using System.Text.Json;
using System.Text.Json.Nodes;

namespace NotebookDoctor.Services;

/// <summary>
/// M07: exporta e importa as preferências em JSON. Ficam de fora os dados desta máquina (posição do widget,
/// datas da última execução, aba aberta), para que importar num PC novo não traga estado velho.
/// </summary>
public static class SettingsTransfer
{
    public const string Marker = "NotebookDoctorSettings";

    private static readonly HashSet<string> MachineOnly = new(StringComparer.OrdinalIgnoreCase)
    {
        "MiniLeft", "MiniTop", "LastTab", "FirstRunDone", "LastWeeklySummary", "LastRestorePoint", "LastWeeklyRun", "LastJunkNotice", "WingetSourceTerms", "LastUpdateCheck", "LastCrashSeen",
        // M18: ligar as estatísticas é decisão de cada computador; a contagem e o último envio também ficam onde nasceram. B25: o envio da avaliação idem
        "TelemetryEnabled", "TelemetryUses", "TelemetryFailures", "LastTelemetrySend", "RatingSentAt",
        "WinLeft", "WinTop", "WinWidth", "WinHeight", "WinMaximized", "Grids", "TrayHintShown",
        // B38: a senha não viaja na exportação nem cai ao importar ou redefinir; só sai por "Remover senha"
        "SettingsLock",
    };

    /// <summary>
    /// Também não viajam num arquivo (o que roda no login, confirmações dispensadas e estados a desfazer), para um arquivo
    /// recebido de outra pessoa não abrir programas nem calar avisos. Redefinir preferências continua zerando estes.
    /// </summary>
    private static readonly HashSet<string> NotPortable = new(StringComparer.OrdinalIgnoreCase)
    {
        "DelayedStartup", "SkipConfirm", "SurvivalState", "LapModePrevious", "DynamicHzHigh",
    };

    public static string Export(string settingsJson, string appVersion)
    {
        var obj = JsonNode.Parse(settingsJson) as JsonObject ?? throw new FormatException("Configurações atuais ilegíveis.");
        var result = new JsonObject { ["_tipo"] = Marker, ["_versao"] = appVersion };
        foreach (var (key, value) in obj)
            if (!MachineOnly.Contains(key) && !NotPortable.Contains(key)) result[key] = value?.DeepClone();
        return result.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
    }

    /// <summary>B42: volta às preferências padrão, mas mantém os dados desta máquina (datas, posição do widget, boas-vindas já vistas).</summary>
    public static string Reset(string currentJson, string defaultsJson)
    {
        var current = JsonNode.Parse(currentJson) as JsonObject ?? new JsonObject();
        var result = JsonNode.Parse(defaultsJson) as JsonObject ?? throw new FormatException("Padrões ilegíveis.");
        foreach (var (key, value) in current)
            if (MachineOnly.Contains(key)) result[key] = value?.DeepClone();
        return result.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
    }

    /// <summary>
    /// O que a importação liga ou desliga e que depois age sozinho ou tira uma proteção: a confirmação lista cada um, com o texto da própria
    /// opção, em vez de só dizer que as preferências mudam.
    /// </summary>
    public static List<string> Sensitive(string currentJson, string mergedJson)
    {
        var before = JsonNode.Parse(currentJson) as JsonObject ?? new JsonObject();
        var after = JsonNode.Parse(mergedJson) as JsonObject ?? new JsonObject();
        bool On(JsonObject o, string key) => o[key] is JsonValue v && v.TryGetValue(out bool b) && b;
        var result = new List<string>();
        void Turned(string key, bool to, string text) { if (On(after, key) == to && On(before, key) != to) result.Add(text); }
        Turned("WeeklyCleanup", true, Loc.T("Liga: Limpeza automática de temporários, com o PC parado"));
        Turned("ScheduleBrowser", true, Loc.T("Liga: a limpeza automática inclui os dados dos navegadores"));
        Turned("BrowserCleanOnClose", true, Loc.T("Liga: Limpar os dados do navegador quando ele fechar"));
        Turned("RestorePointBeforeChanges", false, Loc.T("Desliga: Criar ponto de restauração antes de mudar o sistema"));
        Turned("SimulationMode", false, Loc.T("Desliga: Modo simulação"));
        bool usesBrowser = On(after, "BrowserCleanOnClose") || (On(after, "WeeklyCleanup") && On(after, "ScheduleBrowser"));
        if (usesBrowser && !JsonNode.DeepEquals(before["BrowserKinds"], after["BrowserKinds"])) result.Add(Loc.T("Muda: quais dados do navegador a limpeza automática apaga"));
        if (usesBrowser && !JsonNode.DeepEquals(before["BrowserKeepSites"], after["BrowserKeepSites"])) result.Add(Loc.T("Muda: os sites que a limpeza do navegador mantém"));
        return result;
    }

    /// <summary>Aplica as preferências importadas por cima das atuais. Lança FormatException se o arquivo não for de configurações do app.</summary>
    public static string Merge(string currentJson, string importedJson)
    {
        JsonObject imported;
        try { imported = JsonNode.Parse(importedJson, documentOptions: new JsonDocumentOptions { AllowDuplicateProperties = false }) as JsonObject ?? throw new FormatException(); }
        catch (Exception ex) when (ex is JsonException or FormatException) { throw new FormatException("O arquivo não é um JSON válido."); }
        if (imported["_tipo"] is not JsonValue type || !type.TryGetValue(out string? marker) || marker != Marker)
            throw new FormatException("O arquivo não é uma exportação de configurações do Notebook Doctor.");

        var current = JsonNode.Parse(currentJson) as JsonObject ?? new JsonObject();
        foreach (var (key, value) in imported)
        {
            if (key.StartsWith('_') || MachineOnly.Contains(key) || NotPortable.Contains(key)) continue;
            // Um nulo onde o app espera um texto ou uma lista derrubaria a leitura das preferências a cada abertura
            if (value is null) { if (!current.ContainsKey(key) || current[key] is null) current[key] = null; continue; }
            if (value is JsonArray list && list.Any(i => i is null)) throw new FormatException("O arquivo traz uma lista com itens vazios.");
            current[key] = value.DeepClone();
        }
        return current.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
    }
}
