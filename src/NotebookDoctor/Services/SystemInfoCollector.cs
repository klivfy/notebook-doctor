namespace NotebookDoctor.Services;

/// <summary>
/// Leva 8.1 (S01–S03): junta tudo o que a aba Sistema mostra. O WMI e o registro são lidos direto (leva 9.3; o PowerShell fica de reserva); a tabela SMBIOS, a rede, o
/// Wi-Fi e a NVIDIA vêm de chamadas diretas ao Windows. As fontes rodam em paralelo e nenhuma derruba as outras.
/// </summary>
public static class SystemInfoCollector
{
    public static async Task<List<InfoSection>> CollectAsync(string machine, CancellationToken ct = default)
    {
        var raw = Task.Run(SystemInfoScript.Read, ct);
        var smbios = Task.Run(() => SystemProbe.ReadSmbios() is { } b ? SmbiosParser.Parse(b) : null, ct);
        var net = Task.Run(SystemProbe.Adapters, ct);
        var wifi = Task.Run(SystemProbe.Wifi, ct);
        var nvidia = Task.Run(SystemProbe.NvidiaTemperatures, ct);
        var firmware = Task.Run(SystemProbe.FirmwareKind, ct);
        await Task.WhenAll(raw, smbios, net, wifi, nvidia, firmware);
        var rawSys = await raw;
        var sections = SystemInfoBuilder.Build(rawSys, await smbios, Loc.T(await firmware), await net, await wifi, await nvidia, machine);
        sections.Add(Win11Readiness.ToSection(Win11Readiness.Evaluate(rawSys, SystemDriveTotalGb())));
        return sections;
    }

    private static double? SystemDriveTotalGb()
    {
        try { return new System.IO.DriveInfo(System.IO.Path.GetPathRoot(Environment.SystemDirectory)!).TotalSize / 1073741824.0; }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or ArgumentException) { return null; }
    }
}
