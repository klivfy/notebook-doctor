using System.Collections.ObjectModel;
using System.ComponentModel;

namespace NotebookDoctor.Services;

/// <summary>Uma linha do Diagnóstico na tela. O achado é trocado dentro dela; a linha (e os botões ligados a ela) continua a mesma.</summary>
public sealed class FindingRow : INotifyPropertyChanged
{
    private readonly HashSet<string> _opened;

    internal FindingRow(string key, Finding item, HashSet<string> opened) => (Key, Item, _opened) = (key, item, opened);

    public string Key { get; }
    public Finding Item { get; private set; }

    /// <summary>"Detalhes" aberto. Vale para o achado, não para a linha: se ele sair e voltar, continua como a pessoa deixou.</summary>
    public bool Open
    {
        get => _opened.Contains(Key);
        set
        {
            if (value ? _opened.Add(Key) : _opened.Remove(Key)) PropertyChanged?.Invoke(this, new(nameof(Open)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    internal void Show(Finding item)
    {
        if (Item == item) return;
        Item = item;
        PropertyChanged?.Invoke(this, new(nameof(Item)));
    }
}

/// <summary>
/// As linhas do Diagnóstico, atualizadas a cada leitura (cerca de 3 s) sem recriar a lista. Trocar a lista inteira destruía os
/// botões: o foco do teclado saía de "Corrigir" e um clique iniciado antes da troca se perdia. Quem continua fica na mesma linha e
/// na mesma posição, mesmo que a ordem dos programas pesados mude; só entra o que é novo e só sai o que se resolveu.
/// </summary>
public sealed class FindingRows
{
    private readonly HashSet<string> _opened = [];

    public ObservableCollection<FindingRow> Rows { get; } = [];

    public void Update(IReadOnlyList<Finding> findings)
    {
        var next = Keyed(findings);
        for (int i = Rows.Count - 1; i >= 0; i--)
            if (!next.TryGetValue(Rows[i].Key, out var f) || f.Level != Rows[i].Item.Level) Rows.RemoveAt(i);

        var shown = Rows.ToDictionary(r => r.Key);
        FindingRow? previous = null;
        foreach (var (key, f) in next)
        {
            if (shown.TryGetValue(key, out var row)) row.Show(f);
            else
            {
                row = new FindingRow(key, f, _opened);
                // Logo depois do achado anterior de mesma gravidade; o primeiro da gravidade abre o grupo dela
                Rows.Insert(previous is not null && previous.Item.Level == f.Level ? Rows.IndexOf(previous) + 1 : GroupStart(f), row);
            }
            previous = row;
        }
    }

    private int GroupStart(Finding f)
    {
        int i = 0;
        while (i < Rows.Count && Rank(Rows[i].Item) < Rank(f)) i++;
        return i;
    }

    private static int Rank(Finding f) => f.Level == "PROBLEMA" ? 0 : f.Level == "ATENCAO" ? 1 : 2;

    /// <summary>O título identifica o achado; dois iguais (mesmo programa em duas pastas) se distinguem pela ordem.</summary>
    private static OrderedDictionary<string, Finding> Keyed(IReadOnlyList<Finding> findings)
    {
        var keyed = new OrderedDictionary<string, Finding>();
        foreach (var f in findings)
        {
            string key = f.Title;
            for (int n = 2; keyed.ContainsKey(key); n++) key = $"{f.Title} #{n}";
            keyed.Add(key, f);
        }
        return keyed;
    }
}
