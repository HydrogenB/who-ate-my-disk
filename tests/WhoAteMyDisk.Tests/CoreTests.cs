using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Microsoft.Win32;

[TestClass]
public class CoreTests
{
    string root, t, outside;
    static readonly string[] Skip = { "memory" };
    // As the scan hands them over: size already read, so it is known even after the file is gone.
    static FileInfo Info(string path) { var f = new FileInfo(path); long _ = f.Length; return f; }

    [TestInitialize]
    public void Setup()
    {
        root = Sandbox.Make("core-" + Guid.NewGuid().ToString("N").Substring(0, 6));
        t = Path.Combine(root, "target"); outside = Path.Combine(root, "outside");
        Directory.CreateDirectory(Path.Combine(t, "sub")); Directory.CreateDirectory(Path.Combine(t, "memory")); Directory.CreateDirectory(outside);
        Environment.SetEnvironmentVariable("AIC_T", root);
    }

    [TestMethod]
    public void Expand_resolves_variables_and_wildcards_and_only_returns_existing_folders()
    {
        Assert.AreEqual(Path.Combine(t, "sub"), Core.Expand(@"%AIC_T%\tar*\sub").Single());
        Assert.AreEqual(0, Core.Expand(@"%AIC_NOPE%\x").Count, "undefined variable");
        Assert.AreEqual(0, Core.Expand(@"relative\path").Count, "no drive");
        Assert.AreEqual(0, Core.Expand(@"%AIC_T%\missing").Count);
    }

    [TestMethod]
    public void Expand_skips_a_folder_it_may_not_list()
    {
        string locked = Path.Combine(root, "locked"); Directory.CreateDirectory(Path.Combine(locked, "git-1"));
        Sandbox.Deny(locked);
        try { Assert.AreEqual(0, Core.Expand(@"%AIC_T%\locked\git-*").Count); }
        finally { Sandbox.Allow(locked); }
    }

    [TestMethod]
    public void Walk_honours_age_skip_list_and_never_follows_junctions()
    {
        string fresh = Sandbox.Write(Path.Combine(t, @"sub\new.txt"), 10, 0), old = Sandbox.Write(Path.Combine(t, @"sub\old.txt"));
        string old2 = Sandbox.Write(Path.Combine(t, "old2.txt")), keep = Sandbox.Write(Path.Combine(t, @"memory\keep.txt"));
        Sandbox.Write(Path.Combine(outside, "victim.txt"));
        Sandbox.Junction(Path.Combine(t, "link"), outside);

        var files = new List<FileInfo>();
        Core.Walk(t, Skip, DateTime.Now.AddDays(-30), files);
        CollectionAssert.AreEquivalent(new[] { old, old2 }, files.Select(f => f.FullName).ToList());

        files.Clear(); Core.Walk(t, Skip, DateTime.MaxValue, files);
        CollectionAssert.AreEquivalent(new[] { fresh, old, old2 }, files.Select(f => f.FullName).ToList());
        Assert.IsFalse(files.Any(f => f.FullName == keep));
    }

    [TestMethod]
    public void Walk_ignores_folders_that_are_missing_or_locked()
    {
        var files = new List<FileInfo>();
        Core.Walk(Path.Combine(root, "gone"), Skip, DateTime.MaxValue, files);
        string locked = Path.Combine(root, "locked"); Sandbox.Write(Path.Combine(locked, "a.txt"));
        Sandbox.Deny(locked);
        try { Core.Walk(locked, Skip, DateTime.MaxValue, files); }
        finally { Sandbox.Allow(locked); }
        Assert.AreEqual(0, files.Count);
    }

    [TestMethod]
    public void Delete_counts_what_is_really_gone_keeps_skipped_and_root_and_prunes_empty_folders()
    {
        string a = Sandbox.Write(Path.Combine(t, @"sub\deep\a.txt"), 1000), b = Sandbox.Write(Path.Combine(t, "b.txt"), 500);
        string keep = Sandbox.Write(Path.Combine(t, @"memory\keep.txt")), locked = Sandbox.Write(Path.Combine(t, "locked.txt"), 300);
        Sandbox.Write(Path.Combine(outside, "victim.txt")); Sandbox.Junction(Path.Combine(t, "link"), outside);
        var vanished = new FileInfo(Sandbox.Write(Path.Combine(t, "vanished.txt"), 0)); long cached = vanished.Length; File.Delete(vanished.FullName); // gone since the scan
        var files = new List<FileInfo> { Info(a), Info(b), Info(locked), vanished };
        long[] r;
        using (File.Open(locked, FileMode.Open, FileAccess.Read, FileShare.None))
            r = Core.Clean(new List<string> { t, Path.Combine(root, "gone") }, Skip, files, false, false);
        Assert.AreEqual(1500 + cached, r[0], "bytes freed: a + b");
        Assert.AreEqual(1, r[1], "the locked file is reported, not hidden");
        Assert.IsFalse(File.Exists(a) || File.Exists(b) || Directory.Exists(Path.Combine(t, "sub")));
        Assert.IsTrue(File.Exists(keep) && File.Exists(locked) && Directory.Exists(t) && File.Exists(Path.Combine(outside, "victim.txt")));
    }

    [TestMethod]
    public void Recycle_moves_files_and_retries_one_by_one_when_a_batch_fails()
    {
        string a = Sandbox.Write(Path.Combine(t, @"sub\a.txt"), 200), locked = Sandbox.Write(Path.Combine(t, @"sub\locked.txt"), 100);
        string top = Sandbox.Write(Path.Combine(t, "top.txt"), 10), topLocked = Sandbox.Write(Path.Combine(t, "top-locked.txt"), 1);
        string before = Sandbox.Write(Path.Combine(t, @"a-ok\x.txt"), 20), after = Sandbox.Write(Path.Combine(t, @"z-ok\y.txt"), 30);
        var files = new[] { a, locked, top, topLocked, before, after }.Select(Info).ToList();
        long[] r; int steps = 0;
        using (File.Open(locked, FileMode.Open, FileAccess.Read, FileShare.None))
        using (File.Open(topLocked, FileMode.Open, FileAccess.Read, FileShare.None))
            r = Core.Clean(new List<string> { t }, Skip, files, true, false, n => steps += n);
        Assert.AreEqual(260, r[0], "everything but the two locked files"); Assert.AreEqual(2, r[1]);
        Assert.AreEqual(6, steps, "progress counts every file once");
        Assert.IsFalse(File.Exists(a) || File.Exists(top) || Directory.Exists(Path.GetDirectoryName(before)) || Directory.Exists(Path.GetDirectoryName(after)));
        r = Core.Clean(new List<string> { t }, Skip, new List<FileInfo> { Info(locked), Info(topLocked) }, true, false);
        Assert.AreEqual(101, r[0]); Assert.AreEqual(0, r[1]);
        Assert.IsTrue(Directory.Exists(t), "the root itself stays");
    }

    [TestMethod]
    public void Recycle_sends_a_fully_picked_folder_as_one_item_but_not_one_holding_unpicked_skipped_linked_or_unreadable_things()
    {
        string whole = Sandbox.Write(Path.Combine(t, @"cache\deep\a"), 10); Sandbox.Write(Path.Combine(t, @"cache\b"), 10); Directory.CreateDirectory(Path.Combine(t, @"cache\empty"));
        string partPicked = Sandbox.Write(Path.Combine(t, @"part\picked"), 10), notPicked = Sandbox.Write(Path.Combine(t, @"part\new"), 10);
        string withSkip = Sandbox.Write(Path.Combine(t, @"keep\f"), 10); Sandbox.Write(Path.Combine(t, @"keep\memory\m"), 10);
        string withLink = Sandbox.Write(Path.Combine(t, @"linked\f"), 10); Sandbox.Junction(Path.Combine(t, @"linked\out"), Sandbox.Make("outside-" + Guid.NewGuid().ToString("N")));
        string withShut = Sandbox.Write(Path.Combine(t, @"shut\f"), 10); Directory.CreateDirectory(Path.Combine(t, @"shut\no-entry"));
        Directory.CreateDirectory(Path.Combine(t, "bare")); // nothing in it: left for pruning
        var files = Directory.GetFiles(Path.Combine(t, "cache"), "*", SearchOption.AllDirectories).Concat(new[] { partPicked, withSkip, withLink, withShut }).Select(Info).ToList();
        Sandbox.Deny(Path.Combine(t, @"shut\no-entry"));
        long[] r;
        try { r = Core.Clean(new List<string> { t }, Skip, files, true, false); }
        finally { Sandbox.Allow(Path.Combine(t, @"shut\no-entry")); }
        Assert.AreEqual(60, r[0]); Assert.AreEqual(0, r[1]);
        Assert.IsFalse(Directory.Exists(Path.Combine(t, "cache")), "the whole folder went");
        Assert.IsTrue(File.Exists(notPicked) && File.Exists(Path.Combine(t, @"keep\memory\m")) && Directory.Exists(Path.Combine(t, @"linked\out")));
        Assert.IsFalse(File.Exists(partPicked) || File.Exists(withSkip) || File.Exists(withLink) || File.Exists(withShut));
        Assert.IsTrue(Directory.Exists(t), "the root itself stays");
    }

    [TestMethod]
    public void Recycle_splits_a_huge_folder_so_progress_keeps_moving()
    {
        int big = Core.Big, loose = Core.Loose, batch = Core.Batch;
        try
        {
            Core.Big = 4; Core.Loose = 2; Core.Batch = 2;
            var files = new List<string>();
            foreach (string f in new[] { @"big\a\1", @"big\a\2", @"big\a\3", @"big\b\1", @"big\b\2", @"big\b\3", @"big\c\1", @"big\c\2", @"big\own",
                                         @"flat\1", @"flat\2", @"flat\3", @"flat\4", @"flat\5", @"flat\6", @"part\p1" }) files.Add(Sandbox.Write(Path.Combine(t, f), 10));
            string kept = Sandbox.Write(Path.Combine(t, @"part\keep"), 10);
            var steps = new List<int>();
            long[] r = Core.Clean(new List<string> { t }, Skip, files.Select(Info).ToList(), true, false, steps.Add);
            Assert.AreEqual(160, r[0]); Assert.AreEqual(0, r[1]);
            // big (9 files) goes as a, b, c and its one loose file; flat (6 loose files) is quicker as one move
            CollectionAssert.AreEqual(new[] { 6, 8, 2 }, steps, string.Join(",", steps));
            Assert.IsFalse(Directory.Exists(Path.Combine(t, "big")) || Directory.Exists(Path.Combine(t, "flat")), "the emptied shells are removed");
            Assert.IsTrue(File.Exists(kept));
        }
        finally { Core.Big = big; Core.Loose = loose; Core.Batch = batch; }
    }

    [TestMethod]
    public void Wildcard_roots_are_removed_once_empty_but_kept_while_they_hold_skipped_things()
    {
        Sandbox.Write(Path.Combine(root, @"git-1\a")); Sandbox.Write(Path.Combine(root, @"git-2\b")); Sandbox.Write(Path.Combine(root, @"git-2\memory\k"));
        var row = new Row { Target = new Target("Codex", "n.dl", Core.Review, @"%AIC_T%\git-*", "d.dl", "memory"), Roots = Core.Expand(@"%AIC_T%\git-*"), Files = new List<FileInfo>() };
        foreach (string g in row.Roots) Core.Walk(g, row.Target.Skip, DateTime.MaxValue, row.Files);
        Assert.AreEqual(@"%AIC_T%\git-*".Replace("%AIC_T%", root), row.Shown);
        long[] r = Core.Clean(row, false);
        Assert.AreEqual(2, row.Roots.Count); Assert.AreEqual(200, r[0]);
        Assert.IsFalse(Directory.Exists(Path.Combine(root, "git-1")));
        Assert.IsTrue(File.Exists(Path.Combine(root, @"git-2\memory\k")));
    }

    [TestMethod]
    public void Wsl_items_are_deleted_directly_because_there_is_no_recycle_bin()
    {
        string f = Sandbox.Write(Path.Combine(t, "w.txt"), 50);
        var row = new Row { Target = new Target("Codex", "n.logs", Core.Safe, @"%AIC_T%\target", "d.logs") { Where = "WSL Test" }, Roots = new List<string> { t }, Files = new List<FileInfo> { Info(f) } };
        Assert.AreEqual(t, row.Shown);
        long[] r = Core.Clean(row, true);
        Assert.AreEqual(50, r[0]); Assert.IsFalse(File.Exists(f));
    }

    [TestMethod]
    public void Scan_finds_only_known_places_skips_memory_and_ignores_a_root_that_is_a_junction()
    {
        Fixture.Populate();
        Sandbox.Write(Path.Combine(outside, "victim.txt"));
        string uploads = Path.Combine(Sandbox.Home, @".claude\uploads");
        Sandbox.Junction(uploads, outside);
        try
        {
            List<Row> rows = Core.Scan(DateTime.MaxValue);
            Assert.IsTrue(rows.All(r => r.Files.Count > 0 && r.Size == r.Files.Sum(f => f.Length)));
            List<string> all = rows.SelectMany(r => r.Files).Select(f => f.FullName).ToList();
            CollectionAssert.Contains(all, Fixture.Junk); CollectionAssert.Contains(all, Fixture.Chat); CollectionAssert.Contains(all, Fixture.Npm);
            CollectionAssert.DoesNotContain(all, Fixture.Memory);
            Assert.IsFalse(all.Any(f => f.StartsWith(outside)), "a junction is never followed");
            Assert.AreEqual(2, rows.Single(r => r.Target.Name == "n.dl").Roots.Count);
            Assert.AreEqual(0, Core.Scan(DateTime.Now.AddDays(-365)).Count, "nothing is older than a year");
        }
        finally { Directory.Delete(uploads); Fixture.Clear(); }
    }

    [TestMethod]
    public void Targets_cover_wsl_distros_but_not_docker_and_survive_a_broken_registry()
    {
        const string key = @"Software\WhoAteMyDiskTests\Lxss";
        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(key))
        {
            using (RegistryKey a = k.CreateSubKey("{a}")) a.SetValue("DistributionName", "Ubuntu");
            using (RegistryKey b = k.CreateSubKey("{b}")) b.SetValue("DistributionName", "docker-desktop-data");
            k.CreateSubKey("{c}").Dispose();
        }
        try
        {
            Core.LxssKey = key;
            List<Target> wsl = Core.Targets().Where(x => x.Where != "").ToList();
            Assert.IsTrue(wsl.Count > 0 && wsl.All(x => x.Where == "WSL Ubuntu" && x.Pattern.StartsWith(@"\\wsl.localhost\Ubuntu\") && x.Skip.Contains("memory")));
            Core.LxssKey = null; // the registry cannot be read
            Assert.IsFalse(Core.Targets().Any(x => x.Where != ""));
        }
        finally { Core.LxssKey = Sandbox.NoWsl; Registry.CurrentUser.DeleteSubKeyTree(@"Software\WhoAteMyDiskTests"); }
    }

    [TestMethod]
    public void Never_targets_logins_settings_skills_plugins_or_memory()
    {
        foreach (Target x in Core.Targets())
            foreach (string bad in new[] { "credentials", "auth.json", "settings.json", "config.toml", @"\skills", @"\plugins", @"\agents", @"\memory", "CLAUDE.md", "AGENTS.md" })
                Assert.IsFalse(x.Pattern.IndexOf(bad, StringComparison.OrdinalIgnoreCase) >= 0, x.Pattern);
        Assert.IsTrue(Core.Targets().Where(x => x.Name == "n.chats").All(x => x.Risk == Core.Yours), "chats are always marked as irreplaceable");
    }

    [TestMethod]
    public void Every_target_has_a_name_and_a_note_in_every_language()
    {
        foreach (string lang in L.Codes)
        {
            L.Lang = lang;
            Assert.IsFalse(Core.Targets().Any(x => L.T(x.Name) == x.Name || L.T(x.Note) == x.Note), lang);
        }
        L.Lang = "en";
    }

    [TestMethod]
    public void Human_sizes()
    {
        Assert.AreEqual((1.5).ToString("0.00") + " GB", Core.Human(3L << 29));
        Assert.AreEqual((2.0).ToString("0.0") + " MB", Core.Human(2L << 20));
        Assert.AreEqual("2 KB", Core.Human(2048));
        Assert.IsTrue(Core.IsAi("Codex") && !Core.IsAi("npm"));
    }
}
