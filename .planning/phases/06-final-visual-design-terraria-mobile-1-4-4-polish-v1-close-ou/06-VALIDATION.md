---
phase: "06"
slug: "final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou"
status: draft
nyquist_compliant: false
wave_0_complete: false
created: "2026-12-25"
---

# Fase 06 — Estratégia de validação

## Test Infrastructure

| Propriedade | Contrato |
|---|---|
| Domínio puro | xUnit em net8.0, testes em `tests/tModMobile.Domain.Tests/`. A compilação do cliente e o pacote são outras etapas do mesmo fluxo. |
| Configuração | `.github/workflows/build.yml`, `tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj` |
| Verificação local básica | `git diff --check HEAD` antes do commit e a verificação específica da tarefa. |
| Atlas em memória | `python3 -B -c 'import scripts.generate_hud_atlas as a; a._assert_atlas_invariants(a._build_atlas_pixels())'` |
| Suíte completa em Actions | `dotnet test tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj -c Release --verbosity normal` |
| Tempo de referência | A execução 51793159151 do código base em bb60fb0 levou 42 s. A fila e o cache variam. |

## Sampling Rate

- Por tarefa, antes do commit, conferir chamadores, executar verificação local e examinar o diff. No Android, nenhum comando de .NET local. Comandos C# identificados como CI são verificações no runner Linux.
- Para cada onda, exigir a suíte completa, compilação e pacote para o mesmo SHA na CI. Confirmar o SHA com `gh run view "$RUN_ID" --json headSha,conclusion`. Documentos isolados não disparam o fluxo. Respeitar autorização explícita antes de push. Não aceitar a execução de outra revisão.
- Verificar o resultado local em até 30 s e consultar a CI em até 120 s. Havendo fila, registrar pendência e aguardar o resultado antes de aprovar a onda. Falha inclui saída diferente de zero, zero testes relevantes ou artefato vazio.
- Antes de `$gsd-verify-work 06`, exigir evidência automatizada e observação real no SM-A736B. Nenhum resultado desta estratégia é aprovação antecipada.

## Per-Task Verification Map

Os filtros indicam classes para a execução em CI com `--filter FullyQualifiedName~NomeDaClasse`. A verificação por tarefa deve distinguir provas de comportamento dos testes estáticos.

| Frente | Requisitos | Verificação | Risco coberto | Estado |
|---|---|---|---|---|
| Roteamento | INPT-01–05, MODU-02 | FingerRouterTests, InputModePolicyTests e GestureRecognizerTests | Um dono por dedo, transição, cancelamento, clique duplicado | Pendente |
| Atlas | BUILD-01–02, VISL-01 | Invariantes + HudLayoutBuilderTests + regeneração comparada na CI | Recortes divergentes, arquivo privado no pacote | Pendente |
| HUD, mapa | HUD-01–07, INPT-03 | HudLayoutBuilderTests, HudVisibilityPolicyTests e CoordinateMapperTests | Toque deslocado, ataque residual e colisão | Pendente |
| Editor | EDIT-01–03 | EditorSessionStateTests e LayoutProfileStoreTests | Cancelamento, perfil antigo, chave ausente e soltura | Pendente |
| Adaptador de mods | MODU-01–05 | ModUiDomainTests | Foco, exposição de texto, captura e perda de camada | Pendente |
| Telas e transações | SCRN-01–04 | MobileScreensDomainTests | Slot errado, favorito, preço alterado, confirmação antiga, repetição e rolagem | Pendente |

## Wave 0 Requirements

- [ ] Ampliar as classes existentes no primeiro corte de cada frente. Especificar exemplos de borda antes de alterar a regra. Não instalar ferramentas no telefone.
- [ ] Comprovar em uma rota real de menu onde o desenho ocorre com diagnóstico desligado e como o controle consome o toque. Mapear geração separadamente da entrada em mundo existente.
- [ ] Comparar PNG e mapa de recortes com o gerador e excluir mídia local de Git e do pacote. Verificar falha com atlas indisponível.

## Manual-Only Verifications

| Referência e requisitos | Verificação no RAL sem overlay do launcher | Falha observável |
|---|---|---|
| F1, F2, F4, F5, V4, V6 · SCRN-04 | Título → seleção → criação descartável → geração → entrada → pausa → ajustes → voltar. Também abrir mundo existente, Mods e Configurações de mods. | Tela duplicada, alvo que não corresponde ao desenho, rolagem após saída, erro oculto, progresso fictício. |
| F3, V5 · EDIT-01–03 | Prévia, arraste curto, ajuste de opacidade, cancelamento, aplicação e reinício com perfil de teste. Validar chave real em toque e ao segurar. | Movimento no mundo durante edição, mudança sem aplicar, tecla presa, perda de perfis. |
| F6, V1, V7, V8 · HUD-01–07 | Mover sozinho, mover mirando, soltar em ambas as ordens, saltar, trocar item e ampliar mundo e mapa. | Um ataque ao andar, mira presa, controle cortado ou ícone de mod perdido. |
| V2, V3 · SCRN-01–03 | Selecionar slot diferente do equipado, tocar outro item, arrastar, dividir, proteger favorito, produzir, abrir baú e loja de teste. Registrar contagens e saldo antes/depois sem salvar dados pessoais. | Ação no item errado, perda ou duplicação, modificação após cancelar ou cobrança cara no primeiro toque. |
| V9 · MODU-01–05 | Chat local e campo de nome com `ã é ç` pelo teclado real. Cancelar e confirmar separadamente. Testar gesto longo de 450 ms, cursor em mod, troca de modo e retorno. | Envio duplo, texto secreto visível, teclado em ciclo ou interface de terceiro inoperante. |
| Todas · VISL-01, INPT-03 | Comparar proporções das referências normalizadas à área segura com as cinco resoluções do projeto. Distinguir medidas em testes de domínio das combinações realmente executadas no aparelho. | Texto PT-BR cortado, áreas clicáveis sobrepostas, ícone borrado ou mudança de zoom afetando o HUD. |

Usar somente dados de teste. Não apagar personagens, mundos ou perfis existentes. Não efetuar transações ou enviar mensagens em servidor público. Registrar versão, dispositivo, resolução, escala, estado e resultado por caso. Manter mídia fora do repositório e apenas a build vigente.

## Validation Sign-Off

- [ ] Todas as tarefas têm prova automatizada específica ou dependência identificada.
- [ ] Nenhuma sequência de três tarefas sem verificação.
- [ ] Pré-requisitos de testes executados e CI aprovada para a revisão correspondente.
- [ ] Sem processos de observação permanente. Latência acompanhada e falhas tratadas.
- [ ] Evidência manual registrada por superfície e lacunas explícitas.
- [ ] Atualizar o estado e `nyquist_compliant` apenas após validação.

**Aprovação pendente.**
