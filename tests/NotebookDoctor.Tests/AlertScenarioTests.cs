using NotebookDoctor.Services;

namespace NotebookDoctor.Tests;

/// <summary>E1.1: gerador de carga sintético. Reproduz sequências de leituras e prova que cada alerta dispara (e não dispara em uso normal).</summary>
public class AlertScenarioTests
{
    private static ProcGroup[] Procs(string name, long mb) => [new ProcGroup(name, 1, 1, mb)];

    private static IReadOnlyList<LeakSuspect> Leak(Func<int, long> mbAtMinute, int minutes, Func<int, long>? noise = null)
    {
        var trend = new MemoryTrend();
        for (int m = 0; m <= minutes; m++)
            trend.Feed(Make.Snap(groups: Procs("vazador", mbAtMinute(m) + (noise?.Invoke(m) ?? 0)), time: Make.T0.AddMinutes(m)));
        return trend.Suspects;
    }

    private static List<Finding> Eval(IReadOnlyList<Snapshot> s, HealthInfo? h = null, IReadOnlyList<LeakSuspect>? leaks = null) =>
        Diagnosis.Evaluate(s, h ?? Make.Health(), leaks, Make.FreshBoot);

    // A07: vazamento de memória
    [Fact]
    public void A07_SteadyGrowth_IsSuspect()
    {
        var s = Assert.Single(Leak(m => 500 + m * 30, 25));
        Assert.Equal("vazador", s.Name);
        Assert.True(s.ToMB - s.FromMB >= 300);
    }

    [Fact]
    public void A07_SuspectBecomesAlert()
    {
        var f = Eval(Make.Minute(Make.Snap()), leaks: Leak(m => 500 + m * 30, 25));
        Assert.Contains(f, x => x.Title.StartsWith("Possível vazamento de memória"));
    }

    [Fact]
    public void A07_StableMemory_NoFalsePositive() => Assert.Empty(Leak(_ => 800, 40));

    [Fact]
    public void A07_GrowthThenRelease_NoFalsePositive() =>
        Assert.Empty(Leak(m => m < 15 ? 500 + m * 40 : 500, 30));

    [Fact]
    public void A07_TooShortOrTooSmall_NoFalsePositive()
    {
        Assert.Empty(Leak(m => 500 + m * 30, 10));
        Assert.Empty(Leak(m => 500 + m * 5, 30));
    }

    [Fact]
    public void A07_SamplesFasterThanOnePerMinute_AreIgnored()
    {
        var trend = new MemoryTrend();
        for (int i = 0; i < 600; i++)
            trend.Feed(Make.Snap(groups: Procs("vazador", 500 + i * 10), time: Make.T0.AddSeconds(i * 5)));
        Assert.True(trend.Suspects.Count <= 1);
    }

    // A08: throttling
    private static List<Snapshot> Loaded(double cpu, double perf, double temp) =>
        Enumerable.Range(0, 12).Select(i => Make.Snap(cpu: cpu, cpuPerf: perf, tempC: temp, time: Make.T0.AddSeconds(i * 5))).ToList();

    [Fact]
    public void A08_HotAndSlow_ReportsThermalLoss()
    {
        var f = Assert.Single(Eval(Loaded(90, 55, 92)), x => x.Title.Contains("calor está tirando"));
        Assert.Equal("PROBLEMA", f.Level);
        Assert.Equal("lap-mode", f.FixId);
    }

    [Fact]
    public void A08_SlowButCool_ReportsPowerLimitOnly()
    {
        var f = Eval(Loaded(90, 55, 60));
        Assert.DoesNotContain(f, x => x.Title.Contains("calor está tirando"));
        Assert.Contains(f, x => x.Title.Contains("reduzindo a velocidade"));
    }

    [Fact]
    public void A08_LoadedAtFullSpeed_NoThrottleAlert()
    {
        var f = Eval(Loaded(90, 98, 70));
        Assert.DoesNotContain(f, x => x.Title.Contains("calor está tirando") || x.Title.Contains("reduzindo a velocidade"));
    }

    [Fact]
    public void A08_IdleOrUnknownFrequency_NoThrottleAlert()
    {
        Assert.DoesNotContain(Eval(Loaded(10, 40, 50)), x => x.Title.Contains("velocidade"));
        Assert.DoesNotContain(Eval(Loaded(90, -1, 95)), x => x.Title.Contains("velocidade"));
    }

    [Fact]
    public void A08_TooFewLoadedSamples_NoThrottleAlert()
    {
        var s = Loaded(10, 40, 50);
        for (int i = 0; i < 3; i++) s[i] = Make.Snap(cpu: 90, cpuPerf: 40, tempC: 95);
        Assert.DoesNotContain(Eval(s), x => x.Title.Contains("velocidade"));
    }

    // A42: superaquecimento, com histerese natural pela leitura atual
    [Fact]
    public void A42_HeatRampsThroughLevels()
    {
        var levels = new[] { 70.0, 82, 92, 82, 70 }
            .Select(t => Eval(Make.Minute(Make.Snap(tempC: t))).FirstOrDefault(x => x.Title.StartsWith("Temperatura"))?.Level ?? "-")
            .ToArray();
        Assert.Equal(["-", "ATENCAO", "PROBLEMA", "ATENCAO", "-"], levels);
    }

    [Fact]
    public void A42_NoSensor_NoTemperatureAlert() =>
        Assert.DoesNotContain(Eval(Make.Minute(Make.Snap(tempC: -1))), x => x.Title.StartsWith("Temperatura"));

    // A41: processo pesado sustentado
    [Fact]
    public void A41_SustainedCpu_RaisesOnlyWhenAverageHigh()
    {
        var spike = Enumerable.Range(0, 12).Select(i => Make.Snap(cpu: i == 11 ? 100 : 10)).ToList();
        Assert.DoesNotContain(Eval(spike), x => x.Title.StartsWith("CPU"));

        var sustained = Enumerable.Range(0, 12).Select(_ => Make.Snap(cpu: 85)).ToList();
        Assert.Equal("PROBLEMA", Assert.Single(Eval(sustained), x => x.Title.StartsWith("CPU")).Level);
    }

    [Fact]
    public void A41_OnlyLastMinuteCounts()
    {
        var s = Enumerable.Range(0, 30).Select(i => Make.Snap(cpu: i < 18 ? 100 : 5)).ToList();
        Assert.DoesNotContain(Eval(s), x => x.Title.StartsWith("CPU"));
    }

    // A06: disco cheio
    [Theory]
    [InlineData(35, null)]
    [InlineData(15, "ATENCAO")]
    [InlineData(6, "PROBLEMA")]
    public void A06_DiskFree_Levels(double freePct, string? level)
    {
        var f = Eval(Make.Minute(Make.Snap(freePct: freePct))).FirstOrDefault(x => x.Title is "Disco quase cheio" or "Pouco espaço em disco");
        Assert.Equal(level, f?.Level);
    }

    // Uso normal ao longo do dia: nenhum PROBLEMA
    [Fact]
    public void NormalDay_NeverRaisesProblem()
    {
        var rng = new Random(42);
        for (int i = 0; i < 500; i++)
        {
            var s = Enumerable.Range(0, 12).Select(_ => Make.Snap(cpu: rng.Next(3, 35), ram: rng.Next(35, 70),
                diskBusy: rng.Next(0, 40), freePct: rng.Next(30, 60), cpuPerf: rng.Next(85, 100), tempC: rng.Next(40, 72))).ToList();
            Assert.DoesNotContain(Eval(s), x => x.Level == "PROBLEMA");
        }
    }
}
