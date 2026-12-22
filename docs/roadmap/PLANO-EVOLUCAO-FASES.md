# Plano de Execução — Prontidão da Store e Evolução do Produto (Etapas E0–E6)

**Data:** 1º de dezembro de 2026
**Base:** estudo de funções (01/12/2026) e verificação de prontidão da Microsoft Store
**Complementa:** [PLANO-EXECUCAO-FASES.md](PLANO-EXECUCAO-FASES.md) (validação das Fases 5–8, tarefas T1–T8). Este plano usa "Etapas" (E0–E6) para não confundir com as Fases 5–14 do [MELHORIAS.md](../../MELHORIAS.md).

## Princípios (não mudam)

- Método sala limpa, zero telemetria, offline-first e modo simulação com Desfazer em tudo que muda o sistema (ver [CLAUDE.md](../../CLAUDE.md)).
- Nada entra na edição Store sem validação em Windows real.
- Função nova só entra depois que a etapa de validação anterior fechou.
- Cada função nova segue o contrato de explicabilidade: evidência, mudança proposta, risco, confiança e reversão.

## Visão geral

| Etapa | Objetivo | Entrega | Janela | Depende de |
|---|---|---|---|---|
| **E0** | Destravar a submissão | Identidade da Store, URLs públicas, decisões D1–D6 | 1–8 dez | Proprietário |
| **E1** | Núcleo estável validado | QA em Windows real, alertas provados, métricas de consumo | 1 dez – 15 jan | E0 (D1–D3) |
| **E2** | Pacote Store pronto | WACK aprovado, MSIX com Publisher real, listagens revisadas | 5–20 jan | E0, E1 parcial |
| **E3** | Simplificação da interface | Modo Simples e Ferramentas avançadas | 12 jan – 5 fev | E1 |
| **E4** | Funções de baixo esforço (N3, N4) | Prontidão para Windows 11, perfis automáticos | 12 jan – 6 fev | E1 |
| **E5** | Lançamento v1.1 | Submissão e publicação na Store | 9–20 fev | E2, E3, E4 |
| **E6** | Evolução v1.2 e v1.3 | N1, N2, N6, N7, depois N5, N8–N11 | mar – jun 2027 | E5 |

O encadeamento crítico é E0 → E1 → E2 → E5. E3 e E4 correm em paralelo a E2, mas podem escorregar para a v1.2 sem bloquear a Store (ver "Cortes permitidos").

---

## E0 — Destravar a submissão

**Responsável:** @klivfy. Sem esta etapa o pacote não pode ser enviado.

| # | Tarefa | Critério de aceite |
|---|---|---|
| E0.1 | Confirmar D1–D3 (sala limpa, WinGet COM, escopo do rastreador) | Decisões registradas em [CLAUDE.md](../../CLAUDE.md) ou no plano anterior |
| E0.2 | Confirmar D6 (Store na v1.1) e D4/D5 | Decisão escrita; D4 e D5 podem ficar para janeiro |
| E0.3 | Reservar o nome "Notebook Doctor" no Partner Center e copiar Nome do pacote e Publisher ID | Valores em mãos, sem colocar em arquivo público se forem sensíveis |
| E0.4 | Publicar `klivfy.com`: privacidade, termos e suporte nos 3 idiomas | As 9 URLs do `checar-prontidao-release.ps1` abrem com HTTP 200 (as respostas 429 de 01/12 precisam ser reconfirmadas) |
| E0.5 | Publicar os receptores de avaliação e estatísticas, ou desligar essas chamadas na edição Store | Receptores respondem 2xx, ou a edição Store não os chama |
| E0.6 | Definir quem fornece a máquina Windows de teste (VM descartável com instantâneo) | Máquina agendada para a E1 |

**Saída:** nenhum bloqueio do `checar-prontidao-release.ps1` além de `PinnedKeys` (que não vale para a Store).

---

## E1 — Núcleo estável validado

**Objetivo:** transformar "parcial, não testado no Windows real" em "validado" para tudo que irá na edição Store.

### E1.1 Provar os alertas com carga sintética
- Criar um gerador de carga de teste (CPU sustentada, RAM crescente, I/O de disco) usado só em teste.
- Provar de ponta a ponta: vazamento de memória (A07), throttling (A08), superaquecimento (A42), processo pesado (A41) e disco cheio (A06).
- **Aceite:** cada alerta dispara no cenário esperado e não dispara no cenário normal (sem falso positivo em 24 h de uso comum).
- **Progresso (01/12/2026): parte de software concluída.** `AlertScenarioTests.cs` (19 testes; suíte total 244) prova A07, A08, A41, A42 e A06 com sequências sintéticas no Core, incluindo cenários sem falso positivo e 500 "minutos" aleatórios de uso normal sem nenhum PROBLEMA. **Pendente (depende de PC real):** a verificação de 24 h com processos reais.

### E1.2 QA destrutivo em VM descartável
Executar as seções 7 a 16 do [QA-WINDOWS.md](../../QA-WINDOWS.md), na ordem de risco, sempre simulação primeiro e Desfazer depois:
1. Limpeza e verificador de registro (T2 parcial)
2. Desinstalador com varredura de sobras, com o corpus de 15+ programas reais (T1; riscos R1 e R2)
3. Limpeza de navegadores com sincronização ligada (T2)
4. Inicialização, modo soneca, menu de contexto
5. Recuperação de arquivos e apagar de vez (T3)
- **Aceite:** 0 apagamentos indevidos; todo item com Desfazer volta ao estado anterior; resultados anotados no fim do [QA-WINDOWS.md](../../QA-WINDOWS.md) com data, versão do Windows e tipo de máquina.

### E1.3 Acessibilidade e telas reais
- Narrador, NVDA, Alto Contraste, escalas 100–200% e dois monitores (seções 2 a 4 do QA).
- **Aceite:** nada cortado, foco visível, todos os cartões-linha lidos uma vez.

### E1.4 Sensores e dados ausentes
- Temperatura: tentar contadores nativos de zona térmica antes de qualquer driver de terceiros. Se não houver sensor, mostrar "indisponível neste modelo".
- Tempo de boot: plano B quando o log do Windows não trouxer dados (medir o tempo até a bandeja e a área de trabalho ficarem prontas).
- Impacto de inicialização: indicar na tela se o valor é estimado ou medido.

### E1.5 Consumo do próprio app
- Medir CPU, RAM e acordadas por segundo, em ocioso e na bandeja, em tomada e bateria.
- **Aceite:** metas documentadas (propostas: CPU média abaixo de 1% ociosa, RAM abaixo de 150 MB) e conferidas no Gerenciador de Tarefas.

### E1.6 Suíte de testes
- **Diagnóstico (01/12/2026):** os 21 testes são tudo o que existe em `tests/NotebookDoctor.Tests`. Só há `DriverProvidersTests.cs` e `SmokeTests.cs`, mais os auxiliares `NtfsImage.cs` e `RepoPaths.cs`, que não têm nenhum teste que os use. Os cerca de 1850 testes registrados no QA (recuperação NTFS, contrato das telas, temas, textos embutidos) não estão no disco e não há outra cópia no workspace. O problema não é de execução: a suíte foi perdida.
- **Ação:** procurar em backup ou outra cópia do repositório. Se não existir, recriar os testes por área, começando pelas de maior risco: recuperação NTFS (usando `NtfsImage`), desinstalador e varredura de sobras, limpeza e Desfazer, contrato das telas e textos nos 3 idiomas.
- **Progresso (01/12/2026): concluído.** 225 testes passando (também com `-p:StoreBuild=true`), recriados do zero: recuperação NTFS, desinstalador e sobras, limpeza/Desfazer, alertas, unidades, anonimização, busca, diagnóstico, idiomas en/es (mesmas chaves e marcadores {0}) e XAML/temas (bem formados, Dark e Light com as mesmas chaves). Não há como saber o quanto se parecem com os ~1850 originais.
- **Aceite:** `dotnet test NotebookDoctor.sln -c Release` roda a suíte completa, também com `-p:StoreBuild=true`.

---

## E2 — Pacote Store pronto

| # | Tarefa | Critério de aceite |
|---|---|---|
| E2.1 | Reempacotar com `empacotar-msix.ps1` usando Publisher ID e nome de pacote reais | `AppxManifest.xml` sem `REPLACE_WITH_...`; `checar-prontidao-release.ps1` sem o aviso de placeholder |
| E2.2 | Rodar o Windows App Certification Kit (WACK) nos MSIX x64 e arm64 | Relatório sem falhas |
| E2.3 | Instalar o MSIX em VM limpa Windows 10 22H2 e Windows 11 | Instala, abre, funciona e desinstala sem resíduos |
| E2.4 | Migração de dados entre edições | Gravação em `%LOCALAPPDATA%` é virtualizada em MSIX; garantir importação do backup de preferências e aviso na primeira execução |
| E2.5 | Revisar as 3 listagens | Nenhuma promessa de recurso desativado na Store (WinGet, drivers por Windows Update, registro, winapp2) |
| E2.6 | Substituir screenshots antigas | Existem dois conjuntos em `packaging/store/vitrine`; usar só o conjunto atual (1920×1080), nos 3 idiomas |
| E2.7 | Revisar `runFullTrust` e as notas de certificação | Texto conferido contra o que a edição Store realmente faz |
| E2.8 | Decidir os cortes de risco alto na v1.1 Store | Apagar de vez em unidade inteira, recuperação NTFS própria e limpeza de navegador só entram se aprovados na E1.2 |

---

## E3 — Simplificação da interface

**Objetivo:** reduzir carga cognitiva sem remover função.

- **E3.1 Modo Simples e Avançado:** simples mostra Painel, Limpeza, Inicialização e Histórico; as demais abas e janelas ficam em "Ferramentas avançadas". Preferência salva e incluída no backup de preferências.
  - **Andamento:** feito o modo Simples/Avançado (padrão Avançado, para não surpreender quem já usa): regra em `AppTabs.VisibleInMode` (testada), opção em Configurações, itens do menu recolhidos no Simples (Configurações permanece, para poder voltar), textos en/es. Ponto de acesso feito: botão "Ferramentas avançadas" no Painel (só no Simples) volta ao modo Avançado. Falta: validar visualmente com 3 pessoas de fora. 274 testes passando.
- **E3.2 Atalho para a pergunta comum:** botão "Meu notebook está lento" no Painel, que por enquanto leva ao diagnóstico atual (o assistente completo é o N1 da E6). **Feito (01/12/2026):** botão `SlowBtn` no Painel; compilado e suíte verde.
- **E3.3 Texto de uma linha por ferramenta:** cada janela diz "o que isto faz por mim" com evidência, conforme o [explainability-contract.md](explainability-contract.md).
- **Aceite:** teste com 3 pessoas fora do projeto; cada uma resolve "limpar o notebook" e "ver o que deixa lento" sem ajuda. Telas conferidas nos 3 idiomas e nos temas claro, escuro e alto contraste.

---

## E4 — Funções de baixo esforço

### E4.1 N3 — Prontidão para Windows 11
- **Lê:** TPM, Secure Boot, arquitetura, RAM, espaço livre, CPU e versão atual do Windows. Reaproveita a leitura da aba Sistema.
- **Mostra:** "compatível", "não compatível" ou "incerto", com o motivo e o que fazer. Para Windows 10, explica o estado do suporte.
- **Regras:** só leitura, sem baixar nada, sem atualizar o Windows, sem engenharia reversa; usa apenas requisitos publicados pela Microsoft.
- **Aceite:** testes no Core com cenários (sem TPM, TPM 1.2, Secure Boot desligado, CPU antiga); resultado "incerto" quando faltar dado, nunca falso positivo de compatibilidade.
- **Progresso (01/12/2026): lógica do Core e seção na aba Sistema concluídas.** `Win11Readiness.cs` + 13 testes (suíte 257). Decisão: a lista de processadores aceitos não é verificada offline, então num Windows 10 o melhor resultado é "incerto" com ressalva explícita; "compatível" só quando já está no Windows 11. Seção "Pronto para o Windows 11?" ligada à aba Sistema (suíte 274). Falta: validar em PC real.

### E4.2 N4 — Perfis automáticos por contexto
- **Regras iniciais:** app de chamada aberto → perfil Reunião; tirar da tomada → Bateria; plugar → Desempenho.
- **Controle:** desligado por padrão, com aviso ao ativar; cada troca vai para Ações com Desfazer; respeita o modo simulação e o horário silencioso.
- **Aceite:** não alterna em loop (histerese mínima de 60 s); teste unitário das regras no Core; desligar restaura o perfil anterior.
- **Progresso (01/12/2026): lógica do Core e integração concluídas.** `AutoProfiler.cs` + 14 testes (suíte 271, normal e Store). Cobre: desligado por padrão, 60 s estáveis antes de trocar, sem loop, horário silencioso, simulação sinalizada e restauração do perfil anterior ao desligar. Integrado: opção `AutoProfile` em Configurações > Perfis (desligada por padrão), `AutoProfileTick` a cada snapshot, "app de chamada" = câmera/microfone em uso (`Host.InCall`), troca via `ApplyProfileAsync` com registro em Ações e notificação, simulação só registra, desligar restaura o perfil anterior. Desfazer dedicado concluído: a troca automática grava em Ações o perfil anterior e o Desfazer o restaura e desliga o perfil automático (o plano de energia tem o próprio Desfazer). Falta: validar em PC real.

---

## E5 — Lançamento v1.1

| # | Tarefa | Critério de aceite |
|---|---|---|
| E5.1 | Build RC1 e smoke tests em Windows 10 e 11 (T7–T8 do plano anterior) | 100% das telas abrem; sem crash em 30 min de uso |
| E5.2 | Congelar versão e atualizar Novidades, README e MELHORIAS | Documentação coerente com o que foi entregue |
| E5.3 | Preencher o Partner Center (propriedades, IARC, listagens, notas de certificação) com [questionario-iarc-e-certificacao.md](../../packaging/store/vitrine/questionario-iarc-e-certificacao.md) | Submissão enviada |
| E5.4 | Acompanhar a certificação e tratar eventual rodada de correção | Aprovado, ou lista de pendências respondida em até 2 dias úteis |
| E5.5 | Publicar, monitorar avaliações e falhas relatadas | Primeiro relatório de feedback em 7 dias |

**Critérios para publicar:** E1.2, E2.2 e E2.3 sem pendência crítica; URLs públicas; nenhum bloqueio do verificador de prontidão.

---

## E6 — Evolução v1.2 e v1.3

### v1.2 (março–abril de 2027)
| Função | Resumo | Observação de projeto |
|---|---|---|
| **N1** Assistente "Meu PC está lento" | Fluxo guiado: diagnóstico, causa, correção segura em simulação e antes/depois | Reaproveita diagnóstico, `ImpactComparison` e Ações |
| **N2** "O que mudou?" | Liga a piora a instalação, atualização, driver ou item de inicialização recente | Usa a linha de tempo e o histórico existentes; mostrar confiança, nunca certeza |
| **N6** Segurança básica | BitLocker/criptografia, cópia da chave de recuperação, Windows Hello, backup, Defender | Só leitura; orienta, não altera |
| **N7** Pré-checagem de atualização | Espaço, bateria, drivers com erro, reinício pendente | Reaproveita alertas do A22 e A23 |

### v1.3 (maio–junho de 2027)
**N5** liberar espaço por meta, **N8** tendência térmica, **N9** pacote de ajuda para terceiros, **N10** Wi-Fi com histórico, **N11** piloto automático em três níveis. Em paralelo, liberar gradualmente as ferramentas de risco alto na Store, uma por vez e só após QA.

**Regra de entrada de cada função nova:** especificação curta com evidência, risco e reversão; testes no Core; estado "validado em Windows real" antes de entrar na Store; revisão das notas de certificação.

---

## Cronograma

```
DEZ 2026   E0 ........ decisões, identidade, URLs      (1–8)
           E1 ........ início: carga sintética, VM      (1–31)
JAN 2027   E1 ........ QA destrutivo, acessibilidade    (até 15)
           E2 ........ WACK, reempacotar, listagens     (5–20)
           E3 / E4 ... modo simples, N3, N4             (12 jan – 6 fev)
FEV 2027   E5 ........ RC1, smoke tests, submissão      (9–20)
MAR–JUN    E6 ........ v1.2 e v1.3
```

## Cortes permitidos (se o prazo apertar)

1. Adiar E3 e E4 para a v1.2: a Store não depende deles.
2. Retirar da v1.1 Store qualquer ferramenta de risco alto que não passou na E1.2.
3. Nunca cortar: E0, E1.2 (desinstalador, navegadores, registro), E2.2 (WACK) e E2.3 (instalação limpa).

## Riscos

| ID | Risco | Mitigação |
|---|---|---|
| E-R1 | Máquina Windows de teste indisponível | Agendar VM em E0.6; sem ela, E1 e E5 não avançam |
| E-R2 | Reprovação na certificação por `runFullTrust` ou por "limpador" | Notas de certificação prontas; cortes de risco na E2.8 |
| E-R3 | Perda de dados do usuário ao migrar da edição direta para a Store | E2.4: importação do backup e aviso na primeira execução |
| E-R4 | Escopo crescer durante a E3 e E4 | Itens fixos neste plano; qualquer adição vai para a E6 |
| E-R5 | Falso positivo em alerta ou diagnóstico | E1.1 com carga sintética e uso real de 24 h |
| E-R6 | Site da Klivfy fora do ar na hora da submissão | E0.4 antes de qualquer envio; reconfirmar na véspera |

## Próximas ações (esta semana)

1. @klivfy: confirmar D1–D3 e D6 (E0.1 e E0.2).
2. @klivfy: reservar o nome no Partner Center e fornecer Publisher ID e nome do pacote (E0.3).
3. @klivfy: publicar ou reconfirmar as URLs de `klivfy.com` (E0.4).
4. Equipe técnica: iniciar E1.6 (suíte de testes) e E1.1 (gerador de carga), que não dependem de decisão.
5. Agendar a VM de teste (E0.6).
