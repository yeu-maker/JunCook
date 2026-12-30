# Jun Cook

A cooking QoL mod for **My Dystopian Robot Girlfriend 0.97.12** (PC, MelonLoader 0.7.3).

## Features

- Adds an **Ask her to cook** button to the interaction menu.
- Dish picker shows only dishes that are unlocked and have enough ingredients,
  with the number of times each dish was cooked before.
- Cooking consumes the ingredients, adds the dish to your inventory with a quality tier
  (worst / normal / good / perfect), advances time by 0-60 minutes, plays a fullscreen
  CG for that tier with fade in/out, and shows a result popup.
- Daily limit: 6 dishes. More attempts improve the quality curve; cooking skill grows
  with each cook. Progress is stored in the save (customData).
- Jun can also cook by herself with a configurable chance after fishing, going out
  alone (not with her) and after sex (with a delay). Auto cooking can fail.
- Everything is configurable with plain .txt files:
  trigger chances, success chance, skill gain, dish selection weights, popup lines
  (with placeholders), CG image per quality tier, UI language (zh / en) and font size.
- UI: Chinese / English switch and font size buttons in the panel.

## Install

1. Install [MelonLoader 0.7.3](https://github.com/LavaGang/MelonLoader/releases/tag/v0.7.3)
   (not redistributed here).
2. Copy `Mods\JunCook.dll` into `<GameDir>\Mods\`.
3. Copy the config `.txt` files and the `juncook` folder into `<GameDir>\`.
4. The game path must be ASCII-only.

## Download

[Latest release](https://github.com/yeu-maker/JunCook/releases/latest/download/JunCook.zip)

## Configuration

- `juncook.txt` - auto cooking chances, success/fail chance, skill gain, delay
- `juncook_lines.txt` - popup text (placeholders `{dish}` `{tier}` `{quality}` `{minutes}`)
- `juncook_cg.txt` - CG image per quality tier (images go to `<GameDir>\juncook\cg\`)
- `juncook_weights.txt` - auto-cook dish selection weights
- `juncook_ui.txt` - UI language and font size

## Requirements

- Windows PC
- My Dystopian Robot Girlfriend 0.97.12
- MelonLoader 0.7.3
- ASCII-only game path

## Build from source

1. Put the reference DLLs listed in `libs/PUT_DLLS_HERE.md` into `libs/`
2. Build: `dotnet build -c Release JunCook.csproj`
3. Copy `bin/Release/JunCook.dll` to `<GameDir>\Mods\`
