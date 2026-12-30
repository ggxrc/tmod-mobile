# Phase 8: Telemetry Baseline & Mobile × PC Fast Mode Gate - Discussion Log

> **Audit trail only.** Do not use as input to planning, research, or execution agents.
> Decisions are captured in CONTEXT.md — this log preserves the alternatives considered.

**Date:** 2026-12-30
**Phase:** 8-Telemetry Baseline & Mobile × PC Fast Mode Gate
**Areas discussed:** Telemetria & Overlay, Fronteira Mobile × PC, Controles no MobileConfig, Protocolo de Baseline SM-A736B

---

## Telemetria & Overlay

### Formato visual
| Option | Description | Selected |
|--------|-------------|----------|
| Texto compacto (avg/p95 ms, alloc/frame, Gen0/1/2) | Menor custo de render e zero ruído visual | ✓ |
| Texto compacto + mini-barra/sparkline de 120 amostras | Facilita ver picos de frame visualmente | |
| Apenas linha mínima em gameplay e painel completo só em menu | Menor footprint em combate | |

**User's choice:** "não tenho experiencia, siga o recomendado" (Texto compacto)

### Convivência com retículos/safe-area
| Option | Description | Selected |
|--------|-------------|----------|
| Manter junto no mesmo painel (perf no topo + toque abaixo) | Preserva retículos e borda safe-area | ✓ |
| Esconder retículos quando não houver toque ativo | Mantém só o bloco de perf limpo | |
| Mostrar perf por padrão e retículos com alpha baixo | Retículos discretos em segundo plano | |

**User's choice:** Manter junto no mesmo painel (perf no topo + linhas de toque abaixo) e manter os retículos e borda safe-area.

### Taxa de atualização (throttle StringBuilder)
| Option | Description | Selected |
|--------|-------------|----------|
| 4 Hz (a cada 250 ms) | Leitura suave e praticamente zero impacto | ✓ |
| 2 Hz (a cada 500 ms) | Números mais estáveis para screenshot | |
| Você decide | Escolher entre 2–4 Hz | |

**User's choice:** 4 Hz (a cada 250 ms).

### Escopo do buffer float[120]
| Option | Description | Selected |
|--------|-------------|----------|
| Stopwatch.GetTimestamp entre frames consecutivos no draw | Reflete frame time real percebido na tela | ✓ |
| Tempo isolado de PostUpdateInput + Draw do mod | Custo isolado do mod | |
| Ambos: total + alloc/frame | Dupla métrica | |

**User's choice:** Stopwatch.GetTimestamp entre frames consecutivos no loop de draw.

---

## Fronteira Mobile × PC

### Definição de IsTouchActive
| Option | Description | Selected |
|--------|-------------|----------|
| config.Enabled && CurrentMode == InputMode.Touch | Mantém escuta de toque em background, corta 100% do trabalho HUD/UI em Mouse/KB | ✓ |
| Só falso quando InputPreference == MouseKeyboard explícito | Mantém adaptação em Auto | |
| Desativar até escuta SDL quando InputPreference == MouseKeyboard | Zero overhead absoluto de ponte SDL | |

**User's choice:** `IsTouchActive = config.Enabled && CurrentMode == InputMode.Touch`.

### Troca instantânea Touch ↔ Mouse/KB
| Option | Description | Selected |
|--------|-------------|----------|
| Restaurar imediatamente UIScale/layout vanilla original | Suprime MobileMainMenuSystem/NativeUiAdaptationSystem na hora | ✓ |
| Restaurar só no próximo frame de gameplay | Evita piscada se esbarrar no mouse | |
| Você decide | Mecanismo mais seguro | |

**User's choice:** Restaurar imediatamente o `UIScale`/layout vanilla original e suprimir adaptações mobile.

### SpriteBatch em DrawMenuPostfix
| Option | Description | Selected |
|--------|-------------|----------|
| Só abrir Begin/End se (IsTouchActive && conteúdo) OU IsTelemetryEnabled | Em PC sem telemetria = zero passes extras | ✓ |
| Separar completamente DrawMenuPostfix de telemetria e menu | Dois hooks distintos | |

**User's choice:** Só abrir `SpriteBatch.Begin/End` quando `(IsTouchActive && precisa desenhar menu/editor/modUI) OU IsTelemetryEnabled`.

---

## Controles no MobileConfig

### Toggle de telemetria
| Option | Description | Selected |
|--------|-------------|----------|
| Reaproveitar ShowDiagnosticOverlay | Zero poluição no Config, já governa IsTelemetryEnabled | ✓ |
| Segundo toggle ShowPerformanceOverlay | Separa perf de toque | |
| Enum (Off / Touch / Perf / All) | Granularidade máxima | |

**User's choice:** Reaproveitar o único toggle `ShowDiagnosticOverlay`.

### Log de baseline
| Option | Description | Selected |
|--------|-------------|----------|
| 1 linha resumida no client.log a cada ~5s (só com overlay ligado) | Facilita comparar Fases 8→12 via phone/logs | ✓ |
| Apenas visual, sem log | Zero escrita em arquivo | |
| Snapshot JSON/CSV no SavePath | Arquivo separado | |

**User's choice:** 1 linha resumida no `client.log` a cada ~5s somente quando `ShowDiagnosticOverlay` estiver ligado.

---

## Protocolo de Baseline SM-A736B

### Cenários de referência
| Option | Description | Selected |
|--------|-------------|----------|
| 4 cenários (~15–20s cada): Menu, Gameplay, Inventário, UIAchievementsMenu | Cobre menu, HUD, inventário e modal pesado | ✓ |
| 2 cenários mínimos: Menu + Gameplay | Mais rápido | |
| Completo: 4 acima + Mod Browser / Config | Mais demorado | |

**User's choice:** 4 cenários curtos (~15–20s cada): Menu principal, Gameplay parado/movimento, Inventário aberto e Conquistas (`UIAchievementsMenu`).

### Registro dos números
| Option | Description | Selected |
|--------|-------------|----------|
| Log de 5s + screenshot em 08-BASELINE.md | Persistido no repo para comparação futura | ✓ |
| Apenas anotar na verificação da Fase 8 | Sem arquivo dedicado | |

**User's choice:** Usar log de 5s + screenshot e salvar resumo em `.planning/phases/08-telemetry-baseline-mobile-pc-fast-mode-gate/08-BASELINE.md`.

---

## the agent's Discretion

- Estrutura exata do cálculo de `p95` no buffer circular `float[120]`.
- Prefixo/formatação exata da linha de resumo no `client.log`.
- Detalhes de limpeza em `Unload()` e ao desligar `ShowDiagnosticOverlay`.

## Deferred Ideas

None.
