# Guia de Publicação na Microsoft Store (MSIX)

Este documento orienta o processo de homologação e envio do **Notebook Doctor** para a **Microsoft Store** via **Microsoft Partner Center**.

---

## 1. Como gerar os pacotes para a Loja

O script `scripts/release/empacotar-msix.ps1` compila o aplicativo com o símbolo `STORE` (`-p:StoreBuild=true`) e gera os arquivos `.msix` prontos para upload no Partner Center.

```powershell
# Gerar pacotes para x64 e Arm64
pwsh scripts/release/empacotar-msix.ps1 `
    -PublisherId "CN=SEU-PUBLISHER-ID-DO-PARTNER-CENTER" `
    -PublisherDisplayName "Klivfy Tecnologia" `
    -PackageIdentityName "4886C74A9BC5.NotebookDoctor" `
    -Saida "msix-out"
```

Os pacotes gerados em `msix-out/` serão:
- `NotebookDoctor-x64.msix`
- `NotebookDoctor-arm64.msix`

> **Nota:** Não é necessário assinar digitalmente com certificado próprio para a Microsoft Store. O Partner Center ingere os arquivos `.msix` e assina os pacotes automaticamente com o certificado oficial da Microsoft durante a ingestão.

---

## 2. Diferenças da Edição da Microsoft Store (`STORE`)

Para cumprir estritamente as políticas de segurança e distribuição da Microsoft Store (Seção 10.2):

| Recurso | Distribuição Direta (Inno Setup) | Microsoft Store (MSIX) | Motivo / Política |
| --- | --- | --- | --- |
| **Atualizador Próprio** | Ativo (`Updater.cs`, download de `klivfy.com`) | **Desativado** | Política 10.2.5: atualizações são gerenciadas exclusivamente pela Microsoft Store. |
| **Atualizador WinGet** | Ativo (aba Programas › Atualizar programas) | **Desativado** | Política 10.2.3: proibição de instalação de softwares secundários de terceiros. |
| **Drivers pelo Windows Update** | Ativo (Configurações › Drivers) | **Desativado** | Política 10.2.4: restrição para manipulação de drivers de terceiros. |
| **Verificador de registro** (Limpeza › Verificar registro) | Ativo | **Desativado** (`Edition.RegistryCleanup`) | A Microsoft não dá suporte a limpadores de registro (KB 2563254) e a certificação avalia isso. Pode voltar depois da aprovação, com justificativa por escrito. |
| **Regras de limpeza de arquivo externo** (winapp2.ini importado) | Ativo | **Desativado** (`Edition.CommunityRules`) | Um arquivo externo poderia apontar para qualquer pasta. Na Store ficam só as regras que vão no app. |
| **Funções que exigem administrador** (desfragmentar, recuperar arquivos, serviços, ponto de restauração, limpeza do sistema, Limpeza de Disco do Windows, trocar o DNS, hosts, verificação de malware, SFC/DISM, formatar unidade) | Ativas, com "Reabrir como administrador" | **Escondidas** (`Edition.Elevation`) | A Microsoft não aceita app que exige elevação para qualquer parte da função ([Prepare to package a desktop application](https://learn.microsoft.com/windows/msix/desktop/desktop-to-uwp-prepare)); `allowElevation` fica para uma versão futura, com justificativa por escrito. |
| **Iniciar com o Windows** | Chave `Run` do registro | **Tarefa de inicialização do pacote** (`windows.startupTask`, `Edition.PackagedStartup`) | No MSIX a chave Run não vale. A tarefa nasce desligada, o app a liga e a pessoa pode desligar em Configurações do Windows › Aplicativos › Inicialização. |
| **Drivers / App do Fabricante** | Ativo (links informativos OEM) | **Ativo** | Apenas orienta o usuário para o aplicativo do fabricante do notebook. |
| **Diagnóstico e Limpeza** | Ativo (CPU, RAM, Disco, Bateria, Lixo) | **Ativo** | Recursos centrais do produto. |
| **Privacidade** | Sem telemetria por padrão | **Sem telemetria por padrão** | Política de privacidade pública em `https://klivfy.com/privacidade`. |

---

## 3. Justificativa da Capacidade Restrita (`runFullTrust`)

Ao cadastrar a submissão no Partner Center, o sistema exigirá uma declaração e justificativa para o uso da capacidade restrita `runFullTrust`. Copie e utilize o texto abaixo nas **Notas de Certificação** (em inglês e português):

### Texto para as Notas de Certificação (Submission / Certification Notes):

> **Capacidade:** `runFullTrust`
>
> **English Justification:**
> *"Notebook Doctor is a native desktop system utility and diagnostic tool designed for Windows notebooks. It requires the `runFullTrust` desktop bridge capability to inspect local hardware performance counters (CPU throttling, memory usage, disk health via SMART APIs, battery wear and charge cycles), perform user-approved cleanups of standard Windows temporary directories (AppData\Local\Temp), inspect running processes for high-resource alerts, and allow safe, user-confirmed system maintenance. All actions are strictly initiated by the user or run in read-only simulation mode by default. The Microsoft Store edition disables standalone self-updaters and third-party software installers in full compliance with Store Policy 10.2."*
>
> **Justificativa em Português:**
> *"O Notebook Doctor é um utilitário nativo de diagnóstico e manutenção para notebooks com Windows. Ele necessita da capacidade `runFullTrust` para ler contadores de desempenho de hardware (temperatura/throttling de CPU, uso de RAM, desgaste de bateria e ciclos de recarga, saúde do disco via SMART), realizar limpeza de arquivos temporários autorizada pelo usuário, listar processos pesados em segundo plano e permitir manutenção segura. A edição da Loja não realiza downloads nem instalações de terceiros e não possui atualizador autônomo, respeitando integralmente as Políticas da Store."*

---

## 4. Virtualização do MSIX (B2) e elevação (B1): decisões e justificativa

### 4.1 O que o MSIX muda para este app

Dentro do pacote, toda gravação em `HKCU` e todo arquivo **novo** em `AppData` vão para uma cópia privada do app, que o Windows e os outros programas não enxergam ([como apps empacotados rodam](https://learn.microsoft.com/windows/msix/desktop/desktop-to-uwp-behind-the-scenes)). O Notebook Doctor existe para mudar justamente o que o Windows lê fora do pacote, então sem tratamento a tela diria "feito" e nada mudaria. Funções afetadas (todas gravam em `HKCU` da conta da pessoa):

| Função | Onde grava | Sem tratamento |
| --- | --- | --- |
| Iniciar com o Windows | `HKCU\...\Run` | Sem efeito (resolvido com `windows.startupTask`, abaixo) |
| Inicialização: desativar, ativar e atrasar | `HKCU\...\Explorer\StartupApproved` | O Gerenciador de Tarefas não veria a mudança |
| Menu de contexto (itens da conta) | `HKCU\Software\Classes\...` | O Explorador não veria a mudança |
| Ajustes sem administrador (efeitos visuais, apps em segundo plano, transparência, tema) | `HKCU\...\Explorer`, `Themes\Personalize`, `BackgroundAccessApplications` | O Windows não veria a mudança |
| Limpar recentes e rastros (TypedPaths, RunMRU, regras de limpeza em `HKCU`) | `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\...` | Parece limpo, mas o Windows continua com a lista |
| Tirar o script de proxy | `HKCU\...\Internet Settings` | O proxy continuaria valendo |

### 4.2 Decisão: `unvirtualizedResources`

O manifesto declara a capacidade restrita `unvirtualizedResources` e, em `Properties`, `desktop6:RegistryWriteVirtualization` e `desktop6:FileSystemWriteVirtualization` como `disabled` ([capacidades restritas](https://learn.microsoft.com/windows/apps/package-and-deploy/app-capability-declarations#restricted-capabilities), [virtualização flexível](https://learn.microsoft.com/windows/msix/desktop/flexible-virtualization)). Com isso as gravações em `HKCU` e no `AppData` valem de verdade e **permanecem depois de desinstalar** (inclusive as configurações e os backups do app em `%LOCALAPPDATA%\NotebookDoctor`: o "Seus dados" do app deve avisar que o Windows não os apaga na desinstalação do MSIX).

**Risco que precisa de decisão antes de submeter:** a Microsoft documenta essa capacidade como pensada para jogos de PC publicados por ela e por parceiros, e "não destinada a outros cenários". A aprovação na Loja não é garantida e pode ser negada na certificação. Se for negada, o caminho é remover do manifesto a capacidade e as duas propriedades e **esconder na Loja** as seis funções da tabela acima (a Loja ficaria só com diagnóstico, limpeza de arquivos, processos e bateria). Alternativa que evita o pedido: distribuir também o instalador `.exe` assinado (política 10.2.9), que não tem virtualização.

Texto para as Notas de Certificação (Partner Center):

> **Capability:** `unvirtualizedResources` (with `desktop6:RegistryWriteVirtualization` and `desktop6:FileSystemWriteVirtualization` set to `disabled`)
>
> *"Notebook Doctor is a user-initiated Windows maintenance utility. Its documented purpose is to change settings that Windows and Explorer read outside the package, always for the current user's own account, always after an explicit confirmation, with a backup and an Undo list: enabling or disabling the user's startup entries (HKCU ...\Explorer\StartupApproved), hiding Explorer context-menu entries of the user's account (HKCU\Software\Classes), user-level visual and background-app settings (HKCU), clearing the user's Run dialog and typed-path history (HKCU) and removing a malicious proxy auto-config script (HKCU ...\Internet Settings). With registry virtualization enabled these writes would land in a private copy that Windows never reads, so the app would report changes that never happen. The app writes nothing to HKLM or to other users' hives. Data written outside the package is limited to these HKCU values and to the app's own folder under %LOCALAPPDATA%."*

### 4.3 Início automático e versão mínima

- `windows.startupTask` (`TaskId="NotebookDoctorStartup"`, `Enabled="false"`) substitui a chave Run quando `Edition.PackagedStartup`. O `TaskId` do manifesto e `Edition.StartupTaskId` precisam ser iguais (o `StoreEditionTests` confere). A tarefa não leva argumentos, então o aviso de "aberto no login" vem de `AppInstance.GetActivatedEventArgs()` (`PackagedStartup.LaunchedByStartup`) em vez do `--background`. Se a pessoa desligar em Configurações do Windows, o app não consegue religar e mostra o aviso em Configurações.
- `MinVersion="10.0.19041.0"` (Windows 10 2004): em versões anteriores até apagar arquivo existente no `AppData` seria virtualizado, e a limpeza não liberaria espaço de verdade. O `.exe` fora da Loja continua aceitando o Windows 10 1809.

### 4.4 Elevação (B1)

`Edition.Elevation` é falso na Loja: nenhuma tela oferece "Reabrir como administrador", `AppInfo.RestartElevated` devolve falso e o pedido `runas` existe só ali (o teste confere). Fica fora da Loja: desfragmentar/TRIM, recuperar arquivos (Windows File Recovery), instalação monitorada, remover app da Store de todas as contas, serviços de terceiros, pontos de restauração (criar e apagar), logs de eventos, ajustes que gravam em HKLM (hibernação, Inicialização Rápida, arquivo de paginação), SFC/DISM, Limpeza de Disco do Windows, pastas do Windows e cache do Windows Update na limpeza, formatar unidade, trocar o DNS, restaurar o hosts, Defender e MRT, "quem segura o computador acordado" quando o Windows exige administrador, e itens de "todos os usuários" no menu de contexto e nas sobras.

### 4.5 Validação manual num Windows limpo (o que a CI não cobre)

Instale o `.msix` (assinado de teste ou pelo Partner Center) num Windows 10 2004+ ou 11 sem o Notebook Doctor fora da Loja instalado:

1. Nenhuma tela mostra "Reabrir como administrador", "exige administrador" ou os botões da seção 4.4. O app abre sem aviso do UAC.
2. Configurações › "Iniciar com o Windows" ligado: a entrada aparece no Gerenciador de Tarefas › Inicialização (e em Configurações do Windows › Aplicativos › Inicialização); saia e entre na conta: o app abre sem janela grande (como no `--background`). Desligue no Gerenciador de Tarefas e clique em Salvar no app: aparece o aviso de que o Windows desligou.
3. Inicialização: desative um programa; o Gerenciador de Tarefas mostra "Desabilitado". Ative de novo e confira. "Atrasar 2 min" abre o programa depois do login.
4. Menu de contexto: esconda um item da conta; clique com o botão direito numa pasta e confira que sumiu; reative.
5. Ajustes: aplique "Efeitos visuais" e "Apps em segundo plano"; confira em Configurações do Windows (Desempenho/Privacidade) e desfaça em Ações.
6. Limpeza: crie arquivos antigos em `%TEMP%` e em `%LOCALAPPDATA%\Microsoft\Windows\INetCache`; limpe e confira no Explorador que o espaço voltou. Limpar recentes: a lista do Executar (Win+R) e o Acesso rápido esvaziam.
7. Tirar o script de proxy (defina um PAC de teste em Configurações › Rede › Proxy): ele some das configurações do Windows.
8. Desinstale o app: confira que o atalho e o início automático saem, e anote o que fica em `HKCU` e `%LOCALAPPDATA%\NotebookDoctor` (esperado pela seção 4.2).
9. Se algum item de 2 a 7 não mudar fora do app, a virtualização ainda está ativa: confira a capacidade e as duas propriedades no `AppxManifest.xml` instalado.

---

## 5. Checklist de Submissão no Partner Center

1. **Identidade do Pacote:**
   - Reserve o nome `Notebook Doctor`.
   - Copie o **Nome do pacote** e o **Publisher ID** da página *Gerenciamento de Pacotes / Identidade* e utilize como parâmetros no `empacotar-msix.ps1`.
2. **Propriedades:**
   - Categoria: *Utilitários e Ferramentas* (Utilities & Tools).
   - Classificação etária: Livre / Todas as idades (IARC).
3. **Listagem na Loja por Idioma (Store Listings):**
   - **Português (Brasil):**
     - Política de Privacidade: `https://klivfy.com/pt-BR/privacidade`
     - Termos de Uso: `https://klivfy.com/pt-BR/termos-de-uso`
     - Suporte: `https://klivfy.com/suporte`
   - **English (United States):**
     - Privacy Policy: `https://klivfy.com/en-US/privacidade`
     - Terms of Use: `https://klivfy.com/en-US/termos-de-uso`
     - Support: `https://klivfy.com/suporte`
   - **Español (España / Latam):**
     - Política de Privacidad: `https://klivfy.com/es-ES/privacidade`
     - Términos de Uso: `https://klivfy.com/es-ES/termos-de-uso`
     - Soporte: `https://klivfy.com/suporte`
   - Capturas de tela e kit completo da vitrine: consulte `packaging/store/vitrine/` (`listagem-pt-BR.md`, `listagem-en-US.md`, `listagem-es-ES.md`, `questionario-iarc-e-certificacao.md`, `artes/` e `screenshots/{pt-BR,en-US,es-ES}/`). Para regerar as capturas em `1920×1080`, execute `NotebookDoctor.exe --demo --store-screenshots=<pasta>`.
4. **Pacotes:**
   - Faça upload de `NotebookDoctor-x64.msix` e `NotebookDoctor-arm64.msix`.

