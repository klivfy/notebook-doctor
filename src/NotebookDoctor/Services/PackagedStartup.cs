using System.Runtime.InteropServices;
using Windows.ApplicationModel;
using Windows.ApplicationModel.Activation;

namespace NotebookDoctor.Services;

/// <summary>
/// "Iniciar com o Windows" da edição da Microsoft Store. Num pacote MSIX a chave Run do registro não vale (a gravação fica numa cópia
/// privada do app), então o início automático é a tarefa de inicialização do manifesto (<c>windows.startupTask</c>, id
/// <see cref="Edition.StartupTaskId"/>). O Windows deixa a pessoa desligar essa tarefa em Configurações › Aplicativos › Inicialização
/// ou no Gerenciador de Tarefas, e o app não consegue religar sozinho: nesse caso só mostra o aviso.
/// </summary>
public static class PackagedStartup
{
    /// <summary>Estado em que a tarefa ficou depois do último pedido; nulo se nunca foi pedido ou se o Windows não respondeu.</summary>
    public static StartupTaskState? LastState { get; private set; }

    /// <summary>Verdadeiro quando o Windows desligou a tarefa por outro caminho (a pessoa ou a política da empresa) e o app não pode religar.</summary>
    public static bool BlockedByWindows => LastState is StartupTaskState.DisabledByUser or StartupTaskState.DisabledByPolicy;

    /// <summary>Liga ou desliga a tarefa de inicialização. Sem identidade de pacote (execução fora da Loja) não faz nada.</summary>
    public static void Apply(bool enable)
    {
        try
        {
            // Fora da thread de interface: a espera pelo WinRT não pode depender do dispatcher do WPF
            LastState = Task.Run(async () =>
            {
                var task = await StartupTask.GetAsync(Edition.StartupTaskId);
                if (enable) return await task.RequestEnableAsync();
                task.Disable();
                return task.State;
            }).GetAwaiter().GetResult();
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or ArgumentException or NotSupportedException)
        {
            // Sem identidade de pacote (execução solta) ou tarefa não declarada: fica registrado e o app segue
            LastState = null;
            ErrorJournal.Record(ex, "PackagedStartup.Apply");
        }
    }

    /// <summary>
    /// Verdadeiro quando o Windows abriu o app pela tarefa de inicialização (no login). A tarefa não leva argumentos, então isto
    /// substitui o <c>--background</c> da chave Run. Só responde na primeira chamada do processo: chame cedo, uma vez.
    /// </summary>
    public static bool LaunchedByStartup()
    {
        if (!Edition.PackagedStartup) return false;
        try { return AppInstance.GetActivatedEventArgs()?.Kind == ActivationKind.StartupTask; }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or ArgumentException or NotSupportedException) { return false; }
    }
}
