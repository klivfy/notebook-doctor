using System.Collections.Specialized;
using System.Text.RegularExpressions;
using NotebookDoctor.Services;
using Xunit;

namespace NotebookDoctor.Tests;

/// <summary>A lista do Diagnóstico muda a cada 3 s, mas a linha de um achado que continua é sempre a mesma (foco e clique dependem disso).</summary>
public class FindingRowsTests
{
    private static Finding Problem(string title, string detail = "") => new("PROBLEMA", title, detail, "");
    private static Finding Warn(string title, string detail = "", string? arg = null) => new("ATENCAO", title, detail, "", FixArg: arg);
    private static readonly Finding Ok = new("OK", "Tudo certo", "", "");

    private static string[] Titles(FindingRows r) => r.Rows.Select(x => x.Item.Title).ToArray();

    [Fact]
    public void Achado_que_continua_fica_na_mesma_linha_com_o_numero_novo()
    {
        var list = new FindingRows();
        list.Update([Problem("RAM", "90%"), Warn("Temp")]);
        var ram = list.Rows[0];
        var changes = new List<NotifyCollectionChangedAction>();
        var props = new List<string?>();
        list.Rows.CollectionChanged += (_, e) => changes.Add(e.Action);
        ram.PropertyChanged += (_, e) => props.Add(e.PropertyName);

        list.Update([Problem("RAM", "90%"), Warn("Temp")]);
        Assert.Empty(props); // nada mudou: a tela nem é avisada

        list.Update([Problem("RAM", "92%"), Warn("Temp")]);
        Assert.Same(ram, list.Rows[0]);
        Assert.Equal("92%", ram.Item.Detail);
        Assert.Equal([nameof(FindingRow.Item)], props);
        Assert.Empty(changes);
    }

    [Fact]
    public void Entra_so_o_novo_e_sai_so_o_que_se_resolveu()
    {
        var list = new FindingRows();
        list.Update([Problem("RAM"), Warn("Temp"), Warn("Boot")]);
        var (temp, boot) = (list.Rows[1], list.Rows[2]);
        var changes = new List<NotifyCollectionChangedAction>();
        list.Rows.CollectionChanged += (_, e) => changes.Add(e.Action);

        list.Update([Problem("CPU"), Warn("Temp"), Warn("Bateria"), Warn("Boot")]);
        Assert.Equal(["CPU", "Temp", "Bateria", "Boot"], Titles(list));
        Assert.Same(temp, list.Rows[1]);
        Assert.Same(boot, list.Rows[3]);
        Assert.Equal([NotifyCollectionChangedAction.Remove, NotifyCollectionChangedAction.Add, NotifyCollectionChangedAction.Add], changes);
    }

    [Fact]
    public void Troca_de_ordem_na_mesma_gravidade_nao_mexe_nas_linhas()
    {
        var list = new FindingRows();
        list.Update([Problem("RAM"), Warn("Programa pesado: a"), Warn("Programa pesado: b")]);
        list.Rows.CollectionChanged += (_, _) => Assert.Fail("a lista não devia mudar");
        list.Update([Problem("RAM"), Warn("Programa pesado: b"), Warn("Programa pesado: a")]);
        Assert.Equal(["RAM", "Programa pesado: a", "Programa pesado: b"], Titles(list));
    }

    [Fact]
    public void Problema_vem_antes_de_atencao_mesmo_chegando_depois()
    {
        var list = new FindingRows();
        list.Update([Ok]);
        list.Update([Warn("Temp")]);
        list.Update([Problem("CPU"), Problem("RAM"), Warn("Temp")]);
        Assert.Equal(["CPU", "RAM", "Temp"], Titles(list));
        list.Update([Problem("CPU"), Problem("Temp"), Warn("RAM")]); // a gravidade mudou: a linha vai para o outro grupo
        Assert.Equal(["CPU", "Temp", "RAM"], Titles(list));
        list.Update([Ok]);
        Assert.Equal(["Tudo certo"], Titles(list));
        list.Update([]);
        Assert.Empty(list.Rows);
    }

    [Fact]
    public void Dois_achados_com_o_mesmo_titulo_ficam_em_linhas_separadas()
    {
        var list = new FindingRows();
        list.Update([Warn("Programa sem assinatura digital: x", "C:\\a", "a"), Warn("Programa sem assinatura digital: x", "C:\\b", "b")]);
        Assert.Equal(["a", "b"], list.Rows.Select(r => r.Item.FixArg));
        Assert.Equal(2, list.Rows.Select(r => r.Key).Distinct().Count());
    }

    [Fact]
    public void Detalhes_abertos_continuam_abertos_se_o_achado_some_e_volta()
    {
        var list = new FindingRows();
        list.Update([Warn("CPU"), Warn("Temp")]);
        list.Rows[0].Open = true;
        list.Update([Warn("Temp")]);
        list.Update([Warn("CPU"), Warn("Temp")]);
        Assert.True(list.Rows[0].Open);
        Assert.False(list.Rows[1].Open);
        list.Rows[0].Open = false;
        list.Update([Warn("Temp")]);
        list.Update([Warn("CPU"), Warn("Temp")]);
        Assert.False(list.Rows[0].Open);
    }

    /// <summary>A janela abre com o Diagnóstico à vista: ao lado da nota (largura inicial) ou, em tela menor, logo abaixo dela.</summary>
    [Fact]
    public void Diagnostico_esta_a_vista_quando_a_janela_abre()
    {
        string xaml = File.ReadAllText(Path.Combine(RepoPaths.App, "MainWindow.xaml"));
        double width = double.Parse(Regex.Match(xaml, @"<Window [^>]*?\sWidth=""(\d+)""").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        Assert.True(Density.PainelSideColumn(width, 1), $"largura inicial {width}: o Diagnóstico não abre ao lado da nota");
        int score = xaml.IndexOf("x:Name=\"ScoreText\"", StringComparison.Ordinal), card = xaml.IndexOf("x:Name=\"DiagnosisCard\"", StringComparison.Ordinal);
        Assert.InRange(card, score, xaml.IndexOf("x:Name=\"Tiles\"", StringComparison.Ordinal));

        string code = File.ReadAllText(Path.Combine(RepoPaths.App, "MainWindow.Painel.cs"));
        Assert.Contains("PainelMain.Children.Insert(1, DiagnosisCard)", code);
        Assert.DoesNotContain("FindingsList.ItemsSource = ", code); // trocar a lista inteira tira o foco dos botões
    }
}
