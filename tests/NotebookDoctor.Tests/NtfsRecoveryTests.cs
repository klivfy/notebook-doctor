using System.Text;
using NotebookDoctor.Services;

namespace NotebookDoctor.Tests;

public class NtfsRecoveryRulesTests
{
    [Theory]
    [InlineData("C", @"C:\Recuperado")]
    [InlineData("c", @"C:\")]
    public void Destination_SameDrive_IsRejected(string source, string dest) =>
        Assert.NotNull(NtfsRecoveryRules.CheckDestination(source, dest, dest));

    [Fact]
    public void Destination_OtherDrive_IsAccepted() =>
        Assert.Null(NtfsRecoveryRules.CheckDestination("C", @"D:\Recuperado", @"D:\Recuperado"));

    [Fact]
    public void Destination_JunctionBackToSource_IsRejected() =>
        Assert.NotNull(NtfsRecoveryRules.CheckDestination("C", @"D:\Atalho", @"C:\Users\x"));

    [Theory]
    [InlineData(@"D:\..\C\x")]
    [InlineData(@"relativo")]
    [InlineData("")]
    public void Destination_Invalid_IsRejected(string dest) =>
        Assert.NotNull(NtfsRecoveryRules.CheckDestination("C", dest, null));

    [Fact]
    public void Destination_InvalidSource_IsRejected() =>
        Assert.NotNull(NtfsRecoveryRules.CheckDestination("", @"D:\x", null));

    [Theory]
    [InlineData("CON", "_CON")]
    [InlineData("nul.txt", "_nul.txt")]
    [InlineData("a<b>c.txt", "a_b_c.txt")]
    [InlineData("fim. ", "fim")]
    [InlineData("", "arquivo")]
    [InlineData(null, "arquivo")]
    public void SafeName_MakesWindowsSafeNames(string? input, string expected) =>
        Assert.Equal(expected, NtfsRecoveryRules.SafeName(input));

    [Fact]
    public void SafeName_LongNames_KeepExtensionAndLimit()
    {
        string s = NtfsRecoveryRules.SafeName(new string('a', 400) + ".docx");
        Assert.True(s.Length <= 150);
        Assert.EndsWith(".docx", s);
    }

    [Fact]
    public void SafeFolder_DropsDotsAndTraversal() =>
        Assert.Equal(@"a\b", NtfsRecoveryRules.SafeFolder(@"..\a/./b\.."));

    [Fact]
    public void UniquePath_NeverReturnsExistingPath()
    {
        var taken = new HashSet<string> { @"D:\x\a.txt", @"D:\x\a (2).txt" };
        Assert.Equal(@"D:\x\a (3).txt", NtfsRecoveryRules.UniquePath(@"D:\x\a.txt", taken.Contains));
        Assert.Equal(@"D:\x\b.txt", NtfsRecoveryRules.UniquePath(@"D:\x\b.txt", taken.Contains));
    }

    [Fact]
    public void SpaceNeeded_AddsMargin() =>
        Assert.Equal(1000 + 20 + (64L << 20), NtfsRecoveryRules.SpaceNeeded(1000));
}

public class FileSignaturesTests
{
    [Fact]
    public void Jpeg_Matches_AndMismatchesPng()
    {
        byte[] jpg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0];
        Assert.Equal(SignatureCheck.Match, FileSignatures.Check(".jpg", jpg));
        Assert.Equal(SignatureCheck.Mismatch, FileSignatures.Check(".png", jpg));
    }

    [Fact]
    public void Riff_DistinguishesWavFromAvi()
    {
        var wav = "RIFF\0\0\0\0WAVEfmt "u8.ToArray();
        Assert.Equal(SignatureCheck.Match, FileSignatures.Check(".wav", wav));
        Assert.Equal(SignatureCheck.Mismatch, FileSignatures.Check(".avi", wav));
    }

    [Fact]
    public void Text_NullBytes_AreNotText()
    {
        Assert.Equal(SignatureCheck.Match, FileSignatures.Check(".txt", "olá mundo"u8));
        Assert.Equal(SignatureCheck.Mismatch, FileSignatures.Check(".txt", new byte[] { 65, 0, 66 }));
    }

    [Fact]
    public void UnknownExtension_OrEmpty_IsUnknown()
    {
        Assert.Equal(SignatureCheck.Unknown, FileSignatures.Check(".xyz", new byte[] { 1, 2 }));
        Assert.Equal(SignatureCheck.Unknown, FileSignatures.Check(".jpg", ReadOnlySpan<byte>.Empty));
    }

    [Fact]
    public void AllZero_NeedsContent()
    {
        Assert.True(FileSignatures.AllZero(new byte[8]));
        Assert.False(FileSignatures.AllZero(ReadOnlySpan<byte>.Empty));
        Assert.False(FileSignatures.AllZero(new byte[] { 0, 1 }));
    }

    [Fact]
    public void Preview_Kinds()
    {
        Assert.Equal(PreviewKind.Image, FileSignatures.PreviewOf(".png"));
        Assert.Equal(PreviewKind.Text, FileSignatures.PreviewOf(".csv"));
        Assert.Equal(PreviewKind.None, FileSignatures.PreviewOf(".rtf"));
        Assert.Equal(PreviewKind.None, FileSignatures.PreviewOf(".exe"));
    }
}

public class NtfsRecoveryEndToEndTests : IDisposable
{
    private readonly string _out = Path.Combine(Path.GetTempPath(), "nd-test-" + Guid.NewGuid().ToString("N"));

    public void Dispose() { try { Directory.Delete(_out, true); } catch (IOException) { } }

    // Arquivo apagado (flags 0 = registro fora de uso) com dados em clusters não residentes
    private static NtfsImage ImageWithDeletedFile(byte[] content, long lcn, out int record)
    {
        record = 30;
        var img = new NtfsImage();
        img.PutClusters(lcn, content);
        long size = content.Length;
        img.PutRecord(record, Rec.Build(2, 0, 0,
            Rec.StdInfo(new DateTime(2026, 5, 1, 10, 0, 0, DateTimeKind.Utc)),
            Rec.FileName(5, 5, "relatorio.txt", 1, size),
            Rec.NonResident(0x80, "", size, size, 0, (lcn, (size + NtfsImage.Bpc - 1) / NtfsImage.Bpc))));
        return img;
    }

    [Fact]
    public void Scan_FindsDeletedFile_AndRecoversExactBytes()
    {
        var content = Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat("conteudo importante\n", 300)));
        var img = ImageWithDeletedFile(content, 100, out _);
        var volume = new MemoryVolume(img.Bytes);

        var scan = NtfsScanner.Scan(volume, null, CancellationToken.None);
        var file = Assert.Single(scan.Files, f => f.Name == "relatorio.txt");
        Assert.Equal(content.Length, file.Size);

        var results = NtfsRecoveryJob.Run(volume, scan, [file], _out, null, CancellationToken.None);
        var r = Assert.Single(results);
        Assert.True(r.Complete);
        Assert.Equal(content, File.ReadAllBytes(r.Path));
    }

    [Fact]
    public void Recovery_NeverOverwritesExistingFile()
    {
        var content = "dados"u8.ToArray();
        var img = ImageWithDeletedFile(content, 100, out _);
        var volume = new MemoryVolume(img.Bytes);
        var scan = NtfsScanner.Scan(volume, null, CancellationToken.None);
        var file = scan.Files.Single(f => f.Name == "relatorio.txt");

        Directory.CreateDirectory(_out);
        string existing = Path.Combine(_out, "relatorio.txt");
        File.WriteAllText(existing, "original");

        var r = Assert.Single(NtfsRecoveryJob.Run(volume, scan, [file], _out, null, CancellationToken.None));
        Assert.Equal("original", File.ReadAllText(existing));
        Assert.NotEqual(existing, r.Path);
        Assert.Equal(content, File.ReadAllBytes(r.Path));
    }

    [Fact]
    public void Recovery_ExtentOutsideVolume_FailsWithoutLeavingFile()
    {
        var img = ImageWithDeletedFile("x"u8.ToArray(), 100, out int rec);
        // Aponta o trecho de dados para além do fim da unidade
        img.PutRecord(rec, Rec.Build(2, 0, 0,
            Rec.StdInfo(DateTime.UtcNow),
            Rec.FileName(5, 5, "ruim.txt", 1, 4096),
            Rec.NonResident(0x80, "", 4096, 4096, 0, (NtfsImage.TotalClusters + 50, 1))));
        var volume = new MemoryVolume(img.Bytes);
        var scan = NtfsScanner.Scan(volume, null, CancellationToken.None);
        var file = scan.Files.SingleOrDefault(f => f.Name == "ruim.txt");
        if (file is null) return; // o motor já recusou o arquivo no escaneamento, o que também é seguro

        var r = Assert.Single(NtfsRecoveryJob.Run(volume, scan, [file], _out, null, CancellationToken.None));
        Assert.False(r.Complete);
        Assert.False(File.Exists(r.Path));
    }

    [Fact]
    public void Recovery_Cancelled_LeavesNoPartialFile()
    {
        var img = ImageWithDeletedFile(new byte[8192], 100, out _);
        var volume = new MemoryVolume(img.Bytes);
        var scan = NtfsScanner.Scan(volume, null, CancellationToken.None);
        var file = scan.Files.Single(f => f.Name == "relatorio.txt");
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.ThrowsAny<OperationCanceledException>(() => NtfsRecoveryJob.Run(volume, scan, [file], _out, null, cts.Token));
        Assert.Empty(Directory.Exists(_out) ? Directory.GetFiles(_out, "*", SearchOption.AllDirectories) : []);
    }
}
