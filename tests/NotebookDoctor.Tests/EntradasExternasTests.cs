using System.Text.Json.Nodes;
using NotebookDoctor.Services;
using Xunit;

namespace NotebookDoctor.Tests;

/// <summary>Textos e arquivos que vêm de fora: nome de pasta, preferências importadas, instalador e backup.</summary>
public class EntradasExternasTests
{
    [Theory]
    [InlineData("a'b", "'a''b'")]
    [InlineData("a\u2018b", "'a\u2018\u2018b'")]
    [InlineData("a\u2019b", "'a\u2019\u2019b'")]
    [InlineData("a\u201Ab", "'a\u201A\u201Ab'")]
    [InlineData("a\u201Bb", "'a\u201B\u201Bb'")]
    [InlineData("a$(b)`c", "'a$(b)`c'")]
    public void Todas_as_aspas_simples_do_PowerShell_sao_duplicadas(string texto, string esperado) =>
        Assert.Equal(esperado, DefenderRules.Quote(texto));

    [Fact]
    public void Importar_nao_traz_o_que_roda_no_login_nem_confirmacoes_dispensadas()
    {
        string atual = """{"DelayedStartup":[],"SkipConfirm":[]}""";
        string arquivo = $$"""{"_tipo":"{{SettingsTransfer.Marker}}","DelayedStartup":[{"Name":"x","Command":"x.exe","SubKey":"Run"}],"SkipConfirm":["a"],"TempDays":3}""";
        var junto = JsonNode.Parse(SettingsTransfer.Merge(atual, arquivo))!.AsObject();
        Assert.Empty(junto["DelayedStartup"]!.AsArray());
        Assert.Empty(junto["SkipConfirm"]!.AsArray());
        Assert.Equal(3, (int)junto["TempDays"]!);
        Assert.DoesNotContain("DelayedStartup", SettingsTransfer.Export(atual, "1.2.0"));
    }

    [Theory]
    [InlineData("1.2.0", 1, 2, 0, true)]
    [InlineData("1.2", 1, 2, 0, true)]
    [InlineData("1.2.0", 1, 1, 0, false)]
    [InlineData("2.0.0", 1, 2, 0, false)]
    [InlineData("x", 1, 2, 0, false)]
    public void Instalador_precisa_ser_da_versao_anunciada(string anunciada, int maior, int menor, int build, bool vale) =>
        Assert.Equal(vale, UpdateManifest.SameVersion(anunciada, maior, menor, build));

    [Fact]
    public void Lista_do_que_o_reg_grava_traz_valores_exclusoes_e_linhas_estranhas() =>
        Assert.Equal(new[] { @"[HKEY_CURRENT_USER\Software\A]", "\"v\"=\"x\"", @"[-HKEY_LOCAL_MACHINE\SOFTWARE\B]", @"[HKEY_LOCAL_MACHINE\SOFTWARE\C] ;d" },
            BackupRules.RegFileLines(["Windows Registry Editor Version 5.00", "", @"[HKEY_CURRENT_USER\Software\A]", "\"v\"=\"x\"", @"[-HKEY_LOCAL_MACHINE\SOFTWARE\B]", @"[HKEY_LOCAL_MACHINE\SOFTWARE\C] ;d"]));

    [Fact]
    public void Resumo_da_tarefa_traz_a_conta_o_comando_e_o_componente()
    {
        const string xml = """
            <Task xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task"><Principals><Principal id="A"><UserId>S-1-5-18</UserId><RunLevel>HighestAvailable</RunLevel></Principal></Principals>
            <Actions><Exec><Command>a.exe</Command><Arguments>/x</Arguments><WorkingDirectory>C:\d</WorkingDirectory></Exec><ComHandler><ClassId>{1}</ClassId></ComHandler></Actions></Task>
            """;
        Assert.Equal(new[] { "Principal: S-1-5-18 HighestAvailable", @"Exec: a.exe /x C:\d", "ComHandler: {1}" }, BackupRules.TaskSummary(xml));
        Assert.Null(BackupRules.TaskSummary("não é xml"));
    }

    [Theory]
    [InlineData("a      b\t\tc ", "a b c")]
    [InlineData("a\u202Eexe.txt", "a\uFFFDexe.txt")]
    [InlineData("a\0b", "a\uFFFDb")]
    public void Texto_de_fora_vira_uma_linha_sem_truques(string texto, string esperado) => Assert.Equal(esperado, BackupRules.OneLine(texto));

    [Theory]
    [InlineData("""{"_tipo":1}""")]
    [InlineData("""{"_tipo":["NotebookDoctorSettings"]}""")]
    [InlineData("""{"_tipo":"NotebookDoctorSettings","TempDays":3,"TempDays":4}""")]
    [InlineData("""{"_tipo":"NotebookDoctorSettings","ExtraProtected":[null]}""")]
    public void Importar_recusa_arquivo_malformado_com_mensagem(string arquivo) =>
        Assert.Throws<FormatException>(() => SettingsTransfer.Merge("{}", arquivo));

    [Fact]
    public void Importar_ignora_nulo_onde_ja_ha_valor()
    {
        var junto = JsonNode.Parse(SettingsTransfer.Merge("""{"ExtraProtected":["a"]}""", $$"""{"_tipo":"{{SettingsTransfer.Marker}}","ExtraProtected":null}"""))!.AsObject();
        Assert.Equal("a", (string?)junto["ExtraProtected"]![0]);
    }

    private static readonly KnownPlaces Lugares = new(@"C:\Windows", @"C:\Program Files", @"C:\Program Files (x86)", @"C:\Program Files\Common Files",
        @"C:\Program Files (x86)\Common Files", @"C:\ProgramData", @"C:\Users\ana", @"C:\Users\ana\AppData\Roaming", @"C:\Users\ana\AppData\Local",
        @"C:\Users\ana\Desktop", @"C:\Users\Public\Desktop", @"C:\Users\ana\AppData\Roaming\Microsoft\Windows\Start Menu",
        @"C:\ProgramData\Microsoft\Windows\Start Menu", [@"C:\Users\ana\Documents"]);

    [Theory]
    [InlineData(@"C:/Windows")]
    [InlineData(@"C:\\Windows")]
    [InlineData(@"C:\Windows.")]
    [InlineData(@"C:\.\Windows")]
    [InlineData(@"C:\x\..\Users\ana\Documents")]
    [InlineData(@"\\?\C:\Windows")]
    [InlineData(@"\\localhost\C$\Windows")]
    [InlineData(@"C:\Users\ana\DOCUME~1")]
    public void Pasta_protegida_escrita_de_outro_jeito_continua_protegida(string caminho) =>
        Assert.True(LeftoverRules.IsProtectedPath(caminho, Lugares));

    [Fact]
    public void Pasta_comum_de_programa_segue_removivel_e_nome_curto_so_vale_na_limpeza()
    {
        Assert.False(LeftoverRules.IsProtectedPath(@"C:\Program Files\App 1.0~beta", Lugares));
        Assert.True(CleanSafety.DirAllowed(@"C:\Users\JOAOSI~1\AppData\Local\Temp", true, false, ["*"], Lugares));
        Assert.False(CleanSafety.DirAllowed(@"C:\Users\ana\Documents.", true, false, ["*"], Lugares));
    }

    [Theory]
    [InlineData("João Sá")]
    [InlineData("D'Ávila")]
    public void Nome_com_acento_sai_do_json_do_pacote_de_suporte(string nome)
    {
        string casa = @"C:\Users\" + nome;
        string json = System.Text.Json.JsonSerializer.Serialize(new { pasta = casa + @"\Docs", nome });
        Assert.Equal("""{"pasta":"<pasta-pessoal>\\Docs","nome":"<usuario>"}""", Redaction.Apply(json, casa, nome, "", ""));
    }

    [Fact]
    public void Entrada_de_todos_os_usuarios_vence_a_da_pessoa()
    {
        var sistema = new InstalledProgram { Name = "App", Version = "1", MachineWide = true, UninstallString = "a" };
        var pessoa = new InstalledProgram { Name = "App", Version = "1", MachineWide = false, UninstallString = "b", InstallLocation = @"C:\x" };
        Assert.Same(sistema, Assert.Single(ProgramRules.Dedupe([pessoa, sistema])));
    }

    [Fact]
    public void Extensao_com_manifesto_estranho_nao_derruba_a_lista()
    {
        Assert.Equal("__MSG__", BrowserExtensionRules.FromChromiumManifest("""{"name":"__MSG__"}""", "Chrome", "p", "id", _ => null)!.Name);
        Assert.Equal("a", BrowserExtensionRules.FromChromiumManifest("""{"name":"a","content_scripts":[1]}""", "Chrome", "p", "id", _ => null)!.Name);
        Assert.Empty(BrowserExtensionRules.FromFirefox("""{"addons":[null]}""", "p"));
    }

    [Fact]
    public void PowerShell_so_e_aberto_pelo_ponto_unico()
    {
        // O ponto único fixa a pasta do executável e a dos módulos
        var fora = new[] { RepoPaths.App, Path.Combine(RepoPaths.App, "..", "NotebookDoctor.Windows") }
            .SelectMany(d => Directory.EnumerateFiles(d, "*.cs", SearchOption.AllDirectories))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && Path.GetFileName(f) != "SystemExe.cs")
            .Where(f => File.ReadAllText(f) is var t && (t.Contains("-EncodedCommand") || t.Contains("\"powershell.exe\"")))
            .Select(Path.GetFileName);
        Assert.Empty(fora);
    }

    [WindowsFact]
    public void PowerShell_usa_so_os_modulos_do_sistema()
    {
        var psi = SystemExe.PowerShellScript("Write-Output $env:PSModulePath; Write-Output (Get-Command Get-CimInstance).Module.ModuleBase");
        Assert.True(File.Exists(psi.FileName));
        psi.RedirectStandardOutput = true;
        using var p = System.Diagnostics.Process.Start(psi)!;
        var linhas = p.StandardOutput.ReadToEnd().Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        p.WaitForExit();
        string modulos = SystemExe.System32(@"WindowsPowerShell\v1.0\Modules");
        Assert.Equal(modulos, linhas[0], ignoreCase: true);
        Assert.StartsWith(modulos, linhas[1], StringComparison.OrdinalIgnoreCase);
    }

    [WindowsFact]
    public void Conferencia_mostra_tudo_trava_os_arquivos_e_a_restauracao_segue()
    {
        string tag = "nd-conf-" + Guid.NewGuid().ToString("N")[..8], pasta = Path.Combine(Path.GetTempPath(), tag), chave = @"HKEY_CURRENT_USER\Software\" + tag;
        var store = new BackupStore(pasta + "-backups");
        try
        {
            Directory.CreateDirectory(pasta);
            File.WriteAllText(Path.Combine(pasta, "a.txt"), "x");
            Microsoft.Win32.Registry.SetValue(chave, "v", "valor-visivel");
            string id;
            using (var s = store.Begin(tag)) { s.AddFolder(pasta); s.AddKey(chave); id = s.Id; }
            Directory.Delete(pasta, recursive: true);
            Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(@"Software\" + tag);

            using var conferencia = store.Review(id);
            Assert.True(conferencia.Complete);
            Assert.Contains(conferencia.Lines, l => l.EndsWith("a.txt", StringComparison.Ordinal));
            Assert.Contains(conferencia.Lines, l => l.Contains("valor-visivel", StringComparison.Ordinal));
            Assert.Throws<IOException>(() => File.WriteAllText(Path.Combine(store.Root, id, "manifest.json"), "{}"));

            store.Restore(id, conferencia);
            Assert.True(File.Exists(Path.Combine(pasta, "a.txt")));
            Assert.Equal("valor-visivel", Microsoft.Win32.Registry.GetValue(chave, "v", null));
            Assert.True(store.List().Single(m => m.Id == id).Restored);
        }
        finally
        {
            Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(@"Software\" + tag, throwOnMissingSubKey: false);
            foreach (var d in new[] { pasta, store.Root }) if (Directory.Exists(d)) Directory.Delete(d, recursive: true);
        }
    }

    [WindowsFact]
    public void Conferencia_incompleta_quando_falta_um_arquivo_do_backup()
    {
        string raiz = Path.Combine(Path.GetTempPath(), "nd-conf-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            string dir = Path.Combine(raiz, "s");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "manifest.json"), """{"Id":"s","Title":"t","Items":[{"Kind":2,"OriginalPath":"HKEY_CURRENT_USER\\Software\\A","Archive":"001.reg"}]}""");
            using var conferencia = new BackupStore(raiz).Review("s");
            Assert.False(conferencia.Complete);
        }
        finally { if (Directory.Exists(raiz)) Directory.Delete(raiz, recursive: true); }
    }
}
