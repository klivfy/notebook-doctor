using NotebookDoctor.Services;
using Xunit;

namespace NotebookDoctor.Tests;

public sealed class StoreEditionTests
{
    [Fact]
    public void Edition_propriedades_sao_coerentes_com_a_edicao()
    {
        Assert.Equal(!Edition.IsStore, Edition.SelfUpdate);
        Assert.Equal(!Edition.IsStore, Edition.ThirdPartyInstalls);
        Assert.Equal(!Edition.IsStore, Edition.RegistryCleanup);
        Assert.Equal(!Edition.IsStore, Edition.CommunityRules);
        Assert.Equal(!Edition.IsStore, Edition.Elevation);
        Assert.Equal(Edition.IsStore, Edition.PackagedStartup);
    }

    /// <summary>
    /// B1: a Microsoft Store não aceita app que exige elevação para qualquer parte do que faz. Na edição da Loja o app nunca reabre
    /// como administrador e nunca cria ponto de restauração (que exige administrador).
    /// </summary>
    [Fact]
    public async Task Edicao_da_loja_nunca_pede_elevacao()
    {
        if (!Edition.IsStore) return; // fora da Loja, RestartElevated abriria o aviso do UAC de verdade
        Assert.False(AppInfo.RestartElevated());
        Assert.Equal("não se aplica", await RestorePoint.EnsureAsync(new AppSettings(), "teste", force: true));
    }

    /// <summary>O pedido de elevação (<c>runas</c>) existe num lugar só, e esse lugar fica atrás de <c>Edition.Elevation</c>.</summary>
    [Fact]
    public void Pedido_de_elevacao_existe_so_no_AppInfo_e_atras_da_edicao()
    {
        var comRunas = Directory.EnumerateFiles(RepoPaths.App, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .Where(f => File.ReadAllText(f).Contains("\"runas\"", StringComparison.Ordinal))
            .Select(f => Path.GetFileName(f) ?? "").ToList();
        Assert.Single(comRunas);
        Assert.Equal("AppInfo.cs", comRunas[0]);

        string appInfo = File.ReadAllText(Path.Combine(RepoPaths.App, "Services", "AppInfo.cs"));
        Assert.Contains("if (!Edition.Elevation) return false;", appInfo);
    }

    /// <summary>
    /// B1: o que só funciona como administrador some da edição da Loja (desfragmentar, recuperar arquivos, serviços, limpeza do sistema,
    /// ajustes que mexem em HKLM, integridade do Windows, trocar o DNS, hosts, verificação de malware, Limpeza de Disco do Windows).
    /// </summary>
    [Fact]
    public void Funcoes_que_exigem_administrador_ficam_atras_da_edicao()
    {
        string app = RepoPaths.App;
        string Read(params string[] parts) => File.ReadAllText(Path.Combine(parts.Prepend(app).ToArray()));

        string main = Read("MainWindow.xaml.cs"), mainXaml = Read("MainWindow.xaml");
        Assert.Contains("if (!Edition.Elevation)", main);
        foreach (string name in new[] { "DefragBtn", "RecoveryBtn", "ProgMonitorItem", "ProgStoreAllUsersItem", "ServicesCard", "SystemCleanupCard", "AdminCard", "IntegrityCard", "CfgRestore", "WakeOffBtn" })
        {
            Assert.Contains($"x:Name=\"{name}\"", mainXaml);
            Assert.Contains(name, main[main.IndexOf("private void ApplyEdition()", StringComparison.Ordinal)..]);
        }

        Assert.Contains("Edition.Elevation || !t.NeedsAdmin", Read("MainWindow.Ajustes.cs"));
        Assert.Contains("if (!Edition.Elevation) return true;", Read("MainWindow.Ajustes.cs"));
        Assert.Contains("if (!Edition.Elevation) return;", Read("MainWindow.Configuracoes.cs"));
        Assert.Contains("if (!Edition.Elevation) return;", Read("NetworkWindow.xaml.cs"));
        Assert.Contains("ScanGrid.Visibility", Read("SecurityWindow.xaml.cs"));
        Assert.Contains("x:Name=\"ScanGrid\"", Read("SecurityWindow.xaml"));
        Assert.Contains("TabDisk.Visibility", Read("AdvancedCleanWindow.xaml.cs"));
        Assert.Contains("DriveTab.Visibility", Read("SecureEraseWindow.xaml.cs"));
        Assert.Contains("Edition.Elevation", Read("ContextMenuWindow.xaml.cs"));
        Assert.Contains("Edition.Elevation", Read("SnoozeWindow.xaml.cs"));
        Assert.Contains("if (!Edition.Elevation) return \"não se aplica\";", Read("Services", "RestorePoint.cs"));

        string cleaner = Read("Services", "Cleaner.cs");
        Assert.Contains("if (Edition.Elevation) // Store", cleaner);
        Assert.Contains("if (!Edition.Elevation) yield break;", cleaner);
    }

    /// <summary>
    /// B2: o manifesto da Loja pede Windows 10 2004 ou mais novo, declara o início automático como tarefa de inicialização do pacote
    /// (a chave Run não vale num MSIX) e desliga a virtualização de HKCU e do AppData. Não pede <c>allowElevation</c>.
    /// </summary>
    [Fact]
    public void Manifesto_declara_inicializacao_virtualizacao_e_versao_minima()
    {
        string manifest = File.ReadAllText(Path.Combine(RepoPaths.Root, "packaging", "store", "AppxManifest.xml"));
        Assert.Contains("MinVersion=\"10.0.19041.0\"", manifest);
        Assert.DoesNotContain("allowElevation", manifest);

        Assert.Contains("Category=\"windows.startupTask\"", manifest);
        Assert.Contains($"TaskId=\"{Edition.StartupTaskId}\"", manifest);
        Assert.Contains("Enabled=\"false\"", manifest);

        Assert.Contains("<rescap:Capability Name=\"unvirtualizedResources\" />", manifest);
        Assert.Contains("<desktop6:RegistryWriteVirtualization>disabled</desktop6:RegistryWriteVirtualization>", manifest);
        Assert.Contains("<desktop6:FileSystemWriteVirtualization>disabled</desktop6:FileSystemWriteVirtualization>", manifest);
        Assert.Contains("xmlns:desktop6=\"http://schemas.microsoft.com/appx/manifest/desktop/windows10/6\"", manifest);

        // O documento precisa continuar sendo XML válido depois de todas as edições
        var doc = System.Xml.Linq.XDocument.Parse(manifest);
        Assert.NotNull(doc.Root);
    }

    /// <summary>B2: na Loja, "Iniciar com o Windows" usa a tarefa de inicialização, e o início em segundo plano é reconhecido sem argumento.</summary>
    [Fact]
    public void Iniciar_com_o_Windows_usa_a_tarefa_do_pacote_na_loja()
    {
        string settings = File.ReadAllText(Path.Combine(RepoPaths.App, "Services", "Settings.cs"));
        int apply = settings.IndexOf("public void ApplyStartWithWindows()", StringComparison.Ordinal);
        Assert.True(apply > 0);
        string body = settings[apply..];
        int packaged = body.IndexOf("Edition.PackagedStartup", StringComparison.Ordinal);
        int runKey = body.IndexOf("CurrentUser.OpenSubKey(RunKey", StringComparison.Ordinal);
        Assert.True(packaged > 0 && runKey > packaged, "a tarefa do pacote precisa vir antes de qualquer gravação na chave Run");

        string appStart = File.ReadAllText(Path.Combine(RepoPaths.App, "App.xaml.cs"));
        Assert.Contains("PackagedStartup.LaunchedByStartup()", appStart);
        Assert.DoesNotContain("e.Args.Contains(\"--background\") &&", appStart);

        // Fora da Loja o reconhecimento nem consulta o Windows
        if (!Edition.IsStore) Assert.False(PackagedStartup.LaunchedByStartup());
    }

    /// <summary>
    /// Confere que as funções restritas pelas políticas da Microsoft Store (apagar do registro e regras externas)
    /// ficam atrás de <c>Edition</c> no código da interface.
    /// </summary>
    [Fact]
    public void Registro_e_regras_externas_ficam_atras_da_edicao()
    {
        string app = RepoPaths.App;
        string main = File.ReadAllText(Path.Combine(app, "MainWindow.xaml.cs"));
        Assert.Contains("!Edition.RegistryCleanup && RegistryCheckBtn", main);
        Assert.Contains("x:Name=\"RegistryCheckBtn\"", File.ReadAllText(Path.Combine(app, "MainWindow.xaml")));

        string advanced = File.ReadAllText(Path.Combine(app, "AdvancedCleanWindow.xaml.cs"));
        Assert.Contains("!Edition.CommunityRules", advanced);
        Assert.Contains("Edition.CommunityRules && File.Exists(CommunityFile)", advanced);
        Assert.Contains("x:Name=\"RulesImportBtn\"", File.ReadAllText(Path.Combine(app, "AdvancedCleanWindow.xaml")));
    }

    /// <summary>O manifesto da Store declara o Windows 11 24H2 como a versão testada (a de 21H2 estava velha).</summary>
    [Fact]
    public void Manifesto_declara_versao_testada_recente()
    {
        string manifest = File.ReadAllText(Path.Combine(RepoPaths.Root, "packaging", "store", "AppxManifest.xml"));
        Assert.Contains("MaxVersionTested=\"10.0.26100.0\"", manifest);
    }

    [Fact]
    public void Traducao_da_edicao_store_existe_em_todos_os_idiomas()
    {
        const string chave = "Na edição da Microsoft Store, as atualizações são automáticas pela própria loja.";

        Loc.Use("pt");
        Assert.Equal(chave, Loc.T(chave));

        Loc.Use("en");
        string en = Loc.T(chave);
        Assert.NotEqual(chave, en);
        Assert.Contains("Microsoft Store", en);

        Loc.Use("es");
        string es = Loc.T(chave);
        Assert.NotEqual(chave, es);
        Assert.Contains("Microsoft Store", es);

        Loc.Use("pt");
    }
}

