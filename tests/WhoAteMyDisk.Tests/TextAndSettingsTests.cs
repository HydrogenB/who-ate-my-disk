using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using Microsoft.VisualStudio.TestTools.UnitTesting;

[TestClass]
public class TextAndSettingsTests
{
    static Dictionary<string, Dictionary<string, string>> All()
    {
        return (Dictionary<string, Dictionary<string, string>>)typeof(L).GetField("all", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
    }
    static void ResetSettings() { typeof(Settings).GetField("d", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, null); }

    [TestCleanup]
    public void Restore() { L.Lang = "en"; }

    [TestMethod]
    public void Every_language_has_every_text_and_english_comes_first()
    {
        Assert.AreEqual(0, L.Missing().Count, string.Join(", ", L.Missing()));
        Assert.AreEqual("en", L.Codes[0]);
        Assert.IsTrue(L.Codes.Count >= 2);
        Assert.AreEqual("ไทย", L.NameOf("th"));
    }

    [TestMethod]
    public void Text_falls_back_to_english_then_to_the_key()
    {
        All()["th"].Remove("say.clean"); // a text one language lacks
        try
        {
            L.Lang = "th";
            Assert.AreEqual(All()["en"]["say.clean"], L.T("say.clean"));
            Assert.AreEqual("no.such.key", L.T("no.such.key"));
            L.Lang = "xx"; Assert.AreEqual(All()["en"]["say.clean"], L.T("say.clean"), "a language that is not loaded");
            var en = All()["en"]; All().Remove("en");
            try { Assert.AreEqual("say.clean", L.T("say.clean"), "no English at all: the key"); }
            finally { All()["en"] = en; }
            L.Lang = "th"; Assert.AreNotEqual(L.T("say.scanning"), All()["en"]["say.scanning"]);
        }
        finally { L.Load(); }
    }

    [TestMethod]
    public void Format_keeps_the_text_when_arguments_do_not_fit()
    {
        Assert.AreEqual(string.Format(L.T("say.oops"), "x"), L.F("say.oops", "x"));
        Assert.AreEqual(L.T("say.oops"), L.F("say.oops")); // "{0}" with nothing to put in it
    }

    [TestMethod]
    public void A_language_file_next_to_the_exe_adds_a_language_and_a_broken_one_is_ignored()
    {
        string dir = Path.Combine(Path.GetDirectoryName(typeof(L).Assembly.Location), "lang"), file = Path.Combine(dir, "zz.txt");
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(file, "# comment\nhello = world\nno equals sign\n=empty key\n\n");
            L.Load();
            CollectionAssert.Contains(L.Codes, "zz");
            Assert.AreEqual("zz", L.NameOf("zz"), "no _name: the code is shown");
            Assert.AreEqual(1, All()["zz"].Count);
            using (File.Open(file, FileMode.Open, FileAccess.Read, FileShare.None)) L.Load(); // unreadable: built-in languages still load
            Assert.AreEqual("en", L.Codes[0]);
        }
        finally { Directory.Delete(dir, true); All().Remove("zz"); }
    }

    [TestMethod]
    public void Saved_language_wins_over_the_system_language()
    {
        Settings.Set("lang", "th"); L.Load(); Assert.AreEqual("th", L.Lang);
        Settings.Set("lang", "xx"); L.Load(); Assert.AreNotEqual("xx", L.Lang);
        var culture = System.Threading.Thread.CurrentThread.CurrentUICulture;
        try
        {
            System.Threading.Thread.CurrentThread.CurrentUICulture = new System.Globalization.CultureInfo("th-TH");
            L.Load(); Assert.AreEqual("th", L.Lang, "nothing saved: the Windows language");
            System.Threading.Thread.CurrentThread.CurrentUICulture = new System.Globalization.CultureInfo("fr-FR");
            L.Load(); Assert.AreEqual("en", L.Lang, "a Windows language we do not have: English");
        }
        finally { System.Threading.Thread.CurrentThread.CurrentUICulture = culture; }
        Settings.Set("lang", "en"); L.Load(); Assert.AreEqual("en", L.Lang);
    }

    [TestMethod]
    public void Settings_survive_a_first_run_and_a_folder_that_cannot_be_written()
    {
        string saved = Settings.Dir;
        try
        {
            Settings.Dir = Sandbox.Make("settings-" + Guid.NewGuid().ToString("N").Substring(0, 6)); ResetSettings();
            Assert.AreEqual("", Settings.Get("agent"), "first run");
            Settings.Set("agent", "codex"); Settings.Set("ok.codex", "1");
            ResetSettings();
            Assert.AreEqual("codex", Settings.Get("agent"));
            Assert.AreEqual("1", Settings.Get("ok.codex"));

            File.WriteAllText(Path.Combine(Settings.Dir, "settings.txt"), "garbage line\n=no key\nlang=th\n");
            ResetSettings(); Assert.AreEqual("th", Settings.Get("lang"));

            File.Delete(Path.Combine(Settings.Dir, "settings.txt")); Directory.CreateDirectory(Path.Combine(Settings.Dir, "settings.txt"));
            Settings.Set("agent", "gemini"); // cannot be saved: still remembered for now
            Assert.AreEqual("gemini", Settings.Get("agent"));
        }
        finally { Settings.Dir = saved; ResetSettings(); }
    }

    [TestMethod]
    public void Thai_font_is_unpacked_once_and_a_failure_falls_back_to_the_windows_font()
    {
        string dir = Path.Combine(Sandbox.Make("fonts-" + Guid.NewGuid().ToString("N").Substring(0, 6)), "fonts");
        string first = Fonts.Thai(dir);
        Assert.IsTrue(first.EndsWith("#Noto Sans Thai, ") && File.Exists(Path.Combine(dir, "NotoSansThai-Regular.ttf")));
        DateTime written = File.GetLastWriteTimeUtc(Path.Combine(dir, "NotoSansThai-Regular.ttf"));
        Assert.AreEqual(first, Fonts.Thai(dir));
        Assert.AreEqual(written, File.GetLastWriteTimeUtc(Path.Combine(dir, "NotoSansThai-Regular.ttf")), "not written again");
        string notADir = Sandbox.Write(Path.Combine(Sandbox.Root, "file-not-folder-" + Guid.NewGuid().ToString("N")));
        Assert.AreEqual("", Fonts.Thai(notADir));
        StringAssert.Contains(Fonts.Thai(), "Noto Sans Thai");
    }

    [TestMethod]
    public void Row_view_shows_plain_names_and_marks_only_what_cannot_come_back()
    {
        var yours = new Row { Target = new Target("Claude Code", "n.chats", Core.Yours, @"%USERPROFILE%\.claude\projects", "d.chats.cc") { Where = "WSL Ubuntu" }, Roots = new List<string> { "C:\\x" }, Files = new List<FileInfo> { new FileInfo("C:\\x\\a") }, Size = 2048 };
        var vm = new RowVM(yours, 7, true);
        Assert.AreEqual(L.T("n.chats") + " \u00B7 WSL Ubuntu", vm.Name);
        Assert.AreEqual("Claude Code", vm.App); Assert.AreEqual(L.T("d.chats.cc"), vm.Note);
        Assert.IsFalse(vm.IsSafe); Assert.IsTrue(vm.IsYours); Assert.AreEqual("2 KB", vm.SizeText);
        Assert.AreEqual(L.F("row.files", "1"), vm.FilesText); Assert.AreEqual("C:\\x", vm.Folder);
        Assert.AreEqual(L.T("risk.gone"), vm.RiskText); Assert.AreEqual(Visibility.Visible, vm.RiskVisibility);
        Assert.AreEqual(Visibility.Visible, vm.AskVisibility); Assert.AreEqual(7, vm.Id);
        Assert.AreEqual(((SolidColorBrush)Palette.For("Claude Code")).Color, ((SolidColorBrush)vm.AppBrush).Color);
        vm.IsChecked = true; // nobody listening yet
        var changed = new List<string>(); vm.PropertyChanged += (s, e) => changed.Add(e.PropertyName);
        vm.IsChecked = false;
        CollectionAssert.AreEqual(new[] { "IsChecked" }, changed); Assert.IsFalse(vm.IsChecked);

        var junk = new RowVM(new Row { Target = new Target("npm", "n.pkgs", Core.Safe, "x", "d.pkgs"), Roots = new List<string>(), Files = new List<FileInfo>() }, 1, false);
        Assert.AreEqual(L.T("n.pkgs"), junk.Name); Assert.IsTrue(junk.IsSafe); Assert.IsFalse(junk.IsYours);
        Assert.AreEqual(Visibility.Collapsed, junk.RiskVisibility); Assert.AreEqual(Visibility.Collapsed, junk.AskVisibility);
    }

    [TestMethod]
    public void Every_ai_app_has_its_own_colour_and_tools_share_one()
    {
        string[] apps = { "Claude Desktop", "Claude Code", "Codex", "Gemini", "Antigravity", "Cursor", "Windsurf", "OpenCode", "npm" };
        List<Color> colours = apps.Select(a => ((SolidColorBrush)Palette.For(a)).Color).ToList();
        Assert.AreEqual(apps.Length, colours.Distinct().Count());
        Assert.AreEqual(((SolidColorBrush)Palette.For("pip (Python)")).Color, colours.Last());
        Assert.IsTrue(Palette.Hex("#FF0000").IsFrozen);
    }
}
