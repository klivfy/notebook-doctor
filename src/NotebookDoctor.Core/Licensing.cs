using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace NotebookDoctor.Services;

/// <summary>Origem da licença.</summary>
public enum LicenseSource
{
    None = 0,
    Store = 1,
    Stripe = 2,
    ManualKey = 3,
}

/// <summary>Modo efetivo da pessoa no momento.</summary>
public enum LicenseMode
{
    Free = 0,
    Trial = 1,
    Pro = 2,
}

/// <summary>Resultado normalizado de um provedor de licença.</summary>
public sealed record LicenseProviderResult(
    LicenseSource Source,
    bool IsPro,
    bool IsPerpetual,
    DateTime? SubscriptionEndsAtUtc,
    DateTime ValidatedAtUtc);

/// <summary>Contrato único para Store, Stripe e chave manual.</summary>
public interface ILicenseProvider
{
    string Name { get; }
    ValueTask<LicenseProviderResult?> TryValidateAsync(CancellationToken cancellationToken = default);
}

/// <summary>Licença em cache local, usada para funcionar offline.</summary>
public sealed record CachedLicense(
    LicenseSource Source,
    bool IsPro,
    bool IsPerpetual,
    DateTime? SubscriptionEndsAtUtc,
    DateTime LastValidatedAtUtc);

/// <summary>Estado persistido localmente para calcular trial e proteção contra relógio.</summary>
public sealed record LicenseSnapshot(
    DateTime? TrialStartedAtUtc,
    DateTime? LastSeenAtUtc,
    CachedLicense? Cached);

/// <summary>Saída do motor de licença no momento da avaliação.</summary>
public sealed record LicenseState(
    LicenseMode Mode,
    bool IsPro,
    bool IsPerpetual,
    DateTime? TrialEndsAtUtc,
    int TrialDaysLeft,
    DateTime? SubscriptionEndsAtUtc,
    bool IsClockRollbackDetected,
    bool IsOfflineGrace,
    LicenseSource Source,
    DateTime LastSeenAtUtc,
    LicenseSnapshot UpdatedSnapshot)
{
    public static LicenseState Free(DateTime nowUtc, LicenseSnapshot snapshot, bool rollback = false)
    {
        // Nunca recua a maior hora já vista: com o relógio atrasado, gravar a hora atual apagaria a prova do atraso
        DateTime seen = LicenseEngine.LatestSeen(snapshot.LastSeenAtUtc, nowUtc);
        return new(LicenseMode.Free, false, false, null, 0, null, rollback, false, LicenseSource.None, seen, snapshot with { LastSeenAtUtc = seen });
    }
}

/// <summary>
/// Núcleo da regra de licenciamento: trial local, proteção contra relógio e carência offline de assinatura.
/// Não fala com rede nem com UI.
/// </summary>
public static class LicenseEngine
{
    public static readonly TimeSpan TrialPeriod = TimeSpan.FromDays(15);
    public static readonly TimeSpan OfflineGrace = TimeSpan.FromDays(3);
    public static readonly TimeSpan ClockRollbackTolerance = TimeSpan.FromMinutes(5);

    internal static DateTime LatestSeen(DateTime? previousUtc, DateTime nowUtc) =>
        previousUtc is DateTime prev && prev > nowUtc ? prev : nowUtc;

    public static LicenseState Evaluate(LicenseSnapshot? snapshot, DateTime nowUtc, LicenseProviderResult? provider = null)
    {
        if (nowUtc.Kind != DateTimeKind.Utc)
            throw new ArgumentException("Use UTC para evitar erros de fuso.", nameof(nowUtc));

        LicenseSnapshot local = snapshot ?? new LicenseSnapshot(null, null, null);

        DateTime seen = LatestSeen(local.LastSeenAtUtc, nowUtc);
        CachedLicense? effectiveCache = provider is not null
            ? new CachedLicense(provider.Source, provider.IsPro, provider.IsPerpetual, provider.SubscriptionEndsAtUtc, provider.ValidatedAtUtc)
            : local.Cached;

        // Relógio atrasado só importa para o que vence: uma licença vitalícia não perde nada quando a bateria da placa-mãe zera a hora
        bool rollback = local.LastSeenAtUtc is DateTime lastSeen && nowUtc + ClockRollbackTolerance < lastSeen;
        if (rollback && effectiveCache is not { IsPro: true, IsPerpetual: true })
            return LicenseState.Free(nowUtc, local, rollback: true);

        if (effectiveCache is { IsPro: true })
        {
            if (effectiveCache.IsPerpetual)
            {
                var perpetualSnapshot = local with { LastSeenAtUtc = seen, Cached = effectiveCache };
                return new LicenseState(
                    LicenseMode.Pro,
                    IsPro: true,
                    IsPerpetual: true,
                    TrialEndsAtUtc: null,
                    TrialDaysLeft: 0,
                    SubscriptionEndsAtUtc: null,
                    IsClockRollbackDetected: rollback,
                    IsOfflineGrace: false,
                    Source: effectiveCache.Source,
                    LastSeenAtUtc: seen,
                    UpdatedSnapshot: perpetualSnapshot);
            }

            if (effectiveCache.SubscriptionEndsAtUtc is DateTime ends)
            {
                if (nowUtc <= ends)
                {
                    var activeSnapshot = local with { LastSeenAtUtc = seen, Cached = effectiveCache };
                    return new LicenseState(
                        LicenseMode.Pro,
                        IsPro: true,
                        IsPerpetual: false,
                        TrialEndsAtUtc: null,
                        TrialDaysLeft: 0,
                        SubscriptionEndsAtUtc: ends,
                        IsClockRollbackDetected: false,
                        IsOfflineGrace: false,
                        Source: effectiveCache.Source,
                        LastSeenAtUtc: seen,
                        UpdatedSnapshot: activeSnapshot);
                }

                DateTime graceUntil = ends + OfflineGrace;
                if (nowUtc <= graceUntil)
                {
                    var graceSnapshot = local with { LastSeenAtUtc = seen, Cached = effectiveCache };
                    return new LicenseState(
                        LicenseMode.Pro,
                        IsPro: true,
                        IsPerpetual: false,
                        TrialEndsAtUtc: null,
                        TrialDaysLeft: 0,
                        SubscriptionEndsAtUtc: ends,
                        IsClockRollbackDetected: false,
                        IsOfflineGrace: true,
                        Source: effectiveCache.Source,
                        LastSeenAtUtc: seen,
                        UpdatedSnapshot: graceSnapshot);
                }
            }
        }

        DateTime trialStart = local.TrialStartedAtUtc ?? nowUtc;
        DateTime trialEnds = trialStart + TrialPeriod;
        bool inTrial = nowUtc < trialEnds;
        int daysLeft = inTrial ? Math.Max(1, (int)Math.Ceiling((trialEnds - nowUtc).TotalDays)) : 0;

        var trialSnapshot = local with { TrialStartedAtUtc = trialStart, LastSeenAtUtc = seen, Cached = effectiveCache };

        if (inTrial)
        {
            return new LicenseState(
                LicenseMode.Trial,
                IsPro: true,
                IsPerpetual: false,
                TrialEndsAtUtc: trialEnds,
                TrialDaysLeft: daysLeft,
                SubscriptionEndsAtUtc: null,
                IsClockRollbackDetected: false,
                IsOfflineGrace: false,
                Source: LicenseSource.None,
                LastSeenAtUtc: seen,
                UpdatedSnapshot: trialSnapshot);
        }

        return new LicenseState(
            LicenseMode.Free,
            IsPro: false,
            IsPerpetual: false,
            TrialEndsAtUtc: trialEnds,
            TrialDaysLeft: 0,
            SubscriptionEndsAtUtc: null,
            IsClockRollbackDetected: false,
            IsOfflineGrace: false,
            Source: LicenseSource.None,
            LastSeenAtUtc: seen,
            UpdatedSnapshot: trialSnapshot);
    }
}

/// <summary>Capacidades classificadas na matriz Free × Pro (Fase 6).</summary>
public enum LicenseFeature
{
    // Núcleo gratuito permanente (confiança e diagnóstico)
    CoreDiagnostics = 0,
    BasicCleanup = 1,
    ProcessManager = 2,
    BatteryHealth = 3,
    SimulationAndUndo = 4,

    // Camada Pro (automação avançada, recuperação profunda e modo corporativo)
    ScheduledAutomation = 100,
    InstallMonitorTrace = 101,
    NtfsDeepRecovery = 102,
    BatchDuplicateCleanup = 103,
    EnterpriseSettingsPolicy = 104,
}

/// <summary>
/// Matriz Free × Pro do produto. Na estreia 1.1.0 (<see cref="EnforcementEnabled"/> = <c>false</c>, decisão D1),
/// todos os recursos permanecem liberados gratuitamente até a abertura comercial da edição Pro (v2.0).
/// </summary>
public static class LicenseCatalog
{
    public const bool EnforcementEnabled = false;

    public static bool RequiresPro(LicenseFeature feature) => (int)feature >= 100;

    public static bool IsAllowed(LicenseFeature feature, LicenseState state, bool enforce = EnforcementEnabled)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!enforce || !RequiresPro(feature)) return true;
        return state.IsPro;
    }
}

/// <summary>Carga útil assinada de uma chave de licença offline (<c>ND1.&lt;payload&gt;.&lt;assinatura&gt;</c>).</summary>
public sealed record SignedLicensePayload(
    string Product,
    bool IsPerpetual,
    DateTime? ExpiresAtUtc,
    DateTime IssuedAtUtc);

/// <summary>
/// Validador criptográfico offline de chaves manuais/corporativas usando ECDSA P-256 + SHA-256.
/// Chaves públicas em formato SubjectPublicKeyInfo (hexadecimal). Fica vazio até a Klivfy emitir chaves Pro.
/// </summary>
public static class SignedLicenseKey
{
    public const string Prefix = "ND1.";
    public const string ProductName = "NotebookDoctor";
    public static readonly IReadOnlyList<string> PinnedPublicKeysSpkiHex = Array.Empty<string>();

    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    public static LicenseProviderResult? Verify(
        string? token,
        DateTime nowUtc,
        IReadOnlyList<string>? publicKeysSpkiHex = null)
    {
        if (nowUtc.Kind != DateTimeKind.Utc)
            throw new ArgumentException("Use UTC para validar chaves.", nameof(nowUtc));

        if (string.IsNullOrWhiteSpace(token)) return null;
        string trimmed = token.Trim();
        if (!trimmed.StartsWith(Prefix, StringComparison.Ordinal)) return null;

        string[] parts = trimmed[Prefix.Length..].Split('.');
        if (parts.Length != 2) return null;

        if (!TryFromBase64Url(parts[0], out byte[] payloadBytes) || !TryFromBase64Url(parts[1], out byte[] signatureBytes))
            return null;

        IReadOnlyList<string> keys = publicKeysSpkiHex ?? PinnedPublicKeysSpkiHex;
        if (keys.Count == 0) return null;

        byte[] signedData = Encoding.ASCII.GetBytes(parts[0]);
        bool verified = false;
        foreach (string hexKey in keys)
        {
            if (string.IsNullOrWhiteSpace(hexKey)) continue;
            byte[] spki;
            try { spki = Convert.FromHexString(hexKey.Trim()); }
            catch (FormatException) { continue; }

            try
            {
                using var ecdsa = ECDsa.Create();
                ecdsa.ImportSubjectPublicKeyInfo(spki, out _);
                if (ecdsa.VerifyData(signedData, signatureBytes, HashAlgorithmName.SHA256))
                {
                    verified = true;
                    break;
                }
            }
            catch (CryptographicException) { }
        }

        if (!verified) return null;

        SignedLicensePayload? payload;
        try { payload = JsonSerializer.Deserialize<SignedLicensePayload>(payloadBytes, JsonOpts); }
        catch (JsonException) { return null; }

        if (payload is null || !string.Equals(payload.Product, ProductName, StringComparison.Ordinal))
            return null;

        DateTime? expiresUtc = payload.ExpiresAtUtc?.ToUniversalTime();
        if (!payload.IsPerpetual && expiresUtc is null)
            return null;

        bool active = payload.IsPerpetual || expiresUtc >= nowUtc;
        return new LicenseProviderResult(
            LicenseSource.ManualKey,
            IsPro: active,
            IsPerpetual: payload.IsPerpetual,
            SubscriptionEndsAtUtc: payload.IsPerpetual ? null : expiresUtc,
            ValidatedAtUtc: nowUtc);
    }

    public static string ToBase64Url(ReadOnlySpan<byte> bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static bool TryFromBase64Url(string text, out byte[] bytes)
    {
        bytes = Array.Empty<byte>();
        if (string.IsNullOrWhiteSpace(text)) return false;
        string padded = text.Replace('-', '+').Replace('_', '/');
        int mod = padded.Length % 4;
        if (mod == 1) return false;
        if (mod > 0) padded += new string('=', 4 - mod);
        try
        {
            bytes = Convert.FromBase64String(padded);
            return true;
        }
        catch (FormatException) { return false; }
    }
}

/// <summary>Provedor de licença baseado em chave assinada offline (<see cref="SignedLicenseKey"/>).</summary>
public sealed class ManualKeyLicenseProvider(
    Func<string?> keyReader,
    Func<DateTime>? clockUtc = null,
    IReadOnlyList<string>? publicKeysSpkiHex = null) : ILicenseProvider
{
    public string Name => "ManualKey";

    public ValueTask<LicenseProviderResult?> TryValidateAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string? rawKey = keyReader();
        DateTime now = clockUtc?.Invoke() ?? DateTime.UtcNow;
        return ValueTask.FromResult(SignedLicenseKey.Verify(rawKey, now, publicKeysSpkiHex));
    }
}
