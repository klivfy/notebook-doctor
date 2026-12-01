using System.Net.Http;
using System.Text.Json;

namespace NotebookDoctor.Services;

/// <summary>
/// Fase 6.2: cliente HTTPS de validação de assinatura direta (ex.: Stripe via backend da Klivfy).
/// Só aceita HTTPS no domínio <c>klivfy.com</c> (<see cref="KlivfyUrls.IsTrusted"/>) e nunca envia dados pessoais.
/// </summary>
public sealed class KlivfyLicenseProvider : ILicenseProvider
{
    private static readonly HttpClient DefaultHttp = new() { Timeout = TimeSpan.FromSeconds(15) };
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    private readonly string _endpointUrl;
    private readonly Func<string?> _tokenReader;
    private readonly HttpClient _http;
    private readonly Func<DateTime> _clockUtc;

    public KlivfyLicenseProvider(
        string endpointUrl,
        Func<string?> tokenReader,
        HttpClient? httpClient = null,
        Func<DateTime>? clockUtc = null)
    {
        if (!KlivfyUrls.IsTrusted(endpointUrl))
            throw new ArgumentException("O endereço de validação de licença precisa usar HTTPS em klivfy.com.", nameof(endpointUrl));
        _endpointUrl = endpointUrl;
        _tokenReader = tokenReader ?? throw new ArgumentNullException(nameof(tokenReader));
        _http = httpClient ?? DefaultHttp;
        _clockUtc = clockUtc ?? (() => DateTime.UtcNow);
    }

    public string Name => "Stripe";

    public async ValueTask<LicenseProviderResult?> TryValidateAsync(CancellationToken cancellationToken = default)
    {
        string? token = _tokenReader();
        if (string.IsNullOrWhiteSpace(token)) return null;

        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, _endpointUrl);
            req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token.Trim());
            using var resp = await _http.SendAsync(req, cancellationToken).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode) return null;

            string json = await resp.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            var dto = JsonSerializer.Deserialize<RemoteLicenseDto>(json, JsonOpts);
            if (dto is null) return null;

            DateTime nowUtc = _clockUtc();
            DateTime? endsUtc = dto.SubscriptionEndsAtUtc?.ToUniversalTime();
            if (dto.IsPro && !dto.IsPerpetual && endsUtc is null) return null;

            return new LicenseProviderResult(
                LicenseSource.Stripe,
                IsPro: dto.IsPro,
                IsPerpetual: dto.IsPerpetual,
                SubscriptionEndsAtUtc: dto.IsPerpetual ? null : endsUtc,
                ValidatedAtUtc: nowUtc);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return null;
        }
    }

    private sealed record RemoteLicenseDto(bool IsPro, bool IsPerpetual, DateTime? SubscriptionEndsAtUtc);
}

/// <summary>
/// Fase 6: orquestrador que combina persistência cifrada em DPAPI (<see cref="LicenseStore"/>),
/// provedores de licença (<see cref="ILicenseProvider"/>) e o motor puro (<see cref="LicenseEngine"/>).
/// Na estreia 1.1.0 (<see cref="LicenseCatalog.EnforcementEnabled"/> = <c>false</c>), não bloqueia nenhum recurso.
/// </summary>
public sealed class LicenseCoordinator
{
    private readonly string _storePath;
    private readonly IReadOnlyList<ILicenseProvider> _providers;
    private readonly Func<DateTime> _clockUtc;

    public LicenseCoordinator(
        string storePath,
        IEnumerable<ILicenseProvider>? providers = null,
        Func<DateTime>? clockUtc = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storePath);
        _storePath = storePath;
        _providers = providers?.ToList() ?? [];
        _clockUtc = clockUtc ?? (() => DateTime.UtcNow);
    }

    public async Task<LicenseState> RefreshAsync(CancellationToken cancellationToken = default)
    {
        var persisted = LicenseStore.Load(_storePath);
        LicenseProviderResult? winning = null;

        foreach (var provider in _providers)
        {
            LicenseProviderResult? res = await provider.TryValidateAsync(cancellationToken).ConfigureAwait(false);
            if (res is { IsPro: true })
            {
                winning = res;
                break;
            }
            winning ??= res;
        }

        LicenseState state = LicenseEngine.Evaluate(persisted?.Snapshot, _clockUtc(), winning);
        LicenseStore.Save(_storePath, new PersistedLicenseData(state.UpdatedSnapshot, persisted?.ManualKey));
        return state;
    }

    public Task<LicenseState> ActivateManualKeyAsync(string rawKey, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rawKey);
        var persisted = LicenseStore.Load(_storePath);
        LicenseStore.Save(_storePath, new PersistedLicenseData(
            persisted?.Snapshot ?? new LicenseSnapshot(null, null, null),
            rawKey.Trim()));
        return RefreshAsync(cancellationToken);
    }

    public string? ReadManualKey() => LicenseStore.Load(_storePath)?.ManualKey;
}
