# Gun Master

**English** · [한국어](README.ko.md) · [简体中文](README.zh.md)

A weapon proficiency system mod for **Escape from Duckov**. Gain experience by using your weapons and level them up to make them stronger.

[![Steam Workshop](https://img.shields.io/badge/Steam%20Workshop-Gun%20Master-1b2838)](https://steamcommunity.com/sharedfiles/filedetails/?id=3633198448)
[![License](https://img.shields.io/badge/license-MIT-blue)](LICENSE)

> ⚠️ **This mod requires the Harmony mod.**

![thumbnail](docs/thumb.png)

---

## Features

**Weapon proficiency** — Pistols, SMGs, assault rifles, battle rifles, sniper rifles, shotguns, magnums, energy guns, bows and rockets all gain experience from headshots, kills and headshot-kill bonuses. Each level-up raises one of 15 weapon stats at random, up to level 100 and beyond.

**Melee proficiency** — Melee weapons level up from normal attacks and kills, raising one of 7 melee-exclusive stats.

**Stat point mode** — Spend points earned from level-ups on the stats you want. You get 1 point per level plus 2 extra every 10 levels; investing repeatedly in the same stat costs progressively more. Points can be reset for in-game money. Open it from the inventory right-click menu → "Proficiency", or with the hotkey (default: `K`).

**Milestone Records** — A window showing goal progress and milestone statistics, with tab filters, search, a weapon grid and a stats sidebar. Each goal completed grants 1 free point (up to 20; 19 for melee). Open it at the base with `H`, or by interacting with Jeff (NPC).

**Experience Inheritance** — Extract proficiency from a level 30+ weapon and transfer it to another one. Some proficiency is lost in the process, with a small chance of a perfect transfer. The source weapon's level, proficiency and stats are all reset. Open it by interacting with Jeff (NPC) at the base.

**Settings** — Auto/manual stat distribution, enhancement multiplier (0.1x–10x), experience multiplier (0.1x–10x), experience icon display, hotkey binding, manual backups (up to 10 files), weapon level cap, 1-point investment mode, and hotkey toggles.

## How it works

Proficiency is driven by the game's own damage events, and the UI is grafted onto existing panels
through Harmony:

| Area | Hook |
|---|---|
| XP from hits, headshots and kills | `Health.OnHurt` / `Health.OnDead` events |
| Level badge on item icons | `ItemDisplay.Setup` / `ItemDisplay.Refresh` |
| "Proficiency" entry in the right-click menu | `ItemOperationMenu.Initialize` / `Setup` |
| Settings tab in the ESC panel | `OptionsPanel.Setup` / `OptionsPanel.OnOpen` |
| Jeff (NPC) interaction options | `InteractableBase.Awake` / `Start` / `OnEnable` / `OnInteractStart` |
| Proficiency info on item tooltips | `ItemHoveringUI.onSetupItem` / `onSetupMeta` |
| Save / load on map transitions | `SceneLoader.onStartedLoadingScene` / `onAfterSceneInitialize` |

Proficiency data lives in each item's own variables, so it travels with the weapon and survives
save/load; goals and milestones are stored per save slot.

Base-vs-raid detection goes through `LevelConfig.isBaseLevel`, never through scene-name matching, and
the mod never changes Unity's active scene. Both rules exist because breaking them broke enemy
spawning on one map — see [`docs/게임_씬_구조와_판별_규칙.md`](docs/게임_씬_구조와_판별_규칙.md).

## Installation

**Steam Workshop (recommended)** — Subscribe on the [Workshop page](https://steamcommunity.com/sharedfiles/filedetails/?id=3633198448). Make sure the Harmony mod is also installed and enabled.

**Manual** — Copy the built mod folder into:

```
<Escape from Duckov>/Duckov_Data/Mods/GunMaster/
```

## Building from source

Requirements:

- [.NET SDK](https://dotnet.microsoft.com/download) — built and tested with 10.0.x
- Escape from Duckov installed (the build references the game's assemblies through the Ducky SDK)

```bash
git clone https://github.com/ing-gom/duckov-gun-master.git
cd GunMaster
dotnet build -c Release
```

The build writes the mod straight into `<Escape from Duckov>/Duckov_Data/Mods/GunMaster/`, so you can launch the game right after building.

If the game is not installed in the default Steam location, copy `Local.props.example` to `Local.props` and set your path:

```xml
<Project>
  <PropertyGroup>
    <DuckovFolder>D:\Games\Escape from Duckov\</DuckovFolder>
  </PropertyGroup>
</Project>
```

`Local.props` is git-ignored, so your local path never gets committed.

## Project structure

| Path | Contents |
|---|---|
| `ModBehaviour.cs` | Mod entry point, lifecycle, scene events, hotkeys |
| `Systems/` | Proficiency logic, XP, stat boosts, data persistence |
| `Systems/PlayerProficiency/` | Player-bound proficiency, goals and milestones |
| `UI/` | Milestone Records, Experience Inheritance, stat window, proficiency bar |
| `Patches/` | Harmony patches (item display, options panel, interactables) |
| `Helpers/` | Shared helpers (scene detection, type cache, localization, save slots) |
| `Settings/` | Settings tab in the ESC options panel |
| `assets/` | `info.ini`, locales, Workshop descriptions, icons |
| `docs/` | Design documents and technical notes |

Two documents worth reading before you touch the code:

- [`docs/게임_씬_구조와_판별_규칙.md`](docs/게임_씬_구조와_판별_규칙.md) — how to tell base from raid maps, and why you must never change Unity's active scene in this game. Getting this wrong once stopped enemies from spawning in one specific map.
- [`docs/Troubleshooting_ErrorLog.md`](docs/Troubleshooting_ErrorLog.md) — known issues and how to collect logs.

## Reporting bugs

Please open an [issue](https://github.com/ing-gom/duckov-gun-master/issues) with:

- `Player.log` (or its last 200–300 lines)
- The list of other mods you have enabled
- The map name and roughly how long you had been playing
- Steps to reproduce

Log file locations:

```
Windows   %USERPROFILE%\AppData\LocalLow\TeamSoda\Duckov\Player.log
macOS     ~/Library/Logs/TeamSoda/Duckov/Player.log
```

`Player-prev.log` in the same folder holds the previous session, so grab it before restarting the game if you already closed it.

## Cautions

- **Disabling the mod** — Proficiency values on your weapons may be reset if you disable the mod and enable it again later.
- **Unexpected shutdowns** — A crash or forced shutdown can roll back or reset proficiency values.
- **Backup restore** — Mod data is saved against the latest version, so restoring an older backup may reset your current levelling.

## Credits

- Some icons are from [Icons8](https://icons8.com) and remain under the Icons8 license.
- Code and images were produced with AI assistance.

## License

[MIT](LICENSE) for the source code in this repository. Third-party assets keep their own licenses — see the note at the bottom of the LICENSE file.

## Disclaimer

This is an unofficial fan modification. *Escape from Duckov* and all related assets are the property of **TeamSoda**. This project is not affiliated with, endorsed by or sponsored by TeamSoda, and ships no game assets or decompiled game code.

## Author

inggom — an Escape from Duckov mod, sibling to the [sts2-*](https://github.com/ing-gom?tab=repositories) Slay the Spire 2 mods.
