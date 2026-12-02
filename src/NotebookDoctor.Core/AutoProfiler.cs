namespace NotebookDoctor.Services;

public sealed record AutoContext(DateTime Now, bool HasBattery, bool OnAc, bool CallAppOpen, bool QuietHours, string CurrentProfileId);

/// <param name="Target">Id do perfil a aplicar.</param>
/// <param name="Simulated">Modo simulação: o chamador só registra o que faria, sem aplicar.</param>
/// <param name="IsRestore">Troca de volta ao perfil de antes de ligar o automático.</param>
public sealed record AutoDecision(string Target, string Reason, bool Simulated, bool IsRestore);

/// <summary>
/// N4: escolhe o perfil pelo contexto. Desligado por padrão. Só troca depois de o contexto ficar estável por
/// <see cref="Hysteresis"/> e com o mesmo intervalo desde a última troca, para nunca alternar em loop.
/// Lógica pura: quem chama aplica a decisão (com registro em Ações e Desfazer).
/// </summary>
public sealed class AutoProfiler
{
    public static readonly TimeSpan Hysteresis = TimeSpan.FromSeconds(60);

    private string? _candidate;
    private DateTime _candidateSince;
    private DateTime _lastSwitch = DateTime.MinValue;
    private string? _before;

    public bool Enabled { get; private set; }

    public void Enable(string currentProfileId)
    {
        Enabled = true;
        _before = currentProfileId;
        _candidate = null;
        _lastSwitch = DateTime.MinValue;
    }

    /// <summary>Desliga e devolve o perfil anterior, se houver e se for diferente do atual.</summary>
    public AutoDecision? Disable(string currentProfileId, bool simulation)
    {
        if (!Enabled) return null;
        Enabled = false;
        var before = _before;
        _before = null;
        _candidate = null;
        return before is not null && before != currentProfileId
            ? new AutoDecision(before, "Automático desligado: voltando ao perfil anterior", simulation, true)
            : null;
    }

    public static string? Desired(AutoContext c)
    {
        if (c.CallAppOpen) return "meeting";
        if (!c.HasBattery) return null;
        return c.OnAc ? "performance" : "battery";
    }

    public AutoDecision? Step(AutoContext c, bool simulation)
    {
        if (!Enabled) return null;
        var want = Desired(c);
        if (want is null || want == c.CurrentProfileId) { _candidate = null; return null; }
        if (c.QuietHours) return null;

        if (_candidate != want) { _candidate = want; _candidateSince = c.Now; return null; }
        if (c.Now - _candidateSince < Hysteresis || c.Now - _lastSwitch < Hysteresis) return null;

        _lastSwitch = c.Now;
        _candidate = null;
        return new AutoDecision(want, Reason(want), simulation, false);
    }

    private static string Reason(string id) => id switch
    {
        "meeting" => "App de chamada aberto",
        "battery" => "Notebook fora da tomada",
        "performance" => "Notebook na tomada",
        _ => "Contexto mudou"
    };
}
