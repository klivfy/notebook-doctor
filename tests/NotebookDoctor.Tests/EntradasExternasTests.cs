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
    public void Lista_do_que_o_reg_muda_inclui_o_que_ele_apaga() =>
        Assert.Equal(new[] { @"HKEY_CURRENT_USER\Software\A", @"-HKEY_LOCAL_MACHINE\SOFTWARE\B" },
            BackupRules.RegFileKeys(["Windows Registry Editor Version 5.00", "", @"[HKEY_CURRENT_USER\Software\A]", "\"v\"=\"[x]\"", @"[-HKEY_LOCAL_MACHINE\SOFTWARE\B]"]));

    [Fact]
    public void Comandos_da_tarefa_aparecem_com_os_argumentos()
    {
        const string xml = """<Task xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task"><Actions><Exec><Command>a.exe</Command><Arguments>/x</Arguments></Exec></Actions></Task>""";
        Assert.Equal(new[] { "a.exe /x" }, BackupRules.TaskCommands(xml));
        Assert.Empty(BackupRules.TaskCommands("não é xml"));
    }
}
