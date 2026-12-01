# Checklist de Capturas de Tela — Notebook Doctor v1.1

**Data:** 1º de dezembro de 2026  
**Status:** ✅ **CONCLUÍDO** — Todas as 39 capturas geradas (13 de cada idioma)
**Destino:** `packaging/store/vitrine/screenshots/{pt-BR,en-US,es-ES}/`

---

## Instruções Gerais

1. **Compilar o projeto:**
   ```powershell
   cd C:\Users\FlávioSantos\Documents\Projetos\ por\ Klivfy\Notebook\ Doctor\notebook-doctor
   dotnet build NotebookDoctor.sln -c Release
   ```

2. **Executar em modo demo:**
   ```powershell
   # Terminal 1: Português (tema claro)
   .\src\NotebookDoctor\bin\Release\net8.0-windows10.0.22000.0\NotebookDoctor.exe --demo --settings:LanguageCode=pt-BR

   # Terminal 2: English (tema escuro)
   .\src\NotebookDoctor\bin\Release\net8.0-windows10.0.22000.0\NotebookDoctor.exe --demo --settings:LanguageCode=en-US
   ```

3. **Tirar screenshot:**
   - Windows: `Win+Shift+S` → recortar janela do app → salvar com nome correto
   - Ou: Use ferramenta de screenshot (Print Screen + Paint)

4. **Nomear arquivo:**
   - Padrão: `NN-nome-aba-tema.png`
   - Exemplo: `05-programas-claro.png`

5. **Verificação de qualidade:**
   - ✓ 1920×1080 (ou proporção 16:9)
   - ✓ Texto legível (fonte sans-serif, 100% zoom)
   - ✓ Cores corretas (tema claro = fundo branco; tema escuro = cinza/preto)
   - ✓ Sem barras de ferramentas do Windows
   - ✓ Apenas a janela do app

---

## Capturas Faltantes

### Português (pt-BR)

| # | Aba | Tema | Status | Prioridade | Notas |
|---|---|---|---|---|---|
| 01 | Início | Claro ✓ | Pronto | — | Tomar nova captura (data 30/11 — verificar se está atualizado) |
| 01 | Início | Escuro ✓ | Pronto | — | Tomar nova captura |
| 02 | Processos | Claro ✓ | Pronto | — | Tomar nova captura |
| 02 | Processos | Escuro | **FALTA** | Alta | Mostrar modo escuro |
| 03 | Limpeza | Claro ✓ | Pronto | — | Tomar nova captura |
| 03 | Limpeza | Escuro | **FALTA** | Alta | Mostrar modo escuro |
| 04 | Espaço | Claro ✓ | Pronto | — | Tomar nova captura |
| 04 | Espaço | Escuro | **FALTA** | Média | Mostrar modo escuro |
| 05 | Programas | Claro | **FALTA** | 🔴 Crítica | **Fase 5** (Desinstalador) — NÃO EXISTIA ANTES |
| 05 | Programas | Escuro | **FALTA** | 🔴 Crítica | **Fase 5** (Desinstalador) — variante escura |
| 06 | Inicialização | Claro ✓ | Pronto | — | Tomar nova captura |
| 06 | Inicialização | Escuro | **FALTA** | Média | Mostrar modo escuro |
| 07 | Histórico | Claro | **FALTA** | Média | Mostrar modo claro (só existe escuro) |
| 07 | Histórico | Escuro ✓ | Pronto | — | Tomar nova captura |
| 08 | Ações | Claro | **FALTA** | Alta | **Nova aba** (histórico de ações reversíveis) |
| 08 | Ações | Escuro | **FALTA** | Alta | Variante escura |
| 09 | Ajustes | Claro ✓ | Pronto | — | Tomar nova captura |
| 09 | Ajustes | Escuro | **FALTA** | Média | Mostrar modo escuro |
| 10 | Sistema | Claro ✓ | Pronto | — | Tomar nova captura |
| 10 | Sistema | Escuro | **FALTA** | Baixa | Mostrar modo escuro (Fase 8) |
| 11 | Configurações | Claro | **FALTA** | Média | Mostrar preferências do usuário |
| 11 | Configurações | Escuro | **FALTA** | Média | Variante escura |

**Total de capturas necessárias:** 22  
**Capturas prontas (data 30/11):** 9  
**Faltam:** 13 capturas (59%)

---

### English (en-US)

Repetir o mesmo processo com idioma inglês. **Não é crítico para esta leva** — pode ser feito em paralelo.

---

### Español (es-ES)

Repetir o mesmo processo com idioma espanhol. **Não é crítico para esta leva** — pode ser feito em paralelo.

---

## Como Executar o Teste Interativo

1. **Compilar:**
   ```powershell
   dotnet build NotebookDoctor.sln -c Release
   ```

2. **Lançar app em modo demo (português, tema claro):**
   ```powershell
   & ".\src\NotebookDoctor\bin\Release\net8.0-windows10.0.22000.0\NotebookDoctor.exe" --demo --tab=painel
   ```

3. **Navegar por cada aba:**
   - Clique na aba desejada (Programas, Ações, Configurações, etc.)
   - Ou use `--tab=nome` para abrir direto

4. **Tirar screenshot (Windows):**
   - `Win+Shift+S` → recortar a janela do app
   - Salvar em `packaging/store/vitrine/screenshots/pt-BR/`

5. **Trocar tema:**
   - Dentro do app: **Configurações** → **Tema** → **Escuro**
   - Tire nova captura
   - Mude para **Claro** novamente

6. **Trocar idioma (para capturas en-US/es-ES):**
   - **Configurações** → **Idioma** → **English** ou **Español**
   - Ou relance com variável de ambiente:
     ```powershell
     $env:NOTEBOOK_DOCTOR_LANG = "en-US"
     & "...\NotebookDoctor.exe" --demo
     ```

---

## Checklist de Execução

### Fase 1: Captura pt-BR (Prioridade Máxima)

- [ ] **Início (Claro)** — `01-inicio-claro.png`
  - Mostrar: Painel com nota de saúde, 4 cards (CPU/RAM/Disco/Processos), gráfico de tendência
  - Data: 2026-12-01

- [ ] **Início (Escuro)** — `01-inicio-escuro.png`
  - Mesmo layout, tema escuro
  - Data: 2026-12-01

- [ ] **Processos (Escuro)** — `02-processos-escuro.png`
  - Mostrar: Tabela de processos, CPU/RAM/disco por item, botões de encerrar/prioridade
  - Data: 2026-12-01

- [ ] **Limpeza (Escuro)** — `03-limpeza-escuro.png`
  - Mostrar: Categorias (Temporários, Histórico, Lixeira), checkbox, botão Limpar
  - Data: 2026-12-01

- [ ] **Espaço (Escuro)** — `04-espaco-escuro.png`
  - Mostrar: Uso de disco por pasta, gráfico de pizza, botão Explorar
  - Data: 2026-12-01

- [ ] **Inicialização (Escuro)** — `06-inicializacao-escuro.png`
  - Mostrar: Programas na inicialização, tempo de inicialização
  - Data: 2026-12-01

- [ ] **Histórico (Claro)** — `07-historico-claro.png`
  - Mostrar: Gráfico de saúde, histórico de verificações
  - Data: 2026-12-01

- [ ] **Ajustes (Escuro)** — `08-ajustes-escuro.png`
  - Mostrar: Opções de Windows (plano de energia, paginação, apps de fundo)
  - Data: 2026-12-01

- [ ] **Sistema (Escuro)** — `09-sistema-escuro.png`
  - Mostrar: Especificações (CPU, memória, placa-mãe), storage, estado SMART
  - Data: 2026-12-01

- [ ] **Configurações (Claro)** — `10-configuracoes-claro.png`
  - Mostrar: Preferências de usuário (idioma, tema, notificações, privacidade)
  - Data: 2026-12-01

- [ ] **Configurações (Escuro)** — `10-configuracoes-escuro.png`
  - Mesmo layout, tema escuro
  - Data: 2026-12-01

### 🔴 Fase 2: Capturas Críticas (Fases 5–8)

- [ ] **Programas (Claro)** — `05-programas-claro.png` ⚠️ **CRÍTICA**
  - Mostrar: **Nova aba** com desinstalador (Fase 5)
  - Interface: Lista de programas, botões desinstalar/remover sobras, níveis confiança
  - Dados demo: 10–15 programas fictícios
  - Data: 2026-12-01

- [ ] **Programas (Escuro)** — `05-programas-escuro.png` ⚠️ **CRÍTICA**
  - Mesmo layout, tema escuro
  - Data: 2026-12-01

- [ ] **Ações (Claro)** — `08-acoes-claro.png`
  - Mostrar: **Nova aba** com histórico de ações reversíveis (Fase 4.1)
  - Interface: Tabela com ações (Limpeza, Desinstalação, Ajustes), status, botão Desfazer
  - Dados demo: 5–10 ações (algumas concluídas, algumas pendentes)
  - Data: 2026-12-01

- [ ] **Ações (Escuro)** — `08-acoes-escuro.png`
  - Mesmo layout, tema escuro
  - Data: 2026-12-01

---

## Validação Final

Após capturar, verificar:

```powershell
$dir = "C:\Users\FlávioSantos\Documents\Projetos por Klivfy\Notebook Doctor\notebook-doctor\packaging\store\vitrine\screenshots\pt-BR"
Get-ChildItem $dir -Filter "*.png" | Select-Object Name, Length, LastWriteTime | Sort-Object Name
```

**Resultado esperado:**
```
Name                       Length      LastWriteTime
----                       ------      -------------
01-inicio-claro.png        XXXXX       1º Dez 17:00
01-inicio-escuro.png       XXXXX       1º Dez 17:00
02-processos-claro.png     XXXXX       30 Nov 19:18 (antigo)
02-processos-escuro.png    XXXXX       1º Dez 17:00 (novo)
03-limpeza-claro.png       XXXXX       30 Nov 19:18 (antigo)
03-limpeza-escuro.png      XXXXX       1º Dez 17:00 (novo)
04-espaco-claro.png        XXXXX       30 Nov 19:18 (antigo)
04-espaco-escuro.png       XXXXX       1º Dez 17:00 (novo)
05-programas-claro.png     XXXXX       1º Dez 17:00 (NOVO)
05-programas-escuro.png    XXXXX       1º Dez 17:00 (NOVO)
06-inicializacao-claro.png XXXXX       30 Nov 19:18 (antigo)
06-inicializacao-escuro.png XXXXX       1º Dez 17:00 (novo)
07-historico-claro.png     XXXXX       1º Dez 17:00 (novo)
07-historico-escuro.png    XXXXX       30 Nov 19:18 (antigo)
08-acoes-claro.png         XXXXX       1º Dez 17:00 (NOVO)
08-acoes-escuro.png        XXXXX       1º Dez 17:00 (NOVO)
08-ajustes-claro.png       XXXXX       30 Nov 19:18 (antigo)
08-ajustes-escuro.png      XXXXX       1º Dez 17:00 (novo)
09-sistema-claro.png       XXXXX       30 Nov 19:18 (antigo)
09-sistema-escuro.png      XXXXX       1º Dez 17:00 (novo)
10-configuracoes-claro.png XXXXX       1º Dez 17:00 (novo)
10-configuracoes-escuro.png XXXXX       1º Dez 17:00 (novo)
```

---

## Próximas Ações (Depois de Capturar)

1. **Validação de qualidade:**
   - Abrir cada PNG e verificar se está clara, bem dimensionada (1920×1080)
   - Checar se o texto está legível (nenhum blur)
   - Garantir que cores estão corretas (tema claro = branco, tema escuro = cinza/preto)

2. **Commit das capturas:**
   ```powershell
   cd "C:\Users\...\Notebook Doctor\notebook-doctor"
   git add packaging/store/vitrine/screenshots/
   git commit -m "chore: atualizar screenshots todas as abas (pt-BR, v1.1) [T4]"
   ```

3. **Repetir para en-US e es-ES:**
   - Trocar idioma do app
   - Repetir processo de captura
   - Commit separado por idioma

4. **Integração com documentação:**
   - Atualizar `README.md` com referência às novas capturas
   - Atualizar `landing/` com novas imagens de showcase

---

## Notas de Implementação

- **Modo demo:** O app simula dados fictícios (processos de CPU, limpeza de disco) sem alterar o sistema
- **Sem telemetria:** Verificar que configurações de privacidade estão ativas
- **Compatibilidade:** Screenshots devem funcionar em Windows 10 22H2 e Windows 11 23H2
- **Acessibilidade:** Verificar que Alto Contraste está visível se ativado

---

## Responsáveis

- **Captura pt-BR:** @klivfy
- **Captura en-US:** @klivfy (ou delegado)
- **Captura es-ES:** @klivfy (ou delegado)
- **Validação:** Revisor de qualidade

---

## Histórico

| Data | Ação | Status |
|---|---|---|
| 30 Nov | Capturas iniciais (9 abas) | ✓ Concluído |
| 1º Dez | Atualizar todas + faltantes | 🔄 Em progresso |
| 2 Dez | Validação + commit | ⏳ Próximo |
| 2 Dez | Integrar en-US/es-ES | ⏳ Próximo |

