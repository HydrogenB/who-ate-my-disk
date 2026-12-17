// Who Ate My Disk? - finds and removes disk clutter left behind by Claude and Codex/ChatGPT on Windows.
// Single file, no dependencies: builds with the csc.exe that ships with Windows (see build.cmd).
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
public class Target
{
    public string App, Name, Risk, Pattern, Note;
    public string[] Skip; // directory names that are never entered or deleted
    public Target(string app, string name, string risk, string pattern, string note, params string[] skip)
    {
        App = app; Name = name; Risk = risk; Pattern = pattern; Note = note; Skip = skip;
    }
}

public class Row
{
    public Target Target; public List<string> Roots; public List<FileInfo> Files; public long Size;
    // A wildcard target (many matching folders) is shown as one row.
    public string Shown { get { return Roots.Count == 1 ? Roots[0] : Environment.ExpandEnvironmentVariables(Target.Pattern); } }
}

public static class Core
{
    public const string Safe = "Safe", Review = "Review";

    // Only folders listed here are ever scanned. Credentials, settings, skills, plugins,
    // agents and memory are deliberately absent.
    public static List<Target> Targets()
    {
        var t = new List<Target>();

        // ---- Claude Code (CLI) ----
        string cc = "Claude Code";
        t.Add(new Target(cc, "Conversation transcripts", Review, @"%USERPROFILE%\.claude\projects",
            "Chat history per project. Deleting removes /resume for those chats. 'memory' folders are kept.", "memory"));
        t.Add(new Target(cc, "Temp work files", Review, @"%TEMP%\claude",
            "Scratchpads, task outputs and scripts the agent wrote. May contain results you still want."));
        t.Add(new Target(cc, "Uploads", Review, @"%USERPROFILE%\.claude\uploads", "Files attached to past sessions."));
        t.Add(new Target(cc, "File edit checkpoints", Review, @"%USERPROFILE%\.claude\file-history",
            "Backups used to rewind edits in past sessions."));
        t.Add(new Target(cc, "CLI cache", Safe, @"%LOCALAPPDATA%\claude-cli-nodejs\Cache", "Rebuilt automatically."));
        foreach (string d in new[] { "paste-cache", "shell-snapshots", "session-env", "debug", "telemetry" })
            t.Add(new Target(cc, d, Safe, @"%USERPROFILE%\.claude\" + d, "Per-session leftovers. Rebuilt automatically."));

        // ---- Claude Desktop ----
        string cd = "Claude Desktop";
        t.Add(new Target(cd, "Cowork VM image", Review, @"%APPDATA%\Claude\vm_bundles",
            "Virtual machine disk for Cowork. Very large. Downloaded again the next time Cowork is used."));
        t.Add(new Target(cd, "Cowork session files", Review, @"%APPDATA%\Claude\local-agent-mode-sessions",
            "Working files and history of Cowork sessions, including each session's own login copy."));
        t.Add(new Target(cd, "Bundled Claude Code VM", Review, @"%APPDATA%\Claude\claude-code-vm", "Downloaded again when needed."));
        t.Add(new Target(cd, "Bundled Claude Code binary", Review, @"%APPDATA%\Claude\claude-code", "Downloaded again when needed."));
        t.Add(new Target(cd, "Logs", Safe, @"%LOCALAPPDATA%\Claude\Logs", "Old log files."));

        // ---- Codex / ChatGPT ----
        string cx = "Codex";
        t.Add(new Target(cx, "Session transcripts", Review, @"%USERPROFILE%\.codex\sessions",
            "Chat history. Deleting removes those threads from resume."));
        t.Add(new Target(cx, "Archived sessions", Review, @"%USERPROFILE%\.codex\archived_sessions", "Archived chat history."));
        t.Add(new Target(cx, "Generated images", Review, @"%USERPROFILE%\.codex\generated_images",
            "Images Codex created. These are outputs: keep the ones you want first."));
        t.Add(new Target(cx, "Temp git clones", Review, @"%USERPROFILE%\.codex\.tmp\git-*",
            "Temporary clones made while syncing plugins."));
        t.Add(new Target(cx, "Temp folder", Review, @"%TEMP%\codex", "Temporary work files."));
        t.Add(new Target(cx, "Artifact sessions", Review, @"%TEMP%\codex-artifact-session-*", "Temporary artifact build folders."));
        t.Add(new Target(cx, "Work folders", Review, @"%USERPROFILE%\Documents\Codex",
            "Files Codex wrote for your tasks (reports, CSVs, scripts). Check before deleting."));
        t.Add(new Target(cx, "Cache", Safe, @"%USERPROFILE%\.codex\cache", "Plugin and app catalog cache. Rebuilt automatically."));
        t.Add(new Target(cx, "tmp", Safe, @"%USERPROFILE%\.codex\tmp", "Rebuilt automatically."));
        t.Add(new Target(cx, "log", Safe, @"%USERPROFILE%\.codex\log", "Old log files."));
        t.Add(new Target(cx, "App logs", Safe, @"%LOCALAPPDATA%\Packages\OpenAI.Codex_*\LocalCache\Local\Codex\Logs", "Old log files."));

        // ---- Browser-engine caches of the desktop apps (classic install and Store/MSIX install) ----
        var bases = new[] {
            new[] { cd, @"%APPDATA%\Claude" },
            new[] { cd, @"%LOCALAPPDATA%\Packages\Claude_*\LocalCache\Roaming\Claude" },
            new[] { cx, @"%APPDATA%\Codex" },
            new[] { cx, @"%LOCALAPPDATA%\Packages\OpenAI.Codex_*\LocalCache\Roaming\Codex" },
        };
        foreach (string[] b in bases)
            foreach (string d in new[] { "Cache", "Code Cache", "GPUCache", "DawnGraphiteCache", "DawnWebGPUCache", "Crashpad", "logs" })
                t.Add(new Target(b[0], "App " + d, Safe, b[1] + "\\" + d, "Web/graphics cache or logs. Rebuilt automatically. Chats and login are kept."));
        return t;
    }

    // Expands %VARS% and '*' in folder names. Returns only folders that exist.
    public static List<string> Expand(string pattern)
    {
        string full = Environment.ExpandEnvironmentVariables(pattern);
        string root = Path.GetPathRoot(full);
        var found = new List<string>();
        if (string.IsNullOrEmpty(root) || full.Contains("%")) return found; // undefined variable
        found.Add(root);
        foreach (string seg in full.Substring(root.Length).Split(new[] { '\\' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var next = new List<string>();
            foreach (string r in found)
            {
                if (seg.Contains("*")) { try { next.AddRange(Directory.GetDirectories(r, seg)); } catch (Exception) { } }
                else { string p = Path.Combine(r, seg); if (Directory.Exists(p)) next.Add(p); }
            }
            found = next;
        }
        return found;
    }

    static bool IsLink(FileSystemInfo e) { return (e.Attributes & FileAttributes.ReparsePoint) != 0; }

    // Collects files last written before 'cutoff'. Never follows junctions or symlinks.
    public static void Walk(string dir, string[] skip, DateTime cutoff, List<FileInfo> acc)
    {
        try
        {
            foreach (FileSystemInfo e in new DirectoryInfo(dir).EnumerateFileSystemInfos())
            {
                if (IsLink(e)) continue;
                if (e is DirectoryInfo)
                {
                    if (!skip.Contains(e.Name, StringComparer.OrdinalIgnoreCase)) Walk(e.FullName, skip, cutoff, acc);
                }
                else if (e.LastWriteTime < cutoff) acc.Add((FileInfo)e);
            }
        }
        catch (UnauthorizedAccessException) { }
        catch (IOException) { }
    }

    public static List<Row> Scan(DateTime cutoff)
    {
        var rows = new List<Row>();
        foreach (Target t in Targets())
        {
            List<string> roots = Expand(t.Pattern).Where(p => !IsLink(new DirectoryInfo(p))).ToList();
            var files = new List<FileInfo>();
            foreach (string p in roots) Walk(p, t.Skip, cutoff, files);
            if (files.Count > 0) rows.Add(new Row { Target = t, Roots = roots, Files = files, Size = files.Sum(f => f.Length) });
        }
        return rows;
    }

    // Deletes the files, then removes folders left empty. Returns { bytes freed, files that could not be deleted },
    // counted by checking what is really gone afterwards. Roots matched by a wildcard are removed too once empty.
    public static long[] Clean(Row row, bool recycle)
    {
        return Clean(row.Roots, row.Target.Skip, row.Files, recycle, Path.GetFileName(row.Target.Pattern).Contains("*"));
    }

    public static long[] Clean(List<string> roots, string[] skip, List<FileInfo> files, bool recycle, bool removeRoots)
    {
        if (recycle)
        {
            for (int i = 0; i < files.Count; i += 200)
            {
                List<FileInfo> batch = files.Skip(i).Take(200).ToList();
                // A locked file can abort a whole batch, so retry the survivors one by one.
                if (Recycle(batch.Select(f => f.FullName)) != 0)
                    foreach (FileInfo f in batch) if (File.Exists(f.FullName)) Recycle(new[] { f.FullName });
            }
        }
        else
        {
            foreach (FileInfo f in files)
            {
                try { File.SetAttributes(f.FullName, FileAttributes.Normal); File.Delete(f.FullName); }
                catch (Exception) { } // in use or access denied: counted below
            }
        }
        long freed = 0, failed = 0;
        foreach (FileInfo f in files) { if (File.Exists(f.FullName)) failed++; else freed += f.Length; }
        foreach (string root in roots) Prune(root, skip, !removeRoots);
        return new[] { freed, failed };
    }

    static void Prune(string dir, string[] skip, bool isRoot)
    {
        try
        {
            foreach (DirectoryInfo d in new DirectoryInfo(dir).GetDirectories())
                if (!IsLink(d) && !skip.Contains(d.Name, StringComparer.OrdinalIgnoreCase)) Prune(d.FullName, skip, false);
            if (!isRoot && !Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
        }
        catch (Exception) { }
    }

    // shortcut: struct layout is the 64-bit one; a 32-bit build needs Pack = 1.
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct SHFILEOPSTRUCT
    {
        public IntPtr hwnd; public uint wFunc; public string pFrom; public string pTo; public ushort fFlags;
        public bool fAnyOperationsAborted; public IntPtr hNameMappings; public string lpszProgressTitle;
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern int SHFileOperation(ref SHFILEOPSTRUCT op);

    static int Recycle(IEnumerable<string> paths)
    {
        var op = new SHFILEOPSTRUCT();
        op.wFunc = 3; // FO_DELETE
        op.pFrom = string.Join("\0", paths) + "\0\0";
        op.fFlags = 0x40 | 0x10 | 0x4 | 0x400; // ALLOWUNDO | NOCONFIRMATION | SILENT | NOERRORUI
        return SHFileOperation(ref op);
    }

    public static string Human(long b)
    {
        if (b >= 1L << 30) return (b / (double)(1L << 30)).ToString("0.00") + " GB";
        if (b >= 1L << 20) return (b / (double)(1L << 20)).ToString("0.0") + " MB";
        return (b / 1024.0).ToString("0") + " KB";
    }
}


public class RowVM : INotifyPropertyChanged
{
    public Row Row; bool on;
    public RowVM(Row r, long max)
    {
        Row = r; on = r.Target.Risk == Core.Safe; // "Check first" items are never pre-selected
        BarWidth = Math.Max(3, 150.0 * r.Size / Math.Max(1, max));
    }
    public string Name { get { return Row.Target.Name; } }
    public string Note { get { return Row.Target.Note; } }
    public bool IsSafe { get { return Row.Target.Risk == Core.Safe; } }
    public string Risk { get { return IsSafe ? "Safe to delete" : "Check first"; } }
    public string SizeText { get { return Core.Human(Row.Size); } }
    public string FilesText { get { return Row.Files.Count.ToString("N0") + " files"; } }
    public string Folder { get { return Row.Shown; } }
    public double BarWidth { get; private set; }
    public bool IsChecked
    {
        get { return on; }
        set { on = value; if (PropertyChanged != null) PropertyChanged(this, new PropertyChangedEventArgs("IsChecked")); }
    }
    public event PropertyChangedEventHandler PropertyChanged;
}

public class GroupVM
{
    public string Name { get; set; }
    public string SizeText { get; set; }
    public List<RowVM> Items { get; set; }
}

class Ui
{
    Window w; FrameworkElement main, overlay; ProgressBar busy; Panel age; CheckBox recycle;
    ItemsControl list, dlgList; TextBlock total, totalSub, sel, status, speech, dlgTitle, dlgBody;
    Button cleanBtn, rescan, history, share, dlgOk, dlgCancel;
    List<RowVM> rows = new List<RowVM>(); int days; TaskCompletionSource<bool> dlg;
    static readonly string LogPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WhoAteMyDisk", "history.log");

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    T Get<T>(string name) { return (T)w.FindName(name); }

    public Window Build()
    {
        w = (Window)XamlReader.Parse(Xaml);
        main = Get<FrameworkElement>("Main"); overlay = Get<FrameworkElement>("Overlay"); busy = Get<ProgressBar>("Busy");
        age = Get<Panel>("Age"); recycle = Get<CheckBox>("Recycle"); list = Get<ItemsControl>("List"); dlgList = Get<ItemsControl>("DlgList");
        total = Get<TextBlock>("Total"); totalSub = Get<TextBlock>("TotalSub"); sel = Get<TextBlock>("Sel"); status = Get<TextBlock>("Status");
        dlgTitle = Get<TextBlock>("DlgTitle"); dlgBody = Get<TextBlock>("DlgBody");
        cleanBtn = Get<Button>("CleanBtn"); rescan = Get<Button>("Rescan"); history = Get<Button>("History");
        share = Get<Button>("Share"); speech = Get<TextBlock>("Speech");
        w.Icon = Bill.Mascot(); Get<Image>("Mascot").Source = Bill.Mascot();
        share.Click += delegate { Share(); };
        dlgOk = Get<Button>("DlgOk"); dlgCancel = Get<Button>("DlgCancel");

        w.SourceInitialized += delegate { int on = 1; DwmSetWindowAttribute(new WindowInteropHelper(w).Handle, 20, ref on, 4); }; // dark title bar
        w.Loaded += async delegate { await Scan(); };
        rescan.Click += async delegate { await Scan(); };
        cleanBtn.Click += async delegate { await Clean(); };
        history.Click += delegate { if (File.Exists(LogPath)) Process.Start(LogPath); else status.Text = "No cleanups yet."; };
        dlgOk.Click += delegate { dlg.TrySetResult(true); };
        dlgCancel.Click += delegate { dlg.TrySetResult(false); };
        foreach (RadioButton rb in age.Children.OfType<RadioButton>())
            rb.Checked += async (s, e) => { days = int.Parse((string)((RadioButton)s).Tag); await Scan(); };
        list.AddHandler(Button.ClickEvent, new RoutedEventHandler(OnListClick));
        return w;
    }

    void OnListClick(object s, RoutedEventArgs e)
    {
        Button b = e.OriginalSource as Button; if (b == null) return;
        RowVM row = b.Tag as RowVM; GroupVM g = b.Tag as GroupVM;
        if (row != null) Process.Start(row.Row.Roots[0]);
        if (g != null) { bool all = g.Items.All(i => i.IsChecked); foreach (RowVM i in g.Items) i.IsChecked = !all; }
    }

    void SetBusy(bool on) { main.IsEnabled = !on; busy.Visibility = on ? Visibility.Visible : Visibility.Collapsed; }

    async Task Scan()
    {
        SetBusy(true); status.Text = "Scanning..."; Say("searching", "Sniffing around your disk...");
        DateTime cutoff = days == 0 ? DateTime.MaxValue : DateTime.Now.AddDays(-days);
        List<Row> found = await Task.Run(() => Core.Scan(cutoff));
        long max = found.Count == 0 ? 1 : found.Max(r => r.Size);
        rows = found.Select(r => new RowVM(r, max)).ToList();
        foreach (RowVM vm in rows) vm.PropertyChanged += delegate { Summary(); };
        list.ItemsSource = rows.GroupBy(r => r.Row.Target.App).Select(g => new GroupVM
        {
            Name = g.Key, SizeText = Core.Human(g.Sum(x => x.Row.Size)), Items = g.OrderByDescending(x => x.Row.Size).ToList()
        }).ToList();
        SetBusy(false); status.Text = "Nothing is deleted until you press Clean and confirm."; Summary();
        if (rows.Count == 0) Say("happy", "Nothing left to eat. Your disk is clean.");
        else Say("shocked", "Your AI agents ate " + Core.Human(rows.Sum(r => r.Row.Size)) + " of your disk.");
    }

    void Summary()
    {
        long all = rows.Sum(r => r.Row.Size), safe = rows.Where(r => r.IsSafe).Sum(r => r.Row.Size);
        List<RowVM> pick = rows.Where(r => r.IsChecked).ToList();
        string older = days > 0 ? " older than " + days + " days" : "";
        total.Text = rows.Count == 0 ? "All clean" : Core.Human(all);
        totalSub.Text = rows.Count == 0 ? "No AI leftovers found" + older
            : Core.Human(safe) + " safe to delete   |   " + Core.Human(all - safe) + " to check first";
        cleanBtn.IsEnabled = pick.Count > 0;
        cleanBtn.Content = pick.Count == 0 ? "Nothing selected" : "Clean " + Core.Human(pick.Sum(r => r.Row.Size));
        sel.Text = pick.Count + " of " + rows.Count + " items selected" + older;
    }

    async Task Clean()
    {
        List<RowVM> pick = rows.Where(r => r.IsChecked).ToList(); if (pick.Count == 0) return;
        bool rb = recycle.IsChecked == true;
        int review = pick.Count(r => !r.IsSafe);
        bool ok = await Ask(
            (rb ? "Move " : "Permanently delete ") + Core.Human(pick.Sum(r => r.Row.Size)) + (rb ? " to the Recycle Bin?" : "?"),
            pick.Sum(r => r.Row.Files.Count).ToString("N0") + " files in " + pick.Count + " items."
                + (review > 0 ? " " + review + " of them are marked \"Check first\": chat history or files you made." : "")
                + " Close Claude and Codex first, because files they hold open are skipped.",
            pick.Select(r => r.Row.Target.App + " - " + r.Name + "   " + r.SizeText), rb ? "Move to Recycle Bin" : "Delete permanently", true);
        if (!ok) return;

        SetBusy(true); status.Text = "Cleaning...";
        var done = await Task.Run(() => pick.Select(r => new { r, res = Core.Clean(r.Row, rb) }).ToList());
        long freed = done.Sum(d => d.res[0]), failed = done.Sum(d => d.res[1]);
        string title = (rb ? "Moved " : "Freed ") + Core.Human(freed) + (rb ? " to the Recycle Bin" : "");
        List<string> lines = done.Select(d => d.r.Row.Target.App + " - " + d.r.Name + "   " + Core.Human(d.res[0])
            + (d.res[1] > 0 ? "   (" + d.res[1].ToString("N0") + " files skipped)" : "")).ToList();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
            var log = new List<string> { DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "  " + title };
            for (int i = 0; i < done.Count; i++) log.Add("    " + lines[i] + "   " + done[i].r.Folder);
            File.AppendAllLines(LogPath, log);
        }
        catch (Exception) { } // the history file is a convenience; cleaning already happened
        await Scan();
        Say("full", "Burp. " + title + ".");
        await Ask(title,
            (rb ? "Empty the Recycle Bin to get the space back. " : "")
                + (failed > 0 ? failed.ToString("N0") + " files were in use or protected and were left in place. " : "Everything selected was removed. ")
                + "A record of this cleanup is saved under History.",
            lines, "Done", false);
    }

    // Placeholder assistant: the mascot has one idle bob for every mood, and only the line changes.
    // Per-mood animations (searching, shocked, happy, full) plug in here.
    void Say(string mood, string line) { speech.Text = line; }

    void Share()
    {
        if (rows.Count == 0) { status.Text = "Nothing to share yet."; return; }
        string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "who-ate-my-disk.png");
        try
        {
            BitmapSource bmp = Bill.Render(rows.Select(r => r.Row).ToList());
            Bill.Save(bmp, file);
            try { Clipboard.SetImage(bmp); } catch (Exception) { } // clipboard busy: the file is still saved
            status.Text = "Bill image copied to the clipboard and saved to " + file;
        }
        catch (Exception ex) { status.Text = "Could not save the bill image: " + ex.Message; }
    }

    // In-window dialog. 'danger' shows Cancel and focuses it, so Enter never deletes by accident.
    async Task<bool> Ask(string title, string body, IEnumerable<string> items, string okText, bool danger)
    {
        dlgTitle.Text = title; dlgBody.Text = body; dlgList.ItemsSource = items.ToList(); dlgOk.Content = okText;
        dlgCancel.Visibility = danger ? Visibility.Visible : Visibility.Collapsed;
        dlgOk.Style = (Style)w.FindResource(danger ? "Danger" : "Primary");
        main.IsEnabled = false; overlay.Visibility = Visibility.Visible; (danger ? dlgCancel : dlgOk).Focus();
        dlg = new TaskCompletionSource<bool>();
        bool ok = await dlg.Task;
        overlay.Visibility = Visibility.Collapsed; main.IsEnabled = true;
        return ok;
    }

    // Attributes use single quotes so the markup can live in a C# string. Icons are Segoe Fluent/MDL2 glyphs.
    const string Xaml = @"
<Window xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
        Title='Who Ate My Disk?' Width='1100' Height='780' MinWidth='1000' MinHeight='560' WindowStartupLocation='CenterScreen'
        Background='#0E1014' Foreground='#E8EAED' FontFamily='Segoe UI Variable Text, Segoe UI' FontSize='13' UseLayoutRounding='True'>
  <Window.Resources>
    <SolidColorBrush x:Key='Dim' Color='#8B93A1'/>
    <SolidColorBrush x:Key='Card' Color='#161920'/>
    <SolidColorBrush x:Key='Line' Color='#252932'/>
    <SolidColorBrush x:Key='Accent' Color='#FF6A1A'/>
    <FontFamily x:Key='Icons'>Segoe Fluent Icons, Segoe MDL2 Assets</FontFamily>

    <Style x:Key='Btn' TargetType='Button'>
      <Setter Property='Foreground' Value='#E8EAED'/><Setter Property='Background' Value='#222632'/>
      <Setter Property='Padding' Value='16,9'/><Setter Property='Cursor' Value='Hand'/>
      <Setter Property='Template'><Setter.Value>
        <ControlTemplate TargetType='Button'>
          <Border x:Name='b' Background='{TemplateBinding Background}' CornerRadius='10' Padding='{TemplateBinding Padding}'>
            <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Opacity' Value='0.82'/></Trigger>
            <Trigger Property='IsEnabled' Value='False'><Setter TargetName='b' Property='Opacity' Value='0.35'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value></Setter>
    </Style>
    <Style x:Key='Primary' TargetType='Button' BasedOn='{StaticResource Btn}'>
      <Setter Property='Background' Value='#FF6A1A'/><Setter Property='Foreground' Value='#0E1014'/><Setter Property='FontWeight' Value='SemiBold'/>
    </Style>
    <Style x:Key='Danger' TargetType='Button' BasedOn='{StaticResource Btn}'>
      <Setter Property='Background' Value='#FF4D5E'/><Setter Property='Foreground' Value='#0E1014'/><Setter Property='FontWeight' Value='SemiBold'/>
    </Style>
    <Style x:Key='Ghost' TargetType='Button' BasedOn='{StaticResource Btn}'>
      <Setter Property='Background' Value='Transparent'/><Setter Property='Foreground' Value='#FF6A1A'/><Setter Property='Padding' Value='10,5'/>
    </Style>

    <Style x:Key='Check' TargetType='CheckBox'>
      <Setter Property='Cursor' Value='Hand'/>
      <Setter Property='Template'><Setter.Value>
        <ControlTemplate TargetType='CheckBox'>
          <Border x:Name='box' Width='22' Height='22' CornerRadius='7' BorderThickness='1.5' BorderBrush='#4A5060' Background='Transparent'>
            <TextBlock x:Name='tick' Text='&#xE73E;' FontFamily='{StaticResource Icons}' FontSize='13' Foreground='#0E1014'
                       HorizontalAlignment='Center' VerticalAlignment='Center' Visibility='Collapsed'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsChecked' Value='True'>
              <Setter TargetName='box' Property='Background' Value='#FF6A1A'/><Setter TargetName='box' Property='BorderBrush' Value='#FF6A1A'/>
              <Setter TargetName='tick' Property='Visibility' Value='Visible'/>
            </Trigger>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='box' Property='BorderBrush' Value='#FF6A1A'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value></Setter>
    </Style>

    <Style x:Key='Switch' TargetType='CheckBox'>
      <Setter Property='Foreground' Value='#E8EAED'/><Setter Property='Cursor' Value='Hand'/>
      <Setter Property='Template'><Setter.Value>
        <ControlTemplate TargetType='CheckBox'>
          <StackPanel Orientation='Horizontal' Background='Transparent'>
            <Border x:Name='track' Width='40' Height='22' CornerRadius='11' Background='#3A3F4B'>
              <Ellipse x:Name='knob' Width='16' Height='16' Fill='White' HorizontalAlignment='Left' Margin='3,0'/>
            </Border>
            <ContentPresenter Margin='10,0,0,0' VerticalAlignment='Center'/>
          </StackPanel>
          <ControlTemplate.Triggers>
            <Trigger Property='IsChecked' Value='True'>
              <Setter TargetName='track' Property='Background' Value='#FF6A1A'/><Setter TargetName='knob' Property='HorizontalAlignment' Value='Right'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value></Setter>
    </Style>

    <Style x:Key='Chip' TargetType='RadioButton'>
      <Setter Property='Foreground' Value='#8B93A1'/><Setter Property='Cursor' Value='Hand'/>
      <Setter Property='Template'><Setter.Value>
        <ControlTemplate TargetType='RadioButton'>
          <Border x:Name='b' CornerRadius='8' Padding='13,6' Background='Transparent'><ContentPresenter/></Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsChecked' Value='True'>
              <Setter TargetName='b' Property='Background' Value='#2B3040'/><Setter Property='Foreground' Value='#E8EAED'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value></Setter>
    </Style>

    <Style TargetType='ScrollBar'>
      <Setter Property='Width' Value='8'/><Setter Property='MinWidth' Value='8'/><Setter Property='Background' Value='Transparent'/>
      <Setter Property='Template'><Setter.Value>
        <ControlTemplate TargetType='ScrollBar'>
          <Track x:Name='PART_Track' IsDirectionReversed='True'>
            <Track.Thumb><Thumb><Thumb.Template>
              <ControlTemplate TargetType='Thumb'><Border CornerRadius='4' Background='#353A46'/></ControlTemplate>
            </Thumb.Template></Thumb></Track.Thumb>
          </Track>
        </ControlTemplate>
      </Setter.Value></Setter>
    </Style>
  </Window.Resources>

  <Grid>
    <Grid x:Name='Main'>
      <Grid.RowDefinitions><RowDefinition Height='Auto'/><RowDefinition Height='Auto'/><RowDefinition Height='*'/><RowDefinition Height='Auto'/></Grid.RowDefinitions>

      <!-- What did it find, and how much of it is safe? -->
      <Grid Margin='32,26,32,0'>
        <Image x:Name='Mascot' Width='88' Height='88' Margin='-8,-6,0,0' HorizontalAlignment='Left' VerticalAlignment='Top' RenderTransformOrigin='0.5,0.5'>
          <Image.RenderTransform><TransformGroup><RotateTransform/><TranslateTransform/></TransformGroup></Image.RenderTransform>
          <Image.Triggers><EventTrigger RoutedEvent='Loaded'><BeginStoryboard>
            <!-- placeholder idle animation -->
            <Storyboard RepeatBehavior='Forever' AutoReverse='True'>
              <DoubleAnimation Storyboard.TargetProperty='(UIElement.RenderTransform).(TransformGroup.Children)[1].(TranslateTransform.Y)' From='0' To='-6' Duration='0:0:1.1'>
                <DoubleAnimation.EasingFunction><SineEase EasingMode='EaseInOut'/></DoubleAnimation.EasingFunction>
              </DoubleAnimation>
              <DoubleAnimation Storyboard.TargetProperty='(UIElement.RenderTransform).(TransformGroup.Children)[0].(RotateTransform.Angle)' From='-3' To='3' Duration='0:0:1.1'>
                <DoubleAnimation.EasingFunction><SineEase EasingMode='EaseInOut'/></DoubleAnimation.EasingFunction>
              </DoubleAnimation>
            </Storyboard>
          </BeginStoryboard></EventTrigger></Image.Triggers>
        </Image>
        <StackPanel Margin='96,0,0,0'>
          <TextBlock Text='Who Ate My Disk?' FontSize='28' FontWeight='SemiBold' FontFamily='Segoe UI Variable Display, Segoe UI'/>
          <Border Background='{StaticResource Card}' BorderBrush='{StaticResource Line}' BorderThickness='1' CornerRadius='4,12,12,12' Padding='12,6' Margin='0,6,0,0' HorizontalAlignment='Left'><TextBlock x:Name='Speech' Text='Hi. Let me look around.'/></Border>
          <StackPanel Orientation='Horizontal' Margin='0,10,0,0'>
            <TextBlock Text='&#xE72E;' FontFamily='{StaticResource Icons}' Foreground='#3DDC97' VerticalAlignment='Center' Margin='0,1,7,0'/>
            <TextBlock Text='Never touched: logins, settings, skills, plugins and memory.' Foreground='#3DDC97'/>
          </StackPanel>
        </StackPanel>
        <StackPanel HorizontalAlignment='Right'>
          <TextBlock x:Name='Total' Text='...' FontSize='38' FontWeight='SemiBold' HorizontalAlignment='Right' FontFamily='Segoe UI Variable Display, Segoe UI'/>
          <TextBlock x:Name='TotalSub' Text='Scanning' Foreground='{StaticResource Dim}' HorizontalAlignment='Right'/>
        </StackPanel>
      </Grid>

      <DockPanel Grid.Row='1' Margin='32,22,32,0' LastChildFill='False'>
        <Border DockPanel.Dock='Left' Background='{StaticResource Card}' CornerRadius='11' Padding='3'>
          <StackPanel x:Name='Age' Orientation='Horizontal'>
            <RadioButton Style='{StaticResource Chip}' Content='Any age' Tag='0' IsChecked='True'/>
            <RadioButton Style='{StaticResource Chip}' Content='Older than 7 days' Tag='7'/>
            <RadioButton Style='{StaticResource Chip}' Content='30 days' Tag='30'/>
            <RadioButton Style='{StaticResource Chip}' Content='90 days' Tag='90'/>
          </StackPanel>
        </Border>
        <Button x:Name='History' DockPanel.Dock='Right' Style='{StaticResource Btn}' Content='History' Margin='8,0,0,0'/>
        <Button x:Name='Share' DockPanel.Dock='Right' Style='{StaticResource Btn}' Content='Share my bill' Margin='8,0,0,0'/>
        <Button x:Name='Rescan' DockPanel.Dock='Right' Style='{StaticResource Btn}' Content='Rescan' Margin='18,0,0,0'/>
        <CheckBox x:Name='Recycle' DockPanel.Dock='Right' Style='{StaticResource Switch}' IsChecked='True' VerticalAlignment='Center'
                  Content='Move to Recycle Bin instead of deleting'/>
      </DockPanel>

      <ScrollViewer Grid.Row='2' Margin='32,8,14,0' Padding='0,0,18,0' VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled' Focusable='False'>
        <ItemsControl x:Name='List' Focusable='False'>
          <ItemsControl.ItemTemplate><DataTemplate>
            <StackPanel>
              <DockPanel Margin='2,18,0,10' LastChildFill='False'>
                <TextBlock DockPanel.Dock='Left' Text='{Binding Name}' FontSize='16' FontWeight='SemiBold' VerticalAlignment='Center'/>
                <TextBlock DockPanel.Dock='Left' Text='{Binding SizeText}' Foreground='{StaticResource Dim}' Margin='10,1,0,0' VerticalAlignment='Center'/>
                <Button DockPanel.Dock='Right' Style='{StaticResource Ghost}' Content='Select all / none' Tag='{Binding}'/>
              </DockPanel>
              <ItemsControl ItemsSource='{Binding Items}' Focusable='False'>
                <ItemsControl.ItemTemplate><DataTemplate>
                  <Border Background='{StaticResource Card}' BorderBrush='{StaticResource Line}' BorderThickness='1' CornerRadius='14' Padding='18,14' Margin='0,0,0,8'>
                    <Grid>
                      <Grid.ColumnDefinitions>
                        <ColumnDefinition Width='Auto'/><ColumnDefinition Width='*'/><ColumnDefinition Width='150'/><ColumnDefinition Width='Auto'/>
                      </Grid.ColumnDefinitions>
                      <CheckBox Style='{StaticResource Check}' IsChecked='{Binding IsChecked, Mode=TwoWay}' VerticalAlignment='Center' AutomationProperties.Name='{Binding Name}'/>
                      <StackPanel Grid.Column='1' Margin='16,0,18,0'>
                        <StackPanel Orientation='Horizontal'>
                          <TextBlock Text='{Binding Name}' FontSize='14.5' FontWeight='SemiBold'/>
                          <Border x:Name='pill' CornerRadius='9' Padding='9,1,9,2' Margin='10,0,0,0' Background='#16372A' VerticalAlignment='Center'>
                            <TextBlock x:Name='pillText' Text='{Binding Risk}' FontSize='11' FontWeight='SemiBold' Foreground='#3DDC97'/>
                          </Border>
                        </StackPanel>
                        <TextBlock Text='{Binding Note}' Foreground='{StaticResource Dim}' TextWrapping='Wrap' Margin='0,4,0,0'/>
                        <TextBlock Text='{Binding Folder}' Foreground='#596070' FontSize='11.5' FontFamily='Cascadia Mono, Consolas' TextTrimming='CharacterEllipsis' Margin='0,4,0,0'/>
                      </StackPanel>
                      <StackPanel Grid.Column='2' VerticalAlignment='Center'>
                        <TextBlock Text='{Binding SizeText}' FontSize='17' FontWeight='SemiBold' HorizontalAlignment='Right'/>
                        <TextBlock Text='{Binding FilesText}' Foreground='{StaticResource Dim}' FontSize='11.5' HorizontalAlignment='Right'/>
                        <Border Height='4' CornerRadius='2' Background='#252932' Margin='0,7,0,0'>
                          <Border x:Name='bar' Height='4' CornerRadius='2' HorizontalAlignment='Right' Width='{Binding BarWidth}' Background='#3DDC97'/>
                        </Border>
                      </StackPanel>
                      <Button Grid.Column='3' Style='{StaticResource Btn}' Tag='{Binding}' Margin='18,0,0,0' Padding='11,9' VerticalAlignment='Center'
                              ToolTip='Open this folder' AutomationProperties.Name='Open folder'>
                        <TextBlock Text='&#xE838;' FontFamily='{StaticResource Icons}' FontSize='15'/>
                      </Button>
                    </Grid>
                  </Border>
                  <DataTemplate.Triggers>
                    <DataTrigger Binding='{Binding IsSafe}' Value='False'>
                      <Setter TargetName='pill' Property='Background' Value='#3A2C14'/>
                      <Setter TargetName='pillText' Property='Foreground' Value='#FFB454'/>
                      <Setter TargetName='bar' Property='Background' Value='#FFB454'/>
                    </DataTrigger>
                  </DataTemplate.Triggers>
                </DataTemplate></ItemsControl.ItemTemplate>
              </ItemsControl>
            </StackPanel>
          </DataTemplate></ItemsControl.ItemTemplate>
        </ItemsControl>
      </ScrollViewer>

      <Border Grid.Row='3' BorderBrush='{StaticResource Line}' BorderThickness='0,1,0,0' Background='#12141A' Padding='32,16'>
        <DockPanel LastChildFill='False'>
          <StackPanel DockPanel.Dock='Left' VerticalAlignment='Center'>
            <TextBlock x:Name='Sel' FontSize='14'/>
            <TextBlock x:Name='Status' Foreground='{StaticResource Dim}' Text='Nothing is deleted until you press Clean and confirm.'/>
          </StackPanel>
          <Button x:Name='CleanBtn' DockPanel.Dock='Right' Style='{StaticResource Primary}' Content='Clean' FontSize='15' Padding='30,12' IsEnabled='False'/>
        </DockPanel>
      </Border>
      <ProgressBar x:Name='Busy' IsIndeterminate='True' Height='3' VerticalAlignment='Top' BorderThickness='0' Background='Transparent'
                   Foreground='{StaticResource Accent}' Visibility='Collapsed'/>
    </Grid>

    <!-- Approve-before-delete and what-was-deleted dialogs -->
    <Grid x:Name='Overlay' Background='#C0000000' Visibility='Collapsed'>
      <Border Background='#1A1D25' BorderBrush='{StaticResource Line}' BorderThickness='1' CornerRadius='18' Padding='30' Width='520'
              HorizontalAlignment='Center' VerticalAlignment='Center'>
        <StackPanel>
          <TextBlock x:Name='DlgTitle' FontSize='21' FontWeight='SemiBold' TextWrapping='Wrap' FontFamily='Segoe UI Variable Display, Segoe UI'/>
          <TextBlock x:Name='DlgBody' Foreground='{StaticResource Dim}' TextWrapping='Wrap' Margin='0,10,0,14' LineHeight='20'/>
          <Border Background='#12141A' CornerRadius='10' Padding='14,10'>
            <ScrollViewer MaxHeight='230' VerticalScrollBarVisibility='Auto'>
              <ItemsControl x:Name='DlgList'>
                <ItemsControl.ItemTemplate><DataTemplate><TextBlock Text='{Binding}' Margin='0,3' TextTrimming='CharacterEllipsis'/></DataTemplate></ItemsControl.ItemTemplate>
              </ItemsControl>
            </ScrollViewer>
          </Border>
          <StackPanel Orientation='Horizontal' HorizontalAlignment='Right' Margin='0,22,0,0'>
            <Button x:Name='DlgCancel' Style='{StaticResource Btn}' Content='Cancel' IsCancel='True'/>
            <Button x:Name='DlgOk' Style='{StaticResource Danger}' Content='Delete' Margin='10,0,0,0'/>
          </StackPanel>
        </StackPanel>
      </Border>
    </Grid>
  </Grid>
</Window>";
}

// The shareable "storage bill": app names and sizes only, never paths or user names.
static class Bill
{
    public const string RepoUrl = "github.com/HydrogenB/who-ate-my-disk";

    public static BitmapImage Mascot()
    {
        var img = new BitmapImage();
        img.BeginInit();
        img.StreamSource = Assembly.GetExecutingAssembly().GetManifestResourceStream("mascot.png");
        img.CacheOption = BitmapCacheOption.OnLoad;
        img.EndInit(); img.Freeze();
        return img;
    }

    public static BitmapSource Render(List<Row> rows)
    {
        var card = (FrameworkElement)XamlReader.Parse(Xaml);
        ((Image)card.FindName("M")).Source = Mascot();
        ((TextBlock)card.FindName("Big")).Text = Core.Human(rows.Sum(r => r.Size));
        ((TextBlock)card.FindName("Url")).Text = RepoUrl;
        var lines = (Panel)card.FindName("Lines");
        foreach (var g in rows.GroupBy(r => r.Target.App).OrderByDescending(x => x.Sum(r => r.Size)))
        {
            var line = new DockPanel { Margin = new Thickness(0, 3, 0, 3) };
            var size = new TextBlock { Text = Core.Human(g.Sum(r => r.Size)), FontSize = 24, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White };
            DockPanel.SetDock(size, Dock.Right);
            line.Children.Add(size);
            line.Children.Add(new TextBlock { Text = g.Key, FontSize = 24, Foreground = new SolidColorBrush(Color.FromRgb(0x8B, 0x93, 0xA1)) });
            lines.Children.Add(line);
        }
        card.Measure(new Size(1200, 630)); card.Arrange(new Rect(0, 0, 1200, 630)); card.UpdateLayout();
        var bmp = new RenderTargetBitmap(1200, 630, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(card); bmp.Freeze();
        return bmp;
    }

    public static void Save(BitmapSource bmp, string file)
    {
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using (FileStream fs = File.Create(file)) enc.Save(fs);
    }

    const string Xaml = @"
<Border xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
        Width='1200' Height='630' Background='#0E1014' TextElement.FontFamily='Segoe UI Variable Display, Segoe UI'>
  <Grid Margin='72,52'>
    <StackPanel>
      <TextBlock Text='My AI agents ate' FontSize='40' Foreground='#8B93A1'/>
      <TextBlock x:Name='Big' FontSize='132' FontWeight='Bold' Foreground='#FF6A1A' Margin='-6,-16,0,-8'/>
      <TextBlock Text='of my disk.' FontSize='40' Foreground='#E8EAED'/>
      <StackPanel x:Name='Lines' Width='520' HorizontalAlignment='Left' Margin='0,22,0,0'/>
    </StackPanel>
    <Image x:Name='M' Width='256' Height='256' HorizontalAlignment='Right' VerticalAlignment='Top' Margin='0,10,10,0'/>
    <StackPanel VerticalAlignment='Bottom' HorizontalAlignment='Right'>
      <TextBlock Text='How much did yours eat?' FontSize='30' FontWeight='SemiBold' Foreground='#E8EAED' HorizontalAlignment='Right'/>
      <TextBlock x:Name='Url' FontSize='22' Foreground='#8B93A1' Margin='0,4,0,0' HorizontalAlignment='Right'/>
    </StackPanel>
  </Grid>
</Border>";
}

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--selftest") return SelfTest();
        // Scan only (nothing is deleted) and write the shareable bill image.
        if (args.Length > 1 && args[0] == "--bill") { Bill.Save(Bill.Render(Core.Scan(DateTime.MaxValue)), args[1]); return 0; }
        new Application().Run(new Ui().Build());
        return 0;
    }

    // Exit code 0 = pass; otherwise the number of the failed check.
    static int SelfTest()
    {
        string root = Path.Combine(Path.GetTempPath(), "aicleaner-selftest-" + Guid.NewGuid().ToString("N"));
        string t = Path.Combine(root, "target"), outside = Path.Combine(root, "outside");
        try
        {
            Directory.CreateDirectory(Path.Combine(t, "sub")); Directory.CreateDirectory(Path.Combine(t, "memory")); Directory.CreateDirectory(outside);
            string fresh = Path.Combine(t, "sub", "new.txt"), old = Path.Combine(t, "sub", "old.txt"), old2 = Path.Combine(t, "old2.txt");
            string keep = Path.Combine(t, "memory", "keep.txt"), victim = Path.Combine(outside, "victim.txt");
            foreach (string f in new[] { fresh, old, old2, keep, victim }) File.WriteAllText(f, "x");
            foreach (string f in new[] { old, old2, keep, victim }) File.SetLastWriteTime(f, DateTime.Now.AddDays(-60));
            Process.Start(new ProcessStartInfo("cmd", "/c mklink /J \"" + Path.Combine(t, "link") + "\" \"" + outside + "\"") { CreateNoWindow = true, UseShellExecute = false }).WaitForExit();
            if (!Directory.Exists(Path.Combine(t, "link"))) return 1;
            string[] skip = { "memory" };

            Environment.SetEnvironmentVariable("AIC_T", root);
            if (Core.Expand(@"%AIC_T%\tar*\sub").SingleOrDefault() != Path.Combine(t, "sub")) return 2;
            if (Core.Expand(@"%AIC_NOPE%\x").Count != 0 || Core.Expand(@"%AIC_T%\missing").Count != 0) return 3;

            // age filter: only the two old files, not the skipped folder, not through the junction
            var files = new List<FileInfo>();
            Core.Walk(t, skip, DateTime.Now.AddDays(-30), files);
            if (files.Count != 2) return 4;
            var one = new List<string> { t }; long[] r = Core.Clean(one, skip, files, false, false);
            if (r[0] != 2 || r[1] != 0 || File.Exists(old) || File.Exists(old2)) return 5;
            if (!File.Exists(fresh) || !File.Exists(keep) || !File.Exists(victim)) return 6;

            // no age filter, Recycle Bin mode, two paths in one call
            File.WriteAllText(old2, "x");
            files = new List<FileInfo>();
            Core.Walk(t, skip, DateTime.MaxValue, files);
            if (files.Count != 2) return 7;
            r = Core.Clean(one, skip, files, true, false);
            if (r[0] != 2 || r[1] != 0 || File.Exists(fresh) || File.Exists(old2)) return 8;
            if (Directory.Exists(Path.Combine(t, "sub"))) return 9;                       // emptied folder pruned
            if (!File.Exists(keep) || !File.Exists(victim) || !Directory.Exists(t)) return 10; // skip + junction target + root kept
            // wildcard roots: an emptied root is removed, a root that still has content stays
            string g1 = Path.Combine(root, "git-1"), g2 = Path.Combine(root, "git-2");
            Directory.CreateDirectory(g1); Directory.CreateDirectory(Path.Combine(g2, "memory"));
            File.WriteAllText(Path.Combine(g1, "a"), "x"); File.WriteAllText(Path.Combine(g2, "memory", "k"), "x"); File.WriteAllText(Path.Combine(g2, "b"), "x");
            List<string> gs = Core.Expand(@"%AIC_T%\git-*");
            files = new List<FileInfo>();
            foreach (string g in gs) Core.Walk(g, skip, DateTime.MaxValue, files);
            r = Core.Clean(gs, skip, files, false, true);
            if (gs.Count != 2 || r[0] != 2 || Directory.Exists(g1) || !File.Exists(Path.Combine(g2, "memory", "k"))) return 11;
            return 0;
        }
        finally
        {
            try { Directory.Delete(Path.Combine(t, "link")); } catch (Exception) { } // remove the junction itself first
            try { Directory.Delete(root, true); } catch (Exception) { }
        }
    }
}
