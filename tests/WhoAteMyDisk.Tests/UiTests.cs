using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Microsoft.VisualStudio.TestTools.UnitTesting;

// Drives the real window the way a person would: the app is started through Program.Main and stays open for these tests.
[TestClass]
public class UiTests
{
    static Thread app; static int exit = -1;

    // ---- helpers ----
    static T On<T>(Func<T> f) { return Application.Current.Dispatcher.Invoke(f); }
    static void Do(Action a) { Application.Current.Dispatcher.Invoke(a); }
    static Window W { get { return Application.Current.MainWindow; } }
    static T E<T>(string name) where T : class { return (T)W.FindName(name); }
    static void Click(string name) { Do(() => E<ButtonBase>(name).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent))); }
    static string Text(string name) { return On(() => E<TextBlock>(name).Text); }
    static Visibility Vis(string name) { return On(() => E<UIElement>(name).Visibility); }
    static string Speech { get { return Text("Speech"); } }
    static void WaitSay(string expected) { Sandbox.WaitFor(() => Speech == expected, "the assistant to say: " + expected + " (now: " + Speech + ")"); }
    static void WaitSayStart(string key) { string p = L.T(key).Split('{')[0]; Sandbox.WaitFor(() => Speech.StartsWith(p) && Speech.Length > p.Length, "speech " + key); }
    static bool Idle() { return On(() => E<FrameworkElement>("Main").IsEnabled && E<UIElement>("Busy").Visibility != Visibility.Visible && E<UIElement>("Overlay").Visibility != Visibility.Visible); }
    static void WaitIdle() { Sandbox.WaitFor(Idle, "the window to be ready"); }
    static void WaitDialog(string title) { Sandbox.WaitFor(() => Vis("Overlay") == Visibility.Visible && Text("DlgTitle") == title, "dialog: " + title + " (now: " + Text("DlgTitle") + ")"); }
    static void WaitSlip(string title) { Sandbox.WaitFor(() => Vis("Overlay") == Visibility.Visible && Vis("SlipCard") == Visibility.Visible && Text("SlipTitle").StartsWith(title), "the slip: " + title); }
    static List<RowVM> Rows(string list) { return On(() => ((IEnumerable<RowVM>)E<ItemsControl>(list).ItemsSource ?? new RowVM[0]).ToList()); }
    static List<RowVM> AllRows { get { return Rows("SafeList").Concat(Rows("ReviewList")).ToList(); } }
    static RowVM RowOf(string file) { return AllRows.Single(r => r.Row.Files.Any(f => f.FullName == file)); }
    static void Rescan() { Click("Rescan"); WaitIdle(); }
    static void Chip(string panel, string tag) { Do(() => E<Panel>(panel).Children.OfType<RadioButton>().Single(r => (string)r.Tag == tag).IsChecked = true); }
    static void Age(string days) { Click("AgeBtn"); Assert.IsTrue(On(() => E<Popup>("AgePop").IsOpen)); Chip("AgeList", days); WaitIdle(); }
    static string Human(IEnumerable<RowVM> rows) { return Core.Human(rows.Sum(r => r.Row.Size)); }
    static void Fresh() { Fixture.Populate(); Rescan(); }

    [ClassInitialize]
    public static void Start(TestContext _)
    {
        Fixture.Populate(); Settings.Set("lang", "en");
        string json = Path.Combine(Sandbox.Root, "latest.json");
        File.WriteAllText(json, "{\"tag_name\":\"v9.9.9\"}");
        Ui.UpdateUrl = new Uri(json).AbsoluteUri;
        // Keep the test windows off the screen and out of the taskbar, so they do not cover the person's work.
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler((s, e) => {
            var w = (Window)s; w.ShowInTaskbar = false; w.WindowStartupLocation = WindowStartupLocation.Manual; w.Left = w.Top = -30000; }));
        MethodInfo main = typeof(Program).GetMethod("Main", BindingFlags.NonPublic | BindingFlags.Static);
        app = new Thread(() => exit = (int)main.Invoke(null, new object[] { new string[0] }));
        app.SetApartmentState(ApartmentState.STA); app.Start();
        Sandbox.WaitFor(() => Application.Current != null, "the app");
        Sandbox.WaitFor(() => On(() => W != null && W.IsLoaded), "the window");
        WaitIdle();
    }

    [ClassCleanup]
    public static void Stop()
    {
        Application.Current.Dispatcher.BeginInvoke(new Action(() => Application.Current.Shutdown()));
        Assert.IsTrue(app.Join(30000)); Assert.AreEqual(0, exit);
    }

    [TestMethod]
    public void First_look_offers_only_junk_and_tells_about_a_newer_version()
    {
        Fresh();
        List<RowVM> rows = AllRows, junk = rows.Where(r => r.IsSafe).ToList();
        Assert.IsTrue(junk.Count > 0 && rows.Count > junk.Count);
        Assert.IsTrue(rows.All(r => r.IsChecked == r.IsSafe), "only junk is picked for you");
        WaitSay(L.F("say.safe", Human(rows), Human(junk)));
        Assert.AreEqual(L.F("plan.frees", Human(junk)), Text("PlanText"));
        Assert.AreEqual(L.F("total.junk", Human(junk)), On(() => E<Button>("StatJunk").Content));
        Assert.IsFalse(rows.Any(r => r.Row.Files.Any(f => f.FullName == Fixture.Memory)), "memory is never listed");
        Assert.IsTrue(rows.Single(r => r.Row.Files.Any(f => f.FullName == Fixture.Chat)).IsYours);

        Sandbox.WaitFor(() => Vis("Update") == Visibility.Visible, "the update notice");
        StringAssert.Contains(On(() => E<Button>("Update").Content.ToString()), "9.9.9");
        Click("Update"); Assert.AreEqual("https://" + Bill.RepoUrl + "/releases/latest", Sandbox.Launched.Last());
        Click("Star"); Assert.AreEqual("https://" + Bill.RepoUrl, Sandbox.Launched.Last());

        // the mascot looks at the mouse
        Do(() => W.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseMoveEvent }));
        Thread.Sleep(1600); // let the one-shot moods play out
        Assert.AreEqual(Visibility.Visible, Vis("Composer"), "the ask box shows because helpers are installed");
    }

    [TestMethod]
    public void Chips_filters_legend_and_picking_change_the_plan()
    {
        Fresh();
        var expect = new Dictionary<string, Func<RowVM, bool>> {
            { "all", r => true }, { "claude", r => r.App.StartsWith("Claude") }, { "codex", r => r.App == "Codex" },
            { "tools", r => !Core.IsAi(r.App) }, { "safe", r => r.IsSafe } };
        foreach (var c in expect)
        {
            Chip("Intents", c.Key);
            Assert.IsTrue(AllRows.All(r => r.IsChecked == c.Value(r)), c.Key);
        }

        // the junk switch, its list and the two numbers next to the total
        Do(() => E<ToggleButton>("SafeToggle").IsChecked = false); Assert.IsTrue(AllRows.All(r => !r.IsChecked));
        Do(() => E<ToggleButton>("SafeToggle").IsChecked = true); Assert.IsTrue(AllRows.Where(r => r.IsSafe).All(r => r.IsChecked));
        Visibility before = Vis("SafeList");
        Click("SafeDetails"); Assert.AreNotEqual(before, Vis("SafeList"));
        if (Vis("SafeList") == Visibility.Visible) Click("SafeDetails");
        Click("StatJunk"); Assert.AreEqual(Visibility.Visible, Vis("SafeList"));
        Click("StatJunk"); Assert.AreEqual(Visibility.Visible, Vis("SafeList"));
        Click("StatYours");

        // picking by hand
        RowVM vm = RowOf(Fixture.Vm);
        Do(() => vm.IsChecked = true);
        WaitSay(L.F("say.plan", Human(AllRows.Where(r => r.IsChecked))));
        Do(() => { foreach (RowVM r in AllRows) r.IsChecked = false; });
        WaitSay(L.T("say.plan.empty"));
        Assert.AreEqual(L.T("plan.empty"), Text("PlanText")); Assert.IsFalse(On(() => E<Button>("CleanBtn").IsEnabled));

        // "From": hide one tool, then all of them, then everything back
        Click("ToolBtn"); Assert.IsTrue(On(() => E<Popup>("ToolPop").IsOpen));
        int tools = AllRows.Select(r => r.App).Distinct().Count();
        List<ToggleButton> toggles = On(() => E<Panel>("ToolList").Children.OfType<ToggleButton>().ToList());
        Assert.AreEqual(tools, toggles.Count);
        Do(() => toggles[0].IsChecked = false);
        Assert.AreEqual(L.F("tool.btn.some", tools - 1, tools), Text("ToolText"));
        WaitSay(L.F("say.filter", tools - 1, tools));
        Do(() => { foreach (ToggleButton t in toggles) t.IsChecked = false; });
        Assert.AreEqual(0, AllRows.Count); WaitSay(L.F("say.filter", 0, tools));
        Do(() => toggles[0].IsChecked = true); Assert.IsTrue(AllRows.Count > 0);
        Click("ToolAll"); Assert.AreEqual(L.T("tool.btn.all"), Text("ToolText"));

        // nothing shown: the plan is empty but nothing is lost
        Do(() => { foreach (ToggleButton t in E<Panel>("ToolList").Children.OfType<ToggleButton>()) t.IsChecked = false; });
        Chip("Intents", "safe"); Click("ToolAll");

        // the legend under the bar: one group only, then everything again
        List<Button> legend = On(() => E<Panel>("Legend").Children.OfType<Button>().ToList());
        Assert.IsTrue(legend.Count >= 3);
        Do(() => legend[0].RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)));
        StringAssert.StartsWith(Text("ToolText"), L.T("tool.btn.some").Split('{')[0]);
        Do(() => E<Panel>("Legend").Children.OfType<Button>().First().RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)));
        Assert.AreEqual(L.T("tool.btn.all"), Text("ToolText"));

        // "When": older than a week still finds the 60-day-old files; older than a year finds nothing
        Age("7"); Assert.IsTrue(AllRows.Count > 0);
        Age("365"); Assert.AreEqual(0, AllRows.Count); WaitSay(L.T("say.clean"));
        Thread.Sleep(1500); // the happy jump finishes and settles to idle
        Age("0"); Assert.IsTrue(AllRows.Count > 0);
    }

    [TestMethod]
    public void Cleaning_asks_first_and_moves_only_the_picked_junk_to_the_recycle_bin()
    {
        Fresh();
        string log = Path.Combine(Settings.Dir, "history.log");
        if (Directory.Exists(log)) Directory.Delete(log); if (File.Exists(log)) File.Delete(log);
        Click("History"); WaitSay(L.T("say.history.none"));

        Do(() => { foreach (RowVM r in AllRows) r.IsChecked = false; });
        Click("CleanBtn"); Assert.IsTrue(Idle(), "nothing picked: no dialog");
        Chip("Intents", "safe");
        RowVM inWsl = RowOf(Fixture.CursorCache);
        Do(() => inWsl.Row.Target.Where = "WSL Test"); // WSL has no Recycle Bin: the dialog says so

        List<RowVM> junk = AllRows.Where(r => r.IsSafe).ToList();
        string title = L.F("clean.title.bin", Human(junk));
        Click("CleanBtn"); WaitDialog(title);
        Assert.IsTrue(On(() => E<Button>("DlgCancel").IsFocused), "Enter never deletes by accident");
        StringAssert.Contains(Text("DlgBody"), L.T("clean.body.wsl"));
        Click("DlgCancel"); WaitIdle();
        Assert.IsTrue(File.Exists(Fixture.Junk), "cancel keeps everything");

        Click("CleanBtn"); WaitDialog(title); Click("DlgOk");
        WaitSlip(L.F("done.title.bin", Human(junk)));
        Click("DlgStar"); Assert.AreEqual("https://" + Bill.RepoUrl, Sandbox.Launched.Last());
        Assert.AreEqual(Visibility.Collapsed, Vis("DlgCard"), "this window is only the slip");
        Assert.IsTrue(On(() => E<Button>("DlgCopy").IsFocused), "copy is the one thing to do here");
        // the slip: copy and save say that they worked, then go back to their label
        Func<string, string> label = n => On(() => (string)E<Button>(n).Content);
        string slipFile = Path.Combine(Sandbox.Pictures, "who-ate-my-disk-slip.png");
        KeepClipboard(() =>
        {
            Click("DlgCopy"); Assert.AreEqual(L.T("slip.copied"), label("DlgCopy"));
            Assert.AreEqual("1080x1350", On(() => { var c = Clipboard.GetImage(); return c.PixelWidth + "x" + c.PixelHeight; }));
        });
        Click("DlgSave"); Assert.AreEqual(L.T("slip.saved"), label("DlgSave")); Assert.IsTrue(new FileInfo(slipFile).Length > 20000);
        Sandbox.WaitFor(() => label("DlgCopy") == L.T("slip.copy") && label("DlgSave") == L.T("slip.save"), "the labels to come back");
        string pics = Ui.PicturesDir;
        try { Ui.PicturesDir = Path.Combine(Sandbox.Root, "no-such-folder"); Click("DlgSave"); Assert.AreEqual(L.T("slip.failed"), label("DlgSave")); }
        finally { Ui.PicturesDir = pics; }
        WaitSayStart("say.burp");
        Click("SlipClose"); WaitIdle();
        Assert.AreEqual(Visibility.Visible, Vis("DlgCard")); Assert.AreEqual(Visibility.Collapsed, Vis("SlipCard"));
        // what was done stays: only the picked things, each one cleaned, and nothing to pick from
        Assert.AreEqual(junk.Count, AllRows.Count); Assert.IsTrue(AllRows.All(r => junk.Contains(r) && r.State == "done" && r.StateText == L.T("state.done")));
        Assert.AreEqual(L.F("done.title.bin", Human(junk)), Text("PlanText")); Assert.AreEqual("", Text("Status"));
        Assert.AreEqual(Visibility.Collapsed, Vis("Filters")); Assert.AreEqual(Visibility.Collapsed, Vis("CleanBtn")); Assert.AreEqual(Visibility.Visible, Vis("DonePanel"));
        Click("BinBtn"); Assert.AreEqual("shell:RecycleBinFolder", Sandbox.Launched.Last());
        // every file is written down, and the window says where
        Click("LogBtn"); string fileLog = Sandbox.Launched.Last();
        StringAssert.Contains(Text("LogText"), fileLog); StringAssert.StartsWith(fileLog, Path.Combine(Settings.Dir, "logs"));
        string[] written = File.ReadAllLines(fileLog);
        Assert.IsTrue(written.Any(l => l.Contains(L.T("log.bin")) && l.EndsWith(Fixture.Junk)), "a file that went to the bin");
        Assert.IsTrue(written.Any(l => l.Contains(L.T("log.del")) && l.EndsWith(Fixture.CursorCache)), "WSL has no bin: deleted");
        StringAssert.Contains(File.ReadAllText(log), fileLog);
        Click("SlipBtn"); WaitSlip(L.F("done.title.bin", Human(junk))); Click("SlipClose"); WaitIdle();
        Assert.AreEqual(junk.Count, AllRows.Count, "closing the slip reads nothing again");
        Click("AgainBtn"); WaitIdle();
        Assert.IsFalse(AllRows.Any(r => r.IsSafe), "scanning again starts over");
        Assert.AreEqual(Visibility.Visible, Vis("Filters")); Assert.AreEqual(Visibility.Visible, Vis("CleanBtn")); Assert.AreEqual(Visibility.Collapsed, Vis("DonePanel"));

        Assert.IsFalse(File.Exists(Fixture.Junk) || File.Exists(Fixture.CursorCache));
        Assert.IsTrue(File.Exists(Fixture.Chat) && File.Exists(Fixture.Memory) && File.Exists(Fixture.Vm) && File.Exists(Fixture.Npm));
        Assert.IsTrue(File.ReadAllText(log).Contains(L.F("done.title.bin", Human(junk))));
        Click("History"); Assert.AreEqual(log, Sandbox.Launched.Last());
    }

    [TestMethod]
    public void Deleting_for_good_with_an_age_filter_survives_files_that_changed_vanished_or_are_in_use()
    {
        Fixture.Populate(); Age("7");
        string log = Path.Combine(Settings.Dir, "history.log");
        try
        {
            Do(() => E<CheckBox>("Recycle").IsChecked = false);
            Chip("Intents", "all");
            File.WriteAllText(Fixture.CodexChat, "written after the scan");      // too new now: left alone
            File.Delete(Fixture.Git1);                                         // gone since the scan
            RowVM broken = RowOf(Fixture.CursorCache);
            Do(() => broken.Row.Target.Pattern = @"bad|path\Cache");          // this item fails; the others go on
            RowVM wsl = RowOf(Fixture.Npm);
            Do(() => wsl.Row.Target.Where = "WSL Test");
            if (File.Exists(log)) File.Delete(log); Directory.CreateDirectory(log); // the history cannot be written

            int mine = AllRows.Count(r => r.IsYours);
            using (File.Open(Fixture.Vm, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                Click("CleanBtn"); WaitDialog(L.F("clean.title.del", Human(AllRows)));
                StringAssert.StartsWith(Text("DlgBody"), L.F("clean.body.mine", mine));
                Assert.IsTrue(On(() => ((IEnumerable<string[]>)E<ItemsControl>("DlgList").ItemsSource).First()[2].StartsWith("\u26A0")), "the irreplaceable ones come first, marked");
                Click("DlgOk");
                WaitSlip(L.T("done.title.del").Split('{')[0]);
            }
            Click("SlipClose"); WaitIdle();
            Assert.AreEqual(L.F("done.body.failed", "2"), Text("Status")); // the file in use + the item that failed
            Assert.AreEqual("done", AllRows.Single(r => r.Name.Contains(L.T("n.dl"))).State, "a file that vanished is not a failure");
            RowVM vm = AllRows.Single(r => r.Row.Files.Any(f => f.FullName == Fixture.Vm));
            Assert.AreEqual("skip", vm.State); Assert.AreEqual(L.F("done.skipped", "1"), vm.StateText);
            Assert.AreEqual(Visibility.Collapsed, Vis("BinRow"), "nothing went to the bin");
            Assert.AreEqual(Visibility.Collapsed, Vis("LogRow"), "the log could not be written, so none is promised");

            Assert.IsFalse(File.Exists(Fixture.Chat) || File.Exists(Fixture.Git2) || File.Exists(Fixture.Junk) || File.Exists(Fixture.Npm));
            Assert.IsTrue(File.Exists(Fixture.CodexChat), "changed after the scan, so not old any more");
            Assert.IsTrue(File.Exists(Fixture.Vm), "in use");
            Assert.IsTrue(File.Exists(Fixture.Memory), "memory is never deleted");
            Assert.IsTrue(File.Exists(Fixture.CursorCache), "the item that failed");
        }
        finally
        {
            if (Directory.Exists(log)) Directory.Delete(log);
            Do(() => E<CheckBox>("Recycle").IsChecked = true);
            Age("0");
        }
    }

    [TestMethod]
    public void The_wheel_glides_the_list_a_little_under_one_row_per_notch()
    {
        Fresh();
        double height = On(() => W.Height);
        try
        {
            Do(() => W.Height = 700);
            var list = On(() => E<ScrollViewer>("Scroll"));
            Sandbox.WaitFor(() => On(() => list.ScrollableHeight > 130), "a list long enough to scroll");
            Action<int> wheel = delta => Do(() => list.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, delta) { RoutedEvent = UIElement.PreviewMouseWheelEvent }));
            wheel(-120);
            Sandbox.WaitFor(() => On(() => list.VerticalOffset) > 5, "the glide to start");
            Assert.IsTrue(On(() => list.VerticalOffset) < 60, "it glides, it does not jump");
            wheel(-120); // a second notch while still moving adds to the first
            Sandbox.WaitFor(() => Math.Abs(On(() => list.VerticalOffset) - 120) < 0.5, "two notches = 120 px");
            wheel(120 * 50);
            Sandbox.WaitFor(() => On(() => list.VerticalOffset) == 0, "back to the top, never past it");
        }
        finally { Do(() => W.Height = height); }
    }

    [TestMethod]
    public void Share_saves_a_tall_and_a_wide_picture_and_reports_when_it_cannot()
    {
        KeepClipboard(ShareCases);
    }

    // Copying a picture is part of what is tested; put back whatever the person had on the clipboard.
    static void KeepClipboard(Action test)
    {
        DataObject keep = On(() => { var copy = new DataObject(); IDataObject old = Clipboard.GetDataObject();
            if (old != null) foreach (string f in old.GetFormats(false)) try { copy.SetData(f, old.GetData(f)); } catch (Exception) { }
            return copy; });
        try { test(); }
        finally { Do(() => { try { if (keep.GetFormats().Length == 0) Clipboard.Clear(); else Clipboard.SetDataObject(keep, true); } catch (Exception) { } }); }
    }

    static void ShareCases()
    {
        Fresh();
        Click("Share"); WaitSay(L.T("say.share.ok"));
        Assert.IsTrue(File.Exists(Path.Combine(Sandbox.Pictures, "who-ate-my-disk.png")) && File.Exists(Path.Combine(Sandbox.Pictures, "who-ate-my-disk-wide.png")));

        string saved = Ui.PicturesDir;
        try
        {
            Ui.PicturesDir = Sandbox.Make("pictures-blocked");
            Directory.CreateDirectory(Path.Combine(Ui.PicturesDir, "who-ate-my-disk.png")); // a folder where the picture should go
            Click("Share"); WaitSayStart("say.share.fail");
        }
        finally { Ui.PicturesDir = saved; }

        Fixture.Populate(true); Rescan(); // only coding tools: no AI bill to share
        WaitSay(L.F("say.safe.none", Human(AllRows)));
        Click("Share"); WaitSay(L.T("say.share.none"));
    }

    [TestMethod]
    public void Asking_a_helper_needs_consent_once_and_it_can_only_change_the_plan()
    {
        Fresh();
        string log = Path.Combine(Sandbox.Root, "ui-agent.log");
        Environment.SetEnvironmentVariable("FAKE_AGENT_LOG", log);
        try
        {
            Assert.AreEqual(Visibility.Visible, Vis("AgentMore"));
            Click("AgentBtn"); Assert.IsTrue(On(() => E<Popup>("AgentPop").IsOpen));
            Do(() => E<Panel>("Agents").Children.OfType<RadioButton>().Single(r => (string)r.Content == "Gemini").IsChecked = true);
            Assert.AreEqual("gemini", Settings.Get("agent")); Assert.AreEqual("Gemini", Text("AgentText"));

            RowVM vm = RowOf(Fixture.Vm);
            FakeAgent.Mode("ok", "{\"reply\":\"Picked the virtual machine.\",\"select\":[" + vm.Id + "]}");
            Click("Send"); // empty box: nothing happens
            Do(() => E<TextBox>("AskBox").Text = "free 10 GB");
            Assert.AreEqual(Visibility.Collapsed, Vis("AskHint"));
            Click("Send"); WaitDialog(L.F("consent.title", "Gemini"));
            Click("DlgCancel"); WaitIdle();
            Assert.IsFalse(File.Exists(log), "declined: nothing is sent");

            Click("Send"); WaitDialog(L.F("consent.title", "Gemini")); Click("DlgOk");
            WaitSay("Picked the virtual machine.");
            Assert.IsTrue(AllRows.All(r => r.IsChecked == (r.Id == vm.Id)));
            Assert.AreEqual("", On(() => E<TextBox>("AskBox").Text)); Assert.AreEqual(Visibility.Visible, Vis("AskHint"));
            string sent = File.ReadAllText(log);
            StringAssert.Contains(sent, "<<<free 10 GB>>>");
            Assert.IsFalse(sent.Contains(Sandbox.Root), "no file paths leave the PC");

            // asked again: no second consent; Enter sends; a long answer is cut
            FakeAgent.Mode("ok", "{\"reply\":\"" + new string('y', 1000) + "\"}");
            Do(() =>
            {
                TextBox box = E<TextBox>("AskBox"); box.Text = "again";
                foreach (Key k in new[] { Key.A, Key.Enter })
                    box.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(box), 0, k) { RoutedEvent = Keyboard.KeyDownEvent });
            });
            WaitSay(new string('y', 900) + "...");

            FakeAgent.Mode("fail"); Do(() => E<TextBox>("AskBox").Text = "x"); Click("Send");
            WaitSay(L.F("say.ask.fail", "Gemini", "ERROR: boom")); WaitIdle();

            // the buttons on a row: ask about it, open its folder; anything else is ignored
            FakeAgent.Mode("ok", "{\"reply\":\"It is a virtual machine.\"}");
            Action<Func<object>> raise = make => Do(() => E<ItemsControl>("ReviewList").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, make())));
            raise(() => new Button { Tag = vm, Uid = "ask" }); WaitSay("It is a virtual machine.");
            raise(() => new Button { Tag = vm, Uid = "open" }); Assert.AreEqual(vm.Row.Roots[0], Sandbox.Launched.Last());
            raise(() => new Button()); raise(() => new TextBlock());
        }
        finally { FakeAgent.Mode(null); Environment.SetEnvironmentVariable("FAKE_AGENT_LOG", null); }
    }

    [TestMethod]
    public void Without_helpers_or_a_second_language_those_controls_stay_hidden_and_old_releases_are_not_offered()
    {
        var th = All()["th"]; string path = Environment.GetEnvironmentVariable("PATH"), url = Ui.UpdateUrl, recycle = All()["en"]["plan.recycle"];
        try
        {
            All()["en"]["plan.recycle"] = "{braces} are text"; // a translation starting with { must not be read as markup
            All().Remove("th"); Environment.SetEnvironmentVariable("PATH", Environment.SystemDirectory);
            foreach (string json in new[] { "{\"tag_name\":\"v0.0.1\"}", "{\"name\":\"no tag\"}", "{\"tag_name\":null}" })
            {
                string file = Path.Combine(Sandbox.Root, "release-" + Guid.NewGuid().ToString("N") + ".json"); File.WriteAllText(file, json);
                Ui.UpdateUrl = new Uri(file).AbsoluteUri;
                Window w = null; Ui ui = null;
                Do(() =>
                {
                    ui = new Ui(); w = ui.Build();
                    Assert.AreEqual(Visibility.Collapsed, w.FindName("Lang") is UIElement l ? l.Visibility : Visibility.Visible);
                    Assert.AreEqual(Visibility.Collapsed, ((UIElement)w.FindName("Composer")).Visibility);
                    Assert.AreEqual("{braces} are text", ((ContentControl)w.FindName("Recycle")).Content);
                    Assert.AreEqual(Visibility.Collapsed, ((UIElement)w.FindName("AgentMore")).Visibility);
                    Assert.AreEqual("", ((TextBlock)w.FindName("AgentText")).Text);
                    typeof(Ui).GetMethod("CheckUpdate", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(ui, null);
                });
                Thread.Sleep(700);
                Assert.AreEqual(Visibility.Collapsed, On(() => ((UIElement)w.FindName("Update")).Visibility), json);
                Do(() => w.Close());
            }
        }
        finally { All()["th"] = th; All()["en"]["plan.recycle"] = recycle; Environment.SetEnvironmentVariable("PATH", path); Ui.UpdateUrl = url; }
    }

    static Dictionary<string, Dictionary<string, string>> All()
    {
        return (Dictionary<string, Dictionary<string, string>>)typeof(L).GetField("all", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
    }

    class Nasty : Exception { public override string Message { get { throw new InvalidOperationException("even the message fails"); } } }

    [TestMethod]
    public void Errors_are_told_to_the_user_and_the_window_stays_open()
    {
        Fresh();
        Action<string> saved = Ui.Launch;
        Ui.Launch = s => { throw new InvalidOperationException("no app for this"); };
        try { Click("Star"); WaitSay(L.F("say.open.fail", "no app for this")); Rescan(); Thread.Sleep(1600); }
        finally { Ui.Launch = saved; }

        string home = Environment.GetEnvironmentVariable("USERPROFILE");
        try { Environment.SetEnvironmentVariable("USERPROFILE", home + "|bad"); Click("Rescan"); WaitSayStart("say.oops"); WaitIdle(); }
        finally { Environment.SetEnvironmentVariable("USERPROFILE", home); }

        Do(() => Application.Current.Dispatcher.BeginInvoke(new Action(() => { throw new InvalidOperationException("surprise"); })));
        WaitSay(L.F("say.oops", "surprise"));
        Do(() => Application.Current.Dispatcher.BeginInvoke(new Action(() => { throw new Nasty(); })));
        Thread.Sleep(1800); // the error face plays out and settles back to idle
        Assert.IsTrue(On(() => W.IsVisible)); WaitIdle();

        Sandbox.RealLaunch(Path.Combine(Sandbox.Bin, "noop.cmd")); // the real launcher starts things
        Rescan(); Assert.IsTrue(AllRows.Count > 0);
    }

    [TestMethod]
    public void Switching_language_redraws_the_same_results_without_looking_again()
    {
        Fresh();
        int count = AllRows.Count; Window first = On(() => W);
        string saved = Ui.UpdateUrl;
        Ui.UpdateUrl = new Uri(Path.Combine(Sandbox.Root, "no-such-release.json")).AbsoluteUri; // offline: no notice, no error
        try
        {
            Fixture.Clear(); // the files are gone, yet the list stays: it was not read again
            RowVM big = AllRows.First(); Do(() => big.Row.Size = 11L << 30);
            Click("Lang");
            Sandbox.WaitFor(() => On(() => W != first && W.IsLoaded), "the new window"); WaitIdle();
            Assert.AreEqual("ไทย", Text("LangText")); Assert.AreEqual("th", Settings.Get("lang"));
            Assert.AreEqual(count, AllRows.Count);
            Assert.AreEqual(Visibility.Collapsed, Vis("Update"));
            Assert.IsFalse(On(() => first.IsVisible));
            Click("Lang"); Sandbox.WaitFor(() => On(() => W.IsLoaded && E<TextBlock>("LangText").Text == "English"), "English again"); WaitIdle();
        }
        finally { Ui.UpdateUrl = saved; L.Lang = "en"; Settings.Set("lang", "en"); }
    }
}
