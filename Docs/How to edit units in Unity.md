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

---

# Seeing and redrawing the characters

## Watch every character animate
1. In the **Project** tab open **Assets → Scenes** and double-click **CharacterViewer**.
   (Or use the top menu: **Inkline Siege → Characters → Open Character Viewer**.)
2. Press **▶ Play**. All 6 characters stand in a row.
3. Buttons at the top:
   - **Idle / Walk / Attack / Hit / Death**: which animation plays.
   - **1x / 0.5x / 0.25x**: slow motion.
   - **Team**: black (yours) or pink (enemy).
   - **Facing**: flip left or right.
   - **Level**: shows the level stars and size.
4. Click a character's **name** to zoom in on them. Click **Show all** to go back.

## Edit a character's drawing (move lines, resize, recolor)
Each character is a file in **Assets → GameData → Characters** (ClubGuy, DoorGuy, ...).
1. **Double-click ClubGuy** in the Project tab. He opens by himself in the **Scene** tab
   (this is called *Prefab Mode*).
2. In the **Hierarchy** (top left) you see his parts:
   `LegA, LegB, Torso → Body, Head, ArmBack, ArmFront → Hand → Weapon → Part 1, Part 2 ...`
3. Click a part, then use the tools at the top-left of the Scene tab:
   - **W** = move it
   - **E** = turn it
   - **R** = stretch it (make a line longer, the head bigger)
   - In the **Inspector**, **Color** changes its color.
4. Changes save by themselves (**Auto Save** is ticked at the top of the Scene tab).
5. Click the **<** arrow at the top of the Hierarchy to leave and go back to the scene.

**See it animate while you edit:** press ▶ Play in the CharacterViewer first, then double-click the character.
Every time you change something, the viewer redraws him. Click the **Game** tab to watch, or drag the
Game tab next to the Scene tab so you see both at once. Edits made this way are kept after you stop.

**Rules so the animation keeps working:**
- Don't rename **LegA, LegB, Torso, ArmBack, ArmFront, Hand, Weapon**. The animation finds them by name.
  Everything else (Bar, Head, Part 1...) you can rename, delete or copy (Cmd+D) freely.
- Each character is drawn standing straight with arms down. The animation swings the arms and legs.
  If you turn a whole arm, that tilt gets added to every move.
- Lines with a **Team Tint** component get the team color (black or pink) in battle.
  Remove it from a part to keep your own color. Add it (Add Component → Team Tint) to make a part team-colored.
- Make a character bigger or smaller with **Height** on the unit file (GameData/Units), not by stretching the whole drawing.
- Broke something? **Cmd+Z** undoes. Or tell Claude and I can reset that character.

## Hitboxes (when does a hit count?)
- Every body has a **green box**, and every melee weapon has a **blue box** that follows the animation.
  It turns **red** during the strike, the moment it can hurt.
- Damage only happens when the **weapon box touches an enemy's body box**. If the swing doesn't reach, it misses.
- See them in battle with **F1**, or in the Character Viewer with the **Hitboxes** button.
  Under each character the viewer shows **Weapon reach** next to **Range**.
- **Range** = how close a unit walks before it starts swinging. If you set Range longer than the weapon
  can reach, the unit walks closer anyway, so it never swings at air. A longer weapon drawing = more reach.
- Slingshot Kid's pebble is a real flying object: it hits whatever body it touches.
- **CLANG** happens when two swinging weapons touch at the same moment. Door shoves never clang.

---

# Bot opponents and the 5 levels

## Playing
- Press ▶ Play in the **Battle** scene. A menu asks **"Choose your opponent"**.
- Start with **Level 1**. Beating a level **unlocks the next one** (Level 5 is the hardest).
- **Classic waves** = the old scripted enemies, with no ink rules.
- **Unlock all (testing)** opens every level. **Reset progress** locks them again.
- The bot plays by your rules: it has its own **ink**, **Ink Well** and **tower** (its ammo bar is pink).
  Its ink shows at the top right.

## Editing a bot
Each level is a file in **Assets → GameData → Bots** (Bot_Level1 ... Bot_Level5). Click one and in the Inspector:
- **Troop blocks**: the bot's "scripts". Each block is a list of troops (unit + count) plus a **weight**
  (how often it gets picked). Add a block with **+**, pick units from the dropdown, set counts.
- **Think interval**: how fast it reacts. **Mistake chance**: how often it makes a random pick.
- **Counter skill**: how much it answers what you send.
- **Ink settings**: rule #1 is *use your ink*. **Ink float limit** = how full its ink can get before it MUST spend.
- **Tower**: on/off, aim skill, and how many of your units must be in range before it fires.

## Training (Claude does this)
Bots play each other headless (no window) at ~10x speed. The winner of "champion vs a changed copy"
keeps its blocks and numbers. Then 5 bots play a round-robin tournament, and the results become Levels 1-5.
The results are in **Docs/Bot Training Report.md**. Unity must be closed while training runs.
