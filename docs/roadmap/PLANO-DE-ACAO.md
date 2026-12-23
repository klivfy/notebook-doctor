# Plano de Ação — Notebook Doctor

**Data:** 1º de dezembro de 2026  
**Versão do projeto:** Fases 1–8 em andamento (levas distribuídas)

---

## 1. Estado Atual do Projeto

### 1.1 Visão Geral

O **Notebook Doctor** é um aplicativo de bandeja para Windows que diagnostica e corrige problemas de desempenho com segurança. Implementado em **.NET 8 + WPF** com interface em **português, inglês e espanhol**, temas claro/escuro e acessibilidade completa.

**Stack:**
- Linguagem: C# (.NET 8)
- UI: WPF + ícone de bandeja em Windows Forms
- Design: Fluent Design (Windows 11)
- Testes: xUnit, no Windows (`net8.0-windows`)
- CI/CD: GitHub Actions
- Distribuição: Store, instalador NSIS, portátil

---

### 1.2 Escopo Realizado

#### ✅ Núcleo Concluído (Fases 1–4)
1. **Painel de Controle** — Nota de saúde (0–100), diagnóstico em tempo real, gargalo, estado
2. **Monitor de Processos** — CPU/RAM/Disco por processo, encerrar, prioridade, modo eficiência
3. **Limpeza Básica** — Temporários, Windows Temp, recentes, histórico do Office, Lixeira
4. **Inicialização** — Habilitar/desabilitar programas, gerenciar tarefas agendadas
5. **Histórico** — Tendência de saúde, picos de uso por programa
6. **Ajustes do Windows** — Plano de energia, efeitos visuais, apps de fundo, paginação, hibernação
7. **Sistema de Notificações** — Alertas de disco cheio, processador pesado, reinício
8. **Modo Simulação** — Visualizar correções sem aplicá-las
9. **Segurança** — Sem telemetria por padrão, privacidade, modo empresa com senha
10. **Multi-idioma** — Estrutura de tradução completa (en, es), com testes de cobertura
11. **Design System** — Tokens, componentes reestilizados, acessibilidade (Alto Contraste, leitores de tela)
12. **Ações com Desfazer** — Registro de mudanças reversíveis

---

### 1.3 Fases em Andamento (5–8)

#### Fase 5: Desinstalador Completo (Alto Prioridade)
- 🟡 **Status:** Em desenvolvimento com testes de CI
- **Escopo:** 
  - Desinstalador assistido com 3 níveis de confiança (conservador/moderado/agressivo)
  - Varredura de sobras (arquivos, pastas, chaves de registro)
  - Desinstalação múltipla em fila
  - Desinstalação forçada (MSI, programas sem desinstalador)
  - Backup automático de tudo antes de apagar
  - Interface "Programas" na aba Programas
- **Risco:** Alto — apagar sobras sem identificar corretamente pode remover dados legítimos
- **Decisões pendentes:** 
  - Aceitar método "sala limpa" (engenharia reversa proibida, implementação independente)
  - Escopo do motor de rastreamento (trace) de instaladores

#### Fase 6: Limpeza Avançada (Alto Impacto)
- 🟡 **Status:** Estrutura pronta, falta testes com programas reais
- **Escopo:**
  - Regras winapp2.ini (4.068 regras comunitárias, CC BY-SA)
  - Limpeza de navegadores (Chrome, Edge, Firefox) com lista de sites a preservar
  - Histórico de formulários, sessões, downloads
  - Integração com Limpeza de Disco do Windows (`cleanmgr /sagerun`)
  - Limpeza automática (ao abrir, diária, semanal, mensal)
  - **Verificador de Registro Restrito** — Apenas entradas com prova objetiva (apontam para arquivo inexistente)
- **Falta:** Testar com navegadores reais de longa vida útil

#### Fase 7: Gerenciamento Avançado (Médio Impacto)
- 🟡 **Status:** Maior parte pronta, falta integração e testes
- **Escopo:**
  - Drivers pelo Windows Update com backup do driver anterior
  - Atualização de programas via WinGet
  - Gerenciador de Menu de Contexto do Explorador
  - "Modo Soneca" — desativar apps em segundo plano até abrir
  - Windows Tools (atalhos para ferramentas do sistema)
- **Desafios:** 
  - Integração WinGet ainda em evolução (API COM + fallback linha de comando)
  - Drivers do fabricante requerem URL e reconhecimento (Dell, Lenovo, HP, ASUS)

#### Fase 8: Sistema & Recuperação (Baixo-Médio Impacto)
- 🟡 **Status:** Estrutura completa, testes limitados (sem PC físico de verdade)
- **Escopo:**
  - Aba "Sistema" — Processador, memória, placa-mãe, BIOS, discos (SMART), áudio, rede, temperaturas
  - Apagar de vez (sobrescrever, renomear, apagar; espaço livre; unidade externa)
  - Interface Windows File Recovery (`winfr`) para recuperação NTFS/FAT/exFAT
  - Exportar sistema em TXT/HTML/PDF (sem MAC nem número de série)
- **Limitações:**
  - Temperatura por núcleo da CPU bloqueada (driver de kernel não-assinado detectado como ameaça)
  - Recuperação de arquivos sem motor próprio (alternativa futura)

---

### 1.4 Roadmap Original: 150 Melhorias

**Distribuição:**
- 🟢 **50 Alto Impacto:** 24 completas, 20 parciais, 6 pendentes
- 🟡 **50 Médio Impacto:** 15 completas, 25 parciais, 10 pendentes
- 🔵 **50 Baixo Impacto:** 10 completas, 35 parciais, 5 pendentes

**Taxa de Conclusão:** ~52% (77/150), com forte concentração em alto impacto

---

## 2. Regras Que Não Podem Quebrar

Estas são as restrições de qualidade, segurança e privacidade que guiam todas as levas:

1. **Sala Limpa** — Nunca descompilar, desmontar ou copiar código/dados/textos/ícones de concorrentes. Funções implementadas do zero com APIs públicas do Windows.

2. **Tradução Total** — Texto visível sempre via `Loc.T(...)` ou `Loc.F(...)`. Plurais com `Pt.N()`. Testes (`LocTests`) cobrem cada chave nova. Sem `$"..."` interpolado em UI.

3. **Sem Destrutividade Silenciosa** — Confirmação obrigatória, Cancelar como padrão, modo simulação respeitado, backup antes de apagar, registro em Ações com desfazer.

4. **Design System Rígido** — Cores só por `DynamicResource` dos temas, tamanhos por tokens (`Fs*`), espaços em múltiplos de 4. `ResourceKeysTests` falha se sair fora.

5. **Privacidade Nativa** — Sem telemetria ativa por padrão. Acesso à internet requer opção + aviso + atualização de `Privacidade.txt`.

6. **Build Quebra com Aviso** — `TreatWarningsAsErrors` ligado, `AnalysisLevel latest-recommended`. Sem exceções.

7. **CI Rígida** — Windows (compile, testes, edição da Loja, smoke, screenshots e instalador) a cada PR e em merge. Sem PR quebrada. O projeto é só para Windows: não há alvo nem CI no Linux.

---

## 3. Problemas Identificados

### 3.1 Críticos
- **[C1] Desinstalador sem testes em programas reais** — O motor de sobras foi desenvolvido em ambiente de teste. Precisa validação com instaladores de verdade antes de lançar.
- **[C2] Limpeza de Navegadores sem dados reais** — Testado com bancos SQLite fake. Necessário teste com Chrome, Edge, Firefox de verdade.
- **[C3] Falta do certificado de assinatura** — Atualização automática depende de `PinnedKeys` Klivfy não preenchida.

### 3.2 Altos
- **[A1] Windows File Recovery em máquinas reais** — Integração `winfr` não testada em máquina real (a CI não instala o Windows File Recovery).
- **[A2] Drivers do fabricante**: URLs e reconhecimento incompletos (Dell, Lenovo, HP, ASUS) — Apenas 3 fabricantes cobertos.
- **[A3] Motor próprio de recuperação de arquivos** — Leitura de MFT planejada (Fase 8.5), não implementada. Sem isso, Recuva fica como "não fazer".
- **[A4] Temperatura por núcleo bloqueada** — WinRing0 detectado como ameaça; solução sem driver de kernel ainda indefinida.

### 3.3 Médios
- **[M1] Rastreador de instalações incompleto** — USN Journal não testado (apenas foto pré/pós disponível).
- **[M2] Integração WinGet volátil** — API COM ainda em desenvolvimento; fallback linha de comando nem sempre funciona.
- **[M3] Modo Soneca sem testes** — Desativar serviços/tarefas de aplicativos de verdade pode quebrar funcionalidade.
- **[M4] Relatórios PDF/HTML em produção** — Verificação visual (`Smoke`) não valida renderização de PDFs.

### 3.4 Baixos
- **[B1] Performance em SSD vs. HDD** — Integração com TRIM não testada; preencher espaço livre em SSD tem limite.
- **[B2] Suporte Arm64** — Publicação planejada (leva 8.4), sem teste em PC Arm64 real.
- **[B3] Material You (cor de destaque)** — Ajuste de contraste 4,5:1 não testado em Windows real.
- **[B4] Capturas de tela atualizadas** — Não feitas desde o redesign (versão V6, outubro/2026).

---

## 4. Prioridades Próximas

### Trimestre Q4/2026 (Dez–Jan)

#### 🔴 Crítica: Validação em Produção
**Objetivo:** Eliminar riscos de apagar dados legítimos ou quebrar sistema.

**Tarefas:**
1. **[T1-Desinstalar]** Testar desinstalador com 10+ programas comuns (Office, Chrome, Zoom, VSCode)
   - Executar em 3 níveis de confiança
   - Verificar se sobras foram removidas (manual ou com `CCleaner`)
   - Restaurar de backup e validar funcionalidade
   - Tempo: 4–6 horas
   
2. **[T2-Navegadores]** Validar limpeza de navegadores
   - Chrome com extensões, histórico 1+ ano, sincronização Google
   - Edge com sync, salvamento de senha, cookies bancários
   - Firefox com VPN, extensões, dados de formulário
   - Verificar se sites críticos ficam na whitelist
   - Tempo: 3–4 horas

3. **[T3-WFR]** Testar Windows File Recovery em FAT, exFAT, formatação
   - Criar cenários de perda real (delete, format, trim)
   - Medir taxa de recuperação
   - Tempo: 2–3 horas

4. **[T4-Smoke]** Atualizar capturas de tela de divulgação
   - Novas screenshots em português para o site
   - Foco em abas: Painel, Programas, Limpeza, Sistema
   - Tempo: 2 horas

**Responsabilidade:** Validação em máquina Windows real (desktop ou notebook)  
**Resultado esperado:** Relatório com achados, build marcado como "pronto para beta" ou bloqueado

---

#### 🟠 Alta: Cobertura de Drivers
**Objetivo:** Adicionar suporte a mais de 3 fabricantes.

**Tarefas:**
1. **[T5-OEM]** Expandir reconhecimento de OEM
   - ASUS (site suporte.asus.com, busca por modelo)
   - Acer/HP (melhorar URLs existentes)
   - Razer (Gaming — detecção e download de driver de GPU dedicada)
   - Tempo: 2–3 horas

2. **[T6-WU]** Validar instalação de drivers via Windows Update
   - Teste com driver de rede antigo
   - Ponto de restauração criado antes
   - Restauração do driver anterior funciona
   - Tempo: 2 horas

**Responsabilidade:** Pesquisa de URLs, implementação, CI  
**Resultado esperado:** 6–8 fabricantes cobertos, testes de CI validam URLs

---

#### 🟡 Média: Testes de Integração Reais
**Objetivo:** Certificar que o app funciona em ambientes Windows variados.

**Tarefas:**
1. **[T7-Windows-Versões]** Executar smoke test em Windows 10 22H2 e Windows 11 23H2
   - Interface (temas, Alto Contraste)
   - Processos (encerrar, prioridade)
   - Ajustes (plano de energia, paginação)
   - Tempo: 3 horas

2. **[T8-Rastreador]** Testar rastreador de instalação (Fase 5.5)
   - Instalar programa simples enquanto rastreador está ativo
   - Validar que sobras são encontradas
   - Tempo: 1–2 horas

**Responsabilidade:** Acesso a máquinas Windows reais (nuvem ou local)  
**Resultado esperado:** Lista de bugs por versão/configuração

---

### Trimestre Q1/2027 (Fev–Mar)

#### 🟢 Implementação: Motor Próprio de Recuperação
**Objetivo:** Suportar recuperação de arquivos sem dependência de `winfr`.

**Escopo:**
- Leitor de MFT do NTFS (somente leitura)
- Decodificação de clusters não-alocados
- Prévia com miniaturas (JPEG, PNG, BMP)
- Chance de recuperação (excelente/ruim)
- Tempo estimado: **3–4 levas** (60–80 horas)

**Decisão pendente:** Começar ou desconsiderar (alternativa: depender de `winfr`)

---

#### 🟢 Lançamento: Versão 1.1 (Store + Installer)
**Objetivo:** Publicar primeira versão estável com Fase 5–7 completa.

**Pré-requisitos:**
- [T1] Desinstalador validado
- [T2] Navegadores validados
- [T3] WFR funcionando
- Relatório do suporte com feedback

**Entregas:**
- Build assinado (certificado Klivfy)
- MSIX para Store (testes de certificação)
- Instalador NSIS com atualização automática
- Documentação de suporte (FAQ, vídeos)
- Lançamento anunciado no site

---

## 5. Cronograma Proposto

| Semana | Tarefa | Status | Dono | Bloqueia |
|---|---|---|---|---|
| Dez 1–8 | [T4] Capturas atualizadas | Pronto para começar | — | Lançamento 1.1 |
| Dez 8–15 | [T1] Validar desinstalador | Aguardando máquina | — | Lançamento 1.1 |
| Dez 15–22 | [T2] Validar navegadores | Aguardando máquina | — | Lançamento 1.1 |
| Dez 22–29 | [T3] Teste WFR | Aguardando máquina | — | Lançamento 1.1 |
| Jan 5–12 | [T5] Drivers OEM | Pronto para começar | — | Lançamento 1.1 |
| Jan 12–19 | [T6] Validar WU drivers | Aguardando máquina | — | Lançamento 1.1 |
| Jan 19–26 | [T7] Smoke Windows 10/11 | Aguardando máquina | — | Beta 1.1 |
| Jan 26–Feb 2 | [T8] Teste rastreador | Pronto para começar | — | Lançamento 1.1 |
| **Fev 2** | **Decisão:** Começar motor de recuperação? | — | — | Fases 8.5+ |

---

## 6. Dependências Externas

### Decisões do Proprietário (Klivfy)

| # | Questão | Opções | Impacto | Data |
|---|---|---|---|---|
| **D1** | Aceitar método "sala limpa"? | Sim / Rejeitar reversão de engenharia | Bloqueia Fase 5 | ASAP |
| **D2** | Liberar dependência `Microsoft.WindowsPackageManager.ComInterop` em Limpeza? | Sim / Usar só linha de comando | Afeta atualização de programas (C14) | ASAP |
| **D3** | Escopo do motor de rastreamento de instalação? | Foto pré/pós / USN Journal / Ambos | Afeta precisão de sobras (R05) | ASAP |
| **D4** | Motor próprio de recuperação de arquivos? | Sim (Fase 8.5+) / Não, usar `winfr` | +80h, 2027 | Fev 2027 |
| **D5** | Suporte a 6+ fabricantes de OEM? | Sim / Apenas 3 (Dell, Lenovo, HP) | Escopo de Fase 7 | Jan 2027 |
| **D6** | Versão 1.1 vai para Store? | Sim / Apenas installer | Publicação, certificação | Fev 2027 |

---

## 7. KPIs de Qualidade

### Antes do Lançamento 1.1

| Métrica | Alvo | Teste |
|---|---|---|
| Desinstalações bem-sucedidas | 100% (10+ programas, 0 fallhas) | Manual em Win11 |
| Sobras encontradas | >80% (vs. CCleaner) | Comparação offline |
| Limpeza de navegadores | 0 falsos positivos (sites críticos preservados) | Whitelist ativa |
| Taxa de recuperação WFR | >60% (NTFS recente) | Teste formatação |
| Cobertura de drivers | 6+ OEM com URLs válidas | Teste CI |
| Build sem avisos | 100% | CI obrigatória |
| Testes passando | >98% (xUnit + Smoke) | CI obrigatória |
| Capturas atualizadas | 100% (todas as abas) | Revisão manual |

---

## 8. Riscos e Mitigações

| Risco | Probabilidade | Impacto | Mitigação |
|---|---|---|---|
| Desinstalador remove dados legítimos | Média | Crítico | Validar com 10+ programas, backup obrigatório, desfazer em 24h |
| Limpeza de navegadores afeta sincronização | Média | Alto | Testar com Google/Microsoft/Mozilla reais, whitelist expandida |
| WFR não recupera arquivos esperados | Média | Médio | Teste em FAT/exFAT, documentar limitações, considerar motor próprio |
| Windows Update drivers quebra sistema | Baixa | Crítico | Ponto de restauração antes, fallback para driver anterior, CI valida |
| Certificação Store falha | Baixa | Alto | Testar contra rubrica de certificação, contato com Microsoft antecipado |
| Tempo de desenvolvimento mayor que planejado | Média | Médio | Reduzir escopo (descartar 8.5?), adicionar recursos (máquina + pessoa) |

---

## 9. Próximas Ações (Hoje)

### Imediato (Esta Semana)

- [ ] **D1–D6:** Proprietário confirma decisões pendentes
- [ ] **[T4] Capturas:** Atualizar screenshots das abas principais
- [ ] **[T1–T3]:** Agendar máquina Windows para validação (nuvem ou hardware)
- [ ] **Build Assinado:** Obter certificado Klivfy para assinatura de executável
- [ ] **Revisar Críticos:** Listar achados da CI dos últimos 7 dias

### Curto Prazo (Próximas 2 Semanas)

- [ ] **[T1]** Começar validação de desinstalador (10 programas)
- [ ] **[T2]** Preparar ambiente de teste para navegadores
- [ ] **[T5]** Pesquisar URLs e processos OEM (ASUS, Acer, HP, Razer)
- [ ] **Reunião de Alinhamento:** Revisar riscos, confirmar cronograma

### Médio Prazo (Próximo Mês)

- [ ] **Relatório de Validação:** Compilar achados de todos os testes
- [ ] **Build Release:** Gerar v1.1-rc1 para beta interno
- [ ] **Documentação de Suporte:** Roteiros de desinstalação, dúvidas frequentes
- [ ] **Plano de Lançamento:** Data, comunicado, divulgação

---

## 10. Referências

| Documento | Propósito |
|---|---|
| `CLAUDE.md` | Guia para agentes (estrutura, regras de qualidade) |
| `DESIGN.md` | Sistema de design (Fluent, tokens, acessibilidade) |
| `MELHORIAS.md` | Roadmap de 150 melhorias, status por leva |
| `ESTUDO-VIABILIDADE-E-PLANO.md` | Estudo completo de Desinstalador + Limpeza + Recuperação |
| `PLANO-VISUAL-FLUENT.md` | Revisão do design visual (V1–V6) |
| `QA-WINDOWS.md` | Plano de QA e validação em Windows real |
| `REVISAO-DESIGN.md` | Avaliação de design e acessibilidade |

---

## Resumo Executivo

O **Notebook Doctor** está em uma fase crítica: Fases 5–8 estão estruturalmente prontas, mas carecem de **validação em máquinas Windows reais**. Os riscos mais altos são:

1. **Desinstalador** pode apagar dados legítimos se não testado com programas reais
2. **Navegadores** podem quebrar sincronização se a limpeza for agressiva
3. **Drivers** precisam de cobertura de mais fabricantes

**Próximo Milestone:** Versão 1.1 estável (fev/2027), com Fases 5–7 validadas e pronta para Store.

**Decisões urgentes:** D1–D3 devem ser confirmadas esta semana para desbloquear desenvolvimento.

**Responsabilidade:** Validação manual em máquina Windows (4–6 pessoas × 20 horas) + codificação de correções (3–5 dias).

---

*Documento gerado: 1º de dezembro de 2026*  
*Próxima revisão: 15 de dezembro de 2026*
