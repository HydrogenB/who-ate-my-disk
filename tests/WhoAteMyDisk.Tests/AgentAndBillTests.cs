using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Media.Imaging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

[TestClass]
public class AgentTests
{
    string log;

    [TestInitialize]
    public void Setup()
    {
        log = Path.Combine(Sandbox.Root, "agent-" + Guid.NewGuid().ToString("N") + ".log");
        Environment.SetEnvironmentVariable("FAKE_AGENT_LOG", log);
    }

    [TestCleanup]
    public void Done() { FakeAgent.Mode(null); Environment.SetEnvironmentVariable("FAKE_AGENT_LOG", null); Agent.TimeoutMs = 120000; }

    static AgentDef Def(string id) { return Agent.Installed().Single(a => a.Id == id); }

    [TestMethod]
    public void Only_installed_tools_are_offered_and_a_bad_path_entry_is_skipped()
    {
        string path = Environment.GetEnvironmentVariable("PATH");
        try
        {
            Environment.SetEnvironmentVariable("PATH", "bad<path;;" + path);
            List<AgentDef> found = Agent.Installed();
            CollectionAssert.AreEqual(new[] { "claude", "codex", "gemini", "opencode" }, found.Select(a => a.Id).ToList());
            Assert.IsTrue(Def("claude").Exe.EndsWith("claude.cmd") && Def("codex").Exe.EndsWith("codex.exe"));
            Assert.AreEqual("Claude Code", Def("claude").Label);
            Environment.SetEnvironmentVariable("PATH", null);
            Assert.AreEqual(0, Agent.Installed().Count);
        }
        finally { Environment.SetEnvironmentVariable("PATH", path); }
    }

    [TestMethod]
    public void Each_tool_gets_the_request_read_only_and_answers()
    {
        FakeAgent.Mode("ok", "{\"reply\":\"สวัสดี\"}");
        foreach (string id in new[] { "claude", "codex", "gemini", "opencode" })
            Assert.AreEqual("{\"reply\":\"สวัสดี\"}", Agent.Ask(Def(id), "ขอพื้นที่คืน " + id).Trim(), id);
        string seen = File.ReadAllText(log);
        foreach (string id in new[] { "claude", "codex", "gemini", "opencode" }) StringAssert.Contains(seen, "ขอพื้นที่คืน " + id); // UTF-8 all the way
        StringAssert.Contains(seen, "--tools  --no-session-persistence"); StringAssert.Contains(seen, "--sandbox read-only"); StringAssert.Contains(seen, "run --agent plan"); // "--tools" gets an empty argument
        Assert.AreEqual(0, Directory.GetFiles(Path.GetTempPath(), "tmp*.tmp").Length, "temp files are removed");
    }

    [TestMethod]
    public void A_failing_tool_reports_its_most_useful_line()
    {
        AgentDef g = Def("gemini");
        foreach (var c in new[] { new[] { "fail", "ERROR: boom" }, new[] { "plain", "something broke" }, new[] { "empty", "it gave no answer" } })
        {
            FakeAgent.Mode(c[0]);
            Assert.AreEqual(c[1], Assert.ThrowsException<Exception>(() => Agent.Ask(g, "q")).Message, c[0]);
        }
        FakeAgent.Mode("long");
        Assert.AreEqual(new string('x', 220) + "...", Assert.ThrowsException<Exception>(() => Agent.Ask(g, "q")).Message);
        FakeAgent.Mode("empty");
        Assert.AreEqual("it gave no answer", Assert.ThrowsException<Exception>(() => Agent.Ask(Def("codex"), "q")).Message, "codex writes its answer to a file");
    }

    [TestMethod]
    public void A_tool_that_hangs_is_stopped()
    {
        FakeAgent.Mode("sleep"); Agent.TimeoutMs = 1500;
        Assert.AreEqual("no answer after 2 minutes", Assert.ThrowsException<Exception>(() => Agent.Ask(Def("claude"), "q")).Message);
    }

    [TestMethod]
    public void A_tool_that_cannot_start_is_an_error()
    {
        Assert.ThrowsException<System.ComponentModel.Win32Exception>(() => Agent.Ask(new AgentDef { Id = "gemini", Label = "Gemini", Exe = Path.Combine(Sandbox.Bin, "missing.exe") }, "q"));
    }

    [TestMethod]
    public void Answers_are_untrusted_only_reply_and_ids_are_taken()
    {
        string reply; List<int> select;
        Agent.Parse("  just words  ", out reply, out select); Assert.AreEqual("just words", reply); Assert.IsNull(select);
        Agent.Parse("} backwards {", out reply, out select); Assert.IsNull(select);
        Agent.Parse("noise {\"reply\":\"hi\",\"select\":[1,\"2\",null,\"x\",3.0]} noise", out reply, out select);
        Assert.AreEqual("hi", reply); CollectionAssert.AreEqual(new[] { 1, 2 }, select);
        Agent.Parse("{\"reply\":null,\"select\":\"1,2\"}", out reply, out select);
        Assert.AreEqual("{\"reply\":null,\"select\":\"1,2\"}", reply); Assert.IsNull(select);
        Agent.Parse("{not json}", out reply, out select); Assert.AreEqual("{not json}", reply); Assert.IsNull(select);
        Agent.Parse("{\"select\":[]}", out reply, out select); Assert.AreEqual(0, select.Count);
    }
}

[TestClass]
public class BillTests
{
    static List<Row> Rows(params string[] apps)
    {
        return apps.Select((a, i) => new Row { Target = new Target(a, "n.chats", Core.Yours, "x", "d.chats.cc"), Roots = new List<string>(), Files = new List<FileInfo>(), Size = (i + 1) * (1L << 30) }).ToList();
    }

    [TestMethod]
    public void The_bill_comes_in_two_sizes_with_at_most_five_apps()
    {
        string wide = Path.Combine(Sandbox.Root, "bill.png"), tall = Path.Combine(Sandbox.Root, "bill-tall.png");
        Sandbox.Sta(() =>
        {
            List<Row> rows = Rows("Claude Code", "Codex", "Gemini", "Cursor", "Windsurf", "OpenCode", "Codex");
            BitmapSource w = Bill.Render(rows), t = Bill.Render(rows, true);
            Assert.AreEqual(1200, w.PixelWidth); Assert.AreEqual(630, w.PixelHeight);
            Assert.AreEqual(1080, t.PixelWidth); Assert.AreEqual(1920, t.PixelHeight);
            Bill.Save(w, wide); Bill.Save(t, tall);
            Assert.AreEqual(512, Bill.Icon().PixelWidth > 0 ? 512 : 0);
            Bill.Render(Rows()); // nothing found: still a picture
        });
        Assert.IsTrue(new FileInfo(wide).Length > 10000 && new FileInfo(tall).Length > 10000);
    }

    [TestMethod]
    public void Command_line_writes_the_bill_from_a_scan_without_deleting_anything()
    {
        Fixture.Populate();
        try
        {
            MethodInfo main = typeof(Program).GetMethod("Main", BindingFlags.NonPublic | BindingFlags.Static);
            string wide = Path.Combine(Sandbox.Root, "cli.png"), tall = Path.Combine(Sandbox.Root, "cli-tall.png");
            Sandbox.Sta(() =>
            {
                Assert.AreEqual(0, main.Invoke(null, new object[] { new[] { "--bill", wide } }));
                Assert.AreEqual(0, main.Invoke(null, new object[] { new[] { "--bill-tall", tall } }));
            });
            Assert.IsTrue(File.Exists(wide) && File.Exists(tall));
            Assert.IsTrue(File.Exists(Fixture.Chat) && File.Exists(Fixture.Junk));
        }
        finally { Fixture.Clear(); L.Lang = "en"; }
    }
}
