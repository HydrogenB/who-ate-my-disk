using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;

// Every place the app looks (home, AppData, temp, settings, PATH, WSL list) is pointed at a throw-away folder
// before any test runs, and checked, so the tests can never read or delete the real user's files.
[TestClass]
public static class Sandbox
{
    public static string Root, Home, Local, Roaming, Temp, Bin, Pictures;
    public static readonly List<string> Launched = new List<string>();
    public static Action<string> RealLaunch;
    public const string NoWsl = @"Software\WhoAteMyDiskTests\NoSuchKey";

    [AssemblyInitialize]
    public static void Init(TestContext _)
    {
        Root = Path.Combine(Path.GetTempPath(), "wamd-tests-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        Home = Make("home"); Local = Make(@"home\AppData\Local"); Roaming = Make(@"home\AppData\Roaming");
        Temp = Make("temp"); Bin = Make("bin"); Pictures = Make("pictures");
        Environment.SetEnvironmentVariable("USERPROFILE", Home);
        Environment.SetEnvironmentVariable("LOCALAPPDATA", Local);
        Environment.SetEnvironmentVariable("APPDATA", Roaming);
        Environment.SetEnvironmentVariable("TEMP", Temp);
        Environment.SetEnvironmentVariable("TMP", Temp);
        Environment.SetEnvironmentVariable("PATH", Bin + ";" + Environment.SystemDirectory);
        Core.LxssKey = NoWsl;
        Settings.Dir = Path.Combine(Local, "WhoAteMyDisk");
        Ui.PicturesDir = Pictures;
        Ui.UpdateUrl = new Uri(Path.Combine(Root, "no-such-release.json")).AbsoluteUri;
        RealLaunch = Ui.Launch;
        Ui.Launch = s => { lock (Launched) Launched.Add(s); };

        foreach (Target t in Core.Targets())
            Assert.IsTrue(Environment.ExpandEnvironmentVariables(t.Pattern).StartsWith(Root), "outside the sandbox: " + t.Pattern);
        Assert.IsTrue(Settings.Dir.StartsWith(Root) && Path.GetTempPath().StartsWith(Root));

        FakeAgent.Build(Bin);
        L.Load(); L.Lang = "en";
    }

    [AssemblyCleanup]
    public static void Cleanup()
    {
        for (int i = 0; i < 5 && Directory.Exists(Root); i++)
            try { Directory.Delete(Root, true); } catch (Exception) { Thread.Sleep(500); }
        EmptyOurRecycled();
    }

    // The clean tests really send sandbox files to the Recycle Bin. Take out exactly those (this run's and any earlier
    // run's): each binned item is a $I file naming where it came from, plus its $R content with the same suffix.
    public static int EmptyOurRecycled()
    {
        string bin = Path.Combine(Path.GetPathRoot(Path.GetTempPath()), "$Recycle.Bin", WindowsIdentity.GetCurrent().User.Value);
        if (!Directory.Exists(bin)) return 0;
        int n = 0;
        foreach (string info in Directory.GetFiles(bin, "$I*"))
        {
            try
            {
                byte[] b = File.ReadAllBytes(info);
                if (b.Length < 24 || !System.Text.Encoding.Unicode.GetString(b, 24, b.Length - 24).Contains("\\wamd-tests-")) continue;
                string data = Path.Combine(bin, "$R" + Path.GetFileName(info).Substring(2));
                if (Directory.Exists(data)) Directory.Delete(data, true); else if (File.Exists(data)) File.Delete(data);
                File.Delete(info); n++;
            }
            catch (Exception) { } // in use: left for the next run
        }
        return n;
    }

    public static string Make(string rel) { string p = Path.Combine(Root, rel); Directory.CreateDirectory(p); return p; }

    public static string Write(string path, int bytes = 100, int daysOld = 60)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllBytes(path, new byte[bytes]);
        File.SetLastWriteTime(path, DateTime.Now.AddDays(-daysOld));
        return path;
    }

    public static void Junction(string link, string target)
    {
        Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/c mklink /J \"" + link + "\" \"" + target + "\"")
            { CreateNoWindow = true, UseShellExecute = false }).WaitForExit();
        Assert.IsTrue(Directory.Exists(link), "junction");
    }

    static FileSystemAccessRule Rule() { return new FileSystemAccessRule(WindowsIdentity.GetCurrent().Name, FileSystemRights.ListDirectory, AccessControlType.Deny); }
    public static void Deny(string dir) { var s = Directory.GetAccessControl(dir); s.AddAccessRule(Rule()); Directory.SetAccessControl(dir, s); }
    public static void Allow(string dir) { var s = Directory.GetAccessControl(dir); s.RemoveAccessRule(Rule()); Directory.SetAccessControl(dir, s); }

    // Runs WPF code that needs a single-threaded apartment.
    public static void Sta(Action a)
    {
        Exception err = null;
        var t = new Thread(() => { try { a(); } catch (Exception e) { err = e; } });
        t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join();
        if (err != null) throw new AssertFailedException(err.ToString());
    }

    public static void WaitFor(Func<bool> done, string what, int ms = 30000)
    {
        var sw = Stopwatch.StartNew();
        while (!done()) { if (sw.ElapsedMilliseconds > ms) Assert.Fail("timed out waiting for " + what); Thread.Sleep(50); }
    }
}

// The things a real install leaves behind, inside the sandbox. All old enough for every age filter.
public static class Fixture
{
    public static string Junk, Chat, Memory, Vm, CodexChat, Git1, Git2, Npm, CursorCache;

    public static void Clear()
    {
        foreach (string d in new[] { Path.Combine(Sandbox.Home, ".claude"), Path.Combine(Sandbox.Home, ".codex"), Path.Combine(Sandbox.Roaming, "Claude"),
                                     Path.Combine(Sandbox.Roaming, "Cursor"), Path.Combine(Sandbox.Local, "npm-cache") })
            if (Directory.Exists(d)) Directory.Delete(d, true);
    }

    public static void Populate(bool toolsOnly = false)
    {
        Clear();
        Npm = Sandbox.Write(Path.Combine(Sandbox.Local, @"npm-cache\c.tgz"), 4000);
        if (toolsOnly) return;
        Junk = Sandbox.Write(Path.Combine(Sandbox.Home, @".claude\paste-cache\p1.txt"), 2000);
        Chat = Sandbox.Write(Path.Combine(Sandbox.Home, @".claude\projects\proj\chat.jsonl"), 3000);
        Memory = Sandbox.Write(Path.Combine(Sandbox.Home, @".claude\projects\proj\memory\m.md"), 500);
        Vm = Sandbox.Write(Path.Combine(Sandbox.Roaming, @"Claude\vm_bundles\vm.img"), 5000);
        CodexChat = Sandbox.Write(Path.Combine(Sandbox.Home, @".codex\sessions\s.jsonl"), 1000);
        Git1 = Sandbox.Write(Path.Combine(Sandbox.Home, @".codex\.tmp\git-1\a"), 700);
        Git2 = Sandbox.Write(Path.Combine(Sandbox.Home, @".codex\.tmp\git-2\b"), 700);
        CursorCache = Sandbox.Write(Path.Combine(Sandbox.Roaming, @"Cursor\Cache\x"), 1500);
    }
}

// Stands in for claude / codex / gemini / opencode. FAKE_AGENT_MODE picks the behaviour; FAKE_AGENT_LOG records what it got.
public static class FakeAgent
{
    const string Src = @"
using System; using System.IO; using System.Text; using System.Threading; using System.Text.RegularExpressions;
class P { static int Main(string[] a) {
  string mode = Environment.GetEnvironmentVariable(""FAKE_AGENT_MODE"") ?? ""ok"", log = Environment.GetEnvironmentVariable(""FAKE_AGENT_LOG"");
  string args = string.Join("" "", a), input;
  if (a.Length > 0 && a[0] == ""run"") input = File.ReadAllText(Regex.Match(args, ""'([^']+)'"").Groups[1].Value);
  else using (var r = new StreamReader(Console.OpenStandardInput(), Encoding.UTF8)) input = r.ReadToEnd();
  if (log != null) File.AppendAllText(log, ""ARGS:"" + args + ""\nINPUT:"" + input + ""\n"", Encoding.UTF8);
  if (mode == ""sleep"") { Thread.Sleep(30000); return 0; }
  if (mode == ""fail"") { Console.WriteLine(""working""); Console.Error.WriteLine(""ERROR: boom""); return 1; }
  if (mode == ""plain"") { Console.Error.WriteLine(""first""); Console.Error.WriteLine(""something broke""); return 2; }
  if (mode == ""long"") { Console.Error.WriteLine(new string('x', 300)); return 3; }
  if (mode == ""empty"") return 0;
  string answer = Environment.GetEnvironmentVariable(""FAKE_AGENT_ANSWER"") ?? ""{\""reply\"":\""ok\""}"";
  int o = Array.IndexOf(a, ""-o"");
  if (o >= 0) File.WriteAllText(a[o + 1], answer);
  else { byte[] b = Encoding.UTF8.GetBytes(answer); Stream s = Console.OpenStandardOutput(); s.Write(b, 0, b.Length); s.Flush(); }
  return 0; } }";

    public static void Build(string bin)
    {
        string exe = Path.Combine(bin, "fakeagent.exe");
        var p = new CompilerParameters { GenerateExecutable = true, OutputAssembly = exe };
        p.ReferencedAssemblies.Add("System.dll");
        CompilerResults r = new Microsoft.CSharp.CSharpCodeProvider().CompileAssemblyFromSource(p, Src);
        Assert.AreEqual(0, r.Errors.Count, string.Join("\n", r.Errors.Cast<CompilerError>().Select(e => e.ToString())));
        foreach (string n in new[] { "codex", "gemini", "opencode" }) File.Copy(exe, Path.Combine(bin, n + ".exe"));
        File.WriteAllText(Path.Combine(bin, "claude.cmd"), "@\"%~dp0fakeagent.exe\" %*\r\n"); // claude arrives as a .cmd, like an npm install
        File.WriteAllText(Path.Combine(bin, "noop.cmd"), "@exit /b 0\r\n");
    }

    public static void Mode(string mode, string answer = null)
    {
        Environment.SetEnvironmentVariable("FAKE_AGENT_MODE", mode);
        Environment.SetEnvironmentVariable("FAKE_AGENT_ANSWER", answer);
    }
}
