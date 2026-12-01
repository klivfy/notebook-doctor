using NotebookDoctor.Services;
using Xunit;

namespace NotebookDoctor.Tests;

public sealed class ExplainabilityTests
{
    [Theory]
    [InlineData("hibernate", true)]
    [InlineData("faststartup", true)]
    [InlineData("pagefile", false)]
    [InlineData("visualfx", false)]
    [InlineData("bgapps", false)]
    public void Ajustes_expoem_mudanca_risco_confianca_e_reversao(string id, bool recommended)
    {
        var brief = Explainability.ForTweak(id, "Ligada", "Altera configuração de teste", recommended);

        Assert.NotEmpty(brief.EvidenceLine);
        Assert.NotEmpty(brief.ProposedChangeLine);
        Assert.NotEmpty(brief.RiskLine);
        Assert.NotEmpty(brief.ConfidenceLine);
        Assert.NotEmpty(brief.UndoLine);
        Assert.Contains("Altera configuração de teste", brief.ProposedChangeLine);
        Assert.Contains(recommended ? "Alta" : "Média", brief.ConfidenceLine);
    }

    [Fact]
    public void Modo_soneca_diferencia_programa_comum_sincronizacao_e_bloqueado()
    {
        var normal = new SnoozeApp
        {
            Key = "steam",
            Name = "Steam",
            Startup = [new("Steam", "Run", "steam.exe", @"C:\Steam\steam.exe", true)],
            Background = [new("steamwebhelper", "", 300, 50, false, 2)],
        };
        var sync = new SnoozeApp
        {
            Key = "onedrive",
            Name = "OneDrive",
            Startup = [new("OneDrive", "Run", "OneDrive.exe", @"C:\OneDrive\OneDrive.exe", true)],
            Warn = "A sincronização para.",
        };
        var blocked = new SnoozeApp
        {
            Key = "defender",
            Name = "Defender",
            Block = "Segurança, driver, rede ou acesso remoto: fica como está",
        };

        var bNormal = Explainability.ForSnooze(normal);
        var bSync = Explainability.ForSnooze(sync);
        var bBlocked = Explainability.ForSnooze(blocked);

        Assert.Contains("Baixo", bNormal.RiskLine);
        Assert.Contains("Médio", bSync.RiskLine);
        Assert.Contains("Nenhuma alteração é permitida", bBlocked.ProposedChangeLine);
        Assert.Contains("Acordar", bNormal.UndoLine);
    }

    [Fact]
    public void Registro_classifica_progid_como_risco_medio_e_demais_como_baixo()
    {
        var runIssue = new RegIssue(RegIssueKind.Run, @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run", "App", "App", "O programa não existe", true);
        var progIssue = new RegIssue(RegIssueKind.ProgId, @"HKEY_CURRENT_USER\Software\Classes\Antigo.Doc", null, "Antigo.Doc", "O programa não existe", false);

        Assert.Contains("Baixo", Explainability.ForRegistry(runIssue).RiskLine);
        Assert.Contains("Médio", Explainability.ForRegistry(progIssue).RiskLine);
        Assert.Contains("Backups", Explainability.ForRegistry(runIssue).UndoLine);
    }

    [Fact]
    public void Comparativo_antes_e_depois_formata_dados_reais_e_devolve_vazio_sem_amostra()
    {
        Assert.Equal("", ImpactComparison.Full(null, null, 70, 75));
        Assert.Equal("", ImpactComparison.DiskSpace(null, 120));
        Assert.Equal("", ImpactComparison.CpuAndRam(null, null));

        var now = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        var before = new Snapshot(now, Cpu: 64, RamPct: 82, RamUsedGB: 13.1, RamTotalGB: 16, DiskBusy: 15, DiskFreePct: 18, DiskFreeGB: 45.2, Groups: []);
        var after = new Snapshot(now.AddSeconds(4), Cpu: 22, RamPct: 71, RamUsedGB: 11.4, RamTotalGB: 16, DiskBusy: 5, DiskFreePct: 19, DiskFreeGB: 48.7, Groups: []);

        string full = ImpactComparison.Full(before, after, 62, 78);
        Assert.Contains("62 → 78", full);
        Assert.Contains("82% → 71%", full);

        string cpuRam = ImpactComparison.CpuAndRam(before, after);
        Assert.Contains("64% → 22%", cpuRam);
        Assert.Contains("82% → 71%", cpuRam);

        string disk = ImpactComparison.DiskSpace(45.2, 48.7);
        Assert.NotEmpty(disk);
        Assert.Contains("→", disk);
    }
}
