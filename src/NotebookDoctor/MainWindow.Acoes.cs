using System.Windows;
using System.Windows.Controls;
using NotebookDoctor.Services;

namespace NotebookDoctor;

/// <summary>Aba Ações: registro das mudanças feitas pelo app e Desfazer.</summary>
public partial class MainWindow
{
    // ---------- Ações (registro + desfazer) ----------
    private void LoadActions() => ActionsGrid.ItemsSource = ActionLog.Load().OrderByDescending(a => a.Time).ToList();

    private void Undo_Click(object sender, RoutedEventArgs e)
    {
        if (ActionsGrid.SelectedItem is not ActionEntry entry) { ActionsMsg.Text = Loc.T("Selecione uma ação na lista."); return; }
        if (!entry.CanUndo) { ActionsMsg.Text = Loc.T(entry.Undone ? "Essa ação já foi desfeita." : "Essa ação é definitiva e não pode ser desfeita."); return; }
        if (Simulate(Loc.F("Desfazer: {0}", entry.TitleText), entry.DetailText)) return;
        if (AppInfo.IsAdmin && entry.UndoKind is "leftovers" or "ctxmenu")
        {
            string root = entry.UndoKind == "leftovers" ? AppPaths.Backups : ContextMenuEditor.BackupRoot(AppPaths.Dir);
            using var review = Dialogs.ConfirmAdminRestore(this, new BackupStore(root), entry.UndoArg1);
            if (review is null) return;
            ActionsMsg.Text = ActionLog.Undo(entry, review);
        }
        else
        {
            // O registro de ações é um arquivo do usuário: sem o selo do app, a pessoa vê os valores que vão para o Windows, não só o título
            if (AppInfo.IsAdmin && entry.UndoKind is "service" or "task" or "tweak" or "dns" or "driver" or "wake" && !AdminSeal.HasAction(entry)
                && !Dialogs.Confirm(this, Loc.T("Desfazer como administrador?"),
                    Loc.F("O app não consegue confirmar que foi ele que registrou esta ação. Confira o que será mudado no Windows. Se não reconhecer, cancele.\n\nTipo: {0}\nItem: {1}\nValor: {2}",
                        entry.UndoKind, BackupRules.OneLine(entry.UndoArg1), BackupRules.OneLine(entry.UndoArg2)), Loc.T("Desfazer"))) return;
            if (entry.UndoKind == "snooze" && Host.Snooze.Load().FirstOrDefault(a => a.Key == entry.UndoArg1) is { } snoozed
                && Host.Snooze.NeedsReview(snoozed) && !Dialogs.ConfirmSnoozeParts(this, snoozed)) return;
            if (entry.UndoKind == "driver" && DriverUpdater.Find(AppPaths.Dir, entry.UndoArg1) is { } copy && !Dialogs.ConfirmDriverCopy(this, copy)) return;
            ActionsMsg.Text = ActionLog.Undo(entry);
        }
        ActionLog.Add(Loc.F("Desfeito: {0}", entry.TitleText), entry.DetailText);
        RefreshStartup();
        LoadActions();
        _ = Host.RefreshHealthAsync();
    }
}
