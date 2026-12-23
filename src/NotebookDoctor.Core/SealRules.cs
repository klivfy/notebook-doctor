using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace NotebookDoctor.Services;

/// <summary>Como está o selo de algo que o app guardou enquanto rodava como administrador.</summary>
public enum SealState
{
    /// <summary>Sem selo: guardado sem administrador ou por uma versão antiga. O app não tem como saber se alguém mexeu.</summary>
    None,
    /// <summary>Igual ao que o app guardou.</summary>
    Valid,
    /// <summary>Mudou depois que o app guardou.</summary>
    Broken,
}

/// <summary>
/// Selos de administrador: o resumo (SHA-256) do que o app guardou como administrador. Os backups, o registro de ações, a Soneca e as
/// cópias de driver ficam na pasta da pessoa, onde qualquer programa dela escreve; o selo fica onde só um administrador escreve
/// (<c>AdminSeal</c>). Na hora de devolver algo como administrador, o que não confere não é usado sem a pessoa saber.
/// </summary>
public static class SealRules
{
    public static SealState Check(IReadOnlyCollection<string>? stored, string current) =>
        stored is not { Count: > 0 } ? SealState.None : stored.Contains(current, StringComparer.OrdinalIgnoreCase) ? SealState.Valid : SealState.Broken;

    /// <summary>
    /// O manifesto, menos <see cref="BackupManifest.Restored"/>, que muda ao restaurar. Os campos vão um a um, e não como JSON: um campo
    /// novo numa versão futura não pode invalidar os selos já gravados.
    /// </summary>
    public static string OfBackup(BackupManifest m) => Digest(
        [m.Id, m.Title, .. m.Items.SelectMany(i => new[]
        {
            i.Kind.ToString(), i.OriginalPath, i.ValueName, i.ValueKind, i.ValueData, i.Archive, i.Zip, i.Sha256, i.Bytes.ToString(CultureInfo.InvariantCulture),
        })]);

    /// <summary>O que o Desfazer executa e o texto que a pessoa lê. "Já desfeita" fica de fora, porque muda depois.</summary>
    public static string OfAction(ActionEntry e) => Digest([e.UndoKind, e.UndoArg1, e.UndoArg2, e.Title, e.Detail]);

    /// <summary>As peças da Soneca e como devolvê-las. O que está ligado ou desligado agora fica de fora, porque o vigia muda.</summary>
    public static string OfSnooze(SnoozedApp a) => Digest(
        [a.Key, a.WakeOnOpen ? "1" : "0", .. a.MainExes, "", .. a.Items.SelectMany(i => new[] { i.Kind, i.Id, i.Sub, i.Prev.ToString(CultureInfo.InvariantCulture) })]);

    /// <summary>A cópia de um driver: de que dispositivo ela é e cada arquivo com o próprio resumo.</summary>
    public static string OfDriver(DriverBackup b, IEnumerable<(string Name, string Sha256)> files) => Digest(
        [b.Id, b.DeviceId, b.DeviceName, b.Version, b.InfName, .. files.OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase).SelectMany(f => new[] { f.Name.ToUpperInvariant(), f.Sha256 })]);

    /// <summary>Cada parte entra com o tamanho na frente: "ab"+"c" e "a"+"bc" dão resumos diferentes.</summary>
    public static string Digest(IEnumerable<string?> parts)
    {
        var text = new StringBuilder();
        foreach (var p in parts) text.Append(p?.Length ?? 0).Append(':').Append(p).Append('\n');
        return Convert.ToHexString(SHA256.HashData(Encoding.Unicode.GetBytes(text.ToString())));
    }
}
