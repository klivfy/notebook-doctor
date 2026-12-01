using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace NotebookDoctor.Services;

/// <summary>Envelope gravado localmente com o estado da licença e eventual chave manual.</summary>
public sealed record PersistedLicenseData(LicenseSnapshot Snapshot, string? ManualKey = null);

/// <summary>
/// Fase 6.3: persistência local do <see cref="LicenseSnapshot"/> cifrada por usuário do Windows via DPAPI
/// (<c>CryptProtectData</c> / <c>CryptUnprotectData</c>) e gravada de forma atômica via <see cref="AtomicFile"/>.
/// Evita que edição casual de texto puro reinicie o período de avaliação ou apague <c>LastSeenAtUtc</c>.
/// </summary>
public static class LicenseStore
{
    private const uint CryptProtectUiForbidden = 0x1;
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Klivfy.NotebookDoctor.License.v1");

    [StructLayout(LayoutKind.Sequential)]
    private struct DataBlob
    {
        public int cbData;
        public nint pbData;
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptProtectData(
        ref DataBlob pDataIn,
        string? szDataDescr,
        ref DataBlob pOptionalEntropy,
        nint pvReserved,
        nint pPromptStruct,
        uint dwFlags,
        out DataBlob pDataOut);

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptUnprotectData(
        ref DataBlob pDataIn,
        nint ppszDataDescr,
        ref DataBlob pOptionalEntropy,
        nint pvReserved,
        nint pPromptStruct,
        uint dwFlags,
        out DataBlob pDataOut);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint LocalFree(nint hMem);

    public static void Save(string filePath, PersistedLicenseData data)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(data);

        byte[] plain = JsonSerializer.SerializeToUtf8Bytes(data);
        byte[] encrypted = Protect(plain);
        AtomicFile.WriteAllText(filePath, Convert.ToBase64String(encrypted));
    }

    public static PersistedLicenseData? Load(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            return null;

        try
        {
            string b64 = File.ReadAllText(filePath).Trim();
            if (b64.Length == 0) return null;
            byte[] encrypted = Convert.FromBase64String(b64);
            byte[] plain = Unprotect(encrypted);
            return JsonSerializer.Deserialize<PersistedLicenseData>(plain);
        }
        catch (Exception ex) when (ex is FormatException or JsonException or InvalidOperationException)
        {
            AtomicFile.KeepCopy(filePath, "ilegivel");
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static byte[] Protect(byte[] plain)
    {
        GCHandle hIn = GCHandle.Alloc(plain, GCHandleType.Pinned);
        GCHandle hEnt = GCHandle.Alloc(Entropy, GCHandleType.Pinned);
        try
        {
            var dataIn = new DataBlob { cbData = plain.Length, pbData = hIn.AddrOfPinnedObject() };
            var entBlob = new DataBlob { cbData = Entropy.Length, pbData = hEnt.AddrOfPinnedObject() };
            if (!CryptProtectData(ref dataIn, "NotebookDoctorLicense", ref entBlob, 0, 0, CryptProtectUiForbidden, out DataBlob dataOut))
                throw new InvalidOperationException($"CryptProtectData falhou ({Marshal.GetLastWin32Error()}).");

            try
            {
                var result = new byte[dataOut.cbData];
                Marshal.Copy(dataOut.pbData, result, 0, dataOut.cbData);
                return result;
            }
            finally
            {
                if (dataOut.pbData != 0) LocalFree(dataOut.pbData);
            }
        }
        finally
        {
            hIn.Free();
            hEnt.Free();
        }
    }

    private static byte[] Unprotect(byte[] encrypted)
    {
        if (encrypted.Length == 0) throw new InvalidOperationException("Dados vazios.");
        GCHandle hIn = GCHandle.Alloc(encrypted, GCHandleType.Pinned);
        GCHandle hEnt = GCHandle.Alloc(Entropy, GCHandleType.Pinned);
        try
        {
            var dataIn = new DataBlob { cbData = encrypted.Length, pbData = hIn.AddrOfPinnedObject() };
            var entBlob = new DataBlob { cbData = Entropy.Length, pbData = hEnt.AddrOfPinnedObject() };
            if (!CryptUnprotectData(ref dataIn, 0, ref entBlob, 0, 0, CryptProtectUiForbidden, out DataBlob dataOut))
                throw new InvalidOperationException($"CryptUnprotectData falhou ({Marshal.GetLastWin32Error()}).");

            try
            {
                var result = new byte[dataOut.cbData];
                Marshal.Copy(dataOut.pbData, result, 0, dataOut.cbData);
                return result;
            }
            finally
            {
                if (dataOut.pbData != 0) LocalFree(dataOut.pbData);
            }
        }
        finally
        {
            hIn.Free();
            hEnt.Free();
        }
    }
}
