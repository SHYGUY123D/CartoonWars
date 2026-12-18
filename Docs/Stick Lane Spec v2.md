# Stick Figure Lane Game: Starter Design Spec

A 2D lane-defense game inspired by Cartoon Wars. The player spends ink to send stick figure warriors down a lane. Units fight the enemy's units, earn XP from kills, and evolve into stronger tiers.

This spec covers the first build: **6 base units, level 1 form only**, plus the XP system they need.

---

## 1. Core Rules

### Ink and value
- Every unit has an **ink cost**.
- Ink cost reflects how strong the unit is. Stronger units cost more.
- Every unit has an **XP value**, derived from its ink cost. Suggested start: `xpValue = inkCost`.

### XP from kills (damage-share split)
- Each unit tracks a running damage ledger: `{ attackerId: totalDamageDealt }`.
- When a unit dies, its XP value is split among every attacker by the share of damage they dealt.
  - `attackerXP = victim.xpValue * (attackerDamage / victim.totalDamageTaken)`
- Attackers that died before the kill get nothing. Their share is dropped (don't redistribute it).
- Overkill damage should not count. Cap the final hit at the victim's remaining HP.

### Tiers
- Long-term: up to **4 tiers** per unit. Not every unit needs all four.
- Units level up from XP earned in battle, **not** from base upgrades. (This is deliberately unlike Age of War.)
- Each unit type has its own XP curve. Tanks get a **lower curve** to make up for dealing less damage.
- For this first build, define the XP thresholds and fire a `levelUp` event, but the evolved forms can be placeholders.

### Scope
- End goal: around 30 base unit types.
- This build: the 6 units below.

---

## 2. Starter Roster (Level 1, deliberately scrappy)

Numbers are starting points for tuning, not final balance.

| Unit | Role | Ink | HP | Damage | Attack speed | Range | Move speed | Notes |
|---|---|---|---|---|---|---|---|---|
| Club Guy | Cheap melee | 10 | 60 | 8 | Slow | Melee | Normal | Swings a lumpy tree branch. Filler unit. |
| Rusty Swordsman | Balanced melee | 20 | 80 | 12 | Normal | Melee | Normal | Chipped short sword. The baseline unit. |
| Slingshot Kid | Ranged | 25 | 40 | 7 | Normal | Long | Normal | Flings pebbles from the back. Fragile. |
| Pitchfork Farmer | Reach | 25 | 55 | 11 | Normal | Short reach | Normal | Pokes from a step back. Goes down fast. |
| Door Guy | Tank | 35 | 220 | 4 | Slow | Melee | Slow | Hides behind a shed door he ripped off. Barely hits. Lower XP curve. |
| Stick Runner | Fast skirmisher | 8 | 30 | 5 | Fast | Melee | Very fast | Just a guy running with a stick. Great at sneaking last hits, so he levels fast. |

### Suggested XP thresholds (per level, level 1 → 4)
- Standard units: 30 / 80 / 160
- Door Guy (tank): 18 / 50 / 100

---

## 3. Art Direction

- **Bodies:** plain stick figures. Circle head, line limbs. No faces, armour or clothing on level 1 units.
- **Weapons:** this is where the detail goes. Each weapon should be clearly readable and a bit beat-up.
  - Club: knobby branch, a twig sticking off it.
  - Sword: short blade with visible chips and rust spots.
  - Slingshot: forked stick, rubber band, small pebble projectile.
  - Pitchfork: wooden handle, three bent tines.
  - Door: wooden planks with a handle and a missing hinge.
  - Runner's stick: plain thin stick, maybe slightly crooked.
- Keep line weight consistent across bodies, and let weapons have slightly more detail and colour.
- Later tiers will add bigger weapons, armour and capes. Level 1 should look obviously "starter."

---

## 4. Attack Animations

Every attack follows three beats: **wind-up, strike, recovery.**

- **Wind-up:** the weapon pulls back. Telegraphs the hit. 4–6 frames.
- **Strike:** fast, 2–3 frames. Damage lands on the impact frame.
- **Recovery:** hold the end pose briefly, then return to idle. 3–5 frames.

Per unit:
- **Club Guy:** big overhead swing, slow wind-up, heavy thud.
- **Swordsman:** quick horizontal slash.
- **Slingshot Kid:** pull back the band, release, pebble arcs to target.
- **Pitchfork Farmer:** forward thrust and pull back.
- **Door Guy:** shoves forward with the door. Idle pose is crouched behind it.
- **Runner:** quick double jab, constant bobbing run cycle.

Extras that sell the hit:
- Small screen shake or hit-pause (2–3 frames) on heavy hits.
- Knockback nudge on the victim.
- Little impact spark or dust puff.

### Interactions are a priority
Unit-to-unit interactions will matter a lot later (tier abilities, counters, special moves), so the animation system should be built for them from day one, not bolted on.

**Full animation set per unit (level 1):**
- Idle, walk/run, attack (wind-up / strike / recovery)
- Hit reaction: light flinch, plus a heavier stagger for big hits
- Knockback: slide back, stumble, recover
- Death: ragdoll-style collapse; the weapon drops and bounces separately
- Victory/taunt: a short celebration when nothing is in range (optional for v1)

**Reactions depend on who hit whom.** Every hit carries data about the attacker so the victim can react properly:
- `hitType` (slash, blunt, pierce, projectile, shove)
- `force` (light, heavy)
- `direction` and the attacker's id

Starting interaction rules:
- **Blunt (Club Guy) vs anyone:** heavier stagger, bigger knockback.
- **Pierce (Pitchfork) vs anyone:** short push back, the victim is held at reach distance.
- **Projectile (Slingshot):** the pebble is a real object that travels, hits, and bounces off or drops. Door Guy's door blocks pebbles with a "thunk" and a deflect.
- **Anything vs Door Guy from the front:** the hit lands on the door. Door shudders, Door Guy barely moves. Hits from behind (later) skip the door.
- **Door Guy shove:** pushes the victim back and briefly interrupts their wind-up.
- **Runner:** can dodge-roll or slip past slow units' swings (later tier ability). For v1, just give him a quick, bouncy flinch.
- **Weapon clash:** if two melee strikes land on the same frame, play a clang, a spark, and both units recoil. Cheap to build, and it reads great.

**Interrupts:** a heavy hit during an enemy's wind-up cancels their attack (they have to start over). This makes timing and unit matchups feel real.

**How to build it:**
1. Animation state machine per unit: `idle → walk → windup → strike → recovery`, with `hitReact`, `knockback` and `death` able to interrupt any state.
2. Rig the stick figures as simple bone hierarchies (torso, head, upper/lower arms and legs, weapon). Procedural animation or a light skeletal tool works well and lets later tiers reuse the same rig.
3. The weapon is its own object attached to the hand bone, so it can swing, clash, drop on death, and be swapped for upgraded weapons.
4. Use hitboxes on the weapon during the strike frames, and hurtboxes on the body (and on Door Guy's door).
5. Add a short hit-stop (game freezes 2–4 frames) on impact, scaled by force. This one trick makes combat feel much better.
6. Keep all interaction rules in data (a `hitType × unitType` reaction table) so new units and tiers can plug in without rewriting combat code.

---

## 5. Recommendations for Implementation

1. **Data-driven units.** Define each unit in a config file (JSON or similar) with stats, XP curve and sprite/animation keys. Adding units 7–30 should mean adding data, not code.
2. **Separate systems:** keep combat, the damage ledger/XP split, leveling and animation in their own modules.
3. **Damage ledger lives on the victim.** Payout happens in one `onDeath` handler.
4. **Animation-driven damage.** Apply damage on the strike frame via an animation event, not on a timer, so hits match the visuals.
5. **Tier hooks now, content later.** Build the `levelUp` → swap-to-next-tier flow with placeholder sprites so evolutions can be dropped in later.
6. **Debug overlay:** show each unit's HP, XP and current damage ledger. This makes tuning the XP split much easier.
7. **Stick figures in code first.** Drawing bodies procedurally (lines and a circle) keeps them consistent and lets weapons be the only hand-drawn art.

### First milestone
- One lane, both sides able to spawn all 6 units.
- Ink regenerates over time.
- Combat, XP split and level-up events working, with the debug overlay.
