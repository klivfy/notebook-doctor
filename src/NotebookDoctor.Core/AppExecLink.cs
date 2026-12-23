using System.Buffers.Binary;
using System.Text;

namespace NotebookDoctor.Services;

/// <summary>
/// O atalho que a Microsoft Store cria em WindowsApps para um programa de linha de comando (winget, winfr): um ponto de nova análise com o
/// pacote e o executável. A pasta é da pessoa, então o destino é conferido antes de o app elevado abrir o atalho.
/// </summary>
public sealed record AppExecLink(string PackageFamily, string Target)
{
    private const uint Tag = 0x8000001B; // IO_REPARSE_TAG_APPEXECLINK
    /// <summary>Identificador da Microsoft como editora de pacotes da Store: vem do certificado dela, e outro editor não consegue o mesmo.</summary>
    private const string MicrosoftPublisher = "8wekyb3d8bbwe";

    /// <summary>Lê o conteúdo do ponto de nova análise; null se não for um atalho da Store.</summary>
    public static AppExecLink? Parse(ReadOnlySpan<byte> data)
    {
        // rótulo (4), tamanho (2), reservado (2), versão (4) e os textos em UTF-16, separados por \0: pacote, entrada, executável e tipo
        if (data.Length < 12 || BinaryPrimitives.ReadUInt32LittleEndian(data) != Tag) return null;
        int length = BinaryPrimitives.ReadUInt16LittleEndian(data[4..]);
        if (length < 4 || length > data.Length - 8) return null;
        var parts = Encoding.Unicode.GetString(data[12..(8 + length)]).Split('\0');
        return parts.Length >= 3 && parts[0].Length > 0 && parts[2].Length > 0 ? new AppExecLink(parts[0], parts[2]) : null;
    }

    /// <summary>O pacote é da Microsoft e o executável, com o nome esperado, fica dentro dele, na pasta de pacotes que só o Windows altera?</summary>
    /// <param name="packagesRoot">Normalmente <c>C:\Program Files\WindowsApps</c>.</param>
    public bool IsMicrosoft(string fileName, string packagesRoot)
    {
        var family = PackageFamily.Split('_');
        if (family.Length != 2 || family[0].Length == 0 || family[1] != MicrosoftPublisher) return false;
        if (!Paths.IsCanonicalLocal(Target) || !Paths.IsUnder(Target, packagesRoot)) return false;
        var inside = Target[(packagesRoot.TrimEnd('\\').Length + 1)..].Split('\\');
        return inside.Length >= 2 && inside[^1].Equals(fileName, StringComparison.OrdinalIgnoreCase)
            && inside[0].StartsWith(family[0] + "_", StringComparison.OrdinalIgnoreCase) && inside[0].EndsWith("__" + MicrosoftPublisher, StringComparison.OrdinalIgnoreCase);
    }
}
