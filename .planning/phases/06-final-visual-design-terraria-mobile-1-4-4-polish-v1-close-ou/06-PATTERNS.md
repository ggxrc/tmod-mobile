# Fase 06 — Mapa de padrões da v1

25/12/2026 · Prevalece a decisão de 06-UI-SPEC.md sobre a fase 02. A barra 2×5 expandida e as poções à esquerda valem para instalações sem configuração anterior. Só o inventário comum admite movimento e salto com a mochila aberta.

## File Classification

Cada nome entre chaves expande para um arquivo. Os 35 alvos abaixo são extensões de arquivos rastreados. Os exemplos da última coluna indicam o trecho mais próximo a reutilizar.

| Alvos | Papel | Fluxo | Análogo |
|---|---|---|---|
| `Core/Touch/TouchEngineSystem.cs`, `Core/Input/{InputInjector,MobileControlPlayer}.cs` | controlador | eventos | FingerRouter 27–51, mesmo fluxo |
| `Domain/Input/FingerRouter.cs`, `Domain/ModUi/ModUiDomain.cs` | modelo | eventos | FingerRouter 66–74 |
| `Core/Debug/DiagnosticOverlaySystem.cs`, `Core/Screens/MobileMainMenuSystem.cs`, `Core/ModUi/UniversalModUiSystem.cs` | componente | eventos | DiagnosticOverlaySystem 18–32, 57–87 |
| `Common/Config/MobileConfig.cs`, `Domain/Hud/HudEnums.cs` | configuração | transformação | HudEnums 16–20 |
| `Domain/Hud/{HudLayoutBuilder,HudVisibilityPolicy}.cs`, `Domain/Editor/ProfileLayoutApplier.cs` | utilitário | transformação | HudLayoutBuilder 91–130, 221–250 |
| `Core/HUD/{HudRuntimeBridge,MobileHudRenderer,MobileHudSystem}.cs` | componente | eventos | HudRuntimeBridge 187–213 |
| `Domain/Screens/MobileScreensDomain.cs`, `Core/Screens/MobileInventorySystem.cs` | modelo e controlador | eventos | MobileScreensDomain 16–67, MobileInventorySystem 158–164 |
| `Domain/Editor/{EditorSessionState,LayoutProfile}.cs`, `Core/Editor/TouchControlsEditorSystem.cs` | modelo e persistência | eventos e arquivo | EditorSessionState 15–47 |
| `Core/Assets/HudAtlas.cs`, `Domain/Hud/HudAtlasMap.cs` | utilitário | transformação | HudAtlas 76–92, HudAtlasMap 18 |
| `scripts/generate_hud_atlas.py`, `Assets/Textures/MobileHudAtlas.png` | gerador e recurso | arquivo | generate_hud_atlas 575–606, 636–664 |
| `.github/workflows/build.yml`, `.gitignore`, `build.txt` | configuração | lote | build.yml 67–88, build.txt 8 |
| `tests/tModMobile.Domain.Tests/{FingerRouter,HudLayoutBuilder,HudVisibilityPolicy,MobileScreensDomain,ModUiDomain,EditorSessionState,LayoutProfileStore}Tests.cs` | teste | eventos e transformação | MobileScreensDomainTests 8–46 |

## Pattern Assignments

- **Entrada.** Em `Core/Touch/TouchEngineSystem.cs:138–157`, arbitrar antes dos consumidores. Copiar de `Domain/Input/FingerRouter.cs:29,51` a resolução no Down (`TouchLayer owner = hitTest(screenPos);`) e a retenção no Move (`return existing.Owner;`). Corrigir 54–63 e 73 para impedir que Move ou Up órfão recapture ou acione o mundo após cancelamento. Reservar um único emissor de rolagem entre MobileMainMenuSystem 56 e UniversalModUiSystem 346.
- **Menu e IME.** Em `Core/Debug/DiagnosticOverlaySystem.cs:59–87`, manter `orig(self, gameTime);` uma vez e o fechamento em finally (`if (begun)` seguido de `Main.spriteBatch.End();`). Separar a guarda do diagnóstico para desenhar menu, prévia e teclado com ele desligado. Vincular o espelho ao campo conhecido, sem expor texto sensível. Preservar navegação nativa em tela desconhecida.
- **Geometria.** Preservar `Horizontal = 0` e `Vertical = 1` e distinguir opção antiga omitida do primeiro uso antes de alterar MobileConfig 51. Em `Core/HUD/HudRuntimeBridge.cs:209–210`, reutilizar a projeção abaixo no desenho, toque e prévia. Manter o teste `ctrl.IsVisible && ctrl.HitRect.Contains(pos.X, pos.Y);` de HudLayoutBuilder 250. Separar visibilidade do analógico direito em repouso da autorização de ataque.

```csharp
AppliedHudLayout applied = ProfileLayoutApplier.Apply(baseLayout, TouchControlsEditorSystem.ActiveProfileForHud, safeArea, scale);
CurrentLayout = applied.Layout;
```

- **Inventário.** Usar a mesma projeção dos índices 0–9 na barra e na grade, sem mover dados. Vincular SelectedSlot, ComputeSplitAmount e ShouldCraftRepeat de `Domain/Screens/MobileScreensDomain.cs:19–40` às ações. Seguir `Core/Screens/MobileInventorySystem.cs:162` com `Add("LootAll", 72, () => ChestUI.LootAll());` para delegar ao jogo. Trocar a guarda por slot isolado de 43–67 do domínio pela revalidação de vendedor, contexto, operação, slot, item, quantidade e preço no segundo toque a partir de 10.000 cobres.
- **Editor.** Estender `WorkingCopy = activeProfile.Clone();` de `Domain/Editor/EditorSessionState.cs:18` à coleção e índice. Rever TouchControlsEditorSystem 115–153 para fechar só após gravar com sucesso, preservando arquivo ilegível e rascunho. Validar o vínculo lógico em 59 e liberar teclas na saída.
- **Atlas.** Reusar `public static readonly AtlasRect WhitePixel = new(248, 0, 4, 4);` de `Domain/Hud/HudAtlasMap.cs:18` no diagnóstico 100. Os ícones seguem `Texture2D? itemTex = HudAtlas.GetItemTexture(item.type);` de MobileHudRenderer 526. Sincronizar recortes, PNG, contagens do gerador 576 e HudLayoutBuilderTests 193–211. Ampliar a verificação de MagicPixel na CI e excluir anexos locais do Git e pacote.

## Shared Patterns

Camadas físicas seguem `InterfaceScaleType.None` em MobileHudSystem 80, MobileInventorySystem 55, UniversalModUiSystem 236 e TouchControlsEditorSystem 444. Converter apenas na fronteira nativa. Atlas indisponível desativa capturas próprias. Preservar a âncora Vanilla: Inventory.

Seguir `tests/tModMobile.Domain.Tests/MobileScreensDomainTests.cs:1–2,11` com `using tModMobile.Domain.Screens;`, `using Xunit;` e `Assert.False(MobileInventoryState.CanTrashItem(isFavorited: true));`. Cobrir cancelamento e primeiro toque, perfis antigos e falha de gravação, 50 índices únicos, três orientações, movimento sem ataque, repetição e preço alterado. Executar xUnit em Actions.

## No Analog Found

Não há exemplo completo de painel em nove partes, transação nativa de loja ou cobertura de todas as transições do menu. Integrar nas superfícies acima e verificar no RAL conforme 06-VALIDATION.md. Nenhum arquivo novo é obrigatório pelo mapa.
