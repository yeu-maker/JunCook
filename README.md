# Jun Cook

A cooking QoL mod for **My Dystopian Robot Girlfriend 0.97.12** (PC, MelonLoader 0.7.3).

## Features

- Adds an **Ask her to cook** button to the interaction menu.
- Dish picker shows only dishes that are unlocked and have enough ingredients,
  with the number of times each dish was cooked before.
- Manual cooking consumes the ingredients, adds the dish to your inventory with a quality
  tier (worst / normal / good / perfect), advances time by 0-60 minutes, plays a fullscreen
  CG for that tier with fade in/out, and shows a result popup.
- Daily limit: 6 dishes. More attempts improve the quality curve; cooking skill grows
  with each cook. Progress is stored in the save (customData).
- Jun can also cook by herself with a configurable chance after fishing, going out
  alone (not with her) and after sex (with a delay). Auto cooking can fail, and auto
  results show a popup only (no CG).
- UI: Chinese / English switch and font size buttons in the panel.

## Install

1. Install [MelonLoader 0.7.3](https://github.com/LavaGang/MelonLoader/releases/tag/v0.7.3)
   (not redistributed here).
2. Copy `Mods\JunCook.dll` into `<GameDir>\Mods\`.
3. Copy the config `.txt` files and the `juncook` folder into `<GameDir>\`.
4. The game path must be ASCII-only.

## Download

[Latest release](https://github.com/yeu-maker/JunCook/releases/latest/download/JunCook.zip)

## Customization

All settings are plain `.txt` files in the game folder. Lines starting with `#` are
comments. Save the file and the mod reloads it about 2 seconds later.

### Popup text - `juncook_lines.txt`

The mod shows one popup after each cook. Each line has the form `key=text`; only change
the text after `=` and do not rename the keys. Deleting a line falls back to the default.

| Key | When it is shown |
|---|---|
| `manual_success` | manual cooking (Ask her to cook) |
| `auto_success_fish` | auto cooking after fishing, success |
| `auto_success_alone` | auto cooking after going out alone, success |
| `auto_success_aftersex` | auto cooking after sex, success |
| `auto_fail_fish` | auto cooking after fishing, failed |
| `auto_fail_alone` | auto cooking after going out alone, failed |
| `auto_fail_aftersex` | auto cooking after sex, failed |

Placeholders: `{dish}` dish name, `{tier}` quality tier, `{quality}` quality value,
`{minutes}` time in minutes. Use `\n` for a newline (two characters, not a Enter).

Example:

```
manual_success=Hot off the stove!\n\n{dish} is ready ({tier} / {quality}).\nTime +{minutes} min.
```

The shipped file contains English defaults. If the panel language is Chinese and the
line still has its untouched English default, the Chinese default is shown instead.
Any custom text you write is always shown as-is.

### Auto cooking - `juncook.txt`

| Key | Meaning |
|---|---|
| `auto` | `on` / `off` - enable Jun's auto cooking |
| `chance_fish` | % chance after fishing (0-100) |
| `chance_leave_alone` | % chance after going out alone |
| `chance_after_sex` | % chance after sex |
| `fail_chance` | % failure chance for auto cooking |
| `success_chance` | % success chance; if set it overrides `fail_chance` |
| `skill_per_cook` | skill gained per cook (default for both) |
| `skill_per_manual` | manual skill gain; `-1` = use `skill_per_cook` |
| `skill_per_auto` | auto skill gain; `-1` = use `skill_per_cook` |
| `after_sex_delay` | in-game minutes to wait before the after-sex check |

### CG images - `juncook_cg.txt` + `juncook\cg\`

`juncook_cg.txt` maps a quality tier (0 worst - 3 perfect) to an image file name.
Put the images in `<GameDir>\juncook\cg\`.

**The 4 images bundled in the zip are only placeholder test images - replace them with
your own!** The mod does not ship proper CG artwork.

- Recommended aspect ratio 16:9; the image is scaled to cover the screen (edges may be
  cropped) and fades in/out.
- png and jpg are supported.
- Missing image = black screen (no error).

### Auto-cook dish weights - `juncook_weights.txt`

When Jun cooks by herself, the dish is picked at random from the unlocked dishes that
have enough ingredients. Each line is `DishKey=weight` (default 1, higher = more likely).
The keys are internal dish names; keep them as they are.

### Interface - `juncook_ui.txt`

- `lang=zh` / `lang=en` - panel language (the panel's Lang button writes this)
- `font_size=12..20` - panel font size (the Font button writes this)

## Requirements

- Windows PC
- My Dystopian Robot Girlfriend 0.97.12
- MelonLoader 0.7.3
- ASCII-only game path

## Build from source

1. Put the reference DLLs listed in `libs/PUT_DLLS_HERE.md` into `libs/`
2. Build: `dotnet build -c Release JunCook.csproj`
3. Copy `bin/Release/JunCook.dll` to `<GameDir>\Mods\`
