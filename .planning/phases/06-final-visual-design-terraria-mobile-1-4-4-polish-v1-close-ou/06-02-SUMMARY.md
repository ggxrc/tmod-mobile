---
phase: 06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou
plan: "02"
subsystem: input
tags: [touch, sdl2, finger-router, world-click-gate, input-mode, tdd]

requires:
  - phase: 06-01
    provides: Atlas 256x256 e overlay diagnóstico passivo sem HudClaimTestRect
provides:
  - FingerRouter.TryRoute e CancelAll com TouchTarget estável por fingerId
  - Despacho exclusivo por consumidor em TouchEngineSystem com HitTest separado de execução
  - WorldClickGate baseado em intenção explícita, bloqueio em debuff e CancelContext completo
  - InputPreference (Auto, Touch, MouseKeyboard) em MobileConfig, InputModeManager e InputModePolicy
  - Captura e restauração dos hints SDL_HINT_TOUCH_MOUSE_EVENTS e SDL_HINT_MOUSE_TOUCH_EVENTS
affects: [06-03, 06-04, 06-06, 06-08, 06-13]

actuals:
  tokens: 13318
  tasks: 3
  commits: 3
  plan_head_before: 8e3ba2f29671831a9dc52202ecf2baf15753d2ca
  plan_head_after: f140f8711be35a66eddd7cfb7572396eef9974d8

tech-stack:
  added: []
  patterns:
    - "TouchTarget capture on Down by fingerId with orphan Move/Up/Cancel rejection"
    - "Explicit-intent WorldClickGate + CancelContext generation cleanup"
    - "InputPreference (Auto/Touch/MouseKeyboard) applied prior to event drain"

key-files:
  created: []
  modified:
    - Domain/Input/FingerRouter.cs
    - Domain/Input/WorldClickGate.cs
    - Domain/Input/InputModePolicy.cs
    - Core/Touch/TouchEngineSystem.cs
    - Core/Touch/InputModeManager.cs
    - Core/Touch/SdlTouchBridge.cs
    - Core/Input/InputInjector.cs
    - Core/Input/MobileControlPlayer.cs
    - Core/Screens/MobileInventorySystem.cs
    - Core/Screens/MobileMainMenuSystem.cs
    - Core/ModUi/UniversalModUiSystem.cs
    - Core/HUD/HudRuntimeBridge.cs
    - Core/Debug/DiagnosticOverlaySystem.cs
    - Common/Config/MobileConfig.cs
    - tests/tModMobile.Domain.Tests/FingerRouterTests.cs
    - tests/tModMobile.Domain.Tests/ModUiDomainTests.cs
    - tests/tModMobile.Domain.Tests/InputModePolicyTests.cs

key-decisions:
  - "Separar HitTest de execução em MobileInventorySystem e UniversalModUiSystem para confirmar toques comuns somente no Up interno."
  - "Vincular WorldClickGate.ShouldSuppressMouseLeft à intenção explícita (UseItemHeld, AutoSwingPulse, primary unclaimed, quickTap ou uiClickAuthorized) e limpar Player.controlUseItem mesmo sob debuff."
  - "Capturar valores prévios de SDL_HINT_TOUCH_MOUSE_EVENTS e SDL_HINT_MOUSE_TOUCH_EVENTS na inicialização da ponte SDL e restaurá-los ao desativar ou descarregar."

patterns-established:
  - "FingerRouter.TryRoute: captura única no Down, recusa Down duplicado e eventos órfãos."
  - "TouchEngineSystem.CancelContext: limpa roteador, gestos, HUD, injetor e estados de UI própria em qualquer mudança de contexto."

requirements-completed: [INPT-01, INPT-02, INPT-03, INPT-04, HUD-07, MODU-02]

coverage:
  - id: D1
    description: "Roteamento exclusivo por fingerId com TouchTarget estável, confirmação no Up interno e rejeição de órfãos/Down duplicado"
    requirement: INPT-01
    verification:
      - kind: unit
        ref: "tests/tModMobile.Domain.Tests/FingerRouterTests.cs"
        status: unknown
      - kind: other
        ref: "git diff --check HEAD"
        status: pass
    human_judgment: true
    rationale: "dotnet test roda no GitHub Actions (ambiente Android proot sem .NET SDK) e comportamento multi-touch real requer verificação no RALauncher SM-A736B."
  - id: D2
    description: "Supressão de ataque residual (04 D-07) via intenção explícita em WorldClickGate, InputInjector, MobileControlPlayer e CancelContext"
    requirement: INPT-02
    verification:
      - kind: unit
        ref: "tests/tModMobile.Domain.Tests/ModUiDomainTests.cs#WorldClickGate_SuppressesStrayMouseLeftWhenOnlyMovingOrTransitioning"
        status: unknown
      - kind: other
        ref: "git diff --check HEAD"
        status: pass
    human_judgment: true
    rationale: "Exige execução da suíte no GitHub Actions e reprodução de 04 D-07 no SM-A736B."
  - id: D3
    description: "InputPreference (Auto/Touch/MouseKeyboard), limites E07/E08 e restauração de hints SDL"
    requirement: INPT-04
    verification:
      - kind: unit
        ref: "tests/tModMobile.Domain.Tests/InputModePolicyTests.cs"
        status: unknown
      - kind: other
        ref: "git diff --check HEAD"
        status: pass
    human_judgment: true
    rationale: "Exige execução da suíte no GitHub Actions e validação de hints/alternância de modo no aparelho."

duration: 5min
completed: 2026-12-25
status: complete
---

# Phase 06 Plan 02: Roteamento de Toques, WorldClickGate e Modo de Entrada Summary

**Roteamento exclusivo por `fingerId` com alvo estável (`TouchTarget`), bloqueio de uso residual de item no movimento/transições (`WorldClickGate` + `CancelContext`) e preferência de entrada (`Auto`/`Touch`/`MouseKeyboard`) com restauração de hints SDL**

## Performance

- **Duration:** 5 min
- **Started:** 2026-12-25T21:34:43Z
- **Completed:** 2026-12-25T21:39:34Z
- **Tasks:** 3
- **Files modified:** 17

## Accomplishments
- `FingerRouter.TryRoute` e `CancelAll` implementados com `TouchTarget` estável, rejeição de eventos órfãos e `Down` duplicado, e exclusão de toques consumidos do ponteiro primário.
- `TouchEngineSystem` sincroniza modo e geometria antes e durante o lote, prioriza editor → UI própria (teclado/cursor/inventário) → UI externa → HUD → mapa → mundo, remove captura diagnóstica e chama apenas o consumidor eleito.
- `WorldClickGate.ShouldSuppressMouseLeft`, `InputInjector`, `MobileControlPlayer` e `CancelContext` eliminam escrita sintética indevida de `MouseLeft` e `controlUseItem` em movimento isolado, `AimOnly`, debuffs e transições de tela.
- `InputPreference` (`Auto`, `Touch`, `MouseKeyboard`) adicionado ao `MobileConfig`, `InputModeManager` e `InputModePolicy` (com validação de escala inválida → `1` e janela inclusiva de `250 ms`), além da captura/restauração de `SDL_HINT_TOUCH_MOUSE_EVENTS` e `SDL_HINT_MOUSE_TOUCH_EVENTS` no `SdlTouchBridge`.

## Task Commits

Each task was committed atomically on `master`:

1. **Task 1: 06-02-1 — Tocar a mochila já aberta uma vez sem acionar o mundo** - `85a5c09` (feat)
2. **Task 2: 06-02-2 — Impedir uso residual no movimento e nas transições** - `2105508` (fix)
3. **Task 3: 06-02-3 — Preservar a troca manual e automática com SDL ou ponteiro** - `f140f87` (feat)

## Files Created/Modified
- `Domain/Input/FingerRouter.cs` - `TouchTarget`, `TryRoute`, `CancelAll`, rejeição de órfãos/duplicados e filtro de consumidos.
- `Domain/Input/WorldClickGate.cs` - Autorização explícita de `MouseLeft` vinculada à intenção do quadro.
- `Domain/Input/InputModePolicy.cs` - `InputPreference`, `ApplyPreference` e correção de escala inválida (`<= 0` ou não finita → `1`).
- `Core/Touch/TouchEngineSystem.cs` - Despacho exclusivo por `TouchTarget`, `CancelContext`, `ResolveTouchTarget` com fallback nativo sem `HudAtlas.IsLoaded`.
- `Core/Touch/InputModeManager.cs` - Exposição de `Preference` e `ApplyPreference`.
- `Core/Touch/SdlTouchBridge.cs` - Captura e restauração de `SDL_HINT_TOUCH_MOUSE_EVENTS` e `SDL_HINT_MOUSE_TOUCH_EVENTS`.
- `Core/Input/InputInjector.cs` - Bloqueio de `MouseLeft` sintético mesmo com `AimStick` ativo em `AimOnly`.
- `Core/Input/MobileControlPlayer.cs` - Limpeza explícita de `controlUseItem` em debuffs e ausência de intenção.
- `Core/Screens/MobileInventorySystem.cs` - Separação entre `HitTest` e execução confirmada no `Up` interno.
- `Core/Screens/MobileMainMenuSystem.cs` - `CancelContext` para zerar arraste/velocidade.
- `Core/ModUi/UniversalModUiSystem.cs` - Separação entre `HitTest`/`HitTestExternalUi` e execução, `IsUiClickAuthorized` e `CancelContext`.
- `Core/HUD/HudRuntimeBridge.cs` - Remoção da captura diagnóstica (`_diagClaimFingers`, `hudClaimTestRect`, `isDiagClaim`).
- `Core/Debug/DiagnosticOverlaySystem.cs` - Remoção das referências a `HudClaimTestRect`.
- `Common/Config/MobileConfig.cs` - Propriedade `InputPreference` (`Auto` por padrão).
- `tests/tModMobile.Domain.Tests/FingerRouterTests.cs` - Casos de `TryRoute`, `CancelAll`, órfãos, `Down` duplicado e consumidos.
- `tests/tModMobile.Domain.Tests/ModUiDomainTests.cs` - Caso atualizado de `WorldClickGate`.
- `tests/tModMobile.Domain.Tests/InputModePolicyTests.cs` - Casos de `InputPreference`, janela `249/250/251 ms`, limiar `12 * s` e escala/entrada inválida.

## Decisions Made
- Mantido `FingerRouter.Route` delegando a `TryRoute` para compatibilidade com testes existentes enquanto novos fluxos usam `TryRoute` + `TouchTarget`.
- Em `MobileControlPlayer.SetControls`, `Player.controlUseItem = false` agora é garantido tanto sob debuff (`frozen`/`stoned`/`webbed`) quanto quando não há intenção explícita (`UseItemHeld`, `AutoSwingPulse`, `HasUnclaimedWorldUse`).

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] Escala negativa ou zero em InputModePolicy.OnPointerEvent**
- **Found during:** Task 3 (InputModePolicyTests)
- **Issue:** `Math.Clamp(responsiveScale, MinResponsiveScale, MaxResponsiveScale)` transformava escala inválida `<= 0` em `0.5f` em vez de `1f` (E08).
- **Fix:** Adicionada guarda `responsiveScale > 0f` junto de `float.IsFinite(responsiveScale)` para usar `1f` quando inválida.
- **Files modified:** `Domain/Input/InputModePolicy.cs`
- **Verification:** Verificado por leitura e coberto em `InputModePolicyTests.InvalidScaleDefaultsToOne_AndNonFiniteInputDoesNotAlterMode`.
- **Committed in:** `f140f87` (Task 3 commit)

---

**Total deviations:** 1 auto-fixed (1 bug)
**Impact on plan:** Correção pontual exigida pela especificação E08; sem escopo extra.

## Issues Encountered
- `dotnet test` e build `.tmod` não executados localmente conforme restrição de `ENVIRONMENT.md` (dispositivo Android proot sem `.NET SDK`); pendentes de execução no GitHub Actions após Wave 1.
- Verificação ao vivo no RALauncher (`SM-A736B`, caso 04 D-07 e hints SDL) pendente de execução após o build do `.tmod` no CI.

## User Setup Required
None - no external service configuration required.

## Next Phase Readiness
- Commits `85a5c09`, `2105508` e `f140f87` prontos em `master` para compilação, testes xUnit e empacotamento `.tmod` no GitHub Actions, seguidos de teste ao vivo no `SM-A736B`.

## Self-Check: PASSED
- Commits `85a5c09`, `2105508`, `f140f87` verificados no histórico de `master`.
- `git diff --check` passou em todas as tarefas sem erros de formatação/espaços.

---
*Phase: 06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou*
*Completed: 2026-12-25*
