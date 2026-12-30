# Fase 06 — Pesquisa para o acabamento visual da v1

<user_constraints>

## User Constraints

- Usar a interface Mobile 1.4.6.2 como referência de composição para o mod cliente de 1.4.4.9+2026.10.3.1. Manter recursos autorais e texturas disponíveis no jogo. Não copiar imagens, dados pessoais, cenas, logotipos ou conteúdo de APK. [CITED: orientação do usuário, seis referências visuais e .planning/REQUIREMENTS.md:54-56,71-83]
- Preservar os controles e perfis configuráveis. Entrada no editor e ativação do cursor virtual exclusivamente pelo ModConfig. Não acrescentar botão flutuante permanente. Manter a troca automática para mouse/teclado, os mods adjacentes e as ações nativas. [CITED: 02-CONTEXT.md:31-54, 03-CONTEXT.md:21-35, 04-CONTEXT.md:24-37, 05-CONTEXT.md:20-39]
- Não há decisões adicionais de um CONTEXT da fase 06. Usar a especificação visual da fase para resolver diferenças de composição. Excluir o backlog de v2. [CITED: orientação do orquestrador e .planning/REQUIREMENTS.md:58-69]

</user_constraints>

## Summary

A fase pede “Visual close-out of v1 (deferred from Phases 3–5 per user directive)”. O roteiro marca as fases anteriores como funcionais. A implementação observada exige distinguir acabamento de integração pendente. O sistema de menus calcula rolagem, o editor monta barras e o inventário sobrepõe atalhos. Um toque pode passar por mais de um consumidor antes da arbitragem. [VERIFIED: .planning/ROADMAP.md:103-108,117-122] [VERIFIED: Core/Screens/MobileMainMenuSystem.cs:14-58, Core/Editor/TouchControlsEditorSystem.cs:447-473, Core/Screens/MobileInventorySystem.cs:38-82, Core/Touch/TouchEngineSystem.cs:124-157]

**Recomendação principal** — Primeiro resolver a propriedade do toque e o desenho em menus. Depois compartilhar a geometria de desenho e interação e o atlas entre superfícies. Para encerrar v1, exigir evidência de que os controles visíveis executam a ação correta. Registrar lacunas funcionais separadamente se o escopo aprovado for só visual. [CITED: .planning/REQUIREMENTS.md:4-8,18-20,49-56]

## Architectural Responsibility Map

| Capacidade | Responsável | Integração e motivo |
|---|---|---|
| Entrada e coordenadas | Ponte SDL e domínio puro | Centralizar dedo, escala e área segura antes de despachar. [VERIFIED: Core/Touch/TouchEngineSystem.cs:106-157, Domain/Input/FingerRouter.cs:21-75] |
| HUD e editor | Domínio de layout e perfis | Compartilhar retângulos e raios da prévia com o jogo. O adaptador já produz `CurrentLayout = applied.Layout`. [VERIFIED: Core/HUD/HudRuntimeBridge.cs:197-214] |
| Estado do jogo, inventário e menus | Adaptadores do cliente tML | Deixar ações, progressão e dados com o jogo. Preservar `"Vanilla: Inventory"`. [VERIFIED: Core/Screens/MobileInventorySystem.cs:38-55,99-105,158-174] |
| Apresentação | Renderizadores do mod | Atlas local e ícones carregados por `GetItemTexture`. Usar `SamplerState.PointClamp` na passagem do mod. [VERIFIED: Core/Assets/HudAtlas.cs:29-47,76-92, Core/HUD/MobileHudRenderer.cs:152-163] |

<phase_requirements>

## Phase Requirements

Mapeamento de regressão da v1. A fase 06 tem um objetivo textual e mantém os IDs originais. [VERIFIED: .planning/ROADMAP.md:103-108, .planning/REQUIREMENTS.md:85-117]

| IDs | Cobertura necessária |
|---|---|
| VISL-01, BUILD-01, BUILD-02 | Atlas, painéis de nove partes, ícones vanilla, empacotamento limpo e somente cliente. [CITED: .planning/REQUIREMENTS.md:12-13,56] |
| INPT-02, INPT-03, INPT-04, INPT-05 | Sem vazamento entre camadas, escala, transição de modo e diagnóstico. [CITED: .planning/REQUIREMENTS.md:18-21] |
| HUD-01, HUD-02, HUD-03, HUD-04, HUD-05, HUD-06, HUD-07 | Sticks, arco, ações rápidas, dez espaços, mapa e ocultação contextual. [CITED: .planning/REQUIREMENTS.md:25-31] |
| EDIT-01, EDIT-02, EDIT-03 | Prévia editável, controles e perfis persistentes, teclas de mods. [CITED: .planning/REQUIREMENTS.md:35-37] |
| MODU-01, MODU-02, MODU-03, MODU-04, MODU-05 | Preservação de camadas, gestos, margens, teclado, espelho e cursor. [CITED: .planning/REQUIREMENTS.md:41-45, 04-CONTEXT.md:32-34] |
| SCRN-01, SCRN-02, SCRN-03, SCRN-04 | Abas, itens, baús, lojas, criação e menus até entrar no mundo. [CITED: .planning/REQUIREMENTS.md:49-52] |

</phase_requirements>

## Project Constraints (from AGENTS.md)

Regras globais e locais de trabalho. [CITED: AGENTS.md fornecido pelo usuário, ENVIRONMENT.md local e Ponytail full]

- Ler e preservar o arquivo local de ambiente fora do Git. Em Android, usar `phone` para comandos e avisos, sem ler `rish` diretamente. Para texto acentuado, testar com o teclado real. Builds de APK usariam `buildapk`, fora deste escopo.
- Sem instalações, Gradle, SDK/NDK, outro JDK ou .NET local. Testes C# e empacotamento em Actions. Manter somente a última build e remover temporários da tarefa. Confirmar `master` antes de commits. Não criar ou trocar branch, nem fazer push sem pedido explícito.
- Ponytail completo com GSD. Conferir chamadores, reutilizar estruturas, testar lógica arriscada, manter critérios, `read_first`, `<threat_model>`, `Artifacts this phase produces` e `<automated>`. Decisões rotineiras autônomas. Proteger dados e ações irreversíveis, comunicar riscos e omissões ao final.

## Standard Stack

| Componente existente | Uso |
|---|---|
| `TML_VERSION: v2026.10.3.1`, `side = Client` | Preservar a versão fixada e o contrato do mod. [VERIFIED: .github/workflows/build.yml:15-31, build.txt:1-8] |
| `<TargetFramework>net8.0</TargetFramework>`, `Include="xunit" Version="2.9.3"` | Testes puros em CI, com `Domain\**\*.cs` vinculado. [VERIFIED: tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj:1-17] |
| Python 3 com biblioteca padrão | Gerar e versionar `Assets/Textures/MobileHudAtlas.png`. Manter `ATLAS_SIZE = 256` enquanto couber. [VERIFIED: scripts/generate_hud_atlas.py:1-26,636-664] |

**Package Legitimacy Audit** — Nenhuma instalação proposta. Manter as versões existentes e os recursos do runtime. [CITED: .planning/STATE.md:63-68]

## Architecture Patterns

### System Architecture Diagram

```text
SDL → modo atual + área segura → dono do dedo
                                ├─ editor aberto → prévia e cópia de trabalho
                                ├─ alvo próprio → ação validada → API do jogo
                                ├─ UI nativa → gesto único → injeção no cliente
                                └─ HUD / mapa / mundo → controles existentes
estado + geometria do mesmo quadro → menu? → sim → DrawMenu original → camada local
                                         → não → camadas do jogo → atlas e ícones
```

Fluxo proposto sobre o roteamento atual e as duas entradas de desenho existentes. [VERIFIED: Core/Touch/TouchEngineSystem.cs:131-222, Core/Debug/DiagnosticOverlaySystem.cs:18-88]

### 1. Um gesto, um efeito

A sequência atual chama editor, adaptador universal, inventário e menu antes de `Router.Route`. `CurrentMode = ModeManager.CurrentMode` só ocorre após percorrer os eventos. A UI universal trata `case TouchPhase.Cancel:` como soltura e pode armar clique. O inventário reage em `TouchPhase.Down`. O roteador admite `TouchLayer.Ui` e `TouchLayer.World` como candidatos a mouse. [VERIFIED: Core/Touch/TouchEngineSystem.cs:124-183,198-222, Core/ModUi/UniversalModUiSystem.cs:180-216, Core/Screens/MobileInventorySystem.cs:58-82, Domain/Input/FingerRouter.cs:89-104]

- Sincronizar modo e visibilidade antes do primeiro evento que altera o modo. Reter o alvo por dedo até soltar ou cancelar. Excluir dedos consumidos da injeção e da rolagem genérica. Cancelar sem clique, limpar pulsos, inércia e arrastes em troca de contexto. Dividir a UI em alvos próprios, incluindo teclado e cursor, e repasse a UI externa. [CITED: .planning/REQUIREMENTS.md:18-20,41-45]
- Usar coordenadas físicas para as camadas `InterfaceScaleType.None`. Converter para UI só na fronteira com o componente nativo. Medir texto, inclusive PT-BR, e limitar o retângulo inteiro após escala e deslocamentos. [VERIFIED: Core/HUD/MobileHudSystem.cs:65-80, Domain/Input/CoordinateMapper.cs:37-80, Domain/Editor/ProfileLayoutApplier.cs:31-58,80-96]

### 2. Título, ajustes, seleção, criação e carregamento

- **Caminho de desenho.** O diagnóstico já registra e remove `On_Main.DrawMenu`, chama `orig(self, gameTime)` e abre seu próprio lote. Reutilizar uma única chamada após o original, fora da condição `!config.ShowDiagnosticOverlay`. Desenhar ali o conteúdo do menu, editor e IME aplicável, seguido do diagnóstico opcional. Separar o conteúdo do gerenciamento de lote, pois o renderizador em jogo começa por `spriteBatch.End()`. Finalizar apenas o lote iniciado pelo mod. [VERIFIED: Core/Debug/DiagnosticOverlaySystem.cs:18-32,57-88, Core/HUD/MobileHudRenderer.cs:152-163, Core/ModUi/UniversalModUiSystem.cs:239-257]
- **Limite do tML.** `ModifyInterfaceLayers` se destina à interface em jogo. `PostUpdateInput` ocorre após a leitura de entrada. O tema `ModMenu` passa pela interface do tema escolhido e pelo logo. O menu do jogo e opções adicionais do tML seguem outros ramos. Evitar trocar o tema selecionado ou presumir que seu desenho substitui a navegação. [CITED: [ModSystem](https://github.com/tModLoader/tModLoader/blob/v2026.10.3.1/patches/tModLoader/Terraria/ModLoader/ModSystem.cs#L257-L297), [MenuLoader](https://github.com/tModLoader/tModLoader/blob/v2026.10.3.1/patches/tModLoader/Terraria/ModLoader/MenuLoader.cs#L104-L136), [Main](https://github.com/tModLoader/tModLoader/blob/v2026.10.3.1/patches/tModLoader/Terraria/Main.cs.patch#L5858-L6186), tModLoader.xml instalado:23484-23490,23521-23527]
- **Interação.** `MobileMainMenuSystem` alimenta `PlayerInput.ScrollWheelDeltaForUI` por inércia, e o adaptador universal também incrementa esse campo. Restringir inércia a listas e zerá-la ao trocar tela. Antes de desenhar alvos ampliados, identificar estado nativo, limites efetivos e ação correspondente. Usar `Main.MenuUI.CurrentState` quando aplicável, distinguir telas clássicas e preservar controles de mods, erros, exclusão e confirmação. Se o alvo não puder ser resolvido, deixar a tela nativa visível e operável. Nunca sobrepor um segundo menu clicável ao original ativo. [VERIFIED: Core/Screens/MobileMainMenuSystem.cs:14-58, Core/ModUi/UniversalModUiSystem.cs:191-196,343-347] [CITED: [Main.MenuUI](https://docs.tmodloader.net/docs/stable/class_main.html), [Main.patch](https://github.com/tModLoader/tModLoader/blob/v2026.10.3.1/patches/tModLoader/Terraria/Main.cs.patch#L2918-L2926)]
- **Geração do mundo.** O patch de `UIWorldLoad` mostra barra, mensagem e progresso total e da etapa. Preservar indicação e dicas nativas, sem simular porcentagem. Validar separadamente geração e entrada em mundo existente. Decorar apenas uma tela reconhecida após o mod carregar, sem bloquear cancelamento ou erros. A cobertura de cada transição pelo postfix requer teste no aparelho [ASSUMED] A1. [CITED: [UIWorldLoad](https://github.com/tModLoader/tModLoader/blob/v2026.10.3.1/patches/tModLoader/Terraria/GameContent/UI/States/UIWorldLoad.cs.patch#L1-L19)]

### 3. HUD e editor

- Nas referências, a barra ocupa duas colunas de cinco no topo esquerdo, com seleção dourada. Os dois sticks ficam nos cantos inferiores e o centro permanece livre. Configurações e seleção usam painéis azuis com título destacado e ações inferiores. O editor agrupa opções no alto e preserva a prévia embaixo. Aproveitar a composição sem reproduzir o cenário. [CITED: seis referências visuais fornecidas para esta pesquisa]
- A configuração atual usa `HotbarOrientation.Horizontal`. O enum contém `Horizontal = 0` e `Vertical = 1`. O construtor distribui dez posições em uma única linha ou coluna. Para 2×5, manter ambas as opções existentes, preservar índices e calcular o recolhimento, o toque e a zona dinâmica juntos. Não deduzir a ordem dos slots pelos itens de uma foto. Confirmar a preferência padrão na especificação da fase antes de alterar o padrão anterior. [VERIFIED: Common/Config/MobileConfig.cs:50-51, Domain/Hud/HudEnums.cs:16-20, Domain/Hud/HudLayoutBuilder.cs:91-130,221-245] [CITED: 02-CONTEXT.md:37-42]
- O editor via `OpenTouchControlsEditor` tem arraste, paleta paginada, incrementos e cópia de trabalho. O nome atual recebe `() => { }`. Trocar ou criar perfil altera a coleção antes de aplicar. Proteger índice e coleção no cancelamento. Usar o deslocamento acumulado desde o início para evitar perder incrementos pequenos ao arredondar para a grade. Mostrar a prévia mesmo fora do mundo, sem presumir jogador ativo. [VERIFIED: Common/Config/MobileConfig.cs:59-71, Core/Editor/TouchControlsEditorSystem.cs:127-153,213-237,263-274,295-326,339-379, Domain/Editor/EditorSessionState.cs:15-47,69-77, Core/HUD/MobileHudRenderer.cs:37-50]
- Aplicar `CurrentOpacities` às bases e ícones dos controles e usar `ColorHex` e `VanillaIconId` com validação e alternativa por rótulo. A ponte calcula multiplicadores, mas a rotina de botões customizados usa opacidade e texto. [VERIFIED: Core/HUD/HudRuntimeBridge.cs:209-213, Domain/Editor/LayoutProfile.cs:26-38, Core/HUD/MobileHudRenderer.cs:126-149]
- A ponte escreve `PlayerInput.Triggers.Current.KeyStatus[assigned[0]] = true`. A versão fixada mantém a enumeração de teclas interna e popula o perfil com nomes completos, inclusive sem tecla física associada. Conservar a leitura do perfil e usar a chave lógica validada. Verificar bordas de pressão e soltura e repetição com mod real. [VERIFIED: Core/Editor/TouchControlsEditorSystem.cs:23-61] [CITED: [KeybindLoader](https://github.com/tModLoader/tModLoader/blob/v2026.10.3.1/patches/tModLoader/Terraria/ModLoader/KeybindLoader.cs#L7-L11), [KeyConfiguration](https://github.com/tModLoader/tModLoader/blob/v2026.10.3.1/patches/tModLoader/Terraria/GameInput/KeyConfiguration.cs.patch#L13-L27), [ModKeybind](https://github.com/tModLoader/tModLoader/blob/v2026.10.3.1/patches/tModLoader/Terraria/ModLoader/ModKeybind.cs#L49-L67)]

### 4. Inventário e interfaces de mods

- O inventário desenha `DrawFunctionalTabBar` após a âncora. Há atalhos para equipamento, habitação, bestiário, Jornada e baú. A aba de criação apenas altera o estado. Favorito e descarte usam `player.selectedItem`. `"BuyCheck"` consulta o valor do item do jogador e só muda a mensagem. `SelectedSlot`, `ComputeSplitAmount` e `ShouldCraftRepeat` estão no domínio. Exigir integração com o slot tocado, resumo, transferência, divisão, criação e compra/venda reais antes de dar aceite funcional. [VERIFIED: Core/Screens/MobileInventorySystem.cs:38-82,99-106,129-175,179-216, Domain/Screens/MobileScreensDomain.cs:16-67]
- Reservar a área das abas e ações sem encobrir slots nativos ainda em uso. Usar o contexto correto de inventário, contêiner e loja. Revalidar item, quantidade, preço efetivo, vendedor, ação e slot na confirmação cara. Desarmar ao mudar contexto. Evitar transferências manuais por clonagem ou apagar o item antes de aceitar o destino. [CITED: 05-CONTEXT.md:22-35, [ItemSlot](https://docs.tmodloader.net/docs/stable/class_item_slot.html), [hooks de compra](https://github.com/tModLoader/tModLoader/blob/v2026.10.3.1/patches/tModLoader/Terraria/UI/ItemSlot.cs.patch#L571-L631)]
- O adaptador desenha anel, teclado manual, espelho e cursor em camada de jogo. A barra usa `Main.drawingPlayerChat ? Main.chatText : string.Empty`, com `"Typing..."` nos demais casos. Confirmar e cancelar alteram flags globais. Para cada campo conhecido, vincular ao proprietário do texto. Em campo desconhecido ou sensível, preservar o teclado nativo sem espelhar conteúdo privado ou limpar outra entrada. [VERIFIED: Core/ModUi/UniversalModUiSystem.cs:97-142,218-237,258-293,349-368]

## Don't Hand-Roll

| Evitar | Reaproveitar |
|---|---|
| Outro motor de gestos, escala ou persistência | `FingerRouter`, `CoordinateMapper`, `LayoutProfileStore`. [VERIFIED: Domain/Input/FingerRouter.cs:15-75, Domain/Input/CoordinateMapper.cs:14-80, Domain/Editor/LayoutProfile.cs:130-145] |
| Contabilidade própria de itens e moedas | Operações existentes de baú e ações nativas com seus hooks. [VERIFIED: Core/Screens/MobileInventorySystem.cs:158-164] [CITED: [ItemSlot](https://github.com/tModLoader/tModLoader/blob/v2026.10.3.1/patches/tModLoader/Terraria/UI/ItemSlot.cs.patch#L327-L361)] |
| Segundo atlas ou biblioteca gráfica | Estender gerador, mapa de recortes e uma rotina compartilhada de nove partes. Medir os textos com a fonte carregada. [VERIFIED: scripts/generate_hud_atlas.py:21-46, Domain/Hud/HudAtlasMap.cs:5-27, Core/HUD/MobileHudRenderer.cs:49-60] |

## Runtime State Inventory

Para mudanças de layout, manter compatibilidade sem migrar dados por padrão.

| Categoria | Ação de planejamento |
|---|---|
| Dados persistidos | Preservar `"tModMobile_layouts.json"` e testar leitura de perfis antigos. [VERIFIED: Core/Editor/TouchControlsEditorSystem.cs:66-78,97-123] |
| Configuração de serviços | Manter o fluxo e versão de Actions. Sem mudança externa proposta. [VERIFIED: .github/workflows/build.yml:1-19] |
| Registros do SO | Manter a integração no mod e encerrar a captura de texto ao descarregar. [VERIFIED: Core/ModUi/UniversalModUiSystem.cs:45-54] |
| Segredos e ambiente | Não exigir novas credenciais. Preservar `ENVIRONMENT.md` fora do pacote. [VERIFIED: build.txt:8] |
| Artefatos | Versionar o PNG regenerado, compilar em CI e conservar só o artefato atual. [CITED: scripts/generate_hud_atlas.py:658-664, AGENTS.md do usuário] |

## Common Pitfalls

1. **Atlas sem correspondência.** O gerador exige `assert len(SPRITES) == 43` e o teste `Assert.Equal(43, all.Length)`. Atualizar ambos, recortes, lista, PNG e testes juntos. Manter margem transparente de dois pixels. A CI verifica `Core/HUD/` e o diagnóstico usa `TextureAssets.MagicPixel.Value`. Substituir essa dependência visual pelo recorte autoral `WhitePixel` e ampliar a verificação. [VERIFIED: scripts/generate_hud_atlas.py:575-606, tests/tModMobile.Domain.Tests/HudLayoutBuilderTests.cs:193-211, .github/workflows/build.yml:82-88, Core/Debug/DiagnosticOverlaySystem.cs:98-107, Domain/Hud/HudAtlasMap.cs:13-18]
2. **Alvos invisíveis.** O atlas carrega com `AssetRequestMode.AsyncLoad`. Condicionar desenho e captura própria à mesma disponibilidade. Preservar a interface original se o recurso faltar. [VERIFIED: Core/Assets/HudAtlas.cs:29-47, Core/HUD/MobileHudSystem.cs:50-79]
3. **Escala artificial nos testes.** O teste base usa a altura. O cliente multiplica por `config.ControlsScale`, cujo padrão é `1.30f`. Verificar também esse produto, margens extremas e perfis editados. [VERIFIED: tests/tModMobile.Domain.Tests/HudLayoutBuilderTests.cs:11-34, Core/Touch/TouchEngineSystem.cs:111-125, Common/Config/MobileConfig.cs:18-39]

## Code Examples

Trecho existente de entrada do desenho de menu. Conservar a chamada única ao original e extrair o conteúdo comum para desenhar dentro do lote apropriado. [VERIFIED: Core/Debug/DiagnosticOverlaySystem.cs:57-59]

```csharp
private static void DrawMenuPostfix(On_Main.orig_DrawMenu orig, Main self, GameTime gameTime)
{
    orig(self, gameTime);
    // Desenhar somente a superfície reconhecida e ativa.
}
```

## Environment Availability

- Android, Python 3.13.5, Git 2.54.0 e gh 2.95.0 identificados localmente. O XML do tML foi lido com `phone` sem abrir o app. Resolver o diretório instalado por busca e ignorar cópias temporárias. O caminho indicado pelo ambiente local retornou `No such file or directory`. Não alterar o arquivo local. [VERIFIED: sondagens locais de versão e leitura de tModLoader.xml:19958-19969,23484-23490,23521-23527]
- CI já executa testes e empacota o mod. A pesquisa não acionou builds nem teste ao vivo. [VERIFIED: .github/workflows/build.yml:15-31,54-95]

## Validation Architecture

### Test Framework

`xunit` no CI em `net8.0`. O fluxo testa o domínio e compila o cliente separadamente. Rodar localmente somente verificações estáticas e o gerador em memória. [VERIFIED: tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj:3-16, .github/workflows/build.yml:30-31,54-65]

```bash
git diff --check
python3 -B -c 'import scripts.generate_hud_atlas as a; a._assert_atlas_invariants(a._build_atlas_pixels())'
```

Na base consultada, as invariantes passaram. Comparação em memória confirmou 43 recortes correspondentes entre Python e C# e zero bytes RGBA divergentes entre PNG descompactado e geração. [VERIFIED: comparação local de scripts/generate_hud_atlas.py:575-604,636-664 e Domain/Hud/HudAtlasMap.cs:13-65]

Comando completo **somente em GitHub Actions**. [VERIFIED: .github/workflows/build.yml:30-31]

```bash
dotnet test tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj -c Release --verbosity normal
```

### Phase Requirements → Test Map

Para cada linha usar o comando de CI acima com o filtro indicado. Os casos são extensões propostas para arquivos existentes. [VERIFIED: tests/tModMobile.Domain.Tests/HudLayoutBuilderTests.cs:9-34, EditorSessionStateTests.cs:7-40, LayoutProfileStoreTests.cs:7-18, ModUiDomainTests.cs:7-28, MobileScreensDomainTests.cs:6-47]

| IDs | Filtro em CI | Casos de domínio e integração a provar |
|---|---|---|
| VISL-01, HUD-01 a HUD-07, INPT-03 | `--filter FullyQualifiedName~HudLayoutBuilderTests` | Cinco alturas, escala real, margem, orientação, dez slots distintos, recolhimento, colisões e recortes. |
| EDIT-01 a EDIT-03 | `--filter FullyQualifiedName~EditorSessionStateTests` e `--filter FullyQualifiedName~LayoutProfileStoreTests` em execuções separadas | Arraste incremental, cancelar criação/troca, persistência, rótulo e ícone inválido, pressão e soltura. |
| MODU-01 a MODU-05, INPT-02/04/05 | `--filter FullyQualifiedName~ModUiDomainTests` | Cancelamento, primeiro toque, um efeito por gesto, foco e saída de modo. |
| SCRN-01 a SCRN-04 | `--filter FullyQualifiedName~MobileScreensDomainTests` | Slot tocado diferente do equipado, favorito, pilha, repetição, confirmação invalidada e troca de lista sem inércia residual. |

### Wave 0 Gaps

- Adicionar os casos acima junto ao código de cada superfície. Na CI comparar o PNG regenerado e a árvore versionada, verificar correspondência dos recortes e preservar as exclusões do pacote. [CITED: .github/workflows/build.yml:67-88]
- Planejar uma verificação inicial curta do caminho de menus e do ciclo de desenho antes do acabamento. Usar apenas tipo de tela e contagem por transição, sem dados pessoais. [ASSUMED] A1

### Sampling Rate

Por tarefa, checagem estática e invariantes afetadas. Por onda, suíte e empacotamento em CI. Ao final, testar com RAL sem overlay externo e comparar com as referências em paisagem. Entrar a partir do título, testar configurações e editor, criar personagem e mundo de teste, observar carregamento, caminhar sem usar item, mirar simultaneamente, abrir mapa e inventário, interagir com baú e loja com itens descartáveis, digitar acentos, navegar em UI de mod, alternar mouse e retornar. Registrar por tela o resultado observado e as pendências. [CITED: .planning/ROADMAP.md:30-34,54-58,68-71,81-85,95-99, .planning/STATE.md:74-78]

## Security Domain

ASVS 4.0.3, nível 1 como referência. V5 para entradas e V4 para limites de atuação no cliente. V2, V3 e V6 fora da mudança proposta, sem autenticação, sessões de servidor ou criptografia novas. [CITED: [OWASP ASVS 4.0.3](https://github.com/OWASP/ASVS/blob/master/4.0/docs_en/OWASP%20Application%20Security%20Verification%20Standard%204.0.3-en.json), .planning/config.json:49-51, .planning/REQUIREMENTS.md:71-83]

| Risco | Controle e prova |
|---|---|
| Divulgação de anexos ou texto digitado | Excluir explicitamente a pasta local de anexos do Git e do pacote. Conferir arquivos rastreados e conteúdo final. Evitar logs de IME, nomes e capturas pessoais. [VERIFIED: .gitignore:1-7, build.txt:4-8] |
| Alteração indevida de dados | Revalidar contexto e alvo antes da ação. Testar cancelamento, item favorito e troca de loja entre toques, preservando o inventário real. [CITED: 05-CONTEXT.md:26-32] |
| Perfil corrompido ou entrada inválida | Validar limites, índices e ícones, manter a última cópia boa em erro de gravação. Hoje a gravação chama `File.WriteAllText(SaveFilePath, json)` e silencia `IOException`. [VERIFIED: Core/Editor/TouchControlsEditorSystem.cs:115-125] |

## Assumptions Log

| ID | Hipótese | Prova e alternativa |
|---|---|---|
| A1 | [ASSUMED] O postfix recebe todas as transições relevantes do RAL com lote disponível. | Confirmar por tela com diagnóstico desligado e ligado. Se não cobrir a transição, preservar o desenho nativo e registrar a diferença. |

## Open Questions

- A ordem visual dos dez espaços e a opção padrão devem vir da especificação atual. A referência comprova a disposição 2×5, e a decisão anterior registra horizontal. [CITED: imagem de gameplay fornecida e 02-CONTEXT.md:37-40]
- A geração e o carregamento efetivo, a interação de teclas com mods e a composição de texto no Android precisam de evidência no aparelho antes do aceite. [CITED: .planning/STATE.md:74-78, .planning/ROADMAP.md:68-71,81-85,95-99]

## Sources

- **Implementação** — arquivos e trechos locais citados acima, inspecionados diretamente em 25/12/2026. [VERIFIED: inspeção local e testes do atlas]
- **API e integração** — fontes oficiais fixadas na tag e documentação da instalação, vinculadas em cada seção. Confiança **MEDIUM** para comportamento externo, segundo classificação com verificação oficial. Cobertura de execução do menu **LOW** até validar A1. [CITED: [tModLoader v2026.10.3.1](https://github.com/tModLoader/tModLoader/tree/v2026.10.3.1/patches/tModLoader/Terraria), classificação GSD]

## Evidência visual complementar de 25/12/2026

Seis imagens distintas de 1280×576 e uma gravação de 1068×480 com 49,79 s fornecidas pelo usuário. A tela inicial mostra Mobile 1.4.6.2 build 1771. O usuário confirmou o uso dessa interface no alvo atual do mod. Os tempos abaixo identificam amostras da gravação. Não medem a duração de um toque. Posições são estimativas antes de recorte, escala e área segura. A imagem e o som da gravação ficam fora da distribuição.

| Ref. | Fonte | Observação verificável |
|---|---|---|
| F1 | Título | Seis ações em coluna, aproximadamente 57 px entre centros. Letras claras contornadas sobre o fundo do jogo. Conservar ações extras, tema e versão reais do tML. |
| F2, F4 | Configurações, personagem | Painel de x ≈ 362 a 869 e y ≈ 69 a 544, cabeçalho sobre a borda, fundo escurecido. Nove ícones de categorias em F2. Em F4, retrato e atributos na ficha, Jogar à direita, Voltar e Novo embaixo. Não fixar a quantidade de categorias nem copiar dados de personagem. |
| F3 | Editor | Painel no alto de x ≈ 362 a 869, y ≈ 6 a 193. Três guias, seleção, edição, retorno e movimento. Instrução abaixo e prévia livre na parte inferior. |
| F5 | Geração | Mensagem da etapa central, barra dupla aproximadamente entre 21% e 76% da largura, dica abaixo. Exibir somente progresso disponível. |
| F6 | Jogo | Centros dos analógicos perto de (175,474) e (1055,474), diâmetro externo ≈ 118 px, centro ≈ 56 px. Barra superior esquerda em duas colunas de cinco (passo ≈ 48 px). Vida, mana e ações no alto à direita. Botões de uso rápido perto da mão esquerda. O centro visual do conjunto está em x ≈ 615. Não impor o deslocamento ao aparelho se os recortes forem diferentes. |
| V1 | 00:00–00:03,55 | Rótulo de inventário, deslocamento do analógico esquerdo, salto e retorno ao repouso. |
| V2 | 00:04,55–00:07,55 | Grade de 10 colunas × 5 linhas no alto esquerdo (x ≈ 40–436, y ≈ 1–198 no vídeo), moedas e munição ao lado. Grupo da direita com abas, ações abaixo. O destaque amarelo e a descrição próxima acompanham dois itens diferentes. Usar e estrela abaixo. O mundo e os analógicos continuam visíveis, alguns botões esmaecem. |
| V3 | 00:08,55–00:12,55 | Alojamento com ponto de interrogação, Jogadores e retorno ao inventário com a seleção anterior. Mostrar somente ações suportadas pelo contexto e pelo cliente. |
| V4 | 00:13,64–00:14,60 e 00:23,35–00:24,60 | Pausa central com seis linhas, ícones à esquerda, realce claro de contorno dourado no toque. Continuar, Controles, Configurações, Conquistas, Bestiário e Salvar e Sair. |
| V5 | 00:15,85–00:18,35 | Alternância entre Personaliz. e Avançado muda a linha do meio e a prévia. Voltar e Mover permanecem disponíveis. |
| V6 | 00:19,60–00:22,73 | Categorias em uma linha e conteúdo por aba. Valores e setas à direita, controles ligados em verde e desligados em vermelho com texto. Voltar fixo. |
| V7 | 00:25,85–00:35,40 | Troca de item, dois analógicos deslocados simultaneamente, realce amarelo de uso e aviso de trava de alvo aos 30,40 s. Zoom no mundo sem ampliar a interface. |
| V8 | 00:36,36–00:39,15 | Mapa em tela cheia, dois níveis de zoom e retorno ao jogo. Sem analógicos no mapa. Preservar marcadores, ações superiores e controles de zoom. |
| V9 | 00:40,40–00:49,79 | Chat translúcido à direita, campo embaixo. IME nativo aparece aos 42,56 s. Um envio aos 45,76 s, teclado fechado aos 46,82 s. Chat recolhido com linha breve e salto destacado aos 47,88 s. |

Amostragem visual cobre as mudanças de estado. Não confirma a ordem lógica dos dez slots, a origem exata de cada gesto nem interações de loja, baú, criação de personagem ou telas de mods. Nessas lacunas, usar requisitos e validar no RAL. O círculo numérico da margem direita é de origem incerta e não fundamenta um controle novo.
