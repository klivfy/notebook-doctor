using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace NotebookDoctor.Services;

/// <summary>
/// Abre o que é da pessoa sem emprestar o poder de administrador do app. Links, documentos, navegadores e desinstaladores registrados
/// só para ela passam por associações e chaves que qualquer programa dela muda: com o app elevado, eles abrem com o acesso comum do
/// Explorador de Arquivos. Sem elevação, tudo abre como sempre.
/// </summary>
public static class UserShell
{
    /// <summary>O programa pede administrador: quem chama decide se ele roda com o poder do app.</summary>
    public const int ElevationRequired = 740;

    private static bool Elevated => Environment.IsPrivilegedProcess;

    /// <summary>Abre um endereço, uma pasta, um documento ou uma tela do Windows (<c>ms-settings:</c>) com o programa padrão.</summary>
    /// <exception cref="Win32Exception">Não abriu.</exception>
    public static void Open(string target)
    {
        if (!Elevated || ShellUser() == ShellOwner.Other)
        {
            using var _ = Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
            return;
        }
        if (target.Contains('"')) throw new Win32Exception(87); // aspas não existem em caminho nem em endereço válido
        using var __ = StartAsUser(SystemExe.Explorer, Quote(target), Environment.SystemDirectory);
    }

    /// <summary>Roda um programa da pessoa e devolve o processo, para quem precisa esperar por ele.</summary>
    /// <exception cref="Win32Exception"><see cref="ElevationRequired"/> quando o programa exige administrador.</exception>
    public static Process? Start(string exe, string arguments, string workingDirectory) =>
        Elevated && ShellUser() != ShellOwner.Other
            ? StartAsUser(exe, arguments, workingDirectory)
            : Process.Start(new ProcessStartInfo(exe, arguments) { UseShellExecute = false, WorkingDirectory = workingDirectory });

    /// <summary>
    /// Abre uma ferramenta do próprio Windows (caminho completo de um .exe, .msc ou .cpl). Elevado, vai direto ao executável, sem
    /// consultar a associação do tipo de arquivo; sem elevação, passa pelo Windows, que mostra o pedido de permissão quando precisa.
    /// </summary>
    public static Process? Tool(string path, string arguments = "")
    {
        if (!Elevated) return Process.Start(new ProcessStartInfo(path, arguments) { UseShellExecute = true, WorkingDirectory = Environment.SystemDirectory });
        var (exe, args) = Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".msc" => (SystemExe.System32("mmc.exe"), Quote(path)),
            ".cpl" => (SystemExe.System32("control.exe"), Quote(path)),
            _ => (path, arguments),
        };
        return Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false, WorkingDirectory = Environment.SystemDirectory });
    }

    /// <summary>Abre um navegador pelo nome do executável, achado no registro "App Paths" (o da pessoa antes do do computador, como o Windows faz).</summary>
    /// <returns>Falso quando o navegador não está instalado.</returns>
    public static bool OpenBrowser(string exeName, string page)
    {
        string? path = new[] { Registry.CurrentUser, Registry.LocalMachine }
            .Select(hive => { using var k = hive.OpenSubKey($@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\{exeName}"); return (k?.GetValue(null) as string)?.Trim().Trim('"'); })
            .FirstOrDefault(p => p is { Length: > 0 } && Path.IsPathFullyQualified(p) && File.Exists(p));
        if (path is null) return false;
        using var _ = Start(path, page, Environment.SystemDirectory);
        return true;
    }

    private static string Quote(string text) => $"\"{text}\"";

    private enum ShellOwner { None, Same, Other }

    /// <summary>
    /// De quem é a área de trabalho. De outra pessoa quando um usuário comum digitou a senha de um administrador: as chaves que o app lê são as
    /// do administrador, fora do alcance da outra conta, e o programa abre com o acesso do app.
    /// </summary>
    private static ShellOwner ShellUser()
    {
        using var token = ShellToken(TokenQuery);
        if (token is null) return ShellOwner.None;
        using var shell = new WindowsIdentity(token.DangerousGetHandle());
        using var me = WindowsIdentity.GetCurrent();
        return shell.User == me.User ? ShellOwner.Same : ShellOwner.Other;
    }

    private static SafeAccessTokenHandle? ShellToken(uint access)
    {
        IntPtr window = GetShellWindow();
        if (window == IntPtr.Zero || GetWindowThreadProcessId(window, out uint pid) == 0) return null;
        using var process = OpenProcess(QueryLimitedInformation, false, pid);
        if (process.IsInvalid) return null;
        return OpenProcessToken(process, access, out var token) ? token : null;
    }

    /// <summary>Cria o processo com uma cópia do acesso do Explorador. Sem Explorador aberto, falha em vez de usar o poder do app.</summary>
    private static Process StartAsUser(string exe, string arguments, string workingDirectory)
    {
        using var shell = ShellToken(TokenQuery | TokenDuplicate) ?? throw new Win32Exception(NoShell);
        if (!DuplicateTokenEx(shell, TokenQuery | TokenDuplicate | TokenAssignPrimary | TokenAdjustDefault | TokenAdjustSessionId, IntPtr.Zero,
                SecurityImpersonation, TokenPrimary, out var primary)) throw new Win32Exception();
        using (primary)
        {
            var startup = new StartupInfo { cb = Marshal.SizeOf<StartupInfo>() };
            char[] line = $"{Quote(exe)} {arguments}\0".ToCharArray(); // o Windows pode escrever neste texto
            // Suspenso até o .NET guardar o processo: um que termina na hora não teria mais como dizer o código de saída
            if (!CreateProcessWithTokenW(primary, 0, null, line, CreateSuspended, IntPtr.Zero, workingDirectory, ref startup, out var info)) throw new Win32Exception();
            try
            {
                var process = Process.GetProcessById(info.dwProcessId);
                _ = process.SafeHandle;
                return process;
            }
            finally
            {
                _ = ResumeThread(info.hThread);
                CloseHandle(info.hThread);
                CloseHandle(info.hProcess);
            }
        }
    }

    private const int NoShell = 1400; // ERROR_INVALID_WINDOW_HANDLE: não há Explorador de Arquivos aberto
    private const uint QueryLimitedInformation = 0x1000;
    private const uint TokenAssignPrimary = 0x1, TokenDuplicate = 0x2, TokenQuery = 0x8, TokenAdjustDefault = 0x80, TokenAdjustSessionId = 0x100;
    private const int SecurityImpersonation = 2, TokenPrimary = 1;
    private const uint CreateSuspended = 0x4;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct StartupInfo
    {
        public int cb;
        public string? lpReserved, lpDesktop, lpTitle;
        public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
        public short wShowWindow, cbReserved2;
        public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessInformation
    {
        public IntPtr hProcess, hThread;
        public int dwProcessId, dwThreadId;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetShellWindow();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern SafeProcessHandle OpenProcess(uint access, bool inherit, uint processId);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool OpenProcessToken(SafeProcessHandle process, uint access, out SafeAccessTokenHandle token);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool DuplicateTokenEx(SafeAccessTokenHandle token, uint access, IntPtr attributes, int impersonationLevel, int tokenType, out SafeAccessTokenHandle copy);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CreateProcessWithTokenW(SafeAccessTokenHandle token, uint logonFlags, string? application, [In, Out] char[] commandLine,
        uint creationFlags, IntPtr environment, string currentDirectory, ref StartupInfo startup, out ProcessInformation info);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint ResumeThread(IntPtr thread);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr handle);
}
