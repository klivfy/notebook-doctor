using NotebookDoctor.Services;

namespace NotebookDoctor.Tests;

public class Win11ReadinessTests
{
    private static RawSystem Pc(string build = "19045", string arch = "64 bits", bool? secure = true, RawTpm? tpm = null, int cores = 4,
                                int mhz = 2400, long ramBytes = 8L << 30, bool noCpu = false) => new()
    {
        OsBuild = build, OsArch = arch, SecureBoot = secure,
        Tpm = tpm ?? new RawTpm(true, "2.0", true),
        Cpus = noCpu ? [] : [new RawCpu("CPU", cores, cores * 2, mhz, mhz, 0, 0, true)],
        Modules = [new RawModule("A", "", ramBytes, 0, 0, "", "", "", "")]
    };

    [Fact]
    public void Section_HasResultOneLinePerRequirementAndNextStep()
    {
        var rep = Win11Readiness.Evaluate(Pc(), 237);
        var sec = Win11Readiness.ToSection(rep);
        Assert.Equal("win11", sec.Key);
        Assert.Equal(rep.Checks.Count + 2, sec.Lines.Count);
    }

    private static Win11Verdict V(RawSystem r, double? disk = 237) => Win11Readiness.Evaluate(r, disk).Verdict;

    [Fact]
    public void AllMeasuredOk_OnWindows10_IsNeverPlainCompatible() => Assert.Equal(Win11Verdict.Uncertain, V(Pc()));

    [Fact]
    public void AlreadyWindows11_IsCompatible() => Assert.Equal(Win11Verdict.Compatible, V(Pc(build: "22631")));

    [Theory]
    [InlineData("secure")]
    [InlineData("tpm12")]
    [InlineData("notpm")]
    [InlineData("tpmoff")]
    [InlineData("ram")]
    [InlineData("cpu")]
    [InlineData("arch")]
    public void HardFailure_IsNotCompatible(string what)
    {
        var r = what switch
        {
            "secure" => Pc(secure: false),
            "tpm12" => Pc(tpm: new RawTpm(true, "1.2", true)),
            "notpm" => Pc(tpm: new RawTpm(false, "", null)),
            "tpmoff" => Pc(tpm: new RawTpm(true, "2.0", false)),
            "ram" => Pc(ramBytes: 2L << 30),
            "cpu" => Pc(cores: 1),
            _ => Pc(arch: "32 bits")
        };
        Assert.Equal(Win11Verdict.NotCompatible, V(r));
    }

    [Fact]
    public void SmallDisk_IsNotCompatible() => Assert.Equal(Win11Verdict.NotCompatible, V(Pc(), 40));

    [Fact]
    public void MissingData_IsUncertain_NotCompatible()
    {
        Assert.Equal(Win11Verdict.Uncertain, V(Pc(tpm: null) is var p ? new RawSystem { OsBuild = "19045", OsArch = "64 bits", SecureBoot = true, Cpus = p.Cpus, Modules = p.Modules } : p));
        Assert.Equal(Win11Verdict.Uncertain, V(Pc(secure: null)));
        Assert.Equal(Win11Verdict.Uncertain, V(Pc(noCpu: true)));
        Assert.Equal(Win11Verdict.Uncertain, V(Pc(), null));
    }

    [Fact]
    public void KnownFailure_WinsOverMissingData() =>
        Assert.Equal(Win11Verdict.NotCompatible, V(Pc(secure: null, ramBytes: 2L << 30)));

    [Fact]
    public void Report_ListsAllSixRequirementsWithReasons()
    {
        var rep = Win11Readiness.Evaluate(Pc(), 237);
        Assert.Equal(6, rep.Checks.Count);
        Assert.All(rep.Checks, c => Assert.False(string.IsNullOrWhiteSpace(c.Reason)));
        Assert.False(string.IsNullOrWhiteSpace(rep.NextStep));
    }

    /// <summary>O nome do requisito é traduzido em ToSection por Loc.T(c.Requirement), que a varredura do LocTests não enxerga.</summary>
    [Fact]
    public void Requirement_names_have_english_and_spanish_translations()
    {
        var en = Loc.Load("en");
        var es = Loc.Load("es");
        var names = new[] { Pc(), Pc(secure: false), Pc(secure: null, noCpu: true) }
            .SelectMany(p => Win11Readiness.Evaluate(p, 237).Checks)
            .Select(c => c.Requirement).Distinct().ToList();
        Assert.Equal(6, names.Count);
        Assert.All(names, n => Assert.True(en.ContainsKey(n) && es.ContainsKey(n), "Sem tradução: " + n));
    }
}
