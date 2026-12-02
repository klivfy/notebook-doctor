using NotebookDoctor.Services;

namespace NotebookDoctor.Tests;

public class AlertPolicyTests
{
    private static TimeOnly T(int h, int m = 0) => new(h, m);

    [Theory]
    [InlineData(23, 0, true)]
    [InlineData(3, 0, true)]
    [InlineData(7, 0, false)]
    [InlineData(12, 0, false)]
    [InlineData(22, 0, true)]
    public void QuietHours_CrossingMidnight(int h, int m, bool quiet) => Assert.Equal(quiet, AlertPolicy.InQuietHours(T(h, m), T(22), T(7)));

    [Fact]
    public void QuietHours_SameDayRangeAndDisabled()
    {
        Assert.True(AlertPolicy.InQuietHours(T(13), T(12), T(14)));
        Assert.False(AlertPolicy.InQuietHours(T(14), T(12), T(14)));
        Assert.False(AlertPolicy.InQuietHours(T(3), T(8), T(8)));
    }

    [Theory]
    [InlineData("22:00", true, 22, 0)]
    [InlineData("7:30", true, 7, 30)]
    [InlineData("7", true, 7, 0)]
    [InlineData("25:00", false, 0, 0)]
    [InlineData("abc", false, 0, 0)]
    [InlineData(null, false, 0, 0)]
    public void TryParseClock_Works(string? text, bool ok, int h, int m)
    {
        Assert.Equal(ok, AlertPolicy.TryParseClock(text, out var t));
        if (ok) Assert.Equal(T(h, m), t);
    }

    [Fact]
    public void Sustained_NeedsConsecutiveMinutesAndResets()
    {
        var s = new Sustained();
        var t0 = new DateTime(2026, 1, 1, 10, 0, 0);
        Assert.False(s.Update(true, t0, 3));
        Assert.False(s.Update(true, t0.AddMinutes(2), 3));
        Assert.True(s.Update(true, t0.AddMinutes(3), 3));
        Assert.False(s.Update(false, t0.AddMinutes(4), 3));
        Assert.False(s.Update(true, t0.AddMinutes(5), 3));
        Assert.False(s.Update(true, t0.AddMinutes(7), 3));
        Assert.True(s.Update(true, t0.AddMinutes(8), 3));
    }
}

public class UnitsTests : IDisposable
{
    public UnitsTests() { Units.Size = SizeUnit.Windows; Units.Temperature = TempUnit.Celsius; }
    public void Dispose() { Units.Size = SizeUnit.Windows; Units.Temperature = TempUnit.Celsius; }

    [Fact]
    public void Bytes_WindowsDecimalBinary()
    {
        Assert.Equal("512 KB", Units.Bytes(512 * 1024));
        Assert.Equal("120 MB", Units.Bytes(120L * 1024 * 1024));
        Assert.Equal("1,5 GB", Units.Bytes(3L << 29));
        Units.Size = SizeUnit.Binary;
        Assert.Equal("1,5 GiB", Units.Bytes(3L << 29));
        Units.Size = SizeUnit.Decimal;
        Assert.Equal("2,0 GB", Units.Bytes(2_000_000_000));
    }

    [Fact]
    public void Temp_CelsiusAndFahrenheit()
    {
        Assert.Equal("64 °C", Units.Temp(64));
        Units.Temperature = TempUnit.Fahrenheit;
        Assert.Equal("147 °F", Units.Temp(64));
    }

    [Fact]
    public void Parse_UnknownFallsBackToDefaults()
    {
        Assert.Equal(SizeUnit.Decimal, Units.ParseSize("decimal"));
        Assert.Equal(SizeUnit.Binary, Units.ParseSize("binary"));
        Assert.Equal(SizeUnit.Windows, Units.ParseSize("xyz"));
        Assert.Equal(TempUnit.Fahrenheit, Units.ParseTemp("f"));
        Assert.Equal(TempUnit.Celsius, Units.ParseTemp(null));
    }
}

public class RedactionTests
{
    [Fact]
    public void Apply_ReplacesIdentifiers_ButIgnoresShortValues()
    {
        string r = Redaction.Apply(@"C:\Users\ana\x PC-ANA ana", @"C:\Users\ana", "ana", "PC-ANA", "");
        Assert.DoesNotContain("ana", r.Replace("<pasta-pessoal>", "").Replace("<usuario>", "").Replace("<computador>", ""), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("<pasta-pessoal>", r);
        Assert.Equal("ab fica", Redaction.Apply("ab fica", @"C:\", "ab", "", ""));
    }

    [Fact]
    public void Anonymize_RemovesEmailMacIpGuidPathAndSerial()
    {
        string r = Redaction.Anonymize(
            "mail ana@exemplo.com mac 00:1A:2B:3C:4D:5E ip 192.168.0.10 v6 fe80::1ff:fe23:4567:890a id 123e4567-e89b-12d3-a456-426614174000 arq C:\\Dados\\x.txt serie ABC12345",
            serial: "ABC12345");
        Assert.Contains("<email>", r);
        Assert.Contains("<mac>", r);
        Assert.Contains("<ip>", r);
        Assert.Contains("<id>", r);
        Assert.Contains("<caminho>", r);
        Assert.Contains("<serie>", r);
        foreach (var leak in new[] { "ana@", "00:1A", "192.168", "fe80", "123e4567", "Dados", "ABC12345" })
            Assert.DoesNotContain(leak, r);
    }

    [Fact]
    public void Anonymize_EmptyIsEmpty() => Assert.Equal("", Redaction.Anonymize(""));
}

public class SearchMatchTests
{
    [Fact]
    public void Split_MarksEveryHitIgnoringCase()
    {
        var parts = SearchMatch.Split("Limpeza de limpeza", "LIMP");
        Assert.Equal([("Limp", true), ("eza de ", false), ("limp", true), ("eza", false)], parts);
    }

    [Theory]
    [InlineData("abc", null)]
    [InlineData("abc", "  ")]
    [InlineData("abc", "xyz")]
    public void Split_NoHit_ReturnsWholeText(string text, string? term) => Assert.Equal([(text, false)], SearchMatch.Split(text, term));
}
