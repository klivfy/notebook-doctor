namespace NotebookDoctor.Services;

/// <summary>
/// Edição do app. A da Microsoft Store (compilada com <c>-p:StoreBuild=true</c>, que define <c>STORE</c>) só é
/// atualizada pela própria Store e não instala nem atualiza software ou drivers de terceiros: o atualizador próprio,
/// o atualizador de programas pelo WinGet e os drivers ficam desligados. Fora da Store nada muda.
/// </summary>
public static class Edition
{
#if STORE
    public static bool IsStore => true;
#else
    public static bool IsStore => false;
#endif

    /// <summary>Procurar e instalar versão nova do próprio app pelo site da Klivfy. Na Store, quem atualiza é a Store.</summary>
    public static bool SelfUpdate => !IsStore;

    /// <summary>Atualizar programas pelo WinGet e instalar drivers (Windows Update ou fabricante).</summary>
    public static bool ThirdPartyInstalls => !IsStore;

    /// <summary>
    /// Apagar entradas do registro (Limpeza › Verificar registro). Fora da Store, só com prova de que a entrada está quebrada,
    /// com backup e Desfazer. Fica de fora da primeira edição da Store: a Microsoft não dá suporte a limpadores de registro
    /// (KB 2563254) e a certificação avalia isso; pode voltar depois, com a certificação aprovada e uma justificativa por escrito.
    /// </summary>
    public static bool RegistryCleanup => !IsStore;

    /// <summary>
    /// Importar e usar regras de limpeza de um arquivo winapp2.ini escolhido pela pessoa (Limpeza avançada › Rastros e programas).
    /// Na Store ficam só as regras que vão no app: um arquivo externo poderia apontar para qualquer pasta.
    /// </summary>
    public static bool CommunityRules => !IsStore;

    /// <summary>
    /// Oferecer "Reabrir como administrador" e as funções que só funcionam com o app elevado (desfragmentar, trocar o DNS,
    /// serviços, ajustes do sistema, ponto de restauração, pastas do Windows na limpeza, senha de Wi-Fi, hosts, SFC/DISM...).
    /// Na Store fica tudo escondido: a Microsoft não aceita app que exige elevação para qualquer parte do que faz, e a
    /// capacidade <c>allowElevation</c> passa por aprovação rígida. Pode voltar numa versão futura, com justificativa por escrito.
    /// </summary>
    public static bool Elevation => !IsStore;

    /// <summary>
    /// "Iniciar com o Windows" pela tarefa de inicialização do pacote (<c>windows.startupTask</c> no manifesto, id
    /// <see cref="StartupTaskId"/>) em vez da chave Run do registro, que não vale para app empacotado.
    /// </summary>
    public static bool PackagedStartup => IsStore;

    /// <summary>Id da tarefa de inicialização declarada em packaging/store/AppxManifest.xml (os dois precisam bater).</summary>
    public const string StartupTaskId = "NotebookDoctorStartup";
}
