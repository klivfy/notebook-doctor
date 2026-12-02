using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using NotebookDoctor.Services;

namespace NotebookDoctor.Tests;

public class LocalizationTests
{
    private static Dictionary<string, string> Read(string lang) =>
        JsonSerializer.Deserialize<Dictionary<string, string>>(
            File.ReadAllText(Path.Combine(RepoPaths.Root, "src", "NotebookDoctor.Core", "Idiomas", lang + ".json")))!;

    private static string[] Holes(string s) =>
        Regex.Matches(s, @"\{(\d+)(?:[:,][^}]*)?\}").Select(m => m.Groups[1].Value).OrderBy(x => x).ToArray();

    [Fact]
    public void EnglishAndSpanish_HaveTheSameKeys()
    {
        var en = Read("en"); var es = Read("es");
        Assert.Empty(en.Keys.Except(es.Keys).Take(10));
        Assert.Empty(es.Keys.Except(en.Keys).Take(10));
    }

    [Theory]
    [InlineData("en")]
    [InlineData("es")]
    public void Translations_AreNotEmpty(string lang) =>
        Assert.Empty(Read(lang).Where(kv => string.IsNullOrWhiteSpace(kv.Value)).Select(kv => kv.Key).Take(10));

    [Theory]
    [InlineData("en")]
    [InlineData("es")]
    public void Translations_KeepTheSamePlaceholders(string lang) =>
        Assert.Empty(Read(lang).Where(kv => !Holes(kv.Key).SequenceEqual(Holes(kv.Value))).Select(kv => kv.Key).Take(10));

    [Theory]
    [InlineData("en")]
    [InlineData("es")]
    public void LanguageFiles_AreEmbeddedAndLoad(string lang) => Assert.True(Loc.Load(lang).Count > 1000);

    [Fact]
    public void Use_SwitchesAndFallsBackToPortuguese()
    {
        try
        {
            Loc.Use("en");
            Assert.Equal("(and 3 more)", Loc.F("(e mais {0})", 3));
            Assert.Equal("texto sem tradução", Loc.T("texto sem tradução"));
            Loc.Use("xx");
            Assert.Equal(Loc.Portuguese, Loc.Language);
            Assert.Equal("(e mais 3)", Loc.F("(e mais {0})", 3));
        }
        finally { Loc.Use(Loc.Portuguese); }
    }

    [Theory]
    [InlineData("pt-BR", "pt")]
    [InlineData("es-MX", "es")]
    [InlineData("en-GB", "en")]
    [InlineData("ja-JP", "en")]
    public void Resolve_AutoFollowsWindows(string windows, string expected) => Assert.Equal(expected, Loc.Resolve(Loc.Auto, windows));

    [Fact]
    public void Resolve_ExplicitChoiceWins() => Assert.Equal("es", Loc.Resolve("es", "pt-BR"));
}

public class ScreenContractTests
{
    public static IEnumerable<object[]> Xamls() =>
        Directory.GetFiles(RepoPaths.App, "*.xaml", SearchOption.AllDirectories)
                 .Where(f => !f.Contains(@"\obj\") && !f.Contains(@"\bin\"))
                 .Select(f => new object[] { Path.GetRelativePath(RepoPaths.App, f) });

    [Theory]
    [MemberData(nameof(Xamls))]
    public void Xaml_IsWellFormed(string rel) => XDocument.Load(Path.Combine(RepoPaths.App, rel));

    [Theory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public void Themes_DefineTheSameKeysAsTheOtherTheme(string theme)
    {
        static HashSet<string> Keys(string name)
        {
            XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
            return XDocument.Load(Path.Combine(RepoPaths.App, "Themes", name + ".xaml")).Descendants()
                            .Select(e => (string?)e.Attribute(x + "Key")).OfType<string>().ToHashSet();
        }
        string other = theme == "Dark" ? "Light" : "Dark";
        Assert.Empty(Keys(other).Except(Keys(theme)).Take(10));
    }

    [Fact]
    public void ThemeFiles_ExistForBothModes()
    {
        Assert.True(File.Exists(Path.Combine(RepoPaths.App, "Themes", "Dark.xaml")));
        Assert.True(File.Exists(Path.Combine(RepoPaths.App, "Themes", "Light.xaml")));
    }
}
