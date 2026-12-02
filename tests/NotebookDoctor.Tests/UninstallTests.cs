using NotebookDoctor.Services;

namespace NotebookDoctor.Tests;

public class ProgramNamesTests
{
    [Theory]
    [InlineData("Mozilla Firefox (x64 pt-BR)", "Mozilla Firefox")]
    [InlineData("Python 3.12.1 (64-bit)", "Python")]
    [InlineData("7-Zip 24.08 (x64)", "7-Zip")]
    public void Product_StripsVersionAndArchitecture(string input, string expected) =>
        Assert.Equal(expected, ProgramNames.Product(input));

    [Theory]
    [InlineData("Spotify AB", "Spotify")]
    [InlineData("Google LLC", "Google")]
    [InlineData("Adobe Inc.", "Adobe")]
    public void Publisher_DropsCompanySuffix(string input, string expected) =>
        Assert.Equal(expected, ProgramNames.Publisher(input));

    [Fact]
    public void PublisherAliases_IncludeFullAndFirstWord() =>
        Assert.Equal(["Adobe Systems", "Adobe"], ProgramNames.PublisherAliases("Adobe Systems Incorporated"));

    [Fact]
    public void Same_IgnoresSeparatorsAndCase()
    {
        Assert.True(ProgramNames.Same("7-Zip", "7zip"));
        Assert.False(ProgramNames.Same("ab", "ab")); // curto demais para identificar
    }

    [Theory]
    [InlineData("Microsoft")]
    [InlineData("Update")]
    [InlineData("ab")]
    public void Usable_RejectsGenericOrShortNames(string name) => Assert.False(ProgramNames.Usable(name));

    [Fact]
    public void FirstWord_OnlyWhenItWorksAlone()
    {
        Assert.Equal("VLC", ProgramNames.FirstWord("VLC media player"));
        Assert.Null(ProgramNames.FirstWord("Microsoft Edge"));
    }
}

public class InstallerDetectionTests
{
    [Theory]
    [InlineData(@"C:\Programs\X\unins000.exe", "", "", InstallerEngine.InnoSetup)]
    [InlineData(@"C:\Windows\System32\msiexec.exe", "/x {GUID}", "", InstallerEngine.Msi)]
    [InlineData(@"C:\X\uninst.exe", "", "Nullsoft Install System", InstallerEngine.Nsis)]
    [InlineData(@"C:\Users\u\AppData\Local\App\Update.exe", "--uninstall", "", InstallerEngine.Squirrel)]
    [InlineData(@"C:\ProgramData\Package Cache\{id}\setup.exe", "/uninstall", "", InstallerEngine.WixBurn)]
    [InlineData(@"C:\X\remove.exe", "", "", InstallerEngine.Unknown)]
    public void Detect_ByNameArgumentsAndVersionText(string file, string args, string text, InstallerEngine expected) =>
        Assert.Equal(expected, InstallerDetection.Detect(file, args, text));

    [Fact]
    public void SilentArguments_ExistOnlyForKnownEngines()
    {
        Assert.Equal("/S", InstallerDetection.SilentArguments(InstallerEngine.Nsis));
        Assert.Contains("/qn", InstallerDetection.SilentArguments(InstallerEngine.Msi));
        Assert.Null(InstallerDetection.SilentArguments(InstallerEngine.Unknown));
        Assert.Null(InstallerDetection.SilentArguments(InstallerEngine.InstallShield));
    }

    [Theory]
    [InlineData(0, UninstallResult.Ok)]
    [InlineData(3010, UninstallResult.RebootNeeded)]
    [InlineData(1641, UninstallResult.RebootNeeded)]
    [InlineData(1605, UninstallResult.NotInstalled)]
    [InlineData(1602, UninstallResult.Canceled)]
    [InlineData(1618, UninstallResult.Busy)]
    [InlineData(1603, UninstallResult.Failed)]
    public void MsiExit_MapsCodes(int code, UninstallResult expected) => Assert.Equal(expected, MsiExit.Result(code));
}

public class UninstallWaitTests
{
    [Fact]
    public void ProcessTree_AdoptsDescendants_AndDropsClosed()
    {
        var tracked = new HashSet<int> { 10 };
        int alive = ProcessTree.Step(tracked, [new(10, 1), new(11, 10), new(12, 11), new(99, 1)]);
        Assert.Equal(3, alive);
        Assert.DoesNotContain(99, tracked);

        // o pai fecha, mas o neto continua acompanhado
        alive = ProcessTree.Step(tracked, [new(11, 10), new(12, 11)]);
        Assert.Equal(2, alive);
    }

    [Fact]
    public void ProcessTree_ReusedPid_IsNotConfusedAfterParentLeft()
    {
        var tracked = new HashSet<int> { 10 };
        ProcessTree.Step(tracked, [new(10, 1)]);
        ProcessTree.Step(tracked, []); // tudo fechou
        Assert.Equal(0, ProcessTree.Step(tracked, [new(50, 10)])); // PID 10 reaproveitado não adota ninguém
    }

    [Fact]
    public void Watch_NeedsQuietPeriodBeforeDone()
    {
        var t0 = new DateTime(2026, 12, 1, 10, 0, 0);
        var w = new UninstallWatch(t0, TimeSpan.FromSeconds(5), TimeSpan.FromMinutes(10));
        Assert.Equal(WaitState.Running, w.Observe(t0.AddSeconds(1), 2));
        Assert.Equal(WaitState.Settling, w.Observe(t0.AddSeconds(2), 0));
        Assert.Equal(WaitState.Running, w.Observe(t0.AddSeconds(4), 1)); // reabriu: zera a contagem
        Assert.Equal(WaitState.Settling, w.Observe(t0.AddSeconds(5), 0));
        Assert.Equal(WaitState.Done, w.Observe(t0.AddSeconds(11), 0));
    }

    [Fact]
    public void Watch_TimesOut()
    {
        var t0 = DateTime.Now;
        var w = new UninstallWatch(t0, TimeSpan.FromSeconds(5), TimeSpan.FromMinutes(1));
        Assert.Equal(WaitState.TimedOut, w.Observe(t0.AddMinutes(2), 3));
    }
}

public class LeftoverRulesTests
{
    private static readonly KnownPlaces Places = new(
        @"C:\Windows", @"C:\Program Files", @"C:\Program Files (x86)", @"C:\Program Files\Common Files", @"C:\Program Files (x86)\Common Files",
        @"C:\ProgramData", @"C:\Users\ana", @"C:\Users\ana\AppData\Roaming", @"C:\Users\ana\AppData\Local",
        @"C:\Users\ana\Desktop", @"C:\Users\Public\Desktop", @"C:\Users\ana\AppData\Roaming\Microsoft\Windows\Start Menu",
        @"C:\ProgramData\Microsoft\Windows\Start Menu", [@"C:\Users\ana\Documents", @"C:\Users\ana\Pictures"]);

    [Theory]
    [InlineData(@"C:\")]
    [InlineData(@"C:\Windows\System32\drivers")]
    [InlineData(@"C:\Program Files")]
    [InlineData(@"C:\Users")]
    [InlineData(@"C:\Users\ana\Documents\Projetos")]
    [InlineData(@"C:\Users\ana\Desktop")]
    [InlineData(@"C:\Users\ana\Desktop\Pasta")]
    public void ProtectedPaths_AreNeverDeleted(string path) => Assert.True(LeftoverRules.IsProtectedPath(path, Places));

    [Theory]
    [InlineData(@"C:\Program Files\Foo")]
    [InlineData(@"C:\Users\ana\AppData\Roaming\Foo")]
    [InlineData(@"C:\ProgramData\Foo")]
    public void OwnFolders_AreNotProtected(string path) => Assert.False(LeftoverRules.IsProtectedPath(path, Places));

    [Fact]
    public void DesktopShortcut_IsTheOnlyDesktopItemAllowed()
    {
        Assert.False(LeftoverRules.IsProtectedPath(@"C:\Users\ana\Desktop\Foo.lnk", Places, shortcutFile: true));
        Assert.True(LeftoverRules.IsProtectedPath(@"C:\Users\ana\Desktop\Foo.docx", Places, shortcutFile: true));
    }

    [Fact]
    public void SharedFolder_WithAnotherProgram_IsNotUsable()
    {
        var other = new InstalledProgram { Name = "Foo Pro", Publisher = "Foo Inc", InstallLocation = @"C:\Program Files\Foo\Pro" };
        Assert.True(LeftoverRules.SharedWithOther(@"C:\Program Files\Foo", [other], Places));
        Assert.False(LeftoverRules.UsableOwnDir(@"C:\Program Files\Foo", Places, [other]));
        Assert.False(LeftoverRules.UsableOwnDir(@"C:\Program Files", Places, []));
        Assert.True(LeftoverRules.UsableOwnDir(@"C:\Program Files\Bar", Places, [other]));
    }

    [Fact]
    public void PublisherAndProductInUse_DetectOtherPrograms()
    {
        var other = new InstalledProgram { Name = "Adobe Reader 24.1", Publisher = "Adobe Inc." };
        Assert.True(LeftoverRules.PublisherInUse("Adobe", [other]));
        Assert.True(LeftoverRules.ProductInUse("Adobe Reader", [other]));
        Assert.False(LeftoverRules.ProductInUse("Photoshop", [other]));
    }

    [Fact]
    public void UserData_IsRecognizedByFolderNameOrExtension()
    {
        Assert.True(LeftoverRules.LooksLikeUserData(@"C:\Users\ana\AppData\Roaming\Jogo\Saves", []));
        Assert.True(LeftoverRules.LooksLikeUserData(@"C:\X\Foo", [@"C:\X\Foo\tese.docx"]));
        Assert.False(LeftoverRules.LooksLikeUserData(@"C:\X\Foo", [@"C:\X\Foo\cache.dat"]));
    }

    [Fact]
    public void ProtectedKey_BlocksRootsContainersAndReservedNames()
    {
        string[] roots = [@"HKCU\Software", @"HKLM\SOFTWARE"];
        string[] containers = [@"HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall"];
        Assert.True(LeftoverRules.IsProtectedKey(@"HKCU", containers, roots));
        Assert.True(LeftoverRules.IsProtectedKey(@"HKCU\Software\Microsoft\Windows\CurrentVersion", containers, roots));
        Assert.True(LeftoverRules.IsProtectedKey(@"HKLM\SOFTWARE\Microsoft", containers, roots));
        Assert.False(LeftoverRules.IsProtectedKey(@"HKCU\Software\FooCorp", containers, roots));
    }
}
