using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace NotebookDoctor.Services;

/// <summary>Lê o destino de um atalho da Microsoft Store (<see cref="AppExecLink"/>) e o segura enquanto o app o usa.</summary>
public static class AppAlias
{
    /// <summary>O atalho aberto só para leitura, que não pode ser trocado nem apagado até o Dispose; null se ele não leva a um pacote da Microsoft.</summary>
    public static IDisposable? HoldIfMicrosoft(string path)
    {
        var file = CreateFileW(path, GenericRead, (uint)FileShare.Read, IntPtr.Zero, OpenExisting, OpenReparsePoint, IntPtr.Zero);
        var data = new byte[16 * 1024];
        if (!file.IsInvalid && DeviceIoControl(file, GetReparsePoint, IntPtr.Zero, 0, data, data.Length, out int read, IntPtr.Zero)
            && AppExecLink.Parse(data.AsSpan(0, read)) is { } link
            && link.IsMicrosoft(Path.GetFileName(path), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WindowsApps"))) return file;
        file.Dispose();
        return null;
    }

    private const uint GenericRead = 0x80000000, OpenExisting = 3, OpenReparsePoint = 0x00200000, GetReparsePoint = 0x000900A8;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(SafeFileHandle device, uint code, IntPtr input, int inputSize, [Out] byte[] output, int outputSize, out int returned, IntPtr overlapped);
}
