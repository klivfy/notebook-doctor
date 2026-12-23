namespace NotebookDoctor.Services;

public enum Win11Verdict { Compatible, NotCompatible, Uncertain }

public sealed record Win11Check(string Requirement, Win11Verdict Verdict, string Reason);

public sealed record Win11Report(Win11Verdict Verdict, IReadOnlyList<Win11Check> Checks, string Summary, string NextStep);

/// <summary>
/// N3: prontidão para o Windows 11, só leitura, com os requisitos mínimos publicados pela Microsoft
/// (64 bits, 2+ núcleos a 1 GHz, 4 GB de RAM, 64 GB de disco, UEFI com Inicialização Segura, TPM 2.0).
/// A lista de processadores aceitos não é verificada aqui: por isso um PC com Windows 10 nunca recebe "compatível" sem ressalva.
/// </summary>
public static class Win11Readiness
{
    public const int Windows11MinBuild = 22000;

    public static Win11Report Evaluate(RawSystem raw, double? systemDriveTotalGb)
    {
        var checks = new List<Win11Check>
        {
            Arch(raw), Cpu(raw), Ram(raw), Disk(systemDriveTotalGb), SecureBoot(raw), Tpm(raw)
        };

        bool alreadyWin11 = int.TryParse(raw.OsBuild, out int build) && build >= Windows11MinBuild;
        if (alreadyWin11)
            return new(Win11Verdict.Compatible, checks, Loc.T("Este computador já usa o Windows 11."), Loc.T("Nada a fazer."));

        if (checks.Any(c => c.Verdict == Win11Verdict.NotCompatible))
            return new(Win11Verdict.NotCompatible, checks,
                Loc.T("Este computador não atende a todos os requisitos mínimos do Windows 11."),
                Loc.T("O Windows 10 só recebe correções de segurança no programa de atualizações estendidas (ESU); avalie isso ou a troca do equipamento."));

        if (checks.Any(c => c.Verdict == Win11Verdict.Uncertain))
            return new(Win11Verdict.Uncertain, checks,
                Loc.T("Não deu para confirmar todos os requisitos."),
                Loc.T("Abra o aplicativo Verificação de Integridade do PC da Microsoft ou rode o Notebook Doctor como administrador para ler o TPM."));

        return new(Win11Verdict.Uncertain, checks,
            Loc.T("Os requisitos medidos foram atendidos, mas a lista de processadores aceitos da Microsoft não é verificada offline."),
            Loc.T("Confirme o modelo do processador na lista da Microsoft ou no aplicativo Verificação de Integridade do PC."));
    }

    /// <summary>Bloco da aba Sistema: o veredito e uma linha por requisito.</summary>
    public static InfoSection ToSection(Win11Report r)
    {
        string Mark(Win11Verdict v) => v switch { Win11Verdict.Compatible => Loc.T("Atende"), Win11Verdict.NotCompatible => Loc.T("Não atende"), _ => Loc.T("Não confirmado") };
        var lines = new List<InfoLine> { new(Loc.T("Resultado"), $"{Mark(r.Verdict)}. {r.Summary}") };
        lines.AddRange(r.Checks.Select(c => new InfoLine(Loc.T(c.Requirement), $"{Mark(c.Verdict)} ({c.Reason})")));
        lines.Add(new(Loc.T("Próximo passo"), r.NextStep));
        return new("win11", Loc.T("Pronto para o Windows 11?"), lines);
    }

    private static Win11Check Arch(RawSystem r)
    {
        const string name = "Arquitetura 64 bits";
        if (string.IsNullOrWhiteSpace(r.OsArch)) return new(name, Win11Verdict.Uncertain, Loc.T("Arquitetura não informada"));
        bool ok = r.OsArch.Contains("64", StringComparison.Ordinal);
        return new(name, ok ? Win11Verdict.Compatible : Win11Verdict.NotCompatible, r.OsArch);
    }

    private static Win11Check Cpu(RawSystem r)
    {
        const string name = "Processador (2+ núcleos, 1 GHz)";
        var c = r.Cpus.FirstOrDefault();
        if (c is null || c.Cores <= 0 || c.MaxMHz <= 0) return new(name, Win11Verdict.Uncertain, Loc.T("Dados do processador indisponíveis"));
        bool ok = c.Cores >= 2 && c.MaxMHz >= 1000;
        return new(name, ok ? Win11Verdict.Compatible : Win11Verdict.NotCompatible, $"{c.Name}: {c.Cores}, {c.MaxMHz} MHz");
    }

    private static Win11Check Ram(RawSystem r)
    {
        const string name = "Memória RAM (4 GB)";
        long bytes = r.Modules.Sum(m => m.Bytes);
        if (bytes <= 0) return new(name, Win11Verdict.Uncertain, Loc.T("Memória instalada não informada"));
        double gb = bytes / 1073741824.0;
        // Memória de vídeo compartilhada faz o Windows relatar um pouco menos que o instalado, mas aqui lemos o pente físico
        return new(name, gb >= 4 ? Win11Verdict.Compatible : Win11Verdict.NotCompatible, $"{gb:0.#} GB");
    }

    private static Win11Check Disk(double? totalGb)
    {
        const string name = "Armazenamento (64 GB)";
        if (totalGb is null or <= 0) return new(name, Win11Verdict.Uncertain, Loc.T("Tamanho do disco não informado"));
        // Discos de "64 GB" vendidos aparecem com ~59 GB no sistema
        return new(name, totalGb >= 58 ? Win11Verdict.Compatible : Win11Verdict.NotCompatible, $"{totalGb:0} GB");
    }

    private const string SecureBootName = "Inicialização Segura (UEFI)";

    private static Win11Check SecureBoot(RawSystem r) => r.SecureBoot switch
    {
        true => new(SecureBootName, Win11Verdict.Compatible, Loc.T("Ativada")),
        false => new(SecureBootName, Win11Verdict.NotCompatible, Loc.T("Desativada ou BIOS legada; veja se dá para ativar na BIOS")),
        _ => new(SecureBootName, Win11Verdict.Uncertain, Loc.T("Não deu para ler (BIOS legada ou sem permissão)"))
    };

    private static Win11Check Tpm(RawSystem r)
    {
        const string name = "TPM 2.0";
        if (r.Tpm is null) return new(name, Win11Verdict.Uncertain, Loc.T("Não informado (exige administrador)"));
        if (!r.Tpm.Present) return new(name, Win11Verdict.NotCompatible, Loc.T("Não encontrado; alguns PCs têm TPM desligado na BIOS (fTPM/PTT)"));
        if (r.Tpm.Enabled == false) return new(name, Win11Verdict.NotCompatible, Loc.T("Presente, mas desligado na BIOS"));
        if (string.IsNullOrWhiteSpace(r.Tpm.Version)) return new(name, Win11Verdict.Uncertain, Loc.T("Versão não informada"));
        return new(name, r.Tpm.Version.Contains("2.0", StringComparison.Ordinal) ? Win11Verdict.Compatible : Win11Verdict.NotCompatible, r.Tpm.Version);
    }
}
