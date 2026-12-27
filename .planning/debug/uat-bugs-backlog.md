# Backlog de Bugs e Ajustes — UAT Manual (Fase 06)

> Lista viva para resolver tudo em lote quando o usuário finalizar a rodada de testes manuais no `SM-A736B` / RALauncher.
> Status atual: **corrigido em lote na branch `master` — aguardando reteste manual no RAL**.

## Bugs Críticos (Runtime)

- **[BUG-01] Sem nenhuma UI dentro do mundo (HUD/UI invisível), apesar de o jogo responder aos comandos**
  - **Evidência (`client.log`):** `InvalidOperationException: Begin has been called before calling End after the last call to Begin.` em loop a partir do carregamento do mundo (`GameInterfaceLayer.Draw` ← `LegacyGameInterfaceLayer.DrawSelf` ← `GameInterfaceLayer.Draw`).
  - **Causa raiz:** `Core/Screens/MobileMainMenuSystem.cs:145-157` envolve `"Vanilla: Ingame Options"` em um `LegacyGameInterfaceLayer` e chama `original.Draw()` dentro do callback (que já está dentro de `SpriteBatch.Begin()`). Isso dispara `Begin()` duas vezes todo frame e aborta `Main.DrawInterface` antes de desenhar HUD/UI.
  - **Correção planejada:** usar `layers[i].Active = !IsInWorldMenuActive` em vez de chamar `original.Draw()` dentro de outro `LegacyGameInterfaceLayer`.

- **[BUG-02] Bug de toque ao interagir com interfaces de outros mods / UIs externas**
  - **Causa raiz (`Core/ModUi/UniversalModUiSystem.cs`):**
    - `if` duplicados sem guarda nas linhas 199–200 (`ImeDebouncer.MirrorBarVisible && TextOwner.ShouldMirror` seguido de `ImeDebouncer.MirrorBarVisible`) e linhas 224–225 (`config.VirtualCursorFallback && HudAtlas.IsLoaded` seguido de `config.VirtualCursorFallback`).
    - Em `modui:gesture` (linhas 354–391): `TouchPhase.Down` não segura `mouseLeft` (só injeta um pulso de 1 frame no `Up`) e não há guarda de dedo único (`_dragFingerId`/`_downFingerId`), quebrando sliders, arrastes e cliques em mods de terceiros e UIs nativas.
  - **Correção planejada:** remover os `if` duplicados, adicionar guarda de dedo único e encaminhar `mouseLeft` down/hold/up/scroll/right-click corretamente para UIs externas.

## Menus Fora da Gameplay (Substituição + Visual + Funcionalidades)

- **[BUG-03] Menus sobrepõem a interface nativa em vez de substituí-la**
  - **Causa raiz:** `Core/Debug/DiagnosticOverlaySystem.cs:57-85` chama `orig(self, gameTime)` (`Main.DrawMenu`) e desenha o overlay por cima. Apenas `"Vanilla: Ingame Options"` tentava suprimir o original.
  - **Correção planejada:** interceptar e suprimir a renderização nativa dos `menuMode`/`UIState` cobertos (`ClassicTitle`, `CharacterSelect`, `WorldSelect`, `WorldLoad`, `Settings`) para substituir de verdade, sem duplicação visual.

- **[BUG-04] Visual fora da gameplay com cara de template / wireframe**
  - **Causa raiz:** `Core/Screens/MobileMainMenuSystem.cs` desenhou caixas sólidas com `WhitePixel` e substitutos em texto (inicial no lugar do personagem, `"X"` no lugar da lixeira) em vez de reutilizar os assets reais disponíveis em runtime (`Terraria/Content/Images/UI/`).
  - **Correção planejada:** usar sprites e fontes nativas do Terraria em runtime (`PanelBackground`, `PanelBorder`, `InnerPanelBackground`, `PlayerBackground`, `Main.PlayerRenderer`, `Heart`/`Mana`, `ButtonPlay`/`ButtonDelete`/`ButtonFavorite*`/`ButtonRename`, `IconCorruption`/`IconCrimson`/`IconHallow*`, `FontAssets.DeathText`, `UIWorldLoad` nativo) + pixel art autoral limpa onde for exclusivo do Mobile. Não copiar assets de APK.

- **[BUG-05] Funcionalidades ausentes nos menus fora da gameplay**
  - **Seleção (`F4`):** faltam Favoritar, Renomear, Nuvem, Semente (seed), tempo jogado, retrato real do personagem e ícone do mundo/bioma.
  - **Configurações (`F2`):** `GetSettingsCategories()` só expõe 1–3 opções fixas por categoria (e duplica `Main.showItemText` em `Efeitos`); faltam as opções reais do Terraria/tModLoader (idioma, vídeo/iluminação, sliders contínuos de áudio, controles, cursor, acesso a `ModConfig`, etc.).
  - **Criação de Personagem/Mundo:** `MenuScreenKind.Creation` fica sem layout mobile próprio.
  - **Título (`F1`):** faltam links/atalhos extras do tModLoader (Workshop etc.).
  - **Carregamento (`F5`):** `TipText` está sempre vazio (`string.Empty`).

## Achados já registrados no Code Review (`06-REVIEW-DISPOSITION.md`)

- **`CR-06-01` [High]** `Common/Config/MobileConfig.cs:125-130`: `OnChanged()` pode sobrescrever `HotbarOrientation` alterada pelo usuário em runtime.
- **`CR-06-02` [High]** `Core/Touch/TouchEngineSystem.cs:54-67`: `CancelContext()` não reseta estado de drag/dedo em `TouchControlsEditorSystem` e `MobileInventorySystem`.
- **`CR-06-03` [Medium]** Falta guarda de dedo único em `MobileInventorySystem`, `MobileMainMenuSystem`, `UniversalModUiSystem`.
- **`CR-06-04` [Medium]** `Core/Screens/MobileInventorySystem.cs`: falta `Unload()` para limpar estado estático.
- **`CR-06-05` [Medium]** `Core/Screens/MobileInventorySystem.cs:759-760`: `inv:housing:world` ignora `CameraZoom` e `gravDir`.
- **`CR-06-06` [Low]** `Core/ModUi/UniversalModUiSystem.cs`: `if` duplicados (absorvido em `BUG-02`).
- **`CR-06-07` [Low]** `.github/workflows/build.yml`: falta `timeout-minutes` explícito.

## Corrigido anteriormente

- ~~Crash no carregamento (`SDL Error: Unknown touch finger` / `ArgumentException: '104' cannot be greater than -104`)~~ — corrigido em `3e48f0f` (CI `51867345578`).


---

## Leva 2 — UAT Manual (pós-CI `51937545843`, 2026-12-26)

> Status: **corrigido em lote na branch `master` — aguardando reteste manual no RAL**.

- **[BUG-06] Sem forma de acessar o inventário (e de lá acessar as configurações)**
  - Não há botão/caminho acessível na tela de gameplay para abrir o inventário e, a partir dele, chegar às configurações.

- **[BUG-07] Compatibilidade com Terraria Overhaul — mira faz o personagem olhar para um lado só**
  - Com o *Terraria Overhaul* ativo, certas interações não funcionam como esperado: ao usar a mira, o personagem fica olhando para um lado só em vez de acompanhar a direção da mira.

- **[BUG-08] Cursor segue o dedo mesmo sobre a HUD (ex.: personagem olhando para baixo)**
  - Mesmo tocando em botões/controles da HUD (sem interagir com o mundo), o cursor acompanha a posição do dedo, podendo fazer o personagem olhar para baixo/direção do botão. (Pode ter influência do *Terraria Overhaul*, mas vale isolar na origem.)

- **[BUG-09] Gancho (grapple) não atira na direção desejada**
  - Em consequência do problema da mira (`BUG-07`/`BUG-08`), o gancho não é disparado na direção pretendida pelo jogador.

- **[BUG-10] Cursor não fica atrelado à mira**
  - Diferente do Terraria Mobile, o cursor visual não acompanha a mira (embora a mira ainda funcione).

- **[BUG-11] Modos de mira do Terraria Mobile ausentes / incompletos**
  - No Terraria Mobile a mira possui dois modos:
    1. **Bloco por bloco** (ícone `+`) — precisão de tile.
    2. **Mira rápida** (ícone círculo) — alcance mais curto e ágil.
  - Deve ser possível direcionar tanto **tocando na tela** (semelhante ao mouse) quanto usando o **direcional de mira**.

- **[BUG-12] Botão de clique direito (Interagir) não mantém o clique ao segurar**
  - Segurar o botão de clique direito não mantém o pressionamento contínuo (comportamento anormal / apenas pulso).


---

## Leva 3 — Pivô para UI Nativa Adaptada + Toque Universal + Barra de Atalhos PC (2026-12-26)

> Status: **corrigido na branch `master` — aguardando reteste manual no RAL**.

- **Substituição de menus e inventário desativada:** `MobileMainMenuSystem` (`IsActive => false`, `IsInWorldMenuActive => false`) e `MobileInventorySystem` (`IsActive => false`, `IsGridReplaced => false`) deixam 100% da UI nativa do Terraria/tModLoader ativa (inventário, equipamento, criação, baús, lojas, menus, configurações, escala da UI e cor do cursor), mantendo apenas a HUD touch de gameplay e o analógico esquerdo durante o inventário.
- **Toque universal em qualquer UI corrigido:** `HudRuntimeBridge` não engole mais toques fora do analógico esquerdo com inventário aberto; `ModUiGestureTranslator` ganhou `dragThresholdPx` escalado (~24dp) para evitar que tremor de dedo vire rolagem; `UniversalModUiSystem` separa rolagem vertical de arraste horizontal (sliders), suporta clique direito contínuo e mantém `CacheMousePositionForZoom()` sincronizado sem conflito com `InputInjector`.
- **Atalhos PC no toque:** barra compacta no topo direito (`KB`, `ESC`, e no inventário: `Dir`, `Shift`, `Alt`, `Ctrl`) com envio real de `Keys.Escape` e modificadores nativos.


---

## Leva 4 — UAT Manual (pós-CI `51944483563`, 2026-12-26)

> Status: **UAT manual pós-CI `51960482614` concluído em 2026-12-27.** Resolução (`BUG-17`) trocando corretamente, escala (`BUG-14`/`BUG-19`) aceitável, toque/scroll (`BUG-16`/`BUG-18`) muito mais consistentes. Pendentes documentados: `BUG-15` (sprites destacados na mira ainda flickam) e `BUG-13` (chat, adiado).

- **[BUG-13] Chat completamente quebrado *(adiado — trabalhar com calma depois)***
  - Abrir o chat levanta a tela para cima, abre o teclado e fecha antes de conseguir digitar.
  - Mesmo que desse para digitar, não é possível visualizar o que está sendo escrito.

- ~~**[BUG-14] Escala da interface (`UIScale`) não muda nada**~~ — *validado em UAT (2026-12-27): escala aceitável.*

- **[BUG-15] Cursor `+` e ícone da picareta / sprites destacados na mira ficam flickando (piscando)** *(parcial — documentado para corrigir depois)*
  - Ao equipar/segurar uma picareta, o símbolo `+` da mira e o ícone ficam flickando em vez de permanecerem fixos.
  - **Reteste pós-CI `51960482614` (2026-12-27):** ocorre com qualquer item destacado na mira (blocos ou ferramentas); mantido apenas documentado por enquanto.

- ~~**[BUG-16] Toque inconsistente no inventário e proposta de gestos configuráveis**~~ — *validado em UAT (2026-12-27): toque muito mais consistente; botão `Jogar` funcionando e segurar o dedo também solta o item no chão.*

- ~~**[BUG-17] Não é possível trocar a resolução (só aparece uma opção)**~~ — *validado em UAT (2026-12-27): resolução pode ser trocada.*

- ~~**[BUG-18] Não dá para rolar (scroll) a interface do Terraria arrastando o dedo**~~ — *validado em UAT (2026-12-27): rolagem funcionando corretamente.*

- ~~**[BUG-19] Interfaces pequenas demais (aproveitar melhor a tela no mobile)**~~ — *validado em UAT (2026-12-27): escala/tamanho aceitáveis.*

- **[BUG-20] Janelas nativas/modded ainda levemente fora do centro** *(aberto — para próxima rodada)*
  - Em `UIWorldSelect`, `UICharacterSelect`, `UIModConfig` e `ConfigurationState` (Terraria Overhaul), as janelas ficaram mais próximas do centro após o CI `51960482614`, mas ainda não estão totalmente centralizadas.
