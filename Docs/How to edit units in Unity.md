# How to edit units and battle settings yourself (Inkline Siege)

Everything you can tune lives in **one folder in Unity: `Assets/GameData`**.
Each thing is its own file. Click a file and its settings appear on the right, in the **Inspector**.

```
Assets/GameData/
  Units/            one file per unit: ClubGuy, RustySwordsman, SlingshotKid,
                    PitchforkFarmer, DoorGuy, StickRunner
  Stages/           enemy waves: Stage_01
  BattleSettings    Ink, game speed, castle HP, army size, tower
  HitReactions      how units react to each kind of hit
```

## Edit a unit (example: make Club Guy stronger)
1. In Unity, find the **Project** tab (bottom left).
2. Open **Assets → GameData → Units**.
3. Click **ClubGuy**. The **Inspector** (right side) shows all its settings.
4. Change a number, for example **Damage** from 8 to 15. Click away or press Enter.
5. Press **▶ Play** and send a Club Guy (key 1). Done.

Hover your mouse over any setting name to see a little explanation.

## What the unit settings mean
| Setting | What it does |
|---|---|
| Display Name | Name on the button |
| Slot Order | Which button / number key it uses (1 = first) |
| Ink Cost | Price to send it. Also its XP value when it dies (if the box under it is on) |
| Xp Thresholds | Total XP to reach level 2, 3, 4 |
| Level Stat Multiplier | How much stronger each level makes it (1.15 = +15%) |
| Hp / Damage | Health and damage per hit |
| Attack Interval | Seconds between attacks (lower = faster) |
| Range | Reach in pixels: melee ~40, pitchfork ~75, slingshot ~300 |
| Move Speed | Walk speed: slow 40, normal 60, very fast 130 |
| Spawn Cooldown | Seconds before you can send another |
| Hit Type / Force | Kind of hit. Decides how the victim reacts (see HitReactions) |
| Hits Per Attack | Runner does 2 (double jab) |
| Front Shield | Door Guy's door: blocks from the front, pebbles bounce off |
| Windup / Strike / Recovery | The attack animation timing, in seconds |
| Weapon / Attack Style | Which weapon is drawn and which swing it uses |
| Height | Size of the stick figure |

## Edit while playing
You can change numbers **while the game is running** and see the effect right away.
Careful: unlike most of Unity, **changes to these files are kept after you stop**. That's handy,
but write down the old number if you're just experimenting.

## Make a brand-new unit
1. Right-click **ClubGuy** → **Duplicate** (or press Cmd+D).
2. Rename the copy (e.g. `AxeGuy`), then change its settings and set **Slot Order** to 7.
3. Click **Battle** in the **Hierarchy** (top left), and in the Inspector find **Loadout**.
4. Press **+** and drag your new unit file into the new empty slot.
(New weapon *drawings* or attack *animations* still need me. Just ask.)

## Change the enemy waves
Click **Stages → Stage_01**. Each wave has a **Time** (seconds), a **Unit** (drag a unit file in),
a **Count** and **Spacing**. **Random Pool** is the list of enemies sent after the script ends.

## Testing tricks (while playing)
- **1–6**: send your unit. **Shift + 1–6**: send that unit for the **enemy** (free).
- **F1**: show or hide the debug info over each unit (level, HP, XP, who hurt it).
- **T**: tower on/off. **U**: Ink Well upgrade. Drag the mouse to aim the tower.

## If something looks broken
- Make sure the **⏸ Pause** button (next to ▶) is NOT pressed.
- Undo a change with **Cmd+Z**, or tell Claude what you changed.
