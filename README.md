# PokePet — Pokémon Desktop Pet para Windows

Um companheiro Pokémon leve e nativo para Windows que fica no cantinho da sua tela (sempre por cima, com transparência real por pixel e suporte a múltiplos monitores) e com quem você pode interagir enquanto trabalha ou estuda.

## Recursos

- **56 Pokémon famosos + linhas evolutivas completas** (organizados por família no menu):
  - **Linha Pikachu**: Pichu → Pikachu → Raichu
  - **Iniciais de Kanto**: Charmander → Charmeleon → Charizard, Bulbasaur → Ivysaur → Venusaur, Squirtle → Wartortle → Blastoise
  - **Linha Eevee**: Eevee → Vaporeon, Jolteon, Flareon, Espeon e Umbreon
  - **Linha Gengar**: Gastly → Haunter → Gengar
  - **Linha Dragonite**: Dratini → Dragonair → Dragonite
  - **Linha Gyarados**: Magikarp → Gyarados
  - **Iniciais de Hoenn**: Mudkip → Marshtomp → Swampert, Torchic → Combusken → Blaziken, Treecko → Grovyle → Sceptile
  - **Linha Cyndaquil**: Cyndaquil → Quilava → Typhlosion
  - **Lucario & Gardevoir**: Riolu → Lucario, Ralts → Kirlia → Gardevoir
  - **Clássicos de Kanto**: Snorlax, Jigglypuff → Wigglytuff, Psyduck → Golduck, Meowth → Persian, Growlithe → Arcanine
  - **Lendários**: Mew, Mewtwo, Lugia e Rayquaza
- **Sistema de Evolução**: evolua seu Pokémon direto pelo menu (inclusive escolhendo qualquer Eeveelution!) com aura dourada, partículas e fanfarra 8-bit.
- **Modo Shiny**: versão shiny oficial para todos os 56 Pokémon.
- **5 estilos oficiais dos jogos** (todos os **560 sprites** embutidos no executável):
  - Pixel Detalhado (*HeartGold / SoulSilver*)
  - Game Boy Advance (*FireRed / LeafGreen*)
  - Game Boy Advance (*Emerald*)
  - Game Boy Color (*Crystal*)
  - Animado (*Black & White*)
- **Interações**:
  - **Clique esquerdo**: fazer carinho (pulo, corações, XP e falas).
  - **Duplo clique**: golpe especial do Pokémon com partículas exclusivas.
  - **Arrastar e soltar**: mova livremente inclusive entre múltiplos monitores.
  - **Clique direito** (no Pokémon ou na Pokébola da bandeja): dar Berry, cochilar, **Evoluir**, trocar Pokémon, alternar Shiny, mudar estilo de sprite, tamanho (`1.5x`, `2x`, `3x`), comportamento (*Ficar no cantinho*, *Passear na barra de tarefas*, *Posição fixa*), sons 8-bit sintetizados e **Iniciar com o Windows**.
- **Zero dependências**: executável nativo `.NET Framework 4.x` (já incluso no Windows 10/11).

## Como usar

1. Baixe o executável **`PokePet.exe`** (já vem com todos os 560 sprites embutidos).
2. Dê duplo clique em `PokePet.exe`.
3. O Pokémon aparecerá no cantinho inferior direito da tela!

## Como compilar a partir do código-fonte

No Windows 10/11 (não precisa instalar Visual Studio, Node ou Python):

```powershell
# (Opcional) Baixar os 560 sprites da PokéAPI:
powershell -ExecutionPolicy Bypass -File .\download_all_sprites.ps1

# Compilar o PokePet.exe com todos os sprites embutidos:
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

## Créditos

Sprites pixel art provenientes do repositório comunitário [PokeAPI/sprites](https://github.com/PokeAPI/sprites). Pokémon é marca registrada da Nintendo / Game Freak / The Pokémon Company. Projeto feito sem fins comerciais.
