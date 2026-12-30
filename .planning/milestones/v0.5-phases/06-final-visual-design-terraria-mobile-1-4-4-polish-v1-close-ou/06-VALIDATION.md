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

Cada linha exige o comando local do plano e o resultado do caminho real. A coluna de provas nomeia classes da suíte completa em Actions. Para repetir um recorte no runner, acrescentar `--filter FullyQualifiedName~NomeDaClasse` ao comando acima. Conferir os casos executados no log. Sucesso sem testes relevantes é inconclusivo. A verificação estática não comprova a integração com o jogo. O primeiro corte de cada plano precisa de prova antes da ampliação.

| Tarefa | Onda | Requisitos | Prova | Caminho e risco | Estado |
|---|---|---|---|---|---|
| 06-01-1 | 1 | VISL-01, INPT-05 | HudLayoutBuilderTests | Mostrar um dedo no diagnóstico sobre painel em nove partes | Pendente |
| 06-01-2 | 1 | VISL-01 | HudLayoutBuilderTests + PNG e recortes | Disponibilizar glifos originais e a moldura dos painéis | Pendente |
| 06-01-3 | 1 | BUILD-01, BUILD-02 | HudLayoutBuilderTests + Git e pacote | Bloquear artefatos privados e publicar o cliente testado | Pendente |
| 06-02-1 | 1 | INPT-01, INPT-02, MODU-02 | FingerRouterTests + GestureRecognizerTests | Tocar a mochila já aberta uma vez sem acionar o mundo | Pendente |
| 06-02-2 | 1 | INPT-02, HUD-07 | ModUiDomainTests | Impedir uso residual no movimento e nas transições | Pendente |
| 06-02-3 | 1 | INPT-01, INPT-03, INPT-04 | InputModePolicyTests | Preservar a troca manual e automática com SDL ou ponteiro | Pendente |
| 06-03-1 | 2 | SCRN-04, INPT-02 | MobileScreensDomainTests + A1 no RAL | Abrir a seleção pelo título com diagnóstico desligado | Pendente |
| 06-03-2 | 2 | SCRN-04, MODU-03 | MobileScreensDomainTests | Navegar entre todas as opções e fichas em listas recortadas | Pendente |
| 06-03-3 | 2 | SCRN-04, VISL-01 | MobileScreensDomainTests | Distinguir geração, carga de mundo existente e erros | Pendente |
| 06-04-1 | 2 | HUD-05, EDIT-02 | HudLayoutBuilderTests | Selecionar o slot inferior esquerdo da barra nova e conservar a base anterior | Pendente |
| 06-04-2 | 2 | INPT-03, HUD-04, HUD-05 | HudLayoutBuilderTests | Acomodar todo o grupo de controles e reservar a grade maior | Pendente |
| 06-04-3 | 2 | HUD-05, VISL-01 | HudLayoutBuilderTests + CoordinateMapperTests | Recolher a barra e selecionar sem vazar clique | Pendente |
| 06-05-1 | 3 | MODU-01, MODU-02, MODU-03 | ModUiDomainTests | Rolar uma lista de mods até Voltar e tocar uma vez | Pendente |
| 06-05-2 | 3 | MODU-05, INPT-02 | ModUiDomainTests | Inspecionar uma dica e soltar um arraste virtual | Pendente |
| 06-05-3 | 3 | MODU-04, VISL-01 | ModUiDomainTests | Editar pelo IME e enviar uma mensagem local uma vez | Pendente |
| 06-06-1 | 3 | HUD-01, HUD-03, HUD-04, HUD-05, VISL-01 | HudLayoutBuilderTests | Andar e acionar cura pela esquerda no novo layout | Pendente |
| 06-06-2 | 3 | HUD-01, HUD-02, HUD-03, HUD-07 | ItemUseClassifierTests + MovementStickLogicTests e CooldownMathTests | Combinar salto, mira, uso, gancho e efeitos nativos | Pendente |
| 06-06-3 | 3 | HUD-06, INPT-02, INPT-03 | GestureRecognizerTests | Ampliar mundo e mapa sem misturar as câmeras | Pendente |
| 06-07-1 | 4 | SCRN-04, MODU-04 | ModUiDomainTests | Criar um personagem pela seleção e voltar com o nome preservado | Pendente |
| 06-07-2 | 4 | SCRN-04, EDIT-01, HUD-07 | ModUiDomainTests | Criar mundo e operar pausa sem sobrepor dois menus | Pendente |
| 06-07-3 | 4 | SCRN-04, MODU-03, VISL-01 | ModUiDomainTests | Alternar categorias de ajustes e retornar à origem | Pendente |
| 06-08-1 | 4 | SCRN-01, SCRN-02, MODU-01, HUD-05 | MobileScreensDomainTests | Selecionar uma pilha fora da barra e ler o resumo | Pendente |
| 06-08-2 | 4 | HUD-01, HUD-07, INPT-03 | HudVisibilityPolicyTests | Manter apenas movimento e salto na mochila comum | Pendente |
| 06-08-3 | 4 | SCRN-02, INPT-02 | MobileScreensDomainTests | Usar apenas a seleção confirmada no comando contextual | Pendente |
| 06-09-1 | 4 | EDIT-01, MODU-04 | EditorSessionStateTests | Criar e nomear um perfil pelo editor, depois cancelar | Pendente |
| 06-09-2 | 4 | EDIT-02, HUD-05 | LayoutProfileStoreTests + EditorSessionStateTests | Aplicar, reabrir e proteger o último arquivo válido | Pendente |
| 06-10-1 | 5 | SCRN-02 | MobileScreensDomainTests | Arrastar uma pilha para um destino livre e cancelar fora da grade | Pendente |
| 06-10-2 | 5 | SCRN-02 | MobileScreensDomainTests | Favoritar, dividir, ordenar e descartar sob confirmação | Pendente |
| 06-10-3 | 5 | SCRN-01, SCRN-02, HUD-07, MODU-01 | MobileScreensDomainTests | Equipar, trocar conjuntos e abrir abas do cliente | Pendente |
| 06-11-1 | 5 | EDIT-01, MODU-04 | EditorSessionStateTests | Abrir a prévia pelo ModConfig no título e no jogo | Pendente |
| 06-11-2 | 5 | EDIT-01, EDIT-02 | EditorSessionStateTests | Arrastar, ajustar e restaurar cada tipo de controle | Pendente |
| 06-11-3 | 5 | EDIT-03, INPT-02, VISL-01 | LayoutProfileStoreTests | Vincular um atalho sem tecla física e liberar ao encerrar | Pendente |
| 06-12-1 | 6 | SCRN-01, SCRN-03 | MobileScreensDomainTests | Fabricar uma unidade e manter a pressão para repetir | Pendente |
| 06-12-2 | 6 | SCRN-02, SCRN-03, HUD-07 | MobileScreensDomainTests | Transferir entre mochila e baú e executar as quatro ações | Pendente |
| 06-12-3 | 6 | SCRN-03 | MobileScreensDomainTests | Comprar e vender com a oferta completa revalidada | Pendente |
| 06-13-1 | 7 | BUILD-01, BUILD-02 | HudLayoutBuilderTests + SHA e artefato | Comprovar o caminho do artefato até a seleção real | Pendente |
| 06-13-2 | 7 | 27 IDs e U1–U13 | git diff --check HEAD + roteiro RAL | Percorrer todas as superfícies e registrar diferenças de forma anônima | Pendente |

## Wave 0 Requirements

Estes casos pertencem às tarefas indicadas. Escrever os exemplos antes das regras e registrar o resultado no SHA ensaiado. Não instalar ferramentas no telefone.

- [ ] 06-01-1 a 06-01-3 — ampliar HudLayoutBuilderTests, conferir recortes, regeneração, atlas ausente e exclusões no Git e no índice do pacote.
- [ ] 06-02-1 a 06-02-3 — FingerRouterTests, ModUiDomainTests e InputModePolicyTests cobrem o primeiro toque, cancelamento, clique sintético e limiares.
- [ ] 06-03-1 — MobileScreensDomainTests e rota mínima de título com diagnóstico desligado e ligado. Confirmar A1 em criação, geração e reentrada separadas antes de expandir.
- [ ] 06-04-1 a 06-04-3 e 06-06-1 a 06-06-3 — matriz de HudLayoutBuilderTests, CoordinateMapperTests, ItemUseClassifierTests e GestureRecognizerTests, incluindo padrões omitidos, offsets antigos, barras e pinça por camada.
- [ ] 06-05-1 a 06-05-3 e 06-07-1 — ModUiDomainTests para listas, bordas do foco, saída com arraste e formulários.
- [ ] 06-08-1 a 06-08-3, 06-10-1 e 06-12-1 a 06-12-3 — MobileScreensDomainTests e HudVisibilityPolicyTests para 50 índices, contextos de movimento, destino, receita e confirmação.
- [ ] 06-09-1 a 06-09-2 e 06-11-1 a 06-11-3 — EditorSessionStateTests e LayoutProfileStoreTests cobrem restauração, falha de escrita e atalhos.

## Cobertura das fontes

COVERED identifica trabalho planejado. O aceite depende de evidência da execução. A fase não tem CONTEXT separado. As decisões 1 e 2 de 06-UI-SPEC prevalecem nos casos indicados.

| SOURCE | ID | Feature/Requirement | Plan | Status | Notes |
|---|---|---|---|---|---|
| GOAL | 06 | Composição, ícones, ações reais e validação do cliente | 01–13 | COVERED | F1–F6, V1–V9 e U1–U13 |
| REQ | BUILD-01, BUILD-02, VISL-01 | Atlas, cliente e pacote | 01, 03–08, 11, 13 | COVERED | Sem mídia privada |
| REQ | INPT-01, INPT-02, INPT-03, INPT-04, INPT-05 | Entrada, modo, escala e diagnóstico | 01–06, 08, 11, 13 | COVERED | Um destino por dedo |
| REQ | HUD-01, HUD-02, HUD-03, HUD-04, HUD-05, HUD-06, HUD-07 | Ações, barra, mapa, contextos | 02, 04, 06–10, 12, 13 | COVERED | Movimento sem uso residual |
| REQ | EDIT-01, EDIT-02, EDIT-03 | Editor, perfis e teclas | 04, 07, 09, 11, 13 | COVERED | ModConfig |
| REQ | MODU-01, MODU-02, MODU-03, MODU-04, MODU-05 | Camadas, gestos, IME, cursor | 02, 03, 05, 07–11, 13 | COVERED | UI real de terceiro |
| REQ | SCRN-01, SCRN-02, SCRN-03, SCRN-04 | Menus, inventário e transações | 03, 07, 08, 10, 12, 13 | COVERED | Dados descartáveis |
| RESEARCH | A1, F1–F5, V4–V6, V9 | Lote único, menus, foco e editor | 03, 05, 07, 09, 11, 13 | COVERED | Testar o hook no cliente |
| RESEARCH | F6, V1–V3, V7–V8 | Atlas, recorte, propriedade, posições e ações | 01, 02, 04, 06, 08, 10, 12, 13 | COVERED | Verificar projeção e conservação |
| CONTEXT | UI 1, 02 D-01–D-15 e D-17 | 2×5 para novos jogadores, legado, zoom, cursor | 01, 04–06 | COVERED | UI 1 atualiza D-09, D-11 e D-12 |
| CONTEXT | UI 2, 02 D-16 | Movimento somente na mochila comum | 02, 06, 08 | COVERED | Exceção de HUD-07 |
| CONTEXT | 03 D-01–D-06, 04 D-01–D-07 | Atalhos, campos, entrada e correção do movimento | 02, 05, 07, 09, 11 | COVERED | Editor e cursor só no ModConfig |
| CONTEXT | 05 D-01–D-07 | Telas e ações nativas | 03, 07, 08, 10, 12 | COVERED | Operações reais |

Dos 59 casos da sondagem, 48 são critérios explícitos nas verdades dos planos e 11 ficaram sinalizados como hipóteses sem classificação. As cinco proibições específicas ficam sem verificação automática vinculada até revisão independente. Controles gerais de segurança seguem ASVS L1 e `$gsd-secure-phase`.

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

- [x] Todas as tarefas têm prova automatizada específica ou dependência identificada.
- [x] Nenhuma sequência de três tarefas sem verificação.
- [x] Pré-requisitos de testes executados e CI aprovada para a revisão correspondente.
- [ ] Sem processos de observação permanente. Latência acompanhada e falhas tratadas.
- [ ] Evidência manual registrada por superfície e lacunas explícitas.
- [ ] Atualizar o estado e `nyquist_compliant` apenas após validação.

**Aprovação pendente — aguardando execução manual no SM-A736B pelo usuário.**

## Evidência de execução

### Build, CI e Pacote Cliente (Automatizado — Aprovado)

- **Workflow:** `Build & Test tModMobile` (`.github/workflows/build.yml`, `ubuntu-latest`, `tModLoader v2026.10.3.1`, `net8.0`)
- **RUN_ID:** `51862937886`
- **headSha:** `c3c28c22b15b7fd39763575d60c6ed3b168533e4`
- **Conclusão:** `success` (1m3s)
- **Artefato:** `tmod-mobile-v2026.10.3.1` (`tModMobile.tmod`, `339797` bytes, `42` entradas, SHA256 `d41cd323e0e0753b5a871c784106ce33010a26c04f65639ca40d39d78b0e8895`)
- **Implantação local:** Copiado apenas `tModMobile.tmod` para `/sdcard/RALauncher/Terraria/tModLoader/Mods/tModMobile.tmod` (mesmo SHA256 verificado; pasta temporária removida).
- **Verificações de pacote e contrato:** `side = Client`, ausência de `ModPacket`, ausência de `TextureAssets.MagicPixel`, exclusões em `build.txt` / `.gitignore` (incluindo `.codex-attachments/`), `check_atlas` (`MobileHudAtlas.png` 256×256 RGBA, 64 recortes, margem >= 2 px) e inspeção de entradas do `.tmod` aprovados antes do upload.

#### Matriz xUnit (`dotnet test ... -c Release --verbosity normal`) — 186/186 aprovados (0 falhas, 0 ignorados)

| Classe de teste | Casos aprovados |
|---|---|
| `CooldownMathTests` | 5 |
| `CoordinateMapperTests` | 21 |
| `EditorSessionStateTests` | 9 |
| `FingerRouterTests` | 5 |
| `GestureRecognizerTests` | 8 |
| `HudLayoutBuilderTests` | 20 |
| `HudVisibilityPolicyTests` | 23 |
| `InputModePolicyTests` | 8 |
| `ItemUseClassifierTests` | 7 |
| `JoystickKinematicsTests` | 8 |
| `LayoutProfileStoreTests` | 15 |
| `MobileScreensDomainTests` | 35 |
| `ModUiDomainTests` | 16 |
| `MovementStickLogicTests` | 6 |

### Verificação ao Vivo no Dispositivo (`SM-A736B` / RALauncher — Pendente do Usuário)

Por instrução explícita do usuário ("não teste por conta própria, isso é comigo pois pode ser que toques via comando cause erro"), nenhuma automação de toque ou abertura do RALauncher foi executada pelo agente. Os cenários abaixo permanecem **Pendentes** de verificação manual pelo usuário no `SM-A736B` (`2400x1080`, `renderscale` e overlay externo do RAL desligado):

| Superfície / Referência | Requisitos | Estado | Observações |
|---|---|---|---|
| Menus e Navegação (`F1`, `F2`, `F4`, `F5`, `V4`, `V6`, `A1`) | `SCRN-04`, `MODU-03`, `MODU-04`, `VISL-01` | Pendente (manual) | Título → seleção → criação descartável → geração/carga → pausa → ajustes → retorno |
| Gameplay HUD (`F6`, `V1`, `V7`, `V8`) | `HUD-01`..`HUD-07`, `INPT-01`..`INPT-03` | Pendente (manual) | Movimento sem ataque residual (`04 D-07`), mira + uso, 2×5 vs legado, pinça mundo/mapa |
| Editor de Controles (`F3`, `V5`) | `EDIT-01`..`EDIT-03` | Pendente (manual) | Prévia, arraste curto, opacidade, cancelamento, persistência e atalho lógico de mod |
| Inventário, Baús, Crafting e Loja (`V2`, `V3`) | `SCRN-01`..`SCRN-03` | Pendente (manual) | Grade 10×5, movimento isolado, uso contextual, transferência, divisão, favorito, crafting e compra/venda |
| Mod UI, Cursor, IME e Diagnóstico (`V9`, `U1`–`U13`) | `MODU-01`..`MODU-05`, `INPT-05` | Pendente (manual) | Chat/campo com acentos (`ã`, `é`, `ç`), cursor virtual, mod de terceiro, troca de modo e painel diagnóstico |
| Servidor Privado Compatível | `BUILD-02` | Pendente (manual) | Entrada em servidor privado sem o mod instalado no servidor |
