using NotebookDoctor.Services;

namespace NotebookDoctor.Tests;

public class CleanSafetyTests
{
    private static readonly KnownPlaces Places = new(
        @"C:\Windows", @"C:\Program Files", @"C:\Program Files (x86)", @"C:\Program Files\Common Files", @"C:\Program Files (x86)\Common Files",
        @"C:\ProgramData", @"C:\Users\ana", @"C:\Users\ana\AppData\Roaming", @"C:\Users\ana\AppData\Local",
        @"C:\Users\ana\Desktop", @"C:\Users\Public\Desktop", @"C:\Users\ana\AppData\Roaming\Microsoft\Windows\Start Menu",
        @"C:\ProgramData\Microsoft\Windows\Start Menu", [@"C:\Users\ana\Documents", @"C:\Users\ana\Pictures"]);

    [Theory]
    [InlineData(@"C:\Users\ana\AppData\Local\Google\Chrome\User Data\Default\Login Data")]
    [InlineData(@"C:\Users\ana\AppData\Roaming\Mozilla\Firefox\Profiles\x\key4.db")]
    [InlineData(@"C:\Users\ana\AppData\Local\Jogo\Saves\slot1")]
    [InlineData(@"C:\X\cookies")]
    [InlineData(@"C:\X\Local Storage\leveldb")]
    public void BlockedWords_ProtectCredentialsAndSaves(string path) => Assert.True(CleanSafety.HasBlockedWord(path));

    [Fact]
    public void BlockedWords_AllowOrdinaryCache() => Assert.False(CleanSafety.HasBlockedWord(@"C:\Users\ana\AppData\Local\App\Cache"));

    [Fact]
    public void CommunityRules_NeverDeleteExecutables_ButBuiltinMay()
    {
        string[] patterns = ["*.tmp", "setup.exe", "lib.dll", "*", "run.ps1"];
        Assert.Equal(["*.tmp", "*"], CleanSafety.UsablePatterns(patterns, RuleOrigin.Community));
        Assert.Equal(patterns, CleanSafety.UsablePatterns(patterns, RuleOrigin.Builtin));
        Assert.Empty(CleanSafety.UsablePatterns([@"sub\a.tmp", "", "../x"], RuleOrigin.Builtin));
    }

    [Theory]
    [InlineData(@"C:\Users\ana\AppData\Local\Temp", true)]
    [InlineData(@"C:\Users\ana\..\..\Windows", false)]
    [InlineData(@"\\servidor\share\x", false)]
    [InlineData(@"C:\", true)]
    [InlineData(@"relativo\x", false)]
    public void PlainPath_RejectsTraversalAndNetwork(string path, bool expected) => Assert.Equal(expected, CleanSafety.IsPlainPath(path));

    [Theory]
    [InlineData(@"C:\Windows\Temp", true)]
    [InlineData(@"C:\Windows\SoftwareDistribution\Download", true)]
    [InlineData(@"C:\Windows\System32", false)]
    [InlineData(@"C:\Windows\WinSxS", false)]
    [InlineData(@"C:\Users\ana\Documents\x", false)]
    [InlineData(@"C:\Users\ana\AppData\Local\Temp", true)]
    public void DirAllowed_OnlyKnownSafeAreas(string dir, bool expected) =>
        Assert.Equal(expected, CleanSafety.DirAllowed(dir, true, false, ["*"], Places));

    [Fact]
    public void DirAllowed_NeverRemovesWindowsFolderItself() =>
        Assert.False(CleanSafety.DirAllowed(@"C:\Windows\Temp", true, true, ["*"], Places));

    [Fact]
    public void DirAllowed_RequiresPatterns() =>
        Assert.False(CleanSafety.DirAllowed(@"C:\Users\ana\AppData\Local\Temp", true, false, [], Places));

    [Theory]
    [InlineData(@"HKEY_CURRENT_USER\Software\FooCorp", false)]
    [InlineData(@"HKEY_CURRENT_USER\Software\FooCorp\Bar", true)]
    [InlineData(@"HKEY_CURRENT_USER\Software\FooCorp\Bar\Recent", true)]
    [InlineData(@"HKEY_CURRENT_USER\Software", false)]
    [InlineData(@"HKEY_CURRENT_USER\Software\Microsoft", false)]
    [InlineData(@"HKEY_CURRENT_USER\Software\Classes\.txt", false)]
    [InlineData(@"HKEY_LOCAL_MACHINE\Software\Microsoft\Windows\CurrentVersion\Run", false)]
    [InlineData(@"HKEY_LOCAL_MACHINE\Software\Microsoft\Windows\CurrentVersion\Uninstall\x", false)]
    [InlineData(@"HKEY_LOCAL_MACHINE\Software\Microsoft\Windows Defender\x", false)]
    [InlineData(@"HKEY_USERS\x\Software\Foo", false)]
    [InlineData(@"HKEY_CURRENT_USER\Software\Foo\..\Microsoft", false)]
    [InlineData(@"HKEY_CURRENT_USER\Software\Google\Chrome\Login Data", false)]
    public void RegKeyAllowed_GuardsSystemBranches(string key, bool expected) => Assert.Equal(expected, CleanSafety.RegKeyAllowed(key));

    [Fact]
    public void NeedsAdmin_OutsideUserProfileAndHklm()
    {
        static FileTarget T(string dir) => new(dir, ["*"], true, false, 0, [], []);
        Assert.False(CleanSafety.NeedsAdmin(T(@"C:\Users\ana\AppData\Local\Temp"), Places));
        Assert.True(CleanSafety.NeedsAdmin(T(@"C:\Windows\Temp"), Places));
    }
}

public class GlobAndParserTests
{
    [Theory]
    [InlineData("*.tmp", "a.TMP", true)]
    [InlineData("*.tmp", "a.tmpx", false)]
    [InlineData("a?c", "abc", true)]
    [InlineData("a?c", "ac", false)]
    [InlineData("*", "qualquer", true)]
    [InlineData("log*.txt", "log2026.txt", true)]
    [InlineData("*a*b", "xaxb", true)]
    public void Glob_Matches(string pattern, string text, bool expected) => Assert.Equal(expected, Glob.IsMatch(pattern, text));

    [Fact]
    public void Winapp2_ParsesRuleWithFileAndRegistryKeys()
    {
        const string text = """
            [Foo Cache *]
            LangSecRef=3025
            Detect=HKCU\Software\Foo
            Default=False
            FileKey1=%AppData%\Foo\Cache|*.*|RECURSE
            RegKey1=HKCU\Software\Foo\Recent

            """;
        var rule = Assert.Single(Winapp2Parser.Parse(text));
        Assert.Equal("Foo Cache", rule.Name);
        Assert.Single(rule.FileKeys);
        Assert.True(rule.FileKeys[0].Recurse);
        Assert.Single(rule.RegKeys);
        Assert.Equal(RuleOrigin.Community, rule.Origin);
        Assert.False(rule.DefaultOn);
    }

    [Fact]
    public void Winapp2_GarbageDoesNotThrow() => Assert.Empty(Winapp2Parser.Parse("isto não é um arquivo de regras\n\n[sem chaves]\n"));
}

public class BackupRulesTests
{
    [Fact]
    public void EntryName_RoundTripsPath()
    {
        string entry = BackupRules.EntryName(@"C:\Program Files\App\a.dll");
        Assert.Equal("C/Program Files/App/a.dll", entry);
        Assert.Equal(@"C:\Program Files\App\a.dll", BackupRules.PathOfEntry(entry));
    }

    [Theory]
    [InlineData("C/Users/ana/Foo/a.txt", true)]
    [InlineData("C/Users/ana/Foo/../../Windows/x.dll", false)]
    [InlineData("D/Users/ana/Foo/a.txt", false)]
    [InlineData("C/Users/ana/Outra/a.txt", false)]
    public void FolderTarget_NeverEscapesTheFolder(string entry, bool allowed) =>
        Assert.Equal(allowed, BackupRules.FolderTarget(entry, @"C:\Users\ana\Foo") is not null);

    [Theory]
    [InlineData("backup.reg", true)]
    [InlineData(@"..\x.reg", false)]
    [InlineData("a/b.reg", false)]
    [InlineData("C:x.reg", false)]
    [InlineData("..", false)]
    [InlineData("", false)]
    public void ArchiveFile_OnlyPlainNames(string name, bool ok) => Assert.Equal(ok, BackupRules.ArchiveFile(name) is not null);

    [Fact]
    public void NewId_IsSortableAndSlugged() =>
        Assert.Equal("20261022-041500-7-zip", BackupRules.NewId(new DateTime(2026, 10, 22, 4, 15, 0), "7-Zip"));

    [Fact]
    public void NewId_StripsAccents() =>
        Assert.Equal("20261022-041500-remocao-de-sobras", BackupRules.NewId(new DateTime(2026, 10, 22, 4, 15, 0), "Remoção de sobras"));

    [Fact]
    public void Expired_KeepsNewestAndDropsOldOrOverBudget()
    {
        var now = new DateTime(2026, 12, 1);
        var sessions = new List<(string, DateTime, long)>
        {
            ("novo", now.AddDays(-1), 100), ("meio", now.AddDays(-10), 100), ("velho", now.AddDays(-40), 100),
        };
        Assert.Equal(["velho"], BackupRules.Expired(sessions, now, BackupRules.MaxAge, BackupRules.MaxBytes));

        // acima do limite de tamanho, cai o mais antigo, mas o mais novo sempre fica
        var big = new List<(string, DateTime, long)> { ("novo", now.AddDays(-1), 3L << 30), ("meio", now.AddDays(-2), 1) };
        Assert.Equal(["meio"], BackupRules.Expired(big, now, BackupRules.MaxAge, BackupRules.MaxBytes));
    }
}
