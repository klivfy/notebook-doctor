using NotebookDoctor.Services;
using Xunit;

namespace NotebookDoctor.Tests;

public class SimpleModeTests
{
    [Fact]
    public void AdvancedMode_ShowsEveryTab()
    {
        for (int i = 0; i < AppTabs.Names.Length; i++)
            Assert.True(AppTabs.VisibleInMode(i, simple: false));
    }

    [Fact]
    public void SimpleMode_ShowsOnlyEssentialsAndSettings()
    {
        Assert.True(AppTabs.VisibleInMode(AppTabs.Panel, true));
        Assert.True(AppTabs.VisibleInMode(AppTabs.Clean, true));
        Assert.True(AppTabs.VisibleInMode(AppTabs.Startup, true));
        Assert.True(AppTabs.VisibleInMode(AppTabs.History, true));
        Assert.True(AppTabs.VisibleInMode(AppTabs.Settings, true)); // senão não há como voltar ao Avançado
        Assert.False(AppTabs.VisibleInMode(AppTabs.Processes, true));
        Assert.False(AppTabs.VisibleInMode(AppTabs.Tweaks, true));
        Assert.False(AppTabs.VisibleInMode(AppTabs.System, true));
    }
}
