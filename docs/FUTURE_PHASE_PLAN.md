# Future Phase Plan

_Created: 2026-03-11 | Updated: 2026-03-11_

## Goal

Deliver a full 5-level horror survival game with weapon progression, key/secret
mechanics, zombie variants, and a level boss. Each phase ships a playable,
stable slice before the next one begins.

---

## Status Summary (March 2026)

| System | State |
|---|---|
| Player movement + combat (fists) | ✅ Done |
| Room transition + door physics | ✅ Done |
| Zombie AI (shambler, walk/attack/death) | ✅ Done |
| Zombie persistence across rooms | ✅ Done |
| Main menu, pause, save/load | ✅ Done |
| Per-room primitive zombie (rounded, animated) | ✅ Done |
| Room colour palettes + corner tables | ✅ Done |
| Item system (keys, weapons, pickups) | ✅ Done |
| `WeaponDefinition` + `WeaponRegistry` | ✅ Done |
| Baseball Bat two-handed viewmodel | ✅ Done |
| Locked door key-gate + HUD hints | ✅ Done |
| Inventory save/load | ✅ Done |
| Zombie variants (runner, brute, armoured...) | Not started |
| Boss zombie + room-lock trigger | Not started |
| Level 1 fully playable end-to-end | Not started |
| Levels 2-5 | Not started |

---

## Phase 0 - Room 001 Stabilisation (DONE)

All exit criteria met. Room 001 is the gameplay baseline.

---

## Phase 1 - Item & Weapon Foundation (DONE)

**Completed: 2026-03-11**

### Delivered
- `ItemType` enum (`Key`, `Weapon`, `HealthShard`) and `WorldItem` class.
- `PlayerInventory` — held keys + current weapon slot; `WeaponDefinition` / `WeaponRegistry`.
- `ItemManager` — per-room pickup list, auto-detects player proximity each frame.
- `RoomDoor.RequiredKeyId` + `KeyDisplayName` — key-gated doors; amber locked-door HUD hint.
- Baseball Bat: 55 damage, 2.6 m range, 1.6× stagger; two-handed viewmodel replaces fist boxes.
- Items placed as floating 3D primitives on corner tables in room_001 (bob animation).
- HUD: weapon name bottom-left (gold when armed), key icons bottom-right, pickup flash.
- Save/load: `HeldKeyIds` + `CurrentWeaponId` persisted to JSON save slot.

### Exit Criteria — All met ✅
1. ✅ Player picks up Baseball Bat; HUD + viewmodel update.
2. ✅ Bat deals 55 damage at 2.6 m range; fists still work as fallback.
3. ✅ Locked door in room_001 requires Maintenance Key found on left table.
4. ✅ Save/load preserves inventory.

---

## Phase 2 - Zombie Variants

**Duration:** 1-2 weeks

### Variants

| Variant | HP | Speed | Trait |
|---|---|---|---|
| Shambler | 100 | 1.0 | Current default |
| Runner | 60 | 2.2 | Closes distance fast, low HP |
| Brute | 250 | 0.7 | Knocks player back, large hitbox |
| Armoured | 180 | 0.9 | Fists deal 25% damage; needs weapon |
| Screamer | 40 | 0.5 | Doesn't attack - alerts all nearby zombies |

### Tasks
1. `ZombieVariant` enum on `ZombieEnemy`; `ZombieDefinition` drives HP/speed/size.
2. `DrawZombieCharacter` scales and tints by variant (Brute = 1.35x scale; Runner = lean forward; Screamer = open-mouthed).
3. rooms.json gains `zombieVariants` array per room, e.g. `["shambler", "runner"]`.
4. `ZombieManager` spawns the correct types from the definition list.

### Exit Criteria
1. Room 002 contains one Shambler and one Runner - runner closes faster.
2. Armoured zombie visually distinct; fists barely scratch it.
3. Screamer makes other zombies charge.

---

## Phase 3 - Boss System & Level 1 Completion

**Duration:** 2-3 weeks

### Boss Design - Level 1: Oversized Security Guard Zombie

- 600 HP, 1.6x scale, dark uniform, helmet
- **Phase 1** (100% to 50% HP): slow charge, heavy punch combo
- **Phase 2** (<50% HP): enrage - speed x1.5, telegraphed lunge with screen shake
- On death: drops Level 1 **Exit Keycard** + **Fire Axe**

### Tasks
1. `BossZombie` subclass: multi-phase state machine, enrage transition.
2. Room-lock trigger: door seals on boss-room entry, unseals on boss death.
3. Boss health bar HUD (full-width bar at top of screen).
4. Level 1 room layout complete: room_001 through room_006 (boss room).
5. Exit portal / stairwell prop after boss room unlocks Level 2.

### Exit Criteria
1. Full Level 1 playable start-to-boss-kill without debug shortcuts.
2. Boss transitions to Phase 2 at 50% HP with visible speed change.
3. Door unseals and exit keycard appears on boss death.
4. Two secrets in Level 1 are collectable and tracked on HUD.

---

## Phase 4 - Secret System & Lore

**Duration:** 1 week (can overlap Phase 3 room work)

### Tasks
1. `SecretTrigger` interactable - placed behind breakable props, under desks, or flush with walls (press E to activate).
2. Secrets show a short lore text overlay (2-3 sentences of horror narrative).
3. `SecretsFound / SecretsTotal` counter on HUD.
4. Collecting all secrets in a level unlocks a **Bonus Room** (strong weapon or shortcut).
5. rooms.json: `secretCount` field; `SecretManager` tracks state per room in save data.

### Exit Criteria
1. At least 3 secrets placed in Level 1; each shows unique lore text.
2. Collecting all 3 unlocks a bonus crate with a Katana.
3. Secret state saves and loads correctly.

---

## Phase 5 - Levels 2 & 3

**Duration:** 3-4 weeks

### Level 2 - Maintenance Tunnels
- 4 rooms + 1 boss room
- Introduces: **Brute** variant, **Shotgun** (rare drop), oil-drum puzzle to break a sealed door
- Boss: Chainsaw Mechanic Zombie - charges in a straight line, second phase throws barrels
- Difficulty multipliers: HP x1.3, speed x1.2, 2-4 zombies per room

### Level 3 - Cold Storage
- 5 rooms + 1 boss room
- Introduces: **Screamer** variant, reduced visibility (fog), power-switch puzzle
- Boss: Twin Freezer Zombies - fight simultaneously, one slow/tanky, one fast/fragile
- Difficulty multipliers: HP x1.6, speed x1.4, 3-5 zombies per room

### Exit Criteria
1. Level 2 and Level 3 fully playable end-to-end.
2. Each level's unique zombie variant behaves as designed.
3. Save/load stable across all rooms in both levels.

---

## Phase 6 - Levels 4 & 5

**Duration:** 3-5 weeks

### Level 4 - Lab / Generator
- 6 rooms + 1 boss room
- Introduces: **Armoured** variant, generator power puzzle (lights out until fixed)
- Boss: Mutated Lab Zombie - acid spit at range, grab attack in melee, three phases
- Difficulty multipliers: HP x2.0, speed x1.5, 4-6 zombies per room, 1 respawn per room

### Level 5 - Rooftop Escape
- 5 rooms + final boss room
- Introduces: **Horde waves** (8+ zombies triggered by proximity), helicopter escape trigger
- Final Boss: fully mutated Director - four-phase fight, summons runners, charges, area slam
- Difficulty multipliers: HP x2.5, speed x1.7, horde waves, 2 respawns per room

### Exit Criteria
1. Full game playable from room_001 to final boss kill.
2. Ending win screen displayed.
3. Game over + retry flow works at every level.
4. Performance stable at 60 FPS across all levels.

---

## Phase 7 - Polish & Release

**Duration:** 2-4 weeks

1. Audio pass - footsteps, zombie groans, hit sounds, boss music stinger.
2. Full settings/accessibility baseline (subtitles, FOV, sensitivity, inverted Y).
3. Achievement hooks (Steam/Xbox).
4. Optimisation pass - draw call batching, LOD for distant zombies.
5. Packaging: Steam + Microsoft Store builds, store assets, legal text.
6. QA checklist - full 90-minute playtest with no blocker bugs.

---

## Cross-Phase Quality Rules

1. No new level starts until the previous level is gameplay-complete and QA-stable.
2. Every new feature ships with a test checklist item on the Task Board.
3. Save schema versioning - any breaking save change increments the schema version and provides a migration path.
4. Boss rooms are the last room authored in each level - boss behaviour is tuned against full level context.
5. Secrets are authored last, after room layout is locked, to prevent placement rework.
