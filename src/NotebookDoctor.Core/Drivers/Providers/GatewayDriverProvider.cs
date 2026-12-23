using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace NotebookDoctor.Services.Drivers.Providers;

/// <summary>
/// Provider para drivers Gateway via HTML Parsing.
/// 
/// Gateway oferece drivers via portal de suporte em https://www.gatewaynotebooks.com/support
/// O parsing HTML extrai modelos de laptop suportados e drivers disponíveis.
/// 
/// Gateway é uma marca Acer (mesma estrutura de download), então compartilha a lógica.
/// 
/// URL base: https://www.gatewaynotebooks.com/support
/// Padrão: https://www.gatewaynotebooks.com/support/driver-downloads
/// </summary>
public class GatewayDriverProvider : IDriverProvider
{
    private readonly HttpClient _httpClient;
    private static readonly string[] SupportedModels = new[]
    {
        "Creator", "Notebook", "GWTN", "Gateway GWTN"
    };

    public string Manufacturer => "Gateway";
    public int Priority => 5;
    public IReadOnlyList<string> DownloadDomains => ["gatewaynotebooks.com"];

    public GatewayDriverProvider()
    {
        var handler = new HttpClientHandler()
        {
            AllowAutoRedirect = true
        };

        _httpClient = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(30)
        };

        // User-Agent realista para Gateway
        _httpClient.DefaultRequestHeaders.Add(
            "User-Agent",
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/119.0.0.0 Safari/537.36"
        );
        _httpClient.DefaultRequestHeaders.Add("Accept-Language", "pt-BR,pt;q=0.9,en-US;q=0.8,en;q=0.7");
    }

    /// <summary>
    /// Busca drivers para um modelo Gateway via parsing HTML.
    /// </summary>
    public async Task<IEnumerable<OemDriver>> GetDriversAsync(string modelName, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(modelName))
            return Enumerable.Empty<OemDriver>();

        try
        {
            // Validar se é modelo suportado por Gateway
            if (!IsModelSupported(modelName))
                return Enumerable.Empty<OemDriver>();

            var slug = ConvertToGatewaySlug(modelName);
            var url = $"https://www.gatewaynotebooks.com/support/driver-downloads/{slug}";

            var response = await _httpClient.GetAsync(url, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                System.Diagnostics.Debug.WriteLine($"[Gateway] HTTP {response.StatusCode}");
                return Enumerable.Empty<OemDriver>();
            }

            var html = await response.Content.ReadAsStringAsync(cancellationToken);
            return ParseHtmlResponse(html, modelName);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Gateway] Erro: {ex.Message}");
            return Enumerable.Empty<OemDriver>();
        }
    }

    private IEnumerable<OemDriver> ParseHtmlResponse(string html, string modelName)
    {
        var drivers = new List<OemDriver>();

        try
        {
            // Padrão para extrair elementos de driver do portal Gateway
            // Formato: <div class="driver"> ... <a href="..."> ... </div>
            var driverPattern = new Regex(
                @"<div[^>]*class=""[^""]*driver[^""]*""[^>]*>.*?<a\s+href=""(?<url>[^""]*)""[^>]*>(?<name>[^<]*)</a>.*?(?:<span[^>]*>(?<version>[^<]*)</span>)?.*?(?:<span[^>]*>(?<size>[^<]*)</span>)?.*?(?:<span[^>]*>(?<date>[^<]*)</span>)?.*?</div>",
                RegexOptions.Singleline | RegexOptions.IgnoreCase
            );

            var matches = driverPattern.Matches(html);

            if (matches.Count == 0)
            {
                // Fallback: procurar por links de download individuais
                var linkPattern = new Regex(
                    @"<a\s+href=""(?<url>https://[^""]*driver[^""]*)""[^>]*>(?<name>[^<]*)</a>",
                    RegexOptions.IgnoreCase
                );

                matches = linkPattern.Matches(html);
            }

            var idCounter = 0;

            foreach (Match match in matches)
            {
                try
                {
                    var url = match.Groups["url"].Value.Trim();
                    var name = System.Net.WebUtility.HtmlDecode(match.Groups["name"].Value.Trim());
                    var version = match.Groups["version"].Success ? match.Groups["version"].Value.Trim() : null;
                    var sizeStr = match.Groups["size"].Success ? match.Groups["size"].Value.Trim() : null;
                    var dateStr = match.Groups["date"].Success ? match.Groups["date"].Value.Trim() : null;

                    // Validação mínima
                    if (string.IsNullOrEmpty(url) || !url.StartsWith("https"))
                        continue;

                    if (string.IsNullOrEmpty(name) || name.Length > 200)
                        continue;

                    var driver = new OemDriver(
                        Id: $"gateway_{modelName.Replace(" ", "_")}_{idCounter++}",
                        Name: name,
                        Version: string.IsNullOrEmpty(version) ? null : version,
                        Category: ExtractCategory(name),
                        DownloadUrl: url,
                        FileSizeBytes: ParseFileSize(sizeStr),
                        ReleaseDate: ParseDate(dateStr),
                        Checksum: null,
                        Manufacturer: Manufacturer,
                        IsRecommended: name.Contains("recommended", StringComparison.OrdinalIgnoreCase),
                        Notes: "Oficial do fabricante Gateway"
                    );

                    drivers.Add(driver);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[Gateway] Erro ao parsear driver: {ex.Message}");
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Gateway] Erro no parse HTML: {ex.Message}");
        }

        return drivers;
    }

    private bool IsModelSupported(string modelName)
    {
        return SupportedModels.Any(m =>
            modelName.Contains(m, StringComparison.OrdinalIgnoreCase)
        );
    }

    private string ConvertToGatewaySlug(string modelName)
    {
        // Converter "Gateway GWTN 156" → "gateway-gwtn-156"
        return Regex.Replace(modelName.ToLowerInvariant(), @"[^a-z0-9]+", "-").Trim('-');
    }

    private string ExtractCategory(string driverName)
    {
        var lower = driverName.ToLower();

        return lower switch
        {
            var n when n.Contains("chipset") => "Chipset",
            var n when n.Contains("gpu") || n.Contains("video") || n.Contains("graphics") => "GPU",
            var n when n.Contains("nvidia") || n.Contains("geforce") => "GPU",
            var n when n.Contains("amd") || n.Contains("radeon") => "GPU",
            var n when n.Contains("intel") || n.Contains("iris") => "GPU",
            var n when n.Contains("audio") || n.Contains("sound") || n.Contains("realtek") => "Audio",
            var n when n.Contains("network") || n.Contains("ethernet") || n.Contains("lan") => "Network",
            var n when n.Contains("wifi") || n.Contains("wireless") || n.Contains("wlan") => "Wireless",
            var n when n.Contains("touchpad") || n.Contains("trackpad") => "Touchpad",
            var n when n.Contains("bios") || n.Contains("firmware") => "BIOS/Firmware",
            var n when n.Contains("management") || n.Contains("utility") => "Utility",
            _ => "Driver"
        };
    }

    private long ParseFileSize(string? sizeString)
    {
        if (string.IsNullOrWhiteSpace(sizeString))
            return 0;

        // "123 MB", "1.5 GB", "512 KB" → bytes
        var match = Regex.Match(sizeString.Trim(), @"(\d+(?:\.\d+)?)\s*(KB|MB|GB|TB)?", RegexOptions.IgnoreCase);
        if (!match.Success)
            return 0;

        if (!decimal.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var size))
            return 0;

        var unit = match.Groups[2].Success ? match.Groups[2].Value.ToUpperInvariant() : "B";

        return unit switch
        {
            "KB" => (long)(size * 1024),
            "MB" => (long)(size * 1024 * 1024),
            "GB" => (long)(size * 1024 * 1024 * 1024),
            "TB" => (long)(size * 1024 * 1024 * 1024 * 1024),
            _ => (long)size
        };
    }

    private DateTime? ParseDate(string? dateString)
    {
        if (string.IsNullOrWhiteSpace(dateString))
            return null;

        dateString = dateString.Trim();

        // Tentar formatos comuns: "2024-11-15", "15/11/2024", "15 Nov 2024", etc
        var formats = new[]
        {
            "yyyy-MM-dd", "dd/MM/yyyy", "dd-MM-yyyy",
            "d MMMM yyyy", "dd MMMM yyyy",
            "MM/dd/yyyy", "yyyy/MM/dd"
        };

        foreach (var format in formats)
        {
            if (DateTime.TryParseExact(dateString, format, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                return date;
        }

        // Fallback: try generic parse
        if (DateTime.TryParse(dateString, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out var genericDate))
            return genericDate;

        return null;
    }
}
