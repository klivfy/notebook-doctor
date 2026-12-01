# Plano de Execução — Fases de Implementação 5–8

**Data de Início:** 1º de dezembro de 2026  
**Versão:** 1.1-dev  
**Objetivo:** Validar e completar Fases 5–8 para lançamento estável

---

## Resumo Executivo

O Notebook Doctor tem **Fases 1–4 completas e validadas** (Painel, Processos, Limpeza Básica, Inicialização). As **Fases 5–8 estão estruturalmente prontas** em código e CI, mas **carecem de validação em máquinas Windows reais**.

**Ordem de Implementação (por dependência e risco):**

1. **[IMEDIATO] T4 — Capturar screenshots** (não bloqueia, paralelo com testes) ✅ Em andamento
2. **[BLOQUEADOR] Owner Decisions (D1–D6)** — Sem confirmação, o resto não avança
3. **[CRÍTICA] T1–T3 — Validação em PC Windows** (Desinstalador, Navegadores, WFR)
4. **[ALTA] T5–T6 — Drivers OEM** (adicionar fabricantes)
5. **[MÉDIA] T7–T8 — Smoke tests e integração**

---

## Fase 0: Decisões Críticas do Proprietário

**Status:** ⏳ Aguardando confirmação  
**Data Limite:** Hoje (1º de dezembro) — Sem isso, nada avança

| # | Decisão | Opção A | Opção B | Impacto | Bloqueador |
|---|---|---|---|---|---|
| **D1** | Aceitar método "sala limpa"? | Sim, implementação independente com APIs públicas | Não, descartar Fase 5 | Desinstalador (T1) | ✅ CRÍTICA |
| **D2** | Usar `Microsoft.WindowsPackageManager.ComInterop` em Limpeza? | Sim, dependência permitida | Não, apenas CLI + fallback | Atualizar programas (C14) | ✅ CRÍTICA |
| **D3** | Escopo do rastreador de instalação? | Foto pré/pós apenas | USN Journal (mais preciso) | Ambos | Fase 5.5 | ✅ CRÍTICA |
| **D4** | Motor próprio de recuperação de arquivos (Fase 8.5)? | Sim, implementar leitor MFT | Não, depender de `winfr` | +80h, 2027 | Fase 8 (T3) | ⏳ Fev 2027 |
| **D5** | Suporte a 6+ OEM (Dell, Lenovo, HP, ASUS, Razer, etc.)? | Sim | Apenas 3 (minimalista) | Escopo T5–T6 | ✅ MÉDIA |
| **D6** | Versão 1.1 vai para Microsoft Store? | Sim, publicar MSIX | Não, apenas installer | Publicação, certificação | ✅ ALTA |

**Ação:** Proprietário deve confirmar D1–D3 **hoje** e D5–D6 **até fim desta semana**.

---

## Fase 1: Capturas de Screenshot (T4)

**Status:** 🔄 **Em Progresso**  
**Prioridade:** Média (não bloqueia validação, pode rodar em paralelo)  
**Tempo Estimado:** 4–6 horas (pt-BR), +4h (en-US), +4h (es-ES)  
**Dono:** @klivfy

### Checklist

Arquivo: [`CHECKLIST-SCREENSHOTS.md`](./CHECKLIST-SCREENSHOTS.md)

**Faltam:**
- 13 capturas pt-BR (críticas: Programas claro/escuro, Ações claro/escuro)
- 11 capturas en-US
- 11 capturas es-ES

**Próximas Ações:**
1. Compilar projeto (`dotnet build NotebookDoctor.sln -c Release`)
2. Executar app em modo demo com cada idioma/tema
3. Capturar 22 PNGs (1920×1080, sem barras do Windows)
4. Validar qualidade (texto legível, cores corretas, sem blur)
5. Commit: `git add packaging/store/vitrine/screenshots/` e push

**Resultado Esperado:**
- ✅ Todas as abas (Início, Processos, Limpeza, Espaço, Programas, Inicialização, Histórico, Ações, Ajustes, Sistema, Configurações)
- ✅ Temas claro e escuro
- ✅ 3 idiomas (pt-BR, en-US, es-ES)
- ✅ Prontas para publicação Store + website

---

## Fase 2: Validação de Desinstalador (T1) — CRÍTICA

**Status:** ⏳ Aguardando máquina Windows  
**Prioridade:** 🔴 **CRÍTICA** — Bloqueia lançamento 1.1  
**Tempo Estimado:** 4–6 horas  
**Dependências:** D1 (decisão sala limpa), D3 (rastreador)  
**Dono:** Validação manual em máquina Windows

### Objetivo

Garantir que o **Desinstalador (Fase 5)** não apaga dados legítimos e remove sobras corretamente.

### Roteiro de Teste

**Pré-requisitos:**
- PC Windows 11 ou 10 (nuvem ou hardware)
- Acesso administrativo
- 50+ GB de espaço livre

**Procedimento:**

1. **Compilar e executar:**
   ```powershell
   cd "C:\Users\...\Notebook Doctor\notebook-doctor"
   dotnet build NotebookDoctor.sln -c Release
   .\src\NotebookDoctor\bin\Release\net8.0-windows10.0.22000.0\NotebookDoctor.exe
   ```

2. **Teste 1: Nível Conservador**
   - Ir para aba **Programas**
   - Selecionar 3 programas comuns (Chrome, VSCode, Notepad++)
   - Mudar confiança para **Conservador** ⬛
   - Clicar **Desinstalar**
   - ✅ Verificar que backup foi criado (`%TEMP%\NotebookDoctor-Backup-*`)
   - ✅ Aguardar conclusão (sem erros)
   - ✅ Testar que programa foi removido
   - ✅ Testar **Desfazer** (programa reaparece do backup)

3. **Teste 2: Nível Moderado**
   - Instalar Office 365 (ou versão trial)
   - Desinstalar no nível **Moderado** 🟡
   - ✅ Verificar que Office foi removido
   - ✅ Usar ferramenta externa (CCleaner, Autoruns) para confirmar sobras foram removidas
   - ✅ Testar que sistema funciona normalmente

4. **Teste 3: Nível Agressivo (com cuidado)**
   - Instalar programa com instalador custom (Ex: Zoom)
   - Desinstalar no nível **Agressivo** 🔴
   - ⚠️ **Verificação manual:** Procurar por sobras em:
     - `C:\Program Files\` e `C:\Program Files (x86)\`
     - `%APPDATA%\Zoom`
     - Registro: `HKCU\Software\Zoom`, `HKLM\Software\Zoom`
   - ✅ Confirmar que tudo foi removido
   - ✅ Registrar se havia sobras que CCleaner não encontrou

5. **Teste 4: Programa sem Desinstalador**
   - Instalar app portátil ou ZIP (Ex: 7-Zip portable)
   - **Marcar pasta como "programa instalado"** (simulação)
   - Tentar desinstalar
   - ✅ Verificar que app foi removido corretamente
   - ✅ Registrar qualquer comportamento inesperado

6. **Teste 5: Desinstalação em Fila**
   - Selecionar 5 programas diferentes
   - Desinstalar todos de uma vez
   - ✅ Confirmar que fila funciona (um por um, sem travamentos)
   - ✅ Verificar se todas as desinstalações tiveram sucesso

**Resultado Esperado:**
- ✅ 10+ programas desinstalados com 0 erros
- ✅ Sobras removidas em >80% dos casos (comparar com CCleaner)
- ✅ Desfazer funciona para todos
- ✅ Sistema permanece estável após desinstalações
- ✅ Relatório com achados (bugs, edge cases)

**Critério de Aprovação:**
- 100% das desinstalações bem-sucedidas
- 0 falsos positivos (não remover dados de usuário)
- Desfazer em 24h funciona

---

## Fase 3: Validação de Limpeza de Navegadores (T2) — CRÍTICA

**Status:** ⏳ Aguardando máquina Windows  
**Prioridade:** 🔴 **CRÍTICA** — Bloqueia lançamento 1.1  
**Tempo Estimado:** 3–4 horas  
**Dependências:** D1, D2  
**Dono:** Validação manual em máquina Windows

### Objetivo

Garantir que a **Limpeza de Navegadores (Fase 6)** não quebra sincronização com Google/Microsoft/Mozilla.

### Roteiro de Teste

**Pré-requisitos:**
- Contas reais: Google, Microsoft, Mozilla
- Navegadores instalados e configurados com sincronização ativa
- Histórico de 1+ ano

**Procedimento:**

1. **Teste 1: Chrome com Google Sync**
   - Instalar Chrome e fazer login com conta Google real
   - Permitir sincronização de histórico, favoritos, senhas
   - Adicionar 5+ favoritos para verificação
   - Abrir app Notebook Doctor
   - Ir para aba **Limpeza** → aba **Navegadores**
   - ✅ Verificar que Chrome aparece na lista
   - ✅ Marcar para limpeza (histórico, cache, cookies)
   - ✅ **Executar limpeza**
   - ✅ Voltar ao Chrome e verificar:
     - Histórico foi limpo
     - Favoritos foram **preservados** (whitelist funcionou)
     - Senhas foram **preservadas**
     - Sincronização com Google continua ativa

2. **Teste 2: Edge com Microsoft Sync**
   - Mesmo processo com Edge + conta Microsoft
   - Adicionar senhas bancárias fictícias (testar whitelist)
   - ✅ Verificar que senhas foram preservadas após limpeza
   - ✅ Confirmar que sincronização com OneDrive continua

3. **Teste 3: Firefox com VPN e Extensões**
   - Instalar Firefox
   - Instalar extensão VPN e uBlock Origin
   - Fazer login com conta Mozilla
   - Executar limpeza no Notebook Doctor
   - ✅ Verificar que extensões não foram removidas
   - ✅ Confirmar que VPN continua funcionando

4. **Teste 4: Limpeza de Lixeira**
   - Excluir 10+ arquivos intencionalmente
   - Pedir ao Notebook Doctor para limpar lixeira
   - ✅ Confirmar que lixeira foi esvaziada
   - ✅ Testar que arquivos não podem ser recuperados

5. **Teste 5: Modo Simulação**
   - Executar limpeza em **modo simulação**
   - ✅ Verificar que nenhum arquivo foi realmente apagado
   - ✅ Visualizar relatório do que seria limpo

**Resultado Esperado:**
- ✅ Histórico de navegadores limpo corretamente
- ✅ 0 falsos positivos (senhas, favoritos, sincronização preservados)
- ✅ Whitelist funcionando em 3 navegadores
- ✅ Relatório com achados

**Critério de Aprovação:**
- 100% de sucesso na limpeza
- 0 casos onde sincronização foi quebrada
- Whitelist expandida se necessário

---

## Fase 4: Validação de Windows File Recovery (T3)

**Status:** ⏳ Aguardando máquina Windows  
**Prioridade:** 🔴 **CRÍTICA** — Bloqueia Fase 8  
**Tempo Estimado:** 2–3 horas  
**Dependências:** D1  
**Dono:** Validação manual em máquina Windows

### Objetivo

Garantir que a integração com **Windows File Recovery (`winfr`)** funciona corretamente.

### Roteiro de Teste

**Pré-requisitos:**
- Windows 10 22H2+ ou Windows 11
- `winfr` instalado (`winget install windows-file-recovery`)
- 1+ unidades (USB externo recomendado para teste sem risco)

**Procedimento:**

1. **Teste 1: Recuperação NTFS (formato recente)**
   - Criar pasta de teste com 10 arquivos (DOCX, XLSX, PDF, PNG)
   - Deletar pasta
   - Abrir Notebook Doctor → aba **Sistema** → botão **Recuperar Arquivos**
   - ✅ Verificar que `winfr` foi invocado corretamente
   - ✅ Aguardar scan (5–10 min)
   - ✅ Visualizar lista de arquivos recuperáveis
   - ✅ Marcar 5 para recuperação
   - ✅ Verificar que foram recuperados corretamente

2. **Teste 2: Formatação FAT32**
   - Criar USB formatado como FAT32
   - Adicionar 5 arquivos, formatar
   - Executar recuperação via Notebook Doctor
   - ✅ Confirmar que arquivos foram encontrados
   - ✅ Testar taxa de recuperação (esperado: >60%)

3. **Teste 3: Formatação exFAT**
   - Repetir com exFAT
   - ✅ Confirmar suporte

4. **Teste 4: TRIM (SSD moderno)**
   - Se disponível, testar em SSD com TRIM ativo
   - ⚠️ Taxa de recuperação será baixa (esperado)
   - ✅ Registrar o comportamento

**Resultado Esperado:**
- ✅ `winfr` invocado corretamente
- ✅ Taxa de recuperação NTFS >60%
- ✅ Interface funciona sem travos
- ✅ Relatório com suporte por formato

**Critério de Aprovação:**
- Funcional em NTFS, FAT32, exFAT
- Taxa aceitável de recuperação
- Interface não congela durante scan

---

## Fase 5: Drivers OEM (T5–T6) — ALTA PRIORIDADE

**Status:** ⏳ Pronto para começar  
**Prioridade:** 🟠 **ALTA** — Bloqueia v1.1 final  
**Tempo Estimado:** 4–5 horas (pesquisa + implementação + CI)  
**Dependências:** D5 (decisão D5)  
**Dono:** Desenvolvimento + validação

### Objetivo

Expandir suporte de Drivers de 3 OEM (Dell, Lenovo, HP) para **6+ (adicionar ASUS, Razer, Acer, Gateway)**.

### Tarefas

#### T5.1: Pesquisa de URLs e Integração

**Fabricantes a adicionar:**

| OEM | Site de Suporte | Busca de Driver | Dificuldade | Prioridade |
|---|---|---|---|---|
| **ASUS** | support.asus.com | Buscar por modelo | Média | 🔴 Crítica |
| **Razer** | support.razer.com | Buscar por product | Média | 🟠 Alta |
| **Acer** | acer.com/support | Buscar por modelo | Média | 🟡 Média |
| **Gateway** (Acer) | gateway.com | Mesmo que Acer | Média | 🔵 Baixa |

**Checklist de implementação:**

```csharp
// Por cada OEM:
1. [ ] Definir URL base e padrão de busca
2. [ ] Implementar parser (HTML/JSON/XML)
3. [ ] Adicionar teste de CI (URL válida, resposta 200)
4. [ ] Integrar com UI de Drivers
5. [ ] Validar em máquina real (se disponível)
```

**Exemplo — ASUS:**
```csharp
// URL padrão: https://support.asus.com/support/download
// Parametros: ?model={ModeloNotebook}, ?deviceId={DeviceID}
// Parser: Extrair linha do arquivo mais recente

public class AsusDriverProvider : IDriverProvider
{
    public async Task<List<DriverInfo>> GetDriversAsync(DeviceInfo device)
    {
        var url = $"https://support.asus.com/support/download?model={device.Model}";
        // ... parse HTML, extract drivers
    }
}
```

#### T5.2: Validação em CI

Adicionar testes de CI:

```yaml
- name: Validate OEM URLs
  run: |
    dotnet test NotebookDoctor.sln -p:Configuration=Release --filter "OemDriverTests"
    # Verifica que URLs respondem com 200
    # Valida formato de resposta
```

#### T5.3: Teste em PC Real (opcional, mas recomendado)

Se tiver acesso a PC ASUS/Razer:
- Executar app e tentar buscar drivers
- Verificar que links estão corretos
- Validar que interface não congela

**Resultado Esperado:**
- ✅ 6+ OEM suportados
- ✅ CI valida URLs a cada PR
- ✅ Sem quebra de funcionalidade existente
- ✅ Performance aceitável (<2s por busca)

---

#### T6: Validação de Windows Update Drivers

**Status:** ⏳ Pronto para começar (após T5)  
**Tempo Estimado:** 2–3 horas  

**Objetivo:**
Garantir que instalação de drivers via Windows Update funciona corretamente.

**Roteiro:**
1. Ter driver antigo instalado (Ex: driver de rede antigo)
2. Executar app Notebook Doctor → aba **Drivers** → **Verificar atualizações**
3. ✅ Verificar que novo driver foi encontrado
4. ✅ Criar ponto de restauração automaticamente
5. ✅ Instalar driver novo
6. ✅ Testar que funcionalidade volta (rede, GPU, etc.)
7. ✅ Testar **Restaurar Driver Anterior** (reverter para versão antiga)

**Resultado Esperado:**
- ✅ Ponto de restauração criado automaticamente
- ✅ Novo driver instalado com sucesso
- ✅ Reverter para driver anterior funciona

---

## Fase 6: Smoke Tests (T7–T8) — MÉDIA PRIORIDADE

**Status:** ⏳ Pronto para começar (após T1–T3)  
**Prioridade:** 🟡 **MÉDIA** — Integração, não bloqueia  
**Tempo Estimado:** 4–5 horas  
**Dono:** Validação manual em máquinas Windows 10 e 11

### T7: Smoke Tests em Windows 10 & 11

**Objetivo:**
Garantir que app funciona corretamente em ambas as versões.

**Pré-requisitos:**
- PC com Windows 10 22H2 e outro com Windows 11 23H2
- Notebook Doctor compilado (Release)

**Checklist:**

| Feature | Windows 10 | Windows 11 | Notas |
|---|---|---|---|
| Iniciar app | ✅ | ✅ | Sem crashes |
| Painel de Saúde | ✅ | ✅ | Nota de saúde calcula corretamente |
| Monitor de Processos | ✅ | ✅ | Encerrar processo funciona |
| Limpeza Básica | ✅ | ✅ | Sem erros de acesso |
| Ajustes Windows | ✅ | ✅ | Plano de energia, paginação |
| Desinstalador (Fase 5) | ✅ | ✅ | Remover programa funciona |
| Drivers (Fase 7) | ✅ | ✅ | Listar drivers funciona |
| Sistema (Fase 8) | ✅ | ✅ | Especificações corretas |
| Temas (claro/escuro) | ✅ | ✅ | Interface responsiva |
| Alto Contraste | ✅ | ✅ | Cores corretas, legibilidade |
| Leitores de Tela | ✅ | ✅ | Navegação com Tab/Enter |

**Resultado Esperado:**
- ✅ 100% dos testes passam em ambas as versões
- ✅ Sem travamentos ou crashes
- ✅ Performance aceitável (<2s por operação)

---

### T8: Teste do Rastreador de Instalação

**Objetivo:**
Validar que o rastreador de instalação (Fase 5.5) encontra sobras de programas.

**Pré-requisito:** D3 confirmado

**Roteiro:**
1. Compilar app com suporte a rastreador
2. Iniciar rastreador no Notebook Doctor
3. Instalar programa simples (Ex: 7-Zip) enquanto rastreador está ativo
4. ✅ Aguardar conclusão da instalação
5. ✅ Parar rastreador
6. ✅ Verificar que app foi registrado como "instalado"
7. ✅ Desinstalar programa via Programas
8. ✅ Verificar que sobras foram encontradas pelo rastreador

**Resultado Esperado:**
- ✅ Rastreador funciona sem erros
- ✅ Programa foi registrado corretamente
- ✅ Sobras foram encontradas

---

## Cronograma Proposto (Dezembro 2026 — Fevereiro 2027)

| Semana | Tarefa | Status | Tempo | Dono | Próxima |
|---|---|---|---|---|---|
| **Dez 1–8** | [T4] Capturas atualizadas (pt-BR) | 🔄 Em andamento | 4–6h | @klivfy | T1 |
| **Dez 1–3** | [D1–D3] Decisões do proprietário | ⏳ Aguardando | — | @klivfy | T1 |
| **Dez 8–15** | [T1] Validar desinstalador | ⏳ Aguardando máquina | 4–6h | Validador | T2 |
| **Dez 15–22** | [T2] Validar navegadores | ⏳ Aguardando máquina | 3–4h | Validador | T3 |
| **Dez 22–29** | [T3] Teste Windows File Recovery | ⏳ Aguardando máquina | 2–3h | Validador | T5 |
| **Jan 5–12** | [T5] Expandir drivers OEM | 🟡 Pronto | 2–3h | Dev | T6 |
| **Jan 12–19** | [T6] Validar Windows Update drivers | ⏳ Aguardando máquina | 2h | Validador | T7 |
| **Jan 19–26** | [T7] Smoke tests Win10/11 | ⏳ Aguardando máquina | 3h | Validador | T8 |
| **Jan 26–Feb 2** | [T8] Teste rastreador instalação | 🟡 Pronto | 1–2h | Dev | Build RC |
| **Fev 2–9** | [D4] Decisão motor recuperação | ⏳ Fev | — | @klivfy | Build 1.1 |
| **Fev 9–16** | Build release 1.1 + assinatura | 🟡 Pronto | 2–3h | Dev | Store |
| **Fev 16+** | Publicação Store + installer | 🟡 Pronto | — | Ops | Live |

---

## Dependências e Bloqueadores

### Críticos (Sem esses, nada avança)

| Bloqueador | Razão | Solução | Data |
|---|---|---|---|
| **D1–D3 Confirmados** | Autorização do proprietário | Proprietário confirma | Hoje |
| **Máquina Windows Real** | Validação prática | Agendar PC nuvem ou hardware | ASAP |
| **Certificado de Assinatura** | Necessário para Store | Obter de Klivfy | Fev |

### Altos

| Bloqueador | Razão | Solução |
|---|---|---|
| Acesso a 3+ PCs Windows reais | Diferentes configs | Nuvem (Azure VMs) + Local |
| Contas reais (Google/MS/Mozilla) | Teste sincronização | Reutilizar contas pessoais |
| Compilação Release funcionando | Builds assinadas | CI validando automaticamente |

---

## Critérios de Sucesso

### Mínimo para "v1.1-rc1" (Release Candidate)

- ✅ [T1] Desinstalador validado (10+ programas)
- ✅ [T2] Navegadores validados (3+ navegadores)
- ✅ [T3] WFR funcionando
- ✅ [T4] Screenshots atualizadas (pt-BR completo)
- ✅ [T7] Smoke tests passam
- ✅ Build sem avisos, CI verde

### Mínimo para "v1.1" (Release)

- ✅ Tudo acima
- ✅ [T5–T6] Drivers validados (6+ OEM)
- ✅ [T8] Rastreador funciona
- ✅ Screenshots finais (en-US, es-ES)
- ✅ Certificado de assinatura configurado
- ✅ Store MSIX aprovado pela Microsoft

---

## Próximas Ações (Hoje)

1. **Proprietário (Klivfy):**
   - [ ] Confirmar D1–D3 **hoje**
   - [ ] Começar T4 (screenshots) **agora**
   - [ ] Agendar máquina Windows para T1–T3 **esta semana**

2. **Dev:**
   - [x] Montar plano de execução (este documento)
   - [ ] Preparar testes de CI para T5–T6
   - [ ] Validar que app compila em Release

3. **Validador (ou @klivfy):**
   - [ ] Executar T1 (Desinstalador) assim que máquina estiver pronta
   - [ ] Executar T2 (Navegadores)
   - [ ] Executar T3 (WFR)

---

## Notas Importantes

- **Sem telemetria:** Verificar que `PrivacySettings.CollectTelemetry = false` antes de testes
- **Modo demo:** Usar `--demo` para testes iniciais sem alterar sistema
- **Desfazer crítico:** Sempre testar reversibilidade de ações
- **Whitelist expandível:** Se teste descobrir edge case, adicionar à whitelist
- **CI obrigatória:** Nenhuma mudança sem PR com CI verde

---

*Documento de planejamento — Atualizar conforme progresso*  
*Próxima revisão: 15 de dezembro de 2026*

