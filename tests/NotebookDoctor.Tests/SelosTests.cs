using System.Text;
using NotebookDoctor.Services;
using NotebookDoctor.Services.Drivers;
using Xunit;

namespace NotebookDoctor.Tests;

/// <summary>O que o app elevado aceita de arquivos e atalhos que ficam na pasta da pessoa.</summary>
public class SelosTests
{
    private static BackupManifest Backup() => new()
    {
        Id = "s", Title = "t", Created = Make.T0,
        Items = [new BackupItem { Kind = BackupKind.RegistryKey, OriginalPath = @"HKEY_CURRENT_USER\Software\A", Archive = "001.reg", Sha256 = "AB" }],
    };

    [Fact]
    public void Selo_do_backup_muda_com_o_conteudo_e_nao_com_a_marca_de_restaurado()
    {
        string antes = SealRules.OfBackup(Backup());
        var restaurado = Backup();
        restaurado.Restored = true;
        Assert.Equal(antes, SealRules.OfBackup(restaurado));

        foreach (Action<BackupManifest> muda in new Action<BackupManifest>[]
        {
            m => m.Id = "x", m => m.Items[0].OriginalPath = @"HKEY_LOCAL_MACHINE\SOFTWARE\A", m => m.Items[0].Archive = "002.reg", m => m.Items[0].Sha256 = "AC",
            m => m.Items[0].Kind = BackupKind.Task, m => m.Items[0].ValueData = "1", m => m.Items.Add(new BackupItem()), m => m.Items.Clear(),
        })
        {
            var outro = Backup();
            muda(outro);
            Assert.NotEqual(antes, SealRules.OfBackup(outro));
        }
    }

    [Fact]
    public void Selo_nao_confunde_onde_um_campo_acaba_e_o_outro_comeca()
    {
        Assert.NotEqual(SealRules.Digest(["ab", "c"]), SealRules.Digest(["a", "bc"]));
        Assert.NotEqual(SealRules.Digest(["a\n1:b"]), SealRules.Digest(["a", "b"]));
        Assert.NotEqual(SealRules.OfAction(new ActionEntry { UndoArg1 = "a" }), SealRules.OfAction(new ActionEntry { UndoArg2 = "a" }));
    }

    [Fact]
    public void Selo_da_acao_e_da_soneca_ignoram_so_o_que_o_app_muda_depois()
    {
        var acao = new ActionEntry { Title = "t", UndoKind = "startup", UndoArg1 = "a", Time = Make.T0 };
        string selo = SealRules.OfAction(acao);
        acao.Undone = true;
        Assert.Equal(selo, SealRules.OfAction(acao));
        acao.UndoArg1 = "b";
        Assert.NotEqual(selo, SealRules.OfAction(acao));

        var soneca = new SnoozedApp { Key = "k", Items = [new SnoozeItem { Kind = "service", Id = "Foo", Prev = 2, Applied = true }] };
        selo = SealRules.OfSnooze(soneca);
        soneca.Awake = true;
        soneca.Items[0].Applied = false;
        Assert.Equal(selo, SealRules.OfSnooze(soneca));
        soneca.Items[0].Id = "Bar";
        Assert.NotEqual(selo, SealRules.OfSnooze(soneca));
    }

    [Fact]
    public void Selo_do_driver_cobre_cada_arquivo_em_qualquer_ordem()
    {
        var b = new DriverBackup { Id = "d", DeviceId = "PCI", InfName = "oem1.inf" };
        string selo = SealRules.OfDriver(b, [("a.inf", "1"), ("b.sys", "2")]);
        Assert.Equal(selo, SealRules.OfDriver(b, [("B.SYS", "2"), ("a.inf", "1")]));
        Assert.NotEqual(selo, SealRules.OfDriver(b, [("a.inf", "1"), ("b.sys", "3")]));
        Assert.NotEqual(selo, SealRules.OfDriver(b, [("a.inf", "1"), ("b.sys", "2"), ("c.inf", "4")]));
    }

    [Fact]
    public void Sem_selo_e_diferente_de_selo_quebrado()
    {
        Assert.Equal(SealState.None, SealRules.Check(null, "A"));
        Assert.Equal(SealState.None, SealRules.Check([], "A"));
        Assert.Equal(SealState.Valid, SealRules.Check(["b", "a"], "A"));
        Assert.Equal(SealState.Broken, SealRules.Check(["b"], "A"));
    }

    [WindowsFact]
    public void Backup_feito_como_administrador_acusa_qualquer_alteracao()
    {
        string raiz = Path.Combine(Path.GetTempPath(), "nd-selo-" + Guid.NewGuid().ToString("N")[..8]);
        var store = new BackupStore(Path.Combine(raiz, "backups"));
        string? id = null;
        try
        {
            Directory.CreateDirectory(raiz);
            string arquivo = Path.Combine(raiz, "a.txt");
            File.WriteAllText(arquivo, "x");
            using (var s = store.Begin("selo")) { s.AddFile(arquivo); id = s.Id; }

            // A CI roda como administrador; num PC sem elevação, o backup fica sem selo e a pessoa confere a lista
            var esperado = Environment.IsPrivilegedProcess ? SealState.Valid : SealState.None;
            using (var r = store.Review(id)) { Assert.Equal(esperado, r.Seal); Assert.True(r.CanRestore); }
            store.Restore(id);
            using (var r = store.Review(id)) Assert.Equal(esperado, r.Seal); // restaurar não quebra o selo

            string dir = Path.Combine(store.Root, id), zip = Path.Combine(dir, "001.zip"), manifesto = Path.Combine(dir, "manifest.json");
            byte[] original = File.ReadAllBytes(zip);
            using (var z = System.IO.Compression.ZipFile.Open(zip, System.IO.Compression.ZipArchiveMode.Update)) z.CreateEntry("outro.txt");
            if (Environment.IsPrivilegedProcess)
            {
                using (var r = store.Review(id)) { Assert.Equal(SealState.Broken, r.Seal); Assert.False(r.CanRestore); }
                File.WriteAllBytes(zip, original);
                File.WriteAllText(manifesto, File.ReadAllText(manifesto).Replace("a.txt", "b.txt", StringComparison.Ordinal));
                using (var r = store.Review(id)) Assert.Equal(SealState.Broken, r.Seal);
            }
        }
        finally
        {
            if (id is not null) store.Delete(id); // tira também o selo
            if (Directory.Exists(raiz)) Directory.Delete(raiz, recursive: true);
        }
    }

    // ---------- Soneca ----------

    [Fact]
    public void Acordar_so_devolve_servico_que_era_automatico()
    {
        var sys = new FakeSnoozeSystem();
        SnoozeEngine.Wake(new SnoozedApp { Key = "k", Items = [new SnoozeItem { Kind = "service", Id = "Boot", Prev = 0, Applied = true }, new SnoozeItem { Kind = "service", Id = "Ok", Prev = 2, Applied = true }] }, sys);
        Assert.Equal(["service:Ok:2"], sys.Calls);
    }

    [Fact]
    public void Vigia_sem_selo_so_mexe_na_inicializacao()
    {
        var sys = new FakeSnoozeSystem();
        var app = new SnoozedApp
        {
            Key = "k",
            Items =
            [
                new SnoozeItem { Kind = "startup", Id = "Foo", Sub = "Run", Prev = 1, Applied = true },
                new SnoozeItem { Kind = "service", Id = "Svc", Prev = 2, Applied = true },
                new SnoozeItem { Kind = "task", Id = @"\Foo", Prev = 1, Applied = true },
            ],
        };
        SnoozeEngine.Wake(app, new StartupOnlySnooze(sys));
        Assert.Equal(["startup:Run:Foo:True"], sys.Calls);
        Assert.False(SnoozeEngine.FullyAwake(app)); // o que falta continua na lista, para a pessoa acordar pela tela
        Assert.Equal(["Svc", @"\Foo"], SnoozeEngine.SystemParts(app));
    }

    // ---------- Atalhos da Microsoft Store (winget, winfr) ----------

    private const string Raiz = @"C:\Program Files\WindowsApps";
    private const string Pacote = "Microsoft.DesktopAppInstaller_8wekyb3d8bbwe";
    private const string Destino = Raiz + @"\Microsoft.DesktopAppInstaller_1.28.0.0_x64__8wekyb3d8bbwe\winget.exe";

    private static byte[] Atalho(string pacote, string destino, uint rotulo = 0x8000001B)
    {
        byte[] texto = Encoding.Unicode.GetBytes($"{pacote}\0{pacote}!winget\0{destino}\0" + "0\0");
        return [.. BitConverter.GetBytes(rotulo), .. BitConverter.GetBytes((ushort)(texto.Length + 4)), 0, 0, .. BitConverter.GetBytes(3), .. texto];
    }

    [Fact]
    public void Atalho_da_Store_da_Microsoft_e_aceito()
    {
        var link = AppExecLink.Parse(Atalho(Pacote, Destino))!;
        Assert.Equal((Pacote, Destino), (link.PackageFamily, link.Target));
        Assert.True(link.IsMicrosoft("winget.exe", Raiz));
        Assert.False(link.IsMicrosoft("winfr.exe", Raiz));
    }

    [Theory]
    [InlineData("Outro.App_abcdefghjkmnp", Raiz + @"\Outro.App_1.0.0.0_x64__abcdefghjkmnp\winget.exe")] // outro editor
    [InlineData(Pacote, @"C:\Users\ana\winget.exe")]
    [InlineData(Pacote, Raiz + @"\..\..\Users\ana\winget.exe")]
    [InlineData(Pacote, Raiz + @"X\Microsoft.DesktopAppInstaller_1_x64__8wekyb3d8bbwe\winget.exe")]
    [InlineData(Pacote, Raiz + @"\Outro.App_1.0.0.0_x64__abcdefghjkmnp\winget.exe")] // diz ser da Microsoft, mas o arquivo é de outro pacote
    [InlineData(Pacote, @"\\servidor\WindowsApps\winget.exe")]
    [InlineData("_8wekyb3d8bbwe", Destino)]
    public void Atalho_que_nao_leva_a_um_pacote_da_Microsoft_e_recusado(string pacote, string destino) =>
        Assert.False(AppExecLink.Parse(Atalho(pacote, destino))!.IsMicrosoft("winget.exe", Raiz));

    [Fact]
    public void Atalho_malformado_nao_e_lido()
    {
        byte[] bom = Atalho(Pacote, Destino);
        Assert.Null(AppExecLink.Parse(Atalho(Pacote, Destino, rotulo: 0xA000000C))); // link simbólico comum
        Assert.Null(AppExecLink.Parse(Atalho(Pacote, "")));
        for (int n = 0; n < bom.Length; n++) Assert.Null(AppExecLink.Parse(bom.AsSpan(0, n)));
        var acaso = new Random(1);
        for (int i = 0; i < 2000; i++)
        {
            byte[] lixo = new byte[acaso.Next(0, 200)];
            acaso.NextBytes(lixo);
            if (lixo.Length >= 4) BitConverter.GetBytes(0x8000001Bu).CopyTo(lixo, 0);
            _ = AppExecLink.Parse(lixo)?.IsMicrosoft("winget.exe", Raiz); // não pode lançar
        }
    }

    [WindowsFact]
    public void Winget_instalado_passa_e_um_link_comum_nao()
    {
        string pasta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WindowsApps");
        string winget = Path.Combine(pasta, "winget.exe");
        if (Directory.Exists(pasta) && new DirectoryInfo(pasta).EnumerateFileSystemInfos("winget.exe").Any())
        {
            using var preso = AppAlias.HoldIfMicrosoft(winget);
            Assert.NotNull(preso);
        }
        string comum = Path.GetTempFileName();
        try { Assert.Null(AppAlias.HoldIfMicrosoft(comum)); }
        finally { File.Delete(comum); }
    }

    // ---------- Abrir com o acesso da pessoa ----------

    [Fact]
    public void Nada_abre_pelo_Shell_fora_dos_pontos_conferidos()
    {
        // Elevado, o Shell usa associações que a pessoa controla: tudo passa por UserShell
        var fora = new[] { RepoPaths.App, Path.Combine(RepoPaths.App, "..", "NotebookDoctor.Windows") }
            .SelectMany(d => Directory.EnumerateFiles(d, "*.cs", SearchOption.AllDirectories))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && Path.GetFileName(f) is not ("UserShell.cs" or "UninstallRunner.cs"))
            .Where(f => File.ReadAllLines(f).Any(l => l.Contains("UseShellExecute = true", StringComparison.Ordinal) && !l.Contains("Verb = \"runas\"", StringComparison.Ordinal)))
            .Select(Path.GetFileName);
        Assert.Empty(fora);
    }

    [WindowsFact]
    public void Programa_da_pessoa_roda_e_devolve_o_codigo_ou_recusa_sem_Explorador()
    {
        try
        {
            using var p = UserShell.Start(SystemExe.System32("cmd.exe"), "/c exit 7", Environment.SystemDirectory);
            Assert.NotNull(p);
            Assert.True(p.WaitForExit(30_000));
            Assert.Equal(7, p.ExitCode);
        }
        // Sem área de trabalho aberta (serviço, CI): falha em vez de usar o poder do app
        catch (System.ComponentModel.Win32Exception ex) { Assert.True(Environment.IsPrivilegedProcess && ex.NativeErrorCode == 1400, ex.Message); }
    }

    [Fact]
    public void App_nao_carrega_codigo_apontado_por_variavel_de_ambiente() =>
        Assert.Contains("<StartupHookSupport>false</StartupHookSupport>", File.ReadAllText(Path.Combine(RepoPaths.App, "NotebookDoctor.csproj")));

    // ---------- Limites do que é apagado, importado e oferecido ----------

    [Theory]
    [InlineData(@"C:\Program Files\Acme\foo.dll", true)]
    [InlineData(@"C:\Program Files (x86)\Acme\foo.dll", true)]
    [InlineData(@"C:\Users\ana\AppData\Local\Acme\foo.dll", false)]
    [InlineData(@"C:\ProgramData\Acme\foo.dll", false)]
    [InlineData(@"C:\Program Files\..\Users\ana\foo.dll", false)]
    [InlineData(@"C:\Program Files", false)]
    public void Apagar_no_reinicio_so_onde_a_pessoa_nao_troca_o_arquivo(string caminho, bool pode) =>
        Assert.Equal(pode, LeftoverRules.CanDeleteAtBoot(caminho, LeftoverScannerTests.Places));

    [Theory]
    [InlineData(@"C:\Users\bia\AppData\Local\Acme\Cache", false)]
    [InlineData(@"C:\Users\anabela\AppData\Local\Acme\Cache", false)]
    [InlineData(@"C:\Users\ana\AppData\Local\Acme\Cache", true)]
    [InlineData(@"C:\Users\Public\Acme\Cache", true)]
    [InlineData(@"C:\Users\JOAOSI~1\AppData\Local\Temp\x", true)] // o %TEMP% de quem tem espaço ou acento no nome
    [InlineData(@"C:\Users\JOAOSI~1\AppData\Local\Acme\Cache", false)]
    public void Limpeza_nao_entra_na_pasta_de_outra_conta(string pasta, bool pode) =>
        Assert.Equal(pode, CleanSafety.DirAllowed(pasta, recurse: true, removeSelf: false, ["*.*"], LeftoverScannerTests.Places));

    [Fact]
    public void Importacao_lista_o_que_passa_a_agir_sozinho()
    {
        const string atual = """{"WeeklyCleanup":false,"BrowserCleanOnClose":false,"RestorePointBeforeChanges":true,"SimulationMode":true,"BrowserKinds":["cache"],"TempDays":7}""";
        Assert.Empty(SettingsTransfer.Sensitive(atual, atual.Replace("7", "3", StringComparison.Ordinal)));
        Assert.Empty(SettingsTransfer.Sensitive(atual, atual.Replace("cache", "cookies", StringComparison.Ordinal))); // a limpeza automática segue desligada
        const string novo = """{"WeeklyCleanup":true,"BrowserCleanOnClose":true,"RestorePointBeforeChanges":false,"SimulationMode":false,"BrowserKinds":["cookies"],"TempDays":7}""";
        Assert.Equal(5, SettingsTransfer.Sensitive(atual, novo).Count);
        Assert.Empty(SettingsTransfer.Sensitive(novo, novo));
    }

    [Theory]
    [InlineData("https://dlcdnets.asus.com/a.zip", true)]
    [InlineData("https://ASUS.com/a.zip", true)]
    [InlineData("http://dlcdnets.asus.com/a.zip", false)]
    [InlineData("https://asus.com.exemplo.net/a.zip", false)]
    [InlineData("https://falsoasus.com/a.zip", false)]
    [InlineData("https://asus.com@exemplo.net/a.zip", false)]
    [InlineData("a.zip", false)]
    [InlineData(null, false)]
    public void Driver_so_do_dominio_do_fabricante(string? url, bool vale) => Assert.Equal(vale, DriverManager.IsFrom(url, ["asus.com"]));

    [Theory]
    [InlineData("oem1.inf", true)]
    [InlineData("*.inf", false)]
    [InlineData(@"..\x.inf", false)]
    [InlineData("a\".inf", false)]
    [InlineData("a.sys", false)]
    public void Volta_do_driver_instala_so_o_arquivo_conferido(string nome, bool vale)
    {
        if (vale) Assert.Equal(["/add-driver", @"C:\copia\" + nome, "/install"], DriverUpdateRules.AddArgs(@"C:\copia", nome));
        else Assert.Throws<ArgumentException>(() => DriverUpdateRules.AddArgs(@"C:\copia", nome));
    }

    [Theory]
    [InlineData("Klivfy", true)]
    [InlineData("KLIVFY TECNOLOGIA E CONSULTORIA EM TI LTDA", true)]
    [InlineData("Klivfy Tecnologia", false)]
    [InlineData("klivfy", false)]
    [InlineData("Klivfy Games", false)]
    public void Atualizacao_aceita_a_marca_e_a_razao_social(string nome, bool vale) =>
        Assert.Equal(vale, PublisherSignature.Trusted([("CN", nome), ("O", nome), ("C", "BR")], "", pinned: []));

    [Fact]
    public void Relogio_atrasado_nao_tira_a_licenca_vitalicia()
    {
        DateTime visto = new(2026, 11, 10, 10, 0, 0, DateTimeKind.Utc);
        var vitalicia = new CachedLicense(LicenseSource.ManualKey, true, true, null, visto);
        var estado = LicenseEngine.Evaluate(new LicenseSnapshot(visto.AddDays(-5), visto, vitalicia), visto.AddYears(-3));
        Assert.True(estado.IsPro);
        Assert.True(estado.IsClockRollbackDetected);
        Assert.Equal(visto, estado.LastSeenAtUtc); // a última data vista não anda para trás
    }

    // ---------- Leitores de respostas e arquivos malformados ----------

    [Fact]
    public void Leitores_nao_caem_com_conteudo_malformado()
    {
        Assert.Empty(BatteryHistory.Parse("""{"Discharge":null,"Capacity":[null],"Usage":null}""").Capacity);
        using (var doc = System.Text.Json.JsonDocument.Parse("""[1,null,"x",[]]""")) Assert.Empty(BootDelays.Parse(doc.RootElement));
        Assert.ThrowsAny<System.Text.Json.JsonException>(() => DriverUpdateRules.ParseScan("[]")); // quem chama já trata
        foreach (long tamanho in new[] { long.MaxValue, long.MinValue, -1, 0, 9 })
        {
            byte[] bloco = [.. BitConverter.GetBytes(0L), .. BitConverter.GetBytes(tamanho), 1, 2, 3];
            Assert.InRange(VolumeBitmap.ParseChunk(bloco, bloco.Length + 50).Bytes.Length, 0, 3);
        }
    }
}
