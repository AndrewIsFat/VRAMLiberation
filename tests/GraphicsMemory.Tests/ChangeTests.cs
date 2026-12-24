using GraphicsMemory.Core; using Microsoft.Win32;
namespace GraphicsMemory.Tests;

sealed class FakeStore(LimitState s) : ILimitStore
{
    public LimitState Now = s; public int FailAt = -1; public bool FailAlways; int _n;
    public LimitState Read() => Now;
    public void Write(string name, StoredValue v) { _n++; if (_n == FailAt || FailAlways && _n >= FailAt) throw new UnauthorizedAccessException(); Now = (name == LimitNames.Frag ? Now with { Frag = v } : Now with { Cap = v }) with { KeyExists = Now.KeyExists || v.Exists }; }
    public void DeleteKeyIfEmpty() { if (Now.IsDefault) Now = LimitState.Untouched; }
}
sealed class FakeRestore(RestoreOutcome o) : IRestorePoints { public int Calls; public RestorePoint Create(string d) { Calls++; return o == RestoreOutcome.Created ? new(o, 7, DateTime.Now) : new(o); } }

[TestClass] public class ChangeTests
{
    string _dir = ""; BackupFolder _b = null!; DateTime _t = new(2026, 12, 25, 14, 10, 0);
    [TestInitialize] public void Start() { _dir = Path.Combine(Path.GetTempPath(), "gm-test-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_dir); _b = new(_dir); }
    [TestCleanup] public void Stop() => Directory.Delete(_dir, true);
    ChangeEngine Engine(ILimitStore s, RestoreOutcome o = RestoreOutcome.Created) => new(s, _b, new FakeRestore(o), () => _t = _t.AddSeconds(1));
    static readonly HelperRequest Raise = new(ChangeKind.Raise, new Pair(4, 2));
    static LimitState Set(int f, int c) => new(true, StoredValue.Dword(f), StoredValue.Dword(c));

    [TestMethod] public void RaiseThenUndoLeavesNothingBehind()
    {
        var s = new FakeStore(LimitState.Untouched);
        Assert.AreEqual(HelperResult.Done, Engine(s).Run(Raise)); Assert.AreEqual(new Pair(4, 2), s.Now.Effective);
        var r = _b.All().Single(); Assert.AreEqual(ChangeStatus.Done, r.Status); Assert.AreEqual(RestoreOutcome.Created, r.Restore.Outcome); Assert.IsFalse(r.Before.KeyExists);
        Assert.AreEqual(HelperResult.Done, Engine(s).Run(new(ChangeKind.Undo, null, r.Id))); Assert.IsFalse(s.Now.KeyExists); Assert.IsTrue(s.Now.IsDefault);
    }
    [TestMethod] public void UndoPutsOldValuesBack() { var s = new FakeStore(Set(7, 3)); Engine(s).Run(Raise); Engine(s).Run(new(ChangeKind.Undo, null, _b.All()[0].Id)); Assert.AreEqual(new Pair(7, 3), s.Now.Effective); }
    [TestMethod] public void DefaultDeletesBothAndCanBeUndone()
    {
        var s = new FakeStore(Set(4, 2)); Assert.AreEqual(HelperResult.Done, Engine(s).Run(new(ChangeKind.Default))); Assert.IsTrue(s.Now.IsDefault);
        Engine(s).Run(new(ChangeKind.Undo, null, _b.All()[0].Id)); Assert.AreEqual(new Pair(4, 2), s.Now.Effective);
    }
    [TestMethod] public void WrongTypeComesBackExactly()
    {
        var odd = new LimitState(true, new(true, "String", "hello"), StoredValue.Missing); Assert.IsTrue(odd.Odd); Assert.AreEqual(Limits.Default, odd.Effective);
        var s = new FakeStore(odd); Engine(s).Run(Raise); Engine(s).Run(new(ChangeKind.Undo, null, _b.All()[0].Id)); Assert.IsTrue(s.Now.SameValues(odd));
    }
    [TestMethod] [DataRow(1)] [DataRow(2)] public void FailedWriteIsPutBack(int at)
    {
        var s = new FakeStore(LimitState.Untouched) { FailAt = at }; Assert.AreEqual(HelperResult.WriteFailedUndone, Engine(s).Run(Raise));
        Assert.IsTrue(s.Now.IsDefault); Assert.IsFalse(s.Now.KeyExists); Assert.AreEqual(ChangeStatus.RolledBack, _b.All()[0].Status);
    }
    [TestMethod] public void FailureThatCannotBePutBackIsReported() { var s = new FakeStore(LimitState.Untouched) { FailAt = 2, FailAlways = true }; Assert.AreEqual(HelperResult.WriteFailed, Engine(s).Run(Raise)); Assert.AreEqual(ChangeStatus.Failed, _b.All()[0].Status); }

    [TestMethod] [DataRow(RestoreOutcome.OnePerDay, HelperResult.NoRestorePointToday)] [DataRow(RestoreOutcome.Off, HelperResult.RestoreOff)] [DataRow(RestoreOutcome.Failed, HelperResult.RestoreFailed)]
    public void NoRestorePointMeansNoChange(RestoreOutcome o, HelperResult r)
    {
        var s = new FakeStore(LimitState.Untouched); Assert.AreEqual(r, Engine(s, o).Run(Raise)); Assert.IsTrue(s.Now.IsDefault);
        Assert.AreEqual(HelperResult.Done, Engine(s, o).Run(Raise with { SkipRestorePoint = true })); Assert.AreEqual(RestoreOutcome.Skipped, _b.All()[0].Restore.Outcome);
    }
    [TestMethod] public void NoBackupMeansNoChange() { var s = new FakeStore(LimitState.Untouched); var e = new ChangeEngine(s, new(Path.Combine(_dir, "missing")), new FakeRestore(RestoreOutcome.Created)); Assert.AreEqual(HelperResult.BackupFailed, e.Run(Raise)); Assert.IsTrue(s.Now.IsDefault); }
    [TestMethod] public void UnknownOrFailedChangeCannotBeUndone()
    {
        var s = new FakeStore(LimitState.Untouched) { FailAt = 1 }; Assert.AreEqual(HelperResult.NotFound, Engine(s).Run(new(ChangeKind.Undo, null, "20260101-000000")));
        Engine(s).Run(Raise); Assert.AreEqual(HelperResult.NotFound, Engine(s).Run(new(ChangeKind.Undo, null, _b.All()[0].Id)));
    }
    [TestMethod] public void DamagedBackupIsIgnored() { File.WriteAllText(Path.Combine(_dir, "20260101-000000.json"), "{ broken"); File.WriteAllText(Path.Combine(_dir, "note.json"), "{}"); Assert.IsEmpty(_b.All()); }

    [TestMethod] public void HelperTakesOnlyKnownRequests()
    {
        foreach (var ok in new[] { "raise 4 2", "raise 10 5", "raise 1 1", "raise 2 1", "raise 1 5", "raise 4 2 --without-restore-point", "undo 20261225-141001", "default" }) { var q = HelperRequest.Parse(ok.Split(' ')); Assert.IsNotNull(q, ok); CollectionAssert.AreEqual(ok.Split(' '), q.ToArgs()); }
        foreach (var bad in new[] { "", "raise", "raise 0 0", "raise 0 2", "raise 2 0", "raise 11 5", "raise 100 1", "raise 4 6", "raise -4 2", "raise 4 2 3", "raise 04x 2", "RAISE 4 2", "undo", @"undo ..\..\x", "undo 20261225-141001.json", "undo 20261225-141001\n", "default now", "--without-restore-point", "raise 4 2 --x" }) Assert.IsNull(HelperRequest.Parse(bad.Split(' ')), bad);
    }

    [TestMethod] public void RealRegistryCodeOnAScratchKey()
    {
        const string root = @"Software\GraphicsMemoryTest"; var path = root + @"\" + Guid.NewGuid().ToString("N");
        try
        {
            var s = new RegistryLimitStore(Registry.CurrentUser, path); Assert.AreEqual(LimitState.Untouched, s.Read());
            Assert.AreEqual(HelperResult.Done, Engine(s).Run(Raise)); Assert.AreEqual(new Pair(4, 2), s.Read().Effective); Assert.IsNotNull(s.Read().LastWrite);
            using (var k = Registry.CurrentUser.OpenSubKey(path)) { Assert.AreEqual(RegistryValueKind.DWord, k!.GetValueKind(LimitNames.Frag)); Assert.AreEqual(4, k.GetValue(LimitNames.Frag)); }
            Assert.AreEqual(HelperResult.Done, Engine(s).Run(new(ChangeKind.Undo, null, _b.All()[0].Id))); Assert.IsNull(Registry.CurrentUser.OpenSubKey(path));
            foreach (var (kind, data) in new (RegistryValueKind, object)[] { (RegistryValueKind.String, "x"), (RegistryValueKind.QWord, 9L), (RegistryValueKind.Binary, new byte[] { 1, 2 }), (RegistryValueKind.MultiString, new[] { "a", "b" }), (RegistryValueKind.DWord, -1) })
            {
                using (var k = Registry.CurrentUser.CreateSubKey(path)) k.SetValue(LimitNames.Frag, data, kind);
                var before = s.Read(); Assert.AreEqual(Limits.Default, before.Effective); Assert.IsTrue(before.Odd);
                Assert.AreEqual(HelperResult.Done, Engine(s).Run(Raise)); Assert.AreEqual(HelperResult.Done, Engine(s).Run(new(ChangeKind.Undo, null, _b.All()[0].Id))); Assert.IsTrue(s.Read().SameValues(before), kind.ToString());
            }
            Assert.ThrowsExactly<ArgumentException>(() => s.Write("HwSchMode", StoredValue.Dword(2)));
        }
        finally { Registry.CurrentUser.DeleteSubKeyTree(root, false); }
    }
}
