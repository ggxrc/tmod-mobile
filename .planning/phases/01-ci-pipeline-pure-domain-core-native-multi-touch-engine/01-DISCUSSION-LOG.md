# Phase 01: CI Pipeline, Pure Domain Core & Native Multi-Touch Engine - Discussion Log

> **Audit trail only.** Do not use as input to planning, research, or execution agents.
> Decisions are captured in CONTEXT.md — this log preserves the alternatives considered.

**Date:** 2026-12-24
**Phase:** 01-ci-pipeline-pure-domain-core-native-multi-touch-engine
**Areas discussed:** Troca de modo Touch ↔ Mouse/Teclado, Destino do scaffold 0.1.0 na Fase 1, Safe-area (2400x1080) / Resoluções (720p–1080p) e Overlay de Diagnóstico, Pipeline CI e repositório GitHub (ggxrc/tmod-mobile)

---

## Troca de modo Touch ↔ Mouse/Teclado

### Q1: Modo de entrada padrão no MobileConfig
| Option | Description | Selected |
|--------|-------------|----------|
| Auto (Recommended) | Inicia em Auto, ativa Touch ao primeiro evento SDL_FINGER (ou padrão Android) e alterna para Mouse/Teclado em entrada física real | ✓ |
| Forçar Touch por padrão | Inicia sempre em Touch; só muda manualmente | |
| Você decide | Critério técnico do agente | |

### Q2: Gatilho de volta Touch → Mouse/Teclado no modo Auto
| Option | Description | Selected |
|--------|-------------|----------|
| Só entrada física deliberada (Recommended) | Clique físico, movimento físico contínuo acima de limiar ou tecla física (filtrando SDL_TOUCH_MOUSEID e ruído Android/RAL) | ✓ |
| Qualquer movimento de mouse ou tecla física | Troca instantânea ao mexer o mouse físico | |
| Você decide | Heurística anti-flicker a critério do agente | |

### Q3: Alternância manual além do modo Auto
| Option | Description | Selected |
|--------|-------------|----------|
| ModConfig + ModKeybind opcional | Enum no MobileConfig + ModKeybind para teclado | |
| Apenas ModConfig | Enum centralizado no MobileConfig | |
| ModConfig + botão flutuante | Botão fixo na tela para alternar modo | |
| Other (free-text) | "não existe troca manual. Hoje no jogo você troca do teclado pro controle quando usa eles, isso não vai se perder aqui" | ✓ |

**User's choice:** Sem troca manual; troca 100% automática por uso igual ao comportamento nativo do Terraria entre Teclado/Mouse e Controle (`PlayerInput.UsingGamepad`), preservando também o suporte a controles.

### Q4: MobileConfig e feedback visual na transição
| Option | Description | Selected |
|--------|-------------|----------|
| Silencioso e só com bool Enabled no MobileConfig (Recommended) | Sem toast/popup e sem enum de modo manual no config; apenas Enabled geral | ✓ |
| Silencioso + opção avançada de fallback no MobileConfig | Enum avançado escondido para troubleshooting | |
| Aviso discreto na troca + só bool Enabled | Breve aviso ~1,5s na tela | |

**Notes:** Decisão alinha perfeitamente com o comportamento nativo do Terraria e simplifica `INPT-04` (removendo troca manual desnecessária).

---

## Destino do scaffold 0.1.0 na Fase 1

### Q1: HUD placeholder de 0.1.0 (`MobileHudState.cs` / `MobileHudSystem.cs`)
| Option | Description | Selected |
|--------|-------------|----------|
| Remover/desativar o HUD placeholder na Fase 1 (Recommended) | Limpar caixas MagicPixel e bug de timing; HUD real com pixel-art entra na Fase 2 | ✓ |
| Reaproveitar um mini-HUD provisório | Manter zonas simples ligadas à engine multi-touch na Fase 1 | |
| Você decide | Critério do agente | |

### Q2: Mutação de `Main.UIScaleWanted` em `ModdedUiAdapter.cs` e campos futuros do `MobileConfig.cs`
| Option | Description | Selected |
|--------|-------------|----------|
| Limpar ambos na Fase 1 (Recommended) | Remover mutação global de Main.UIScaleWanted agora e manter no MobileConfig apenas opções com efeito real na Fase 1 | ✓ |
| Remover Main.UIScaleWanted mas manter sliders futuros | Preservar chaves futuras no config.json | |
| Você decide | Critério do agente | |

### Q3: Menus navegáveis com `SDL_HINT_TOUCH_MOUSE_EVENTS = "0"` na Fase 1
| Option | Description | Selected |
|--------|-------------|----------|
| Repassar dedo primário não-reivindicado pelo InputInjector (Recommended) | Suprime eventos sintéticos SDL o tempo todo no Modo Touch; dedos não reivindicados em UI/World viram cursor + clique esquerdo básico sem vazar cliques de camadas superiores | ✓ |
| Ativar SDL_HINT_TOUCH_MOUSE_EVENTS = "0" só em gameplay | Deixa SDL nativo nos menus na Fase 1 | |
| Você decide | Critério do agente | |

**Notes:** Garante navegação 100% por toque em Tela Inicial, seleção de personagem/mundo e `ModConfig` no `SM-A736B` já na Fase 1 com o overlay externo do RALauncher desligado.

---

## Safe-area (2400x1080), Resoluções (720p–1080p) e Overlay de Diagnóstico

### Q1: Configuração de safe-area / notch no `MobileConfig`
| Option | Description | Selected |
|--------|-------------|----------|
| 2 sliders simétricos (Margem Horizontal e Margem Vertical) (Recommended) | Cobre câmera/notch em qualquer rotação paisagem e barra de gestos com padrão para telas 20:9 | ✓ |
| 4 sliders independentes (Esquerda, Direita, Topo, Base) | Controle separado por borda | |
| Presets em lista (Nenhum / Padrão 20:9 / Amplo) | Dropdown sem sliders numéricos | |

### Q2: Conteúdo visual do Overlay de Diagnóstico (`INPT-05`)
| Option | Description | Selected |
|--------|-------------|----------|
| Completo para diagnóstico (Recommended) | Painel compacto (modo, resolução/UIScale/zoom/gravDir, lista de dedos com ID, coords Norm/Screen/UI/World e camada), retícula em cada dedo e moldura sutil da safe-area | ✓ |
| Minimalista (somente texto) | Caixa compacta sem retículas nem moldura | |
| Você decide | Critério do agente | |

### Q3: Zona de teste `"HUD Claim Test"` no Overlay de Diagnóstico
| Option | Description | Selected |
|--------|-------------|----------|
| Incluir caixa "HUD Claim Test" ativa SOMENTE com diagnóstico ligado (Recommended) | Valida multi-touch + bloqueio de ownership da camada HUD ao vivo no SM-A736B antes da Fase 2 | ✓ |
| Sem caixa de teste no overlay | Validar HUD ownership apenas via xUnit até a Fase 2 | |
| Você decide | Critério do agente | |

### Follow-up espontâneo do usuário: 5 resoluções disponíveis (720p até 1080p)
**User's choice:** "antes quero falar da resolução, que disponibiliza 5 resoluções, sendo a maior 1080p da resolução atual, e a menor sendo 720p" → "não penso em nada muito complexo, apenas que com a mudança da resolução seja responsível a ponto de qualquer coisa ainda manter o seu exato tamanho".
**Notes:** Safe-area em `%` das dimensões do viewport e fator de escala responsivo proporcional à resolução atual (sem tamanhos fixos em pixels), preservando exatamente o mesmo tamanho visual/físico nas 5 resoluções de 720p a 1080p.

---

## Pipeline CI e repositório GitHub (`ggxrc/tmod-mobile`)

### Q1: Visibilidade do repositório `ggxrc/tmod-mobile`
| Option | Description | Selected |
|--------|-------------|----------|
| Público (Recommended) | Minutos ilimitados no GitHub Actions (ubuntu-latest) e pronto para distribuição open-source | ✓ |
| Privado | Apenas na conta ggxrc (cota gratuita mensal de minutos) | |
| Você decide | Critério do agente | |

### Q2: Gatilhos e artefatos do GitHub Actions
| Option | Description | Selected |
|--------|-------------|----------|
| Push na master (paths-ignore .planning/** e README.md) + workflow_dispatch, publicando artifact limpo do .tmod (Recommended) | Evita builds em commits só de docs/planejamento; download direto via gh run download | ✓ |
| Todo push na master + workflow_dispatch, publicando .tmod + relatório TRX | Roda sempre e salva relatório de testes | |
| Você decide | Critério do agente | |

### Q3: Metadados do `build.txt`
| Option | Description | Selected |
|--------|-------------|----------|
| Manter metadados atuais | displayName = "Terraria Mobile UI", author = "tmod-mobile contributors", version = 0.1.0 | |
| Usar "tMod Mobile" / "ggxrc" | Alinhar com nome do projeto/autor | |
| Other (free-text) | "opção 01, mas o autor é ggxrc e o nome do mod é TmodMobile" | ✓ |

**User's choice:** `displayName = TmodMobile`, `author = ggxrc`, `version = 0.1.0`, `side = Client`, `buildIgnore` expandido para excluir `ENVIRONMENT.md`, `GEMINI.md`, `.planning/*`, `.github/*`, `tests/*`, etc.

---

## the agent's Discretion

- Limiar numérico exato e debounce anti-ruído para entrada física de mouse no Android/RAL (`D-03`).
- Valores padrão iniciais em `%` dos 2 sliders de safe-area e resolução de referência para escala responsiva (`D-09`, `D-10`).
- Estrutura interna exata de tipos em `Domain/Input/*` e `Core/Touch/*` seguindo `.planning/research/ARCHITECTURE.md`.
- Necessidade de `xvfb-run` no `.github/workflows/build.yml` em `ubuntu-latest`.
- Detalhes visuais do Overlay de Diagnóstico e caixa `"HUD Claim Test"`.

## Deferred Ideas

None — discussion stayed within Phase 1 scope.
