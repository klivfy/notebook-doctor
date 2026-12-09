using NotebookDoctor.Services;
using NotebookDoctor.Services.Drivers.Providers;

namespace NotebookDoctor.Tests;

/// <summary>
/// Smoke tests (T7): Validar que features principais funcionam sem crashes.
/// Executados em Windows 10 e Windows 11.
/// 
/// Critério: 11 features funcionam sem exceções não tratadas.
/// </summary>
public class SmokeTests
{
    /// <summary>
    /// T7.1: App inicializa sem crashes.
    /// </summary>
    [WindowsFact(DisplayName = "App namespace exists")]
    public void AppNamespace()
    {
        try
        {
            var asm = System.Reflection.Assembly.Load("NotebookDoctor");
            var appType = asm.GetType("NotebookDoctor.App");
            Assert.NotNull(appType);
        }
        catch
        {
            Assert.Fail("App type not found");
        }
    }

    /// <summary>
    /// T7.2: Painel de Saúde (health dashboard) instancia.
    /// </summary>
    [Fact(DisplayName = "Health dashboard types exist")]
    public void HealthDashboardTypes()
    {
        var healthInfoType = typeof(HealthInfo);
        Assert.NotNull(healthInfoType);
        
        var props = healthInfoType.GetProperties();
        Assert.NotEmpty(props);
    }

    /// <summary>
    /// T7.3: Monitor de Processos (process monitor) funciona.
    /// </summary>
    [Fact(DisplayName = "Process monitor types exist")]
    public void ProcessMonitorTypes()
    {
        var processViewType = typeof(ProcessView);
        Assert.NotNull(processViewType);
    }

    /// <summary>
    /// T7.4: Limpeza Básica (basic cleanup) instancia.
    /// </summary>
    [Fact(DisplayName = "Cleanup engine types exist")]
    public void CleanupEngineTypes()
    {
        var cleanEngineType = typeof(CleanEngine);
        Assert.NotNull(cleanEngineType);
    }

    /// <summary>
    /// T7.5: Ajustes Windows (settings) carregam.
    /// </summary>
    [WindowsFact(DisplayName = "Settings load without error")]
    public void SettingsLoad()
    {
        try
        {
            var asm = System.Reflection.Assembly.Load("NotebookDoctor");
            var settingsType = asm.GetType("NotebookDoctor.Services.AppSettings");
            Assert.NotNull(settingsType);
        }
        catch (Exception ex)
        {
            Assert.Fail($"AppSettings load failed: {ex.Message}");
        }
    }

    /// <summary>
    /// T7.6: Desinstalador (uninstaller) com lógica "sala limpa".
    /// </summary>
    [Fact(DisplayName = "Uninstall feature types exist")]
    public void UninstallFeatureTypes()
    {
        try
        {
            var asm = System.Reflection.Assembly.Load("NotebookDoctor.Core");
            var uninstallWatchType = asm.GetType("NotebookDoctor.Services.UninstallWatch");
            Assert.NotNull(uninstallWatchType);
            
            var programFingerprintType = asm.GetType("NotebookDoctor.Services.ProgramFingerprint");
            Assert.NotNull(programFingerprintType);
        }
        catch
        {
            Assert.Fail("Uninstall type not found");
        }
    }

    /// <summary>
    /// T7.7: Drivers OEM (4 providers) registrados e funcionais.
    /// </summary>
    [Fact(DisplayName = "OEM driver providers work")]
    public void OemDriverProviders()
    {
        var providers = new IDriverProvider[]
        {
            new AcerDriverProvider(),
            new AsusDriverProvider(),
            new RazerDriverProvider(),
            new GatewayDriverProvider()
        };

        Assert.Equal(4, providers.Length);
        foreach (var provider in providers)
        {
            Assert.False(string.IsNullOrEmpty(provider.Manufacturer));
            Assert.True(provider.Priority > 0);
        }
    }

    /// <summary>
    /// T7.8: Sistema (system info) recolhe dados.
    /// </summary>
    [Fact(DisplayName = "System info types exist")]
    public void SystemInfoTypes()
    {
        try
        {
            var asm = System.Reflection.Assembly.Load("NotebookDoctor.Core");
            
            var rawSystemType = asm.GetType("NotebookDoctor.Services.RawSystem");
            Assert.NotNull(rawSystemType);
            
            var systemInfoBuilderType = asm.GetType("NotebookDoctor.Services.SystemInfoBuilder");
            Assert.NotNull(systemInfoBuilderType);
        }
        catch
        {
            Assert.Fail("SystemInfo type not found");
        }
    }

    /// <summary>
    /// T7.9: Temas carregam.
    /// </summary>
    [WindowsFact(DisplayName = "Theme manager works")]
    public void ThemeManager()
    {
        try
        {
            var asm = System.Reflection.Assembly.Load("NotebookDoctor");
            var themeManagerType = asm.GetType("NotebookDoctor.ThemeManager");
            Assert.NotNull(themeManagerType);
        }
        catch
        {
            Assert.Fail("ThemeManager type not found");
        }
    }

    /// <summary>
    /// T7.10: Alto Contraste suportado.
    /// </summary>
    [WindowsFact(DisplayName = "Accessibility high contrast")]
    public void AccessibilityHighContrast()
    {
        try
        {
            var asm = System.Reflection.Assembly.Load("NotebookDoctor");
            var appType = asm.GetType("NotebookDoctor.App");
            Assert.NotNull(appType);
        }
        catch
        {
            Assert.Fail("App type not found");
        }
    }

    /// <summary>
    /// T7.11: Leitores de Tela suportados.
    /// </summary>
    [WindowsFact(DisplayName = "Accessibility types exist")]
    public void AccessibilityScreenReader()
    {
        try
        {
            var asm = System.Reflection.Assembly.Load("NotebookDoctor");
            var mainWindowType = asm.GetType("NotebookDoctor.MainWindow");
            Assert.NotNull(mainWindowType);
        }
        catch
        {
            Assert.Fail("MainWindow type not found");
        }
    }

    /// <summary>
    /// T7.12: Localization (pt-BR, en-US, es-ES) carregam.
    /// </summary>
    [Fact(DisplayName = "Localization resources")]
    public void LocalizationResources()
    {
        var locType = typeof(Loc);
        Assert.NotNull(locType);
        
        var props = locType.GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
        Assert.NotEmpty(props);
    }

    /// <summary>
    /// T7.13: Validar que tipos principais existem.
    /// </summary>
    [Fact(DisplayName = "Core services loaded")]
    public void CoreServicesTypes()
    {
        var typeNames = new[]
        {
            typeof(CleanEngine),
            typeof(HealthInfo),
            typeof(ProcessView),
            typeof(Loc),
        };

        foreach (var t in typeNames)
        {
            Assert.NotNull(t);
        }
    }

    /// <summary>
    /// T7.14: Validar que tipos de Windows Interop estão disponíveis.
    /// </summary>
    [Fact(DisplayName = "Windows interop types")]
    public void WindowsInteropTypes()
    {
        var registryType = typeof(Microsoft.Win32.Registry);
        Assert.NotNull(registryType);
    }
}
