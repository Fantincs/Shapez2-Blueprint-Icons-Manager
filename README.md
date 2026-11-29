# Blueprint Manager — a shapez 2 mod

Quality-of-life tools for blueprints, right inside the game's own blueprint editor and library. No new menus, no new windows.

![Category tabs in the icon chooser](assets/category-tabs.gif)

**Steam Workshop:** https://steamcommunity.com/sharedfiles/filedetails/?id=3847120618

## Features
- **Copy & paste icon sets** — two buttons next to the icon in the *Edit* dialog copy all 4 slots (shapes and empty
  slots included) and paste them on any other blueprint or folder. The copied set survives a game restart.
- **Recently used** — a row in the icon chooser with your last 19 icons and shapes, newest first, no duplicates.
- **Category tabs** — the icon chooser gets tabs: All, Symbols, Buildings, Transport, Signals, Platforms, Trains,
  Rockets, Exotic, Misc. Unknown icons (game updates, other mods) land in *Misc*, never hidden.
- **Library multi-select** — every blueprint and folder gets a checkbox (or Ctrl+click the row); drag one ticked item
  onto a folder to move everything you ticked. A plain click keeps the game's behaviour.

  ![Library multi-select: Ctrl+click, then drag and drop](assets/library-multi-select.jpg)

- Translated into the 13 languages of the game. Works with [Folder Icons](https://steamcommunity.com/sharedfiles/filedetails/?id=3757148462) (optional).
- Doesn't touch save games: blueprint icons are saved by the game in its usual format.

## Requirements
- shapez 2 **1.2.0** or later
- [Shapez Shifter](https://steamcommunity.com/sharedfiles/filedetails/?id=3542611357) ^1.2.0

## Building from source
The game's assemblies are **not** included: you need your own copy of shapez 2.

1. Launch the game once with `--set-modding-env-vars` (sets `SPZ2_PATH` and `SPZ2_PERSISTENT`).
2. Set `SPZ2_SHIFTER` to the full path of `ShapezShifter.dll` (Workshop item 3542611357).
3. Build — this installs the mod into `<persistent>/mods/BlueprintManager`:
   ```
   dotnet build src/BlueprintManager -c Release
   ```
   If you are subscribed to the Workshop version, unsubscribe first, or the mod is loaded twice.
4. Pure-logic tests (no game needed):
   ```
   dotnet run --project tests/BlueprintManager.Tests
   ```

## Project layout
| Path | Content |
|---|---|
| `src/BlueprintManager/` | the mod (netstandard2.1): hooks via Shapez Shifter, UI built from clones of native game widgets |
| `tests/BlueprintManager.Tests/` | dependency-free console checks of the pure logic (history, icon categories, library selection, translations) |
| `tools/` | icon generators (`make_paste_icon.py`, `make_checkbox_icons.py`) |
| `assets/` | README images |
| `docs/` | technical notes, in French: verified game API, architecture |

## Fantin's QoL series
Small mods that make everyday shapez 2 a bit smoother:
- [Blueprint Manager](https://steamcommunity.com/sharedfiles/filedetails/?id=3847120618): copy and paste blueprint icons,
  recent icons, category tabs, multi-select in the library.
- [Better Rail Selection](https://steamcommunity.com/sharedfiles/filedetails/?id=3847833412): `O` (Select connected)
  follows train rails.
- [Better Waypoint](https://steamcommunity.com/sharedfiles/filedetails/?id=3847984509): reorder map markers by drag
  and drop.

## License
[MIT](LICENSE) © 2026 Fantin.

Not affiliated with tobspr Games. shapez 2 is a trademark of its respective owners.
