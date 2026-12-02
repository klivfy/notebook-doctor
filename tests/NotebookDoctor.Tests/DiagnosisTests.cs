using NotebookDoctor.Services;

namespace NotebookDoctor.Tests;

public class DiagnosisTests
{
    private static List<Finding> Run(Snapshot s, HealthInfo? h = null) =>
        Diagnosis.Evaluate(Make.Minute(s), h ?? Make.Health(), null, Make.FreshBoot);

    [Fact]
    public void NoSamples_NoFindings() =>
        Assert.Empty(Diagnosis.Evaluate([], Make.Health(), null, Make.FreshBoot));

    [Fact]
    public void HealthyMachine_HasNoProblem()
    {
        var f = Run(Make.Snap());
        Assert.DoesNotContain(f, x => x.Level == "PROBLEMA");
    }

    [Theory]
    [InlineData(90, "PROBLEMA", "Memória RAM quase cheia")]
    [InlineData(80, "ATENCAO", "Memória RAM alta")]
    public void Ram_Levels(double ram, string level, string title)
    {
        var f = Assert.Single(Run(Make.Snap(ram: ram)), x => x.Title.StartsWith("Memória RAM"));
        Assert.Equal(level, f.Level);
        Assert.Equal(title, f.Title);
        Assert.True(f.HasFix);
    }

    [Fact]
    public void Ram_BelowThreshold_Silent() =>
        Assert.DoesNotContain(Run(Make.Snap(ram: 60)), x => x.Title.StartsWith("Memória RAM"));

    [Theory]
    [InlineData(80, "PROBLEMA")]
    [InlineData(50, "ATENCAO")]
    public void Cpu_Levels(double cpu, string level) =>
        Assert.Equal(level, Assert.Single(Run(Make.Snap(cpu: cpu)), x => x.Title.StartsWith("CPU")).Level);

    [Theory]
    [InlineData(95, "PROBLEMA")]
    [InlineData(85, "ATENCAO")]
    public void Temperature_Levels(double temp, string level) =>
        Assert.Equal(level, Assert.Single(Run(Make.Snap(tempC: temp)), x => x.Title.StartsWith("Temperatura")).Level);

    [Fact]
    public void Findings_AlwaysExplainWhatWillChangeAndHowToUndo()
    {
        foreach (var f in Run(Make.Snap(ram: 90, cpu: 80, tempC: 95)).Where(x => x.Level != "OK"))
        {
            Assert.False(string.IsNullOrWhiteSpace(f.ProposedChangeText));
            Assert.False(string.IsNullOrWhiteSpace(f.UndoText));
            Assert.False(string.IsNullOrWhiteSpace(f.RiskText));
            Assert.True(f.HasTransparency);
        }
    }

    [Fact]
    public void WhyText_ExistsForCoreFindings()
    {
        foreach (var f in Run(Make.Snap(ram: 90, cpu: 80)).Where(x => x.Level == "PROBLEMA"))
            Assert.True(f.HasWhy, f.Title);
    }

    [Fact]
    public void Tag_UsesAccentOnlyForAtencao()
    {
        Assert.Equal("ATENÇÃO", new Finding("ATENCAO", "t", "d", "a").Tag);
        Assert.Equal("PROBLEMA", new Finding("PROBLEMA", "t", "d", "a").Tag);
        Assert.Equal("OK", new Finding("OK", "t", "d", "a").Tag);
    }
}
