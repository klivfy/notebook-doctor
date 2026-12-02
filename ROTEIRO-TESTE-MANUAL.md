# Roteiro curto de teste manual

Resumo do [QA-WINDOWS.md](QA-WINDOWS.md) para quem vai operar o app. Os números entre parênteses (7.1, 9.5…) apontam o passo completo lá. Tempo estimado: 2 a 3 horas.

## Antes de começar (10 min)

1. Crie um **ponto de restauração**: Iniciar › "Criar um ponto de restauração" › Criar. Se for VM, tire um instantâneo.
2. Tenha à mão: um programa de teste que possa ser desinstalado, um pendrive vazio de teste (opcional), o app **como administrador** e também sem.
3. Regra de ouro em cada item: **Simulação ligada primeiro** (nada muda), depois desligue, execute e use **Ações › Desfazer**. Confirme que voltou ao estado anterior.
4. Em toda caixa de confirmação, **Enter deve cancelar**. Anote qualquer caixa em que não seja assim.

## Bloco A: seguros (30 min)

| Passo | O que fazer | Passou? |
|-------|-------------|---------|
| Início | Abrir o app: o botão "Meu notebook está lento" aparece no Início (modo Simples)? Clicar abre a janela de diagnóstico. | |
| Modo | Em Configurações trocar Simples/Avançado: as abas mudam; "Ferramentas avançadas" no Início volta ao Avançado. | |
| Sistema | Aba Sistema: seção "Pronto para o Windows 11?" mostra um veredito coerente com este PC. | |
| 10.1 | Tirar e pôr o carregador: o cartão de bateria muda em até 30 s. | |
| 10.9 | Bandeja: trocar o plano de energia e ver em Ações com Desfazer. | |
| 8.2 | Programas: a lista bate com Configurações › Aplicativos. | |
| 8.3 | Inicialização: desativar um item, conferir no Gerenciador de Tarefas, Desfazer. | |
| 9.1–9.4 | Processos: filtros, clique direito (fixar, histórico, soneca, conexões). | |
| 12.1 | Rede: "Conectado, mas não navega" com internet boa: tudo OK. | |
| 13.1 | Wi-Fi salvo: lista com o tipo de proteção. | |
| 14.4 | Drivers do fabricante: batem com o modelo do notebook. | |
| 14.5 | Diagnóstico de atualizações do Windows. | |

## Bloco B: perfil automático (15 min)

1. Configurações › Perfis: ligar o **perfil automático** (aparece o aviso).
2. Com **Simulação ligada**: tirar o carregador por mais de 60 s. Em Ações deve aparecer "Simulação: perfil automático…" e nada mudar.
3. Desligar a simulação e repetir: o perfil troca (bateria), há notificação e registro em Ações.
4. **Desfazer** essa entrada: volta o perfil anterior e o perfil automático desliga. O plano de energia tem o próprio Desfazer.
5. Abrir uma chamada de vídeo (câmera ou microfone em uso) por mais de 60 s: perfil Reunião.

## Bloco C: muda o sistema (use o ponto de restauração; 1 h)

Sempre simulação, depois real, depois Desfazer.

| Passo | O que fazer | Esperado |
|-------|-------------|----------|
| 7.1 | Limpeza de temporários real. | Tamanho liberado, arquivos em uso pulados, backup em Ações. |
| 7.4–7.5 | Verificar registro, limpar 1 item, abrir o programa dono. | Programa abre normal; Desfazer devolve a chave. |
| 7.6 | Apagar de vez: só um arquivo de teste. | Some, não vai à Lixeira; recusa pastas protegidas. |
| 8.1 | Desinstalar o programa de teste. | Espera o desinstalador, varre sobras, com revisão e Desfazer. |
| 8.6, 8.7 | Serviço de terceiros para manual; tarefa agendada desativada (admin). | Muda no `services.msc` / Agendador e volta. |
| 10.4 | Modo Colo e Desfazer. | Turbo some e volta. |
| 12.4 | Trocar o DNS e Desfazer (admin). | Confira com `ipconfig /all`. |
| 13.5 | Modo apresentação ligar e desligar. | Tudo volta ao desligar. |
| 14.2 | Varredura rápida e de uma pasta com arquivo EICAR de teste. | Usa o Defender; registra em Ações. |

**Não faça** na máquina de trabalho: 7.7/7.8 (espaço livre e unidade inteira), 8.8 (pontos de restauração), 9.5 (reiniciar driver de vídeo, só se não houver nada aberto) e 14.1 (recuperação), sem pendrive de teste.

## Bloco D: precisam de reinício ou hardware (opcional)

- 8.4: atraso de 2 min na inicialização, com reinício.
- 2.x Narrador (Win+Ctrl+Enter) e 3.4 Alto Contraste ligado de verdade.
- 4.3 vários monitores; 10.2 carregador fraco; 16.1 Windows Arm64.
- 9.8 e 14.1 com pendrive de teste.

## Como anotar

Para cada item com problema, registre: número do passo, o que aconteceu e o texto exato da tela. Ao final, acrescente uma linha na tabela "Resultados" do [QA-WINDOWS.md](QA-WINDOWS.md) com data, versão do Windows, modelo da máquina e itens com problema.

## Se algo der errado

Ações › Desfazer na entrada correspondente; se não bastar, restaurar o ponto de restauração criado no início.
