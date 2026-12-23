using System.Security;
using System.Security.Cryptography;
using Microsoft.Win32;

namespace NotebookDoctor.Services;

/// <summary>
/// Onde ficam os selos (<see cref="SealRules"/>): em HKLM, que qualquer um lê e só um administrador escreve. Só o app elevado sela; sem
/// administrador, nada muda e o item fica sem selo.
/// </summary>
public static class AdminSeal
{
    private const string Root = @"SOFTWARE\Klivfy\NotebookDoctor\Selos";

    public const string Folders = "Pastas";
    public const string Actions = "Acoes";
    public const string Snooze = "Soneca";

    /// <summary>O registro de ações guarda as últimas 200; o dobro cobre as dos outros usuários do computador.</summary>
    private const int MaxActions = 400;

    public static bool Elevated => Environment.IsPrivilegedProcess;

    /// <summary>Grava os resumos aceitos para o item (mais de um só enquanto o arquivo está sendo trocado).</summary>
    public static void Put(string scope, string name, params string[] digests) => Change(scope, k => k.SetValue(Name(name), digests, RegistryValueKind.MultiString));

    public static void Remove(string scope, string name) => Change(scope, k => k.DeleteValue(Name(name), throwOnMissingValue: false));

    public static SealState Check(string scope, string name, string digest)
    {
        try
        {
            using var hklm = Hklm();
            using var k = hklm.OpenSubKey($@"{Root}\{scope}");
            return SealRules.Check(k?.GetValue(Name(name)) as string[], digest);
        }
        // Não deu para ler o selo: trata como sem selo, que pede a conferência da pessoa
        catch (Exception ex) when (ex is IOException or SecurityException or UnauthorizedAccessException) { return SealState.None; }
    }

    // Uma ação desfazível é selada pelo próprio resumo: ela não tem um nome fixo
    public static void PutAction(ActionEntry e)
    {
        string digest = SealRules.OfAction(e);
        Change(Actions, k =>
        {
            k.SetValue(digest, e.Time.ToUniversalTime().Ticks, RegistryValueKind.QWord);
            foreach (var old in k.GetValueNames().OrderByDescending(n => k.GetValue(n) is long t ? t : 0).Skip(MaxActions)) k.DeleteValue(old, throwOnMissingValue: false);
        });
    }

    public static bool HasAction(ActionEntry e)
    {
        try
        {
            using var hklm = Hklm();
            using var k = hklm.OpenSubKey($@"{Root}\{Actions}");
            return k?.GetValue(SealRules.OfAction(e)) is not null;
        }
        catch (Exception ex) when (ex is IOException or SecurityException or UnauthorizedAccessException) { return false; }
    }

    /// <summary>Tira os selos das pastas que não existem mais (backup vencido ou apagado sem administrador).</summary>
    public static void SweepFolders() => Change(Folders, k =>
    {
        foreach (var n in k.GetValueNames().Where(n => !Directory.Exists(n))) k.DeleteValue(n, throwOnMissingValue: false);
    });

    public static string Sha256(Stream file)
    {
        file.Position = 0;
        return Convert.ToHexString(SHA256.HashData(file));
    }

    private static void Change(string scope, Action<RegistryKey> change)
    {
        if (!Elevated || !OperatingSystem.IsWindows()) return;
        try
        {
            using var hklm = Hklm();
            using var k = hklm.CreateSubKey($@"{Root}\{scope}", writable: true);
            change(k);
        }
        // Sem selo, o app continua funcionando e pede a conferência na hora de devolver
        catch (Exception ex) when (ex is IOException or SecurityException or UnauthorizedAccessException) { }
    }

    private static RegistryKey Hklm() => RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);

    private static string Name(string name) => name.ToLowerInvariant();
}
