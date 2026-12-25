---
status: testing
phase: 06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou
source: [06-VERIFICATION.md]
started: "2026-12-25T23:23:00Z"
updated: "2026-12-25T23:23:00Z"
---

## Current Test

number: 1
name: Menus e Navegação (F1, F2, F4, F5, V4, V6)
expected: |
  Título, seleção de personagem/mundo, criação descartável com IME, carregamento/geração de mundo, pausa em mundo (6 ações V4) e 10 categorias de ajustes com retorno à origem funcionam sem telas duplicadas, sem travar rolagem e com diagnóstico opcional passivo.
awaiting: user response

## Tests

### 1. Menus e Navegação (F1, F2, F4, F5, V4, V6)
expected: Título, seleção de personagem/mundo, criação descartável com IME, carregamento/geração de mundo, pausa em mundo (6 ações V4) e 10 categorias de ajustes com retorno à origem funcionam sem telas duplicadas, sem travar rolagem e com diagnóstico opcional passivo.
result: [pending]

### 2. Gameplay HUD e Multi-Touch (F6, V1, V7, V8)
expected: Mover no analógico esquerdo não dispara ataque residual (04 D-07); mirar e usar item funciona nos modos AimOnly, AimAndUse e UseItem; hotbar 2×5 recolhe/expande sem vazar toque ao mundo; pinça no mapa e no mundo são independentes.
result: [pending]

### 3. Editor de Controles e ModKeybind (F3, V5)
expected: Prévia pelo ModConfig (no título e em jogo) permite arrastar controles com 1 dedo, ajustar opacidade/escala, cancelar sem aplicar alterações, salvar/reabrir perfis e acionar atalho lógico de mod (tap e hold) sem prender tecla.
result: [pending]

### 4. Inventário 10×5, Crafting, Baús e Loja (V2, V3)
expected: Grade 10×5 seleciona sem conflito; inventário comum libera apenas movimento e salto; uso contextual único funciona no Up; mover/dividir/favoritar/descartar (#B53342)/equipar/loadouts/moradia/crafting/baús/loja preservam contagens e saldo.
result: [pending]

### 5. Mod UI, Cursor Virtual, Teclado IME e Servidor Cliente (V9, BUILD-02)
expected: UIs de mods rolam e respondem ao toque; cursor virtual permite hover/arraste sem prender; teclado IME aceita acentos (ã, é, ç) no chat/campos sem envio duplo; alternância toque/mouse funciona; entrada em servidor privado compatível sem mod no servidor.
result: [pending]

## Summary

total: 5
passed: 0
issues: 0
pending: 5
skipped: 0
blocked: 0

## Gaps
