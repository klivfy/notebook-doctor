using NotebookDoctor.Services;

namespace NotebookDoctor.Tests;

public class AutoProfilerTests
{
    private static AutoContext C(int sec, string cur = "work", bool bat = true, bool ac = true, bool call = false, bool quiet = false) =>
        new(Make.T0.AddSeconds(sec), bat, ac, call, quiet, cur);

    private static AutoProfiler On(string cur = "work") { var p = new AutoProfiler(); p.Enable(cur); return p; }

    [Fact]
    public void OffByDefault_NeverDecides()
    {
        var p = new AutoProfiler();
        Assert.False(p.Enabled);
        Assert.Null(p.Step(C(0, ac: false), false));
        Assert.Null(p.Step(C(120, ac: false), false));
    }

    [Theory]
    [InlineData(false, false, "battery")]
    [InlineData(true, false, "performance")]
    [InlineData(true, true, "meeting")]
    [InlineData(false, true, "meeting")]
    public void Desired_Rules(bool ac, bool call, string expected) =>
        Assert.Equal(expected, AutoProfiler.Desired(C(0, ac: ac, call: call)));

    [Fact]
    public void Desktop_WithoutBattery_OnlyCallRuleApplies()
    {
        Assert.Null(AutoProfiler.Desired(C(0, bat: false)));
        Assert.Equal("meeting", AutoProfiler.Desired(C(0, bat: false, call: true)));
    }

    [Fact]
    public void SwitchesOnlyAfterStableFor60s()
    {
        var p = On();
        Assert.Null(p.Step(C(0, ac: false), false));
        Assert.Null(p.Step(C(30, ac: false), false));
        Assert.Null(p.Step(C(59, ac: false), false));
        var d = p.Step(C(60, ac: false), false);
        Assert.Equal("battery", d?.Target);
        Assert.False(d!.Simulated);
    }

    [Fact]
    public void FlappingContext_ResetsTimer_NoSwitch()
    {
        var p = On();
        for (int i = 0; i < 20; i++)
            Assert.Null(p.Step(C(i * 20, ac: i % 2 == 0), false));
    }

    [Fact]
    public void NoLoop_AfterSwitch_WaitsBeforeSwitchingBack()
    {
        var p = On();
        p.Step(C(0, ac: false), false);
        Assert.NotNull(p.Step(C(60, ac: false), false));
        // voltou à tomada logo depois: precisa de mais 60 s estáveis
        Assert.Null(p.Step(C(70, cur: "battery", ac: true), false));
        Assert.Null(p.Step(C(100, cur: "battery", ac: true), false));
        Assert.Equal("performance", p.Step(C(130, cur: "battery", ac: true), false)?.Target);
    }

    [Fact]
    public void AlreadyInDesiredProfile_NoDecision()
    {
        var p = On("performance");
        Assert.Null(p.Step(C(0, cur: "performance"), false));
        Assert.Null(p.Step(C(300, cur: "performance"), false));
    }

    [Fact]
    public void QuietHours_BlockSwitching()
    {
        var p = On();
        Assert.Null(p.Step(C(0, ac: false, quiet: true), false));
        Assert.Null(p.Step(C(300, ac: false, quiet: true), false));
    }

    [Fact]
    public void Simulation_IsFlagged_AndDisableDoesNotRestore()
    {
        var p = On("work");
        p.Step(C(0, ac: false), true);
        var d = p.Step(C(60, ac: false), true);
        Assert.True(d!.Simulated);
        Assert.Null(p.Disable("work", true));
    }

    [Fact]
    public void Disable_RestoresPreviousProfile()
    {
        var p = On("work");
        p.Step(C(0, ac: false), false);
        p.Step(C(60, ac: false), false);
        var d = p.Disable("battery", false);
        Assert.Equal("work", d?.Target);
        Assert.True(d!.IsRestore);
        Assert.False(p.Enabled);
        Assert.Null(p.Step(C(500, ac: false), false));
    }

    [Fact]
    public void Disable_WhenNothingChanged_DoesNothing() => Assert.Null(On("work").Disable("work", false));
}
