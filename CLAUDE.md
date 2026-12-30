# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

# Notebook Doctor: guia para agentes

App de bandeja para Windows (WPF, .NET 10) que mostra o que deixa o notebook lento e corrige com segurança. Interface em português do Brasil, com inglês e espanhol. Produto da Klivfy.

## Onde fica cada coisa

- `src/NotebookDoctor`: o app WPF (janelas `*.xaml`, `MainWindow.*.cs` por aba, `Dialogs.cs`, `Smoke.cs`), `Services/` (o que fala com o Windows a partir do app), `Themes/` e `Textos/`. A solução é `NotebookDoctor.sln`, na raiz.
- `src/NotebookDoctor.Core`: regras puras, sem WPF nem chamadas ao Windows (testadas pelo projeto de testes, no Windows).
- `src/NotebookDoctor.Windows`: chamadas ao Windows (registro, arquivos, volumes, Lixeira, backups).
- `tests/NotebookDoctor.Tests`: xUnit, `net10.0-windows`. `[WindowsFact]` marca testes que mexem no sistema de verdade.
- `Themes/` e `DESIGN.md`: sistema de design (tokens, componentes, como conferir mudança visual).
- `MELHORIAS.md`: andamento das levas e pendências. `Textos/Novidades.txt`: o que a pessoa vê como novidades.

## Regras que não podem quebrar

1. **Sala limpa.** Nunca descompilar nem copiar produtos de terceiros. Nomes de concorrentes não aparecem no produto: código, textos, telas e mensagens de commit.
2. **Todo texto visível passa pela tradução.** A chave é o texto em português: `Loc.T("...")`, ou `Loc.F("... {0}", valor)` quando há valores (nunca interpolação `$"..."` em texto de tela). Plurais com `Pt.N(n, "um", "muitos")`. Cada chave nova entra em `src/NotebookDoctor.Core/Idiomas/en.json` e `es.json`, com os mesmos `{0}` e as mesmas teclas de acesso (`_`). O `LocTests` falha se faltar, inclusive o texto fixo passado a `ShowSnack`, `Simulate`, `Notify`, `Alert`, `ActionLog.Add` e aos diálogos. Texto montado com `$"..."` nunca é traduzido: use `Loc.F`. Os textos longos do Sobre ficam em `Textos/<nome>.en.txt` e `.es.txt`, com a mesma estrutura do `.txt` em português.
3. **Nada destrutivo sem rede de segurança.** Confirmação (Cancelar como padrão), modo simulação respeitado, backup antes de apagar (`BackupStore`) e registro em Ações para desfazer. Senhas, favoritos e dados de jogos nunca entram em limpeza. Histórico, cookies, abas da última sessão e histórico de formulários só saem em Limpeza avançada › Navegadores, quando a pessoa marca. Nas outras limpezas e nas regras importadas, cookies e formulários ficam bloqueados (`CleanSafety`).
4. **Exclusões não seguem links.** Varreduras pulam junções (`AttributesToSkip = ReparsePoint`); exclusões em pastas onde outros usuários escrevem passam por `SafeDelete`.
5. **Visual pelo sistema de design.** Cores só por `DynamicResource` das chaves de `Themes/Light.xaml` e `Dark.xaml` (as duas com as mesmas chaves); tamanhos de texto pelos tokens `Fs*`; espaços em múltiplos de 4. Detalhes em `DESIGN.md`.
6. **Privacidade.** O app não tem telemetria ligada por padrão: a única é a das estatísticas anônimas opcionais (M18, Configurações › Privacidade, desligadas até a pessoa ligar, só contagens de `Telemetry.Tools`, sem identificador). Qualquer acesso novo à internet precisa de opção, aviso e atualização de `Textos/Privacidade.txt` (e das versões `.en` e `.es`).

## Como validar antes do commit

O projeto é só para Windows: o app, os testes e a CI rodam no Windows. Num PC com Windows e o SDK do .NET 10:

```powershell
dotnet build NotebookDoctor.sln -c Release
dotnet test tests/NotebookDoctor.Tests -c Release
```

Um teste só (classe ou método): `dotnet test tests/NotebookDoctor.Tests -c Release --filter "FullyQualifiedName~LocTests"`.

Não há build nem testes fora do Windows. Numa sessão na nuvem (Linux), a validação é a CI do PR.

Não há linter à parte: `Directory.Build.props` liga `TreatWarningsAsErrors` com `AnalysisLevel latest-recommended`, então qualquer aviso quebra o build. As regras de estilo puro já estão rebaixadas para sugestão no `.editorconfig`; não rebaixe outra só para passar.

A CI (`.github/workflows/ci.yml`) roda tudo no Windows: compila, roda os testes (também com `-p:StoreBuild=true`), publica x64 e Arm64 no job `instalador` e abre todas as telas com `NotebookDoctor.exe --demo --smoke=pasta`. O artefato **telas** traz as imagens e o `smoke.txt`, que lista ligação quebrada, texto sem tradução e texto com cara de português na interface em inglês. O job `capturas` (fotos de divulgação em português) só roda quando o título do PR tem `[capturas]`.

## O que exige ler mais de um arquivo

- **Edição da Microsoft Store.** `-p:StoreBuild=true` define `STORE` (em `Directory.Build.props`) e `Edition.IsStore` (Core) passa a ser verdadeiro. O que a certificação da Loja não aceita (atualizador próprio, WinGet, drivers, verificador de registro e regras externas) fica atrás de `Edition.*` e é escondido em `MainWindow.ApplyEdition`. A CI compila `-p:StoreBuild=true` e roda `StoreEditionTests` com essa constante ativa; cubra qualquer gate novo com teste. Pacote e textos da Loja ficam em `packaging/store/` (`LEIA-ME.md`), e `scripts/release/empacotar-msix.ps1` gera os `.msix` (precisa do Windows SDK).
- **Verificação visual (`Smoke*.cs`).** Janela ou ferramenta nova entra na lista `Tools(...)` de `Smoke.cs`; sem isso a CI não a fotografa nem confere a tradução dela. O que só existe num Windows de verdade fica em `Smoke.Windows.cs`.
- **Testes que leem o código.** Vários testes não abrem o WPF: leem o código-fonte (`RepoPaths.App`) e conferem nomes e chamadas. `[WindowsFact]` marca os que mexem no sistema de verdade.

## Fluxo de uma leva

1. Implementar com testes (Core primeiro; `[WindowsFact]` para o que toca o sistema).
2. Traduções em `en.json` e `es.json` (skill `traducoes`, com `scripts/traducoes.py`).
3. Uma linha em `Textos/Novidades.txt` (no topo) e o andamento em `MELHORIAS.md`.
4. Commit em português, descrevendo o que muda para a pessoa e o porquê; push; conferir a CI e as telas (skill `telas`, com `scripts/telas.py`).
