using NotebookDoctor.Services;
using NotebookDoctor.Services.Drivers.Providers;

namespace NotebookDoctor.Tests;

/// <summary>
/// Testes para providers de drivers OEM.
/// </summary>
public class DriverProvidersTests
{
    [Fact]
    public void AcerProvider_HasCorrectManufacturer()
    {
        var provider = new AcerDriverProvider();
        Assert.Equal("Acer", provider.Manufacturer);
        Assert.Equal(2, provider.Priority);
    }

    [Fact]
    public void AsusProvider_HasCorrectManufacturer()
    {
        var provider = new AsusDriverProvider();
        Assert.Equal("ASUS", provider.Manufacturer);
        Assert.Equal(3, provider.Priority);
    }

    [Fact]
    public void RazerProvider_HasCorrectManufacturer()
    {
        var provider = new RazerDriverProvider();
        Assert.Equal("Razer", provider.Manufacturer);
        Assert.Equal(4, provider.Priority);
    }

    [Fact]
    public void GatewayProvider_HasCorrectManufacturer()
    {
        var provider = new GatewayDriverProvider();
        Assert.Equal("Gateway", provider.Manufacturer);
        Assert.Equal(5, provider.Priority);
    }

    [Fact]
    public void FileSizeFormatter_FormatsCorrectly()
    {
        var driver = new OemDriver(
            "bios-update-123",          // Id
            "BIOS Update",              // Name
            "1.0.0",                    // Version
            "System",                   // Category
            "https://example.com/bios", // DownloadUrl
            1536 * 1024,                // FileSizeBytes (1.5 MB)
            DateTime.Now,               // ReleaseDate
            null,                       // Checksum
            "Acer");                    // Manufacturer

        Assert.Contains("MB", driver.FileSizeFormatted);
    }

    [Fact]
    public async Task DriverManager_AggregatesFromMultipleProviders()
    {
        var mockProvider = new MockDriverProvider();
        var manager = new DriverManager(new[] { mockProvider });

        var drivers = await manager.GetDriversAsync("TestModel");

        Assert.NotEmpty(drivers);
        Assert.Equal("MockTest", drivers.First().Manufacturer);
    }

    [Fact]
    public void AllProvidersRegistered_HaveCorrectPriorities()
    {
        var providers = new IDriverProvider[]
        {
            new AcerDriverProvider(),
            new AsusDriverProvider(),
            new RazerDriverProvider(),
            new GatewayDriverProvider()
        };

        // Verificar que todos têm nomes únicos
        var manufacturers = providers.Select(p => p.Manufacturer).Distinct().ToList();
        Assert.Equal(providers.Length, manufacturers.Count);

        // Verificar que prioridades são únicas e ordenadas
        var priorities = providers.Select(p => p.Priority).Distinct().OrderBy(p => p).ToList();
        Assert.Equal(providers.Length, priorities.Count);

        // Verificar ordem: 2 (Acer), 3 (ASUS), 4 (Razer), 5 (Gateway)
        Assert.Equal(2, providers.OfType<AcerDriverProvider>().First().Priority);
        Assert.Equal(3, providers.OfType<AsusDriverProvider>().First().Priority);
        Assert.Equal(4, providers.OfType<RazerDriverProvider>().First().Priority);
        Assert.Equal(5, providers.OfType<GatewayDriverProvider>().First().Priority);
    }

    private class MockDriverProvider : IDriverProvider
    {
        public string Manufacturer => "MockTest";

        public int Priority => 1;

        public IReadOnlyList<string> DownloadDomains => ["example.com"];

        public Task<IEnumerable<OemDriver>> GetDriversAsync(string modelName, CancellationToken cancellationToken = default)
        {
            var result = new List<OemDriver>
            {
                new("driver-1", "Test Driver 1", "1.0", "System", "https://example.com/1", 2048, DateTime.Now, null, "MockTest"),
                new("driver-2", "Test Driver 2", "1.0", "System", "https://example.com/2", 4096, DateTime.Now, null, "MockTest")
            };

            return Task.FromResult((IEnumerable<OemDriver>)result);
        }
    }
}
