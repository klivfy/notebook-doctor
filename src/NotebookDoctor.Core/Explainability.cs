namespace NotebookDoctor.Services;

/// <summary>
/// Fase 5 (docs/roadmap/explainability-contract.md e phase0-governance.md): contrato reutilizável de recomendação
/// explicável (evidência observada, mudança proposta, risco, confiança e como desfazer) e comparativo honesto de
/// impacto medido antes e depois de uma ação.
/// </summary>
public sealed record ExplainableBrief(
    string Id,
    string Evidence,
    string ProposedChange,
    string Risk,
    string Confidence,
    string Undo)
{
    public string EvidenceLine => Evidence.Length == 0 ? "" : $"{Loc.T("Evidência observada:")} {Evidence}";
    public string ProposedChangeLine => ProposedChange.Length == 0 ? "" : $"{Loc.T("Mudança proposta:")} {ProposedChange}";
    public string RiskLine => Risk.Length == 0 ? "" : $"{Loc.T("Risco:")} {Risk}";
    public string ConfidenceLine => Confidence.Length == 0 ? "" : $"{Loc.T("Confiança:")} {Confidence}";
    public string UndoLine => Undo.Length == 0 ? "" : $"{Loc.T("Como desfazer:")} {Undo}";

    public string CompactLine => string.Join(" · ", new[] { RiskLine, UndoLine }.Where(x => x.Length > 0));
    public string MultilineText => string.Join("\n", new[] { EvidenceLine, ProposedChangeLine, RiskLine, ConfidenceLine, UndoLine }.Where(x => x.Length > 0));
}

public static class Explainability
{
    /// <summary>Contrato explicável para cada cartão de Ajustes do Windows (<see cref="WindowsTweaks"/>).</summary>
    public static ExplainableBrief ForTweak(string id, string current, string preview, bool recommended)
    {
        var (risk, undo) = id switch
        {
            "hibernate" => (
                Loc.T("Médio — remove a opção Hibernar do menu Energia e desativa a Inicialização Rápida"),
                Loc.T("Desfazer na seção Ações ou religando a hibernação aqui (cria ponto de restauração como administrador).")),
            "faststartup" => (
                Loc.T("Baixo — o computador leva alguns segundos a mais para ligar, mas cada desligamento passa a ser completo"),
                Loc.T("Desfazer na seção Ações (cria ponto de restauração como administrador).")),
            "pagefile" => (
                Loc.T("Médio — exige reiniciar o computador para valer"),
                Loc.T("Desfazer na seção Ações restaura a configuração anterior (cria ponto de restauração como administrador).")),
            "visualfx" => (
                Loc.T("Baixo — sombras e animações somem para seu usuário; o texto continua suavizado"),
                Loc.T("Desfazer na seção Ações devolve os efeitos visuais na hora.")),
            "bgapps" => (
                Loc.T("Baixo — aplicativos da Store podem parar de exibir avisos até serem abertos"),
                Loc.T("Desfazer na seção Ações ou clicando em Permitir de novo.")),
            _ => (
                Loc.T("Baixo"),
                Loc.T("Você pode desfazer pela seção Ações quando houver desfazer disponível para essa mudança.")),
        };

        string confidence = recommended ? Loc.T("Alta") : Loc.T("Média");
        return new ExplainableBrief(id, current, preview, risk, confidence, undo);
    }

    /// <summary>Contrato explicável para um candidato do Modo Soneca (<see cref="SnoozeApp"/>).</summary>
    public static ExplainableBrief ForSnooze(SnoozeApp app)
    {
        ArgumentNullException.ThrowIfNull(app);

        string parts = SnoozeRules.Describe(app);
        string evidence = app.RamMb > 0
            ? Loc.F("{0} ({1} de RAM em segundo plano)", parts, Units.Bytes(app.RamMb * 1048576))
            : parts;

        if (app.Block is { } block)
        {
            return new ExplainableBrief(
                $"snooze:{app.Key}",
                evidence,
                Loc.T("Nenhuma alteração é permitida para este programa."),
                Loc.T(block),
                Loc.T("Alta"),
                Loc.T("Este aviso é informativo e não aplica mudança automática."));
        }

        string proposed = Loc.T("Desativa inicialização e tarefas agendadas do programa, põe seus serviços em manual e encerra os processos de fundo sem apagar arquivos.");
        string risk = app.Warn is not null
            ? Loc.T("Médio — a sincronização em nuvem fica pausada até o programa acordar")
            : Loc.T("Baixo — nenhum arquivo pessoal é apagado; processos de fundo abertos fecham na hora");
        string undo = Loc.T("Clique em Acordar nesta janela ou use Desfazer na seção Ações.");

        return new ExplainableBrief($"snooze:{app.Key}", evidence, proposed, risk, Loc.T("Alta"), undo);
    }

    /// <summary>Contrato explicável para um achado do Verificador de Registro (<see cref="RegIssue"/>).</summary>
    public static ExplainableBrief ForRegistry(RegIssue issue)
    {
        ArgumentNullException.ThrowIfNull(issue);

        string target = issue.Value is { Length: > 0 } val ? $"{issue.Key} ({val})" : issue.Key;
        string proposed = Loc.F("Remove a referência órfã em {0} após salvar cópia no backup.", target);
        string risk = issue.Kind == RegIssueKind.ProgId
            ? Loc.T("Médio — tipo de arquivo sem programa instalado (desmarcado por padrão para revisão)")
            : Loc.T("Baixo — o arquivo citado não existe mais em uma unidade presente");
        string undo = Loc.T("Backup automático por sessão; restaure em Backups… ou pela seção Ações.");

        return new ExplainableBrief($"reg:{issue.Kind}:{issue.Label}", issue.Evidence, proposed, risk, Loc.T("Alta"), undo);
    }
}

/// <summary>
/// Fase 5.2 (phase0-governance.md §2.2): comparativo honesto de métricas antes e depois de uma ação.
/// Nunca promete ganho fictício: se não há leitura válida antes e depois, devolve texto vazio.
/// </summary>
public static class ImpactComparison
{
    public static string Full(Snapshot? before, Snapshot? after, int scoreBefore, int scoreAfter)
    {
        if (before is null || after is null) return "";
        return Loc.F(
            "Antes → depois: espaço livre {0} → {1} · memória {2:0}% → {3:0}% · nota {4} → {5}.",
            Units.Gb(before.DiskFreeGB),
            Units.Gb(after.DiskFreeGB),
            before.RamPct,
            after.RamPct,
            scoreBefore,
            scoreAfter);
    }

    public static string DiskSpace(double? freeGbBefore, double? freeGbAfter)
    {
        if (freeGbBefore is not { } b || freeGbAfter is not { } a || b <= 0 || a <= 0) return "";
        return Loc.F("Espaço livre no disco: {0} → {1}.", Units.Gb(b), Units.Gb(a));
    }

    public static string CpuAndRam(Snapshot? before, Snapshot? after)
    {
        if (before is null || after is null) return "";
        return Loc.F(
            "Antes → depois: CPU {0:0}% → {1:0}% · memória {2:0}% → {3:0}%.",
            before.Cpu,
            after.Cpu,
            before.RamPct,
            after.RamPct);
    }
}
