using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.ServiceModel;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace NotebookDoctor.Services.Drivers.Providers;

/// <summary>
/// Provider para drivers Acer via API SOAP WSDL.
/// 
/// Acer expõe uma API SOAP documentada em:
/// https://global-download.acer.com/api/wsgdp.asmx?wsdl
/// 
/// Operação principal: SNModel2DriverList(modelName, osType)
/// Suporta filtro por sistema operacional (Windows, Linux, Chrome OS, etc)
/// Retorna lista estruturada com metadados (versão, categoria, URL, tamanho, checksum, data)
/// </summary>
public class AcerDriverProvider : IDriverProvider
{
    private readonly HttpClient _httpClient;
    private static readonly string[] SupportedModels = new[]
    {
        "Aspire", "Predator", "Swift", "Nitro", "Extensa", "TravelMate", "Spin"
    };

    public string Manufacturer => "Acer";
    public int Priority => 2;
    public IReadOnlyList<string> DownloadDomains => ["acer.com"];

    public AcerDriverProvider()
    {
        _httpClient = new HttpClient();
    }

    /// <summary>
    /// Busca drivers para um modelo Acer via API SOAP.
    /// </summary>
    public async Task<IEnumerable<OemDriver>> GetDriversAsync(string modelName, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(modelName))
            return Enumerable.Empty<OemDriver>();

        try
        {
            // Validar se é modelo suportado por Acer
            if (!IsModelSupported(modelName))
                return Enumerable.Empty<OemDriver>();

            // Construir requisição SOAP
            var soapRequest = BuildSoapRequest(modelName, "Windows");

            var content = new StringContent(
                soapRequest,
                System.Text.Encoding.UTF8,
                "text/xml"
            );

            content.Headers.Add("SOAPAction", "http://global-download.acer.com/api/SNModel2DriverList");

            var response = await _httpClient.PostAsync(
                "https://global-download.acer.com/api/wsgdp.asmx",
                content,
                cancellationToken
            );

            if (!response.IsSuccessStatusCode)
            {
                System.Diagnostics.Debug.WriteLine($"[Acer] HTTP {response.StatusCode}");
                return Enumerable.Empty<OemDriver>();
            }

            var soapResponse = await response.Content.ReadAsStringAsync(cancellationToken);
            return ParseSoapResponse(soapResponse);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Acer] Erro: {ex.Message}");
            return Enumerable.Empty<OemDriver>();
        }
    }

    private string BuildSoapRequest(string modelName, string osType)
    {
        // Envelope SOAP simples para chamar SNModel2DriverList
        return $@"<?xml version=""1.0"" encoding=""utf-8""?>
<soap:Envelope xmlns:soap=""http://schemas.xmlsoap.org/soap/envelope/"" xmlns:tns=""http://global-download.acer.com/api"">
  <soap:Body>
    <tns:SNModel2DriverList>
      <tns:modelName>{System.Net.WebUtility.HtmlEncode(modelName)}</tns:modelName>
      <tns:osType>{System.Net.WebUtility.HtmlEncode(osType)}</tns:osType>
    </tns:SNModel2DriverList>
  </soap:Body>
</soap:Envelope>";
    }

    private IEnumerable<OemDriver> ParseSoapResponse(string soapXml)
    {
        var drivers = new List<OemDriver>();

        try
        {
            // Parse simples usando Regex para extrair dados SOAP
            // Em produção, seria melhor usar XDocument ou SOAP client gerado
            var driverPattern = new Regex(
                @"<DriverItem>.*?<DriverID>(?<id>.*?)</DriverID>.*?<DriverName>(?<name>.*?)</DriverName>.*?<Version>(?<version>.*?)</Version>.*?<Category>(?<category>.*?)</Category>.*?<DownloadURL>(?<url>.*?)</DownloadURL>.*?<FileSize>(?<size>.*?)</FileSize>(?:.*?<SHA256>(?<checksum>.*?)</SHA256>)?.*?<ReleaseDate>(?<date>.*?)</ReleaseDate>.*?<IsRecommended>(?<recommended>.*?)</IsRecommended>.*?</DriverItem>",
                RegexOptions.Singleline | RegexOptions.IgnoreCase
            );

            var matches = driverPattern.Matches(soapXml);

            foreach (Match match in matches)
            {
                try
                {
                    var id = match.Groups["id"].Value.Trim();
                    var name = System.Net.WebUtility.HtmlDecode(match.Groups["name"].Value.Trim());
                    var version = match.Groups["version"].Value.Trim();
                    var category = match.Groups["category"].Value.Trim();
                    var url = match.Groups["url"].Value.Trim();
                    var sizeStr = match.Groups["size"].Value.Trim();
                    var checksum = match.Groups["checksum"].Value.Trim();
                    var dateStr = match.Groups["date"].Value.Trim();
                    var recommendedStr = match.Groups["recommended"].Value.Trim().ToLower();

                    if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(url))
                        continue;

                    var driver = new OemDriver(
                        Id: $"acer_{id}",
                        Name: name,
                        Version: string.IsNullOrEmpty(version) ? null : version,
                        Category: NormalizeCategory(category),
                        DownloadUrl: url,
                        FileSizeBytes: ParseFileSize(sizeStr),
                        ReleaseDate: ParseDate(dateStr),
                        Checksum: string.IsNullOrEmpty(checksum) ? null : checksum,
                        Manufacturer: Manufacturer,
                        IsRecommended: recommendedStr is "true" or "1" or "yes",
                        Notes: "Oficial do fabricante Acer"
                    );

                    drivers.Add(driver);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[Acer] Erro ao parsear driver: {ex.Message}");
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Acer] Erro no parse SOAP: {ex.Message}");
        }

        return drivers;
    }

    private bool IsModelSupported(string modelName)
    {
        return SupportedModels.Any(m =>
            modelName.Contains(m, StringComparison.OrdinalIgnoreCase)
        );
    }

    private string NormalizeCategory(string category)
    {
        return category.ToLower() switch
        {
            var c when c.Contains("chipset") => "Chipset",
            var c when c.Contains("gpu") || c.Contains("video") || c.Contains("graphics") => "GPU",
            var c when c.Contains("audio") || c.Contains("sound") => "Audio",
            var c when c.Contains("network") || c.Contains("lan") || c.Contains("ethernet") => "Network",
            var c when c.Contains("wireless") || c.Contains("wifi") || c.Contains("wlan") => "Wireless",
            var c when c.Contains("touchpad") || c.Contains("trackpad") => "Touchpad",
            var c when c.Contains("bios") || c.Contains("firmware") => "BIOS/Firmware",
            _ => category
        };
    }

    private long ParseFileSize(string sizeString)
    {
        if (string.IsNullOrWhiteSpace(sizeString))
            return 0;

        // "123 MB" ou "1.5 GB" → bytes
        var match = Regex.Match(sizeString.Trim(), @"(\d+(?:\.\d+)?)\s*(KB|MB|GB|TB)", RegexOptions.IgnoreCase);
        if (!match.Success)
            return 0;

        if (!decimal.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var size))
            return 0;

        return match.Groups[2].Value.ToUpperInvariant() switch
        {
            "KB" => (long)(size * 1024),
            "MB" => (long)(size * 1024 * 1024),
            "GB" => (long)(size * 1024 * 1024 * 1024),
            "TB" => (long)(size * 1024 * 1024 * 1024 * 1024),
            _ => (long)size
        };
    }

    private DateTime? ParseDate(string dateString)
    {
        if (string.IsNullOrWhiteSpace(dateString))
            return null;

        if (DateTime.TryParse(dateString, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out var date))
            return date;

        return null;
    }
}
