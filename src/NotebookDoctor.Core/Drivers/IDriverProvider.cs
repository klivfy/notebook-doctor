using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NotebookDoctor.Services;

/// <summary>
/// Interface para providers de drivers de OEM específicos.
/// Cada provider busca drivers de um fabricante diferente (Acer, ASUS, Razer, etc).
/// </summary>
public interface IDriverProvider
{
    /// <summary>Fabricante que este provider suporta (ex: "ASUS", "Acer", "Razer")</summary>
    string Manufacturer { get; }

    /// <summary>Prioridade de este provider em relação aos outros (1=máxima, 10=mínima)</summary>
    int Priority { get; }

    /// <summary>
    /// Domínios de onde o fabricante distribui os drivers. A resposta dele não é confiável por si só: um endereço fora destes domínios,
    /// ou sem HTTPS, não chega à pessoa. Sem domínio declarado, nenhum driver passa.
    /// </summary>
    IReadOnlyList<string> DownloadDomains => [];

    /// <summary>
    /// Busca drivers para um modelo específico.
    /// </summary>
    /// <param name="modelName">Nome ou número do modelo (ex: "Aspire 5 A515-57", "ROG Strix G16")</param>
    /// <param name="cancellationToken">Token para cancelamento assíncrono</param>
    /// <returns>Lista de drivers disponíveis para o modelo</returns>
    Task<IEnumerable<OemDriver>> GetDriversAsync(string modelName, CancellationToken cancellationToken = default);
}

/// <summary>
/// Um driver de um provider OEM.
/// Mantém as informações estruturadas necessárias para apresentar e instalar o driver.
/// </summary>
public sealed record OemDriver(
    string Id,
    string Name,
    string? Version,
    string? Category,
    string DownloadUrl,
    long FileSizeBytes,
    DateTime? ReleaseDate,
    string? Checksum,
    string Manufacturer,
    bool IsRecommended = false,
    string? Notes = null
)
{
    public string FileSizeFormatted => FormatBytes(FileSizeBytes);

    private static string FormatBytes(long bytes)
    {
        const long kb = 1024;
        const long mb = kb * 1024;
        const long gb = mb * 1024;

        return bytes switch
        {
            >= gb => $"{bytes / (double)gb:F2} GB",
            >= mb => $"{bytes / (double)mb:F2} MB",
            >= kb => $"{bytes / (double)kb:F2} KB",
            _ => $"{bytes} B"
        };
    }
}

/// <summary>
/// Gerenciador centralizado de drivers OEM.
/// Coordena múltiplos providers e agrega resultados.
/// </summary>
public class DriverManager
{
    private readonly IReadOnlyList<IDriverProvider> _providers;

    public DriverManager(IEnumerable<IDriverProvider> providers)
    {
        _providers = providers
            .OrderBy(p => p.Priority)
            .ToList();
    }

    /// <summary>
    /// Busca drivers para um modelo em todos os providers registrados.
    /// Resultados são agregados e dedupliquados.
    /// </summary>
    public async Task<IEnumerable<OemDriver>> GetDriversAsync(string modelName, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(modelName))
            return Enumerable.Empty<OemDriver>();

        var tasks = _providers
            .Select(p => FetchSafelyAsync(p, modelName, cancellationToken))
            .ToList();

        var results = await Task.WhenAll(tasks);

        // Agregar e desdupliquear por (Manufacturer, Name, Version)
        return results
            .SelectMany(x => x)
            .GroupBy(d => (d.Manufacturer, d.Name, d.Version))
            .Select(g => g.First())
            .OrderBy(d => d.Manufacturer)
            .ThenByDescending(d => d.ReleaseDate ?? DateTime.MinValue)
            .ToList();
    }

    public static bool IsFrom(string? url, IReadOnlyList<string> domains) =>
        Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps && u.UserInfo.Length == 0
        && domains.Any(d => u.Host.Equals(d, StringComparison.OrdinalIgnoreCase) || u.Host.EndsWith("." + d, StringComparison.OrdinalIgnoreCase));

    private static async Task<IEnumerable<OemDriver>> FetchSafelyAsync(
        IDriverProvider provider,
        string modelName,
        CancellationToken cancellationToken)
    {
        try
        {
            var drivers = await provider.GetDriversAsync(modelName, cancellationToken);
            return drivers.Where(d => IsFrom(d.DownloadUrl, provider.DownloadDomains)).ToList();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"[DriverManager] Erro ao buscar drivers de {provider.Manufacturer}: {ex.Message}");
            return Enumerable.Empty<OemDriver>();
        }
    }
}
