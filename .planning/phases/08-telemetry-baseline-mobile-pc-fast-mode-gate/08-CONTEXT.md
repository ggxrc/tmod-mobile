# Phase 8: Telemetry Baseline & Mobile × PC Fast Mode Gate - Context

**Gathered:** 2026-12-30
**Status:** Ready for planning

<domain>
## Phase Boundary

Estabelecer uma linha de base de telemetria confiável e zero-alloc (`DiagnosticOverlaySystem` com buffer circular `float[120]`, `GC.GetAllocatedBytesForCurrentThread`, `GC.CollectionCount` e formatação `StringBuilder` com throttle) e separar de forma limpa os caminhos de execução Mobile e PC (`TouchEngineSystem.IsTouchActive` / `IsTelemetryEnabled`) para que o modo PC `MouseKeyboard` tenha overhead quase zero e mantenha a UI vanilla/modded intacta.

Requisitos cobertos: `TELE-01`, `TELE-02`, `TELE-03`, `MODE-01`, `MODE-02`, `MODE-03`.
Mudanças fora de escopo (Fases 9–12): correção do overflow em `UIAchievementsMenu`/`UISearchBar`, caches gerais (`HudLayoutKey`, `LayoutBackup`, `TextMeasureCache`), SIMD ARM64 e polimento visual amplo (`UiVisualTokens`).

</domain>

<decisions>
## Implementation Decisions

### Telemetria & Overlay (`DiagnosticOverlaySystem`)
- **D-01:** Formato visual **texto compacto** exibindo `avg/p95 ms`, alocações por frame (`GC.GetAllocatedBytesForCurrentThread`, em KB/B) e deltas de `GC.CollectionCount` (Gen0/1/2) — sem sparkline gráfico nesta fase.
- **D-02:** Manter o bloco de métricas de performance **no mesmo painel** atual no canto superior esquerdo (métricas de perf no topo + linhas de dedos/viewport abaixo), preservando os retículos de toque e a borda da safe-area.
- **D-03:** Throttle da formatação de texto via `StringBuilder` em **4 Hz (a cada 250 ms)** para leitura suave e impacto desprezível.
- **D-04:** Medição do tempo de frame usando `Stopwatch.GetTimestamp` entre frames consecutivos no loop de draw, alimentando o buffer circular fixo `float[120]` (reflete o frame time real percebido na tela).
- **D-05:** Usar buffers/coleções estáticas reutilizáveis no `DiagnosticOverlaySystem` para eliminar alocações de `List`, `HashSet`, `Split` e interpolações por frame durante a coleta e renderização do overlay.

### Fronteira Mobile × PC (`TouchEngineSystem` / `MODE-01..03`)
- **D-06:** Definir `TouchEngineSystem.IsTouchActive` como `config.Enabled && CurrentMode == InputMode.Touch` (pré-calculado em `TouchEngineSystem`). A escuta de eventos de toque permanece ativa em background quando `Enabled == true` para permitir troca instantânea, mas todo o trabalho de HUD/UI/adaptação fica curto-circuitado em `MouseKeyboard`. — **Reversibility:** costly — contrato lido como primeira guarda por todos os hooks em `Core/`.
- **D-07:** Ao alternar de `Touch` para `MouseKeyboard` (e vice-versa), **restaurar imediatamente** o `UIScale`/layout vanilla original do jogador e suprimir `MobileMainMenuSystem`/`NativeUiAdaptationSystem`, mantendo DPI e `renderscale` consistentes.
- **D-08:** Em `DiagnosticOverlaySystem.DrawMenuPostfix`, só abrir `SpriteBatch.Begin`/`End` quando `(IsTouchActive && houver conteúdo de menu/editor/modUI a desenhar)` **ou** `IsTelemetryEnabled`. Em PC `MouseKeyboard` com telemetria desligada, o resultado é zero passes extras de `SpriteBatch`.
- **D-09:** `IsTouchActive` e `IsTelemetryEnabled` são verificados como primeiro branch em todos os hooks de runtime: `NativeUiAdaptationSystem`, `HudRuntimeBridge`, `MobileHudRenderer`, `MobileHudSystem`, `UniversalModUiSystem`, `MobileInventorySystem` e `MobileMainMenuSystem`. Detecção usa exclusivamente `InputMode.Touch`, nunca assumindo `Arm64 == Mobile`.

### Controles no `MobileConfig` & Registro em Log
- **D-10:** **Reaproveitar o toggle único `ShowDiagnosticOverlay`** existente em `Common/Config/MobileConfig.cs` (default `false`) para governar `TouchEngineSystem.IsTelemetryEnabled` — sem adicionar novos campos nem enums ao config.
- **D-11:** Somente quando `ShowDiagnosticOverlay` estiver ativado, registrar **1 linha resumida de telemetria no `client.log` a cada ~5s** (além do overlay na tela), para facilitar a coleta e comparação de números entre as Fases 8–12 via `phone`/logs.

### Protocolo de Baseline no `SM-A736B`
- **D-12:** Capturar **4 cenários curtos (~15–20s cada)** no `SM-A736B`: Menu principal, Gameplay parado/movimento, Inventário aberto e Conquistas (`UIAchievementsMenu`).
- **D-13:** Coletar usando o log de 5s + screenshots no aparelho (via `phone` / `scripts/phone_test.py`) e salvar o resumo em `.planning/phases/08-telemetry-baseline-mobile-pc-fast-mode-gate/08-BASELINE.md`.

### the agent's Discretion
- Escolha da estrutura exata do cálculo de `p95` no buffer circular `float[120]` (ex.: cópia para array fixo `float[120]` pré-alocado + `Array.Sort` somente no tick de formatação de 4 Hz).
- Formatação exata da linha de log de 5s em `Mod.Logger.Info` (mantendo prefixo claro como `[tModMobile][Perf]`).
- Detalhes de limpeza/reset de estado em `TouchEngineSystem.Unload()` e ao desativar `ShowDiagnosticOverlay`.

</decisions>

<canonical_refs>
## Canonical References

**Downstream agents MUST read these before planning or implementing.**

### Requisitos e Roadmap v2.0
- `.planning/PROJECT.md` — Escopo do milestone v2.0, restrições (`side = Client`, ARM64 `.NET 10`, Mobile × PC)
- `.planning/REQUIREMENTS.md` — Requisitos `TELE-01`, `TELE-02`, `TELE-03`, `MODE-01`, `MODE-02`, `MODE-03`
- `.planning/ROADMAP.md` — Objetivo e critérios de aceite da Fase 8

### Código de Runtime Existente
- `Core/Debug/DiagnosticOverlaySystem.cs` — Implementação atual do overlay e `DrawMenuPostfix`
- `Core/Touch/TouchEngineSystem.cs` — Orquestrador central onde `IsTouchActive` e `IsTelemetryEnabled` serão expostos
- `Core/Touch/InputModeManager.cs` — Política de troca entre `InputMode.Touch` e `InputMode.MouseKeyboard`
- `Common/Config/MobileConfig.cs` — `Enabled`, `InputPreference`, `ShowDiagnosticOverlay`

</canonical_refs>

<code_context>
## Existing Code Insights

### Reusable Assets
- `Common/Config/MobileConfig.cs`: já possui `ShowDiagnosticOverlay` (`[DefaultValue(false)]`), `Enabled` e `InputPreference`.
- `Core/Touch/InputModeManager.cs`: já encapsula `IsTouchMode`, `ApplyPreference`, `OnTouchEvent`, `OnPointerEvent` e `SyncSuppression`.
- `Core/Assets/HudAtlas.cs`: fornece `DrawPanel` e `DrawLabel` com `PointClamp` reutilizáveis pelo overlay.

### Established Patterns
- Todos os sistemas de UI/input em `Core/` verificam `if (Main.dedServ) return;` no início dos hooks.
- `TouchEngineSystem` já calcula `CurrentMode`, `CurrentViewport`, `CurrentSafeArea`, `CurrentResponsiveScale` e `CurrentUiScaleFactor` em `PostUpdateInput()`.
- `DiagnosticOverlaySystem.DrawMenuPostfix` atualmente é o ponto único que chama `MobileMainMenuSystem.DrawMenuContent`, `TouchControlsEditorSystem.DrawEditorContent`, `UniversalModUiSystem.DrawOverlayContent` e `DrawOverlay` dentro de um único `SpriteBatch.Begin`/`End`.

### Integration Points
- `Core/Touch/TouchEngineSystem.cs`: expor propriedades/campos estáticos pré-calculados `IsTouchActive` e `IsTelemetryEnabled`, atualizados em `PostUpdateInput()` e limpos em `Unload()` / quando `!config.Enabled`.
- `Core/Debug/DiagnosticOverlaySystem.cs`: ring buffer `float[120]`, deltas de `GC.GetAllocatedBytesForCurrentThread()` e `GC.CollectionCount(0/1/2)`, `StringBuilder` com throttle de 250 ms, log de 5s quando ativo, e guard de `SpriteBatch.Begin`/`End` em `DrawMenuPostfix`.
- Hooks a proteger como primeira guarda (`MODE-01`):
  - `Core/ModUi/NativeUiAdaptationSystem.cs` (`PostUpdateInput`, `OnSetUiScale`, `OnSetDisplayMode`, `OnPreDrawMenu`, `OnDrawMenu`, `OnDrawInterface`, `OnUserInterfaceUpdate`, `OnUserInterfaceDraw`, minimap/infoAccs)
  - `Core/HUD/HudRuntimeBridge.cs` / `Core/HUD/MobileHudRenderer.cs` / `Core/HUD/MobileHudSystem.cs`
  - `Core/ModUi/UniversalModUiSystem.cs`
  - `Core/Screens/MobileInventorySystem.cs`
  - `Core/Screens/MobileMainMenuSystem.cs`

</code_context>

<specifics>
## Specific Ideas

- Usuário não tem preferência técnica detalhada sobre visualização de métricas e pediu para seguir as opções recomendadas: texto compacto (`avg/p95 ms`, `alloc/frame`, `Gen0/1/2`) no mesmo painel, refresh 4 Hz e `Stopwatch.GetTimestamp` entre frames.
- Log resumido em `client.log` a cada ~5s apenas com `ShowDiagnosticOverlay = true` serve como fonte numérica principal para comparar Fases 8→12 no `SM-A736B`.

</specifics>

<deferred>
## Deferred Ideas

None — discussion stayed within phase scope.

</deferred>

---

*Phase: 8-Telemetry Baseline & Mobile × PC Fast Mode Gate*
*Context gathered: 2026-12-30*
