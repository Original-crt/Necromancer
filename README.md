# Necromancer

A top-down pixel-art action roguelike about a necromancer and the army of shadows they raise. Built with Godot 4.5 (.NET / C#).

> **Preview build.** The game is playable but still in active development: expect rough edges, balance changes and save files that may not carry over between versions.

![World map, fortresses, inventory, legion and the Bone Market](docs/screenshots/v023_features.png)

Wander an endless procedurally generated world of forests, villages, fortresses and themed dungeons. Reap the shades of everything you kill, raise them as your legion, and hunt down Aurelion the Dawnblade before the heroes hunting you grow too strong. Gold carries over between runs and buys permanent upgrades in the Bone Market.

More detail: [DESIGN.md](DESIGN.md) (design notes) and [docs/BALANCE.md](docs/BALANCE.md) (every number and formula).

## Play
- **Windows:** download the latest build from the Releases page, unzip it and run `Necromancer.exe`.
- **From source:** install the .NET 8 SDK and Godot 4.5.1 **.NET** edition, open `project.godot`, press F5.

The game opens on the main menu. Gold you find is banked when a run ends and buys permanent upgrades and starting items in the Bone Market.

Goal: find and kill Aurelion the Dawnblade (the compass at the top points to him) before the heroes hunting you get too strong.

Controls: WASD move, left mouse bolt, right mouse reap a fresh body, F raise your legion (formation, or every ready shadow), Q Arise: raise every body around you for 5 seconds (from level 10), X recall your legion, V Veil of Night (from level 20), L legion roster, Shift dash, E interact, I or Tab inventory and stats, C sacrifice (once unlocked), G drink a potion, T switch potion, M world map, F5 save (it also autosaves and continues on launch), F11 fullscreen, Esc pause, R new run after death.

Balancing: every shadow army number and formula is in [docs/BALANCE.md](docs/BALANCE.md). Copy `balance.example.json` next to the exe as `balance.json` and edit it to override any of them.

## Layout
- `src/` all game code (one scene, everything built in code)
  - `Main.cs` run lifecycle, area switching, item choices, input
  - `WorldGen.cs` overworld / village / dungeon generators
  - `Area.cs` tile map + combat rules (damage, corpses, raising, explosions, encounters)
  - `Player.cs`, `Enemy.cs`, `Minion.cs`, `Projectile.cs`, ... entities
  - `Items.cs`, `RunState.cs` items, rarities and stats
  - `Atmosphere.cs` colour grade, ambient particles and hit/death bursts; `Ground.cs` the terrain shader
  - `MapScreen.cs`, `MapArt.cs` the parchment world map and minimap
  - `Hud.cs` UI, `AutoTest.cs` scripted smoke test
- `tools/gen_art.py` regenerates all sprites (`python3 tools/gen_art.py`); characters live in `tools/gen_chars.py`, trees, houses and props in `tools/gen_objects.py`
- `tools/gen_content.py` (run by gen_art.py) draws the dungeon monsters, bosses, shots and props, and the village and fortress buildings
- `tools/gen_ui.py` draws the gold-and-purple UI skin into `assets/sprites/ui.png`; `src/Ui.cs` cuts it into nine-slice frames and holds the UI palette
- `tools/gen_items.py` is the item catalogue: names, stats, powers, flavour and icon recipes. Run it to rewrite `assets/sprites/item_icons.png`, `src/ItemCatalog.g.cs` and `docs/items_catalog.png`
- `assets/sprites/` generated PNGs (the art scripts need Python 3 with Pillow and NumPy)

## Test
```
dotnet build
godot --headless --path . -- --autotest          # scripted smoke test, exit code 0 on pass
godot --path . -- --autotest --shots=shots       # same, saving screenshots
godot --path . -- --autotest --repro=tour --shots=shots   # quick screenshots of every kind of place
godot --path . -- --autotest --repro=dungeons --shots=shots   # entrance, hall and boss room of each themed dungeon
godot --path . -- --seed=1234                    # play a specific world
```

## Export
`export_presets.cfg` has Windows and Linux presets:
`godot --headless --path . --export-release "Windows Desktop" build/windows/Necromancer.exe`
