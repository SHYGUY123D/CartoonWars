# Inkline Siege — project notes

2D side-scrolling lane-defense game. Send stick-figure units (the Ink Tribe, black ink on paper)
from your castle to break the enemy castle (the Smudge Legion, corrupted color).
20 units, each levels 1-30 and evolves twice (4 forms each). Original characters, art and story.

Full design: `Docs/Inkline Siege Game Design Document v0.1.docx` (plain-text copy: `Docs/GDD-v0.1.txt`).
Andrew's working title was "Cartoon Wars", but that is the name of an existing game, so the project
uses the design doc's own original name, Inkline Siege.

## Andrew's hard rules for this game
- **NEVER any screen shake or shaking on hit** (no camera shake, no castle wobble, not even as an option). Removed 2026-12-18.

## Team
- Andrew (GitHub: SHYGUY123D) — owner. Separate game from DevWorld: never mix notes or code.

## Tech
- Unity **6000.7.1f1**, 2D (URP 2D template). PC (Windows/Mac) first, mobile later. 1920x1080, 16:9.
- The design doc was written for Godot; we use Unity. Same ideas, Unity names:
  - Godot autoload `GameState` → a `GameState` singleton MonoBehaviour / plain C# class.
  - `Unit.tscn` → one generic `Unit` prefab that reads its stats from data.
  - Data stays in **JSON files** (one per unit / enemy / stage), so balancing = editing data, not code.
- Claude connects to the editor with "MCP for Unity" (package `com.coplaydev.unity-mcp`).
- Claude can also run Unity **headless** (no window) for creating projects, building, running tests and
  editor scripts. Only one Unity can have the project open at a time.

## Git workflow (same rule as DevWorld)
- Repo: github.com/SHYGUY123D/CartoonWars (private; renamed from InklineSiege on 2026-12-18 at Andrew's request — game title in Unity is still Inkline Siege). Branches: `dev` (default) and `master` (stable).
- Build and test locally → push to `dev` only after Andrew tests it and says it works → `dev` into `master` when all good.

## Folder layout (Assets/) — grouped by feature
- `Scenes/` — `Battle.unity` first; later `CampaignMap`, `Loadout`, etc.
- `Scripts/<Feature>/` — `Core/` (GameState, SaveSystem, DataLoader), `Battle/` (BattleManager, InkEconomy,
  WaveSpawner, EnemyAI), `Units/` (Unit, UnitStats, AbilityRunner), `Abilities/`, `UI/`.
  Namespaces match: `InklineSiege.Core`, `InklineSiege.Battle`, ...
- `GameData/` — **editable ScriptableObject files** (Andrew edits these in the Inspector): `Units/*.asset` (UnitDefinition),
  `Stages/Stage_01` (StageDefinition), `BattleSettings`, `HitReactions` (HitReactionTable). Guide: `Docs/How to edit units in Unity.md`.
  (Replaced the old JSON data on 2026-12-18 because Andrew wants to click and edit each thing as an object.)
- `Prefabs/<Feature>/`, `Art/<Feature>/`, `Audio/`.

## Progress / next steps (first week from the design doc)
- [x] Project created headless (2026-12-18), design doc copied into Docs/
- [x] Private GitHub repo created (empty until Andrew tests; then dev + master)
- [x] Battle lane: 2 castles with HP, notebook-paper look, camera pans (arrows / A-D / screen edge / right-drag), minimap
- [x] Generic Unit (placeholder stick figures made in code): walk -> attack -> fall over. Ranged units fire arrows/rocks
- [x] Ink economy (10/s, cap 300), Ink Well upgrades (U), spawn bar with costs + cooldowns (keys 1-5), pop cap 40, speed 1x/2x
- [x] Data-driven: 5 units (Scribbler, Pencil Archer, Doodle Hound, Spearling, Slinger) + 4 enemies + stage_01 in Resources/Data JSON
- [x] Quill Launcher: drag the left mouse to aim (slingshot), release to fire, 1.5 s reload, splash damage
- [x] Enemy waves from stage_01.json, then a random pool that speeds up; victory / defeat screen + Play again
- [ ] Andrew play-tests stage 1 -> then push to dev
- [ ] Enemy stats, Ink Well numbers and launcher power are guesses (not in the design doc) — tune after play-testing
- [x] Asset Manager connected (2026-12-18): Unity Cloud project "InklineSiege" (org andrewdonahue123d), empty library
- [ ] Next: hero spells, unit XP/levels, evolution (Tier II), loadout screen, save system
- [ ] Real art later: draw units in Blender Grease Pencil or LibreSprite -> sprite sheets

## Current design (2026-12-18): `Docs/Stick Lane Spec v2.md`
- 6 starter units (Club Guy, Rusty Swordsman, Slingshot Kid, Pitchfork Farmer, Door Guy, Stick Runner), both sides use them.
- XP from kills split by damage share (DamageLedger on the victim, overkill capped, dead attackers' share dropped).
- Levels 1-4 from XP thresholds, `Unit.LevelUp` event; evolved forms are placeholders (stat multiplier + bigger + stars).
- Wind-up / strike / recovery attacks; damage on the strike. Reactions from HitReactions: stagger, knockback,
  wind-up interrupts, hit-stop (no screen shake, ever). Door Guy front shield, pebbles are real objects, weapon clash (CLANG).
- Debug overlay (F1). Shift+1-6 spawns for the enemy.
- **Character files (2026-12-18):** each unit's drawing is a prefab in `GameData/Characters` (UnitDefinition.look),
  made by `Inkline Siege > Characters > Make Character Files` (CharacterTools.cs) in the rest pose. UnitRig finds bones
  by name (LegA, LegB, Torso, ArmBack, ArmFront, Hand, Weapon) and animates on top of their rest rotation/position.
  TeamTint marks parts that take the team color. Shape sprites are in `Art/Shapes`. Empty look = drawn in code.
- **Hitboxes (2026-12-18):** Combatant.Hurtbox (body box; castle = whole wall). Melee damage lands only when the
  weapon's renderer bounds (UnitRig.WeaponBox) overlap an enemy hurtbox during Strike (one hit per jab segment).
  Unit.Reach is measured from the drawing + strike poses; melee units stop at min(Range, Reach - halfWidth).
  CLANG = both striking and the weapon boxes overlap (never for Shove). Tested: every melee unit lands about 1 hit per attack.
- **CharacterViewer scene:** all units in a row, with Idle/Walk/Attack/Hit/Death, speed, team, facing and level buttons.
  It redraws when a prefab is saved in Prefab Mode (PrefabStage.prefabSaved), so Andrew edits while it plays.

## Game log (2026-12-18)
- `Battle/GameLog.cs`: records spawns (marks Shift test spawns), every 10% of castle HP lost, kills with helpers,
  level-ups, Ink Well, tower on/off/empty, and a snapshot every 30 s. YOU = Ink, BOT = Smudge.
- Saved **only when a game ends** (win or loss) to `<project>/GameLogs/` (gitignored) or persistentDataPath in builds.
  Includes per-unit summary tables. The win/lose screen shows each side's best unit and the file name.

## Bot plan (agreed with Andrew 2026-12-18)
- **GOAL (Andrew): 5 difficulty levels he plays through in order** (beat Level N to unlock N+1), to keep testing the game.
- Andrew's idea: the bot sends **troop blocks** (scripted mixes like "1 Door + 2 Pitchfork" with weights);
  training mixes the blocks, counts and ratios.
- **#1 rule (Andrew): USE YOUR INK.** The bot never floats ink at the cap. It spends on units or the Ink Well, and only
  saves on purpose for a planned push. Log ink wasted at the cap per side.
- The bot plays by the same rules as the player (ink, cooldowns, pop cap, Ink Well, tower).
- Brain: counter-picks, defends when threatened, saves for pushes, upgrades the economy when safe, uses the tower.
- Difficulty = editable BotProfile assets (reaction time, counter chance, tower accuracy, bonus ink, mistakes);
  stages become levels.
- Training: headless sped-up **bot-vs-bot tournaments** (keep the winners, mutate the numbers). Generations become
  difficulty levels. Also train against "ghost players" replayed from Andrew's complete game logs.
  ML-Agents was ruled out for now (too heavy for this Mac).

## Bot opponents - built + trained 2026-12-18
- `BotProfile` (GameData/Bots/Bot_Level1..5): troop blocks (unit + count + weight) + habits (think speed, mistakes,
  counter skill, ink float limit, Ink Well, threat zone, panic-buy, tower skill). `BotPlayer` plays by the player's
  rules: `SideEconomy` per side (ink, Ink Well, pop, cooldowns, wasted ink, killed value) and its own `QuillLauncher`.
- Battle starts with "Choose your opponent": Level 1-5 (beat N to unlock N+1, PlayerPrefs) or classic waves.
- Training: `BotTrainer` + `BotArena` (both sides bots, nothing drawn, captureDeltaTime 1/30, 5-minute limit judged on
  castles + trades). Run it **headless with Unity closed** (the editor pauses when it isn't the front window):
  `Unity -batchmode -projectPath <p> -executeMethod InklineSiege.EditorTools.BotTrainingCLI.Run -trainMinutes 20 -logFile <f>`
  (no -quit). ~5.5 matches per minute. Writes `Docs/Bot Training Report.md`, progress in `BotTraining/` (gitignored).
- First 20-minute run: 110 matches, clean ladder Weak < Seed < Gen7 < Gen22 < Gen28 (win rates 0/25/53/75/98%).
  Learned: spend early (must-spend at ~45%), Door Guy walls with Runners/Pitchforks, fast thinking.
- **Continue training:** add `-continue` to the command: starts from the saved Bot_Level1..5 (old L5 = starting champion,
  smaller mutations) and keeps old L1/L3 in the ranking so Level 1 stays easy.
- Second run (30 min, continued, 188 matches): new L1-L5 = old L1 / old L3 / old L5 / Gen10 / Gen8 (6/25/69/75/75%).
  Top bots mostly hit the 5-minute limit vs each other (Door Guy walls stall). Gap between L2 and L3 is big.
- Next idea: train against ghosts from Andrew's game logs.

## Main menu + cartoon UI (2026-12-18)
- Scenes in build order: `MainMenu` (first), `Battle`, `CharacterViewer`. Made by `Editor/MainMenuSetup.cs`.
- `Tools/MainMenu.cs`: Play (level select) / Character Workshop / Multiplayer (coming soon) / How to Play / Quit,
  with stick figures marching along the bottom. Title text = MainMenu `gameTitle` field (Inspector).
- `Core/CartoonUI.cs`: all buttons/panels (rounded, ink outline, shadow, slight tilt, hover lift, press squish),
  font Luckiest Guy (`Resources/UI`, Apache 2.0). Colors go through `CartoonUI.Fix` (project is Linear color space).
- `Battle/LevelSelect.cs`: the "Choose your opponent" panel, shared by the menu and the battle.
- Battle HUD + win/lose panel (Next level / Play again / Main menu) and Character Viewer use CartoonUI. Tower starts OFF.

## Tower controls + spears + tanks (2026-12-18, Andrew's playtest feedback)
- Andrew: the bot used the tower easily but it was too hard to micro-manage by hand (drag aim + ON/OFF).
- Player tower now: **Up/Down (or W/S, or the on-screen arrow buttons) move the aim farther/closer**; **hold the big animated
  FIRE button (or Space)** to shoot. Ammo recharges while not firing. Drag-aim and the T toggle are gone (bot still uses SetOn/AimAt).
- Shots are big spear-arrows (team-colored feathers, point along the flight, stick in the ground then fade).
  Hit type `Spear` (own row in HitReactions: stun 0.08 s, push 6, no interrupt; was Blunt heavy 0.35 s / 40). towerDamage 10 -> 6.
- Units have a `role` (Melee/Ranged/Reach/Tank/Fast). **Tanks take 40% knockback** from every hit (BattleSettings > Tank Knockback);
  Door Guy's shield cuts front hits further on top.
- Testing tip: when Unity isn't the front window, set `Application.runInBackground = true` from execute_code (runtime only).

## World 1: Hell + world map (2026-12-18, Andrew's request)
- Scene order: MainMenu -> **WorldMap** -> Battle (+ CharacterViewer). `Editor/WorldMapSetup.cs` makes the WorldMap scene.
- `World/WorldMap.cs`: board map. Path = grim charred ash trail (walked part lighter + ink footprints, ahead darker), bones along it. Andrew rejected rainbow and stone-slab tiles. Icons at 70% (NodeSize). Player icon = ink drop on a bone badge above the hero; current level = crossed-swords badge.
  5 level icons: skull (L1), flame (L2), devil's pitchfork (L3), volcano (L4), demon castle (L5). Locked = grey + padlock,
  beaten = green check. Hero stick figure + yellow "you are here" arrow. After a win, "Next level >" sends
  `WorldMap.WalkFrom/WalkTo` and the hero hops along the path to the next icon ("Level N: name!" banner). Click an icon or Play.
- `World/HellTheme.cs`: hell backdrop for battles (sky gradient, parallax volcanoes + spires, lava haze, basalt ground with
  glowing cracks, flickering fires, embers). Flicker/drift only - nothing shakes. Skipped during bot training.
- Enemy base = demon fortress (horns, spikes, glowing eyes, fanged lava gate, torches) - `Castle.BuildHellFortress`.
- **The enemy has no tower** (Andrew). BotPlayer gets null; bots were trained with towers, so retraining would fit better.
- `Shapes.Triangle` added. HUD top text is outlined (light on the dark sky); tower aim dots are light.

## Tools note
- Asset Manager package (`com.unity.asset-manager-for-unity`) — `uam/` folder is its tracking data: commit it.
- If the "MCP for Unity" setup window pops up: close it with the X. Never click Configure.

## Multiplayer plan (decided 2026-12-18, not built yet)
Andrew + his friend (on Windows) want private 1v1 online play. Never going public.
- **Platform:** a WebGL build in the browser, so one link works on Mac and Windows. Host it on a password-protected,
  unlisted itch.io page (Andrew makes the account). No downloads; a reload picks up updates.
- **Networking:** Netcode for GameObjects plus Unity Relay (Multiplayer Services package), using join codes.
  Use Relay over **WebSockets (wss)**, which WebGL needs. Uses the already-linked Unity Cloud project (07f5fb9f-...).
  Relay may need enabling in the cloud.unity.com dashboard.
- **Design:** the host is authoritative and runs the whole battle. The client (player 2 = Smudge side) sends commands only:
  spawn unit, tower on/off plus aim, Ink Well. Sync unit state compactly (custom snapshots, not one NetworkObject per unit).
  The client's camera starts on the right. WaveSpawner is off in versus mode. Keep the vs-computer mode.
- **Menu:** Play vs Computer / Host (shows the code) / Join (enter the code).
- **Testing on this 8 GB Mac:** the editor plus one WebGL or Mac build side by side, or Multiplayer Play Mode (RAM-heavy).
- **Status:** WebGL build support is already installed. Package install was started 2026-12-18.
