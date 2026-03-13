# Task Board

_Created: 2026-03-11 | Updated: 2026-03-11_

## ✅ Completed — Phase 1: Item & Weapon Foundation

1. ✅ Defined `ItemType` enum (`Key`, `Weapon`, `HealthShard`) and `WorldItem` class (position, pickup radius, item id).
2. ✅ Implemented `PlayerInventory` (held keys list + current weapon slot).
3. ✅ Added `RequiredKeyId` / `KeyDisplayName` to `RoomDoor`; amber "Find the [Key Name]" banner shown center-screen until key is held.
4. ✅ Implemented `WeaponDefinition` with damage, range, swing speed, stagger multiplier; wired into punch cone via `WeaponRegistry`.
5. ✅ Baseball Bat two-handed viewmodel — replaces fist boxes entirely; both hands grip the handle; swings as one on attack.
6. ✅ Baseball Bat and Maintenance Key placed on corner tables in room_001; rendered as floating 3D primitives with gentle bob.
7. ✅ HUD additions: weapon name bottom-left (gold when bat equipped), key icon(s) bottom-right, pickup flash notice, locked-door hint.
8. ✅ Save/load persists `HeldKeyIds` + `CurrentWeaponId` to JSON save slot.

**New files:** `Gameplay/ItemType.cs`, `WorldItem.cs`, `WeaponDefinition.cs`, `WeaponRegistry.cs`, `PlayerInventory.cs`, `ItemManager.cs`

---

## ✅ Completed — Phase 2: Zombie Variants

1. ✅ Added `ZombieVariant` enum and `ZombieDefinition` per-variant stats (HP, speed, scale, damage, knockback).
2. ✅ Updated `DrawZombieCharacter` in GameHost — scale, tint, unique silhouettes per variant.
3. ✅ Added `zombieVariants[]` array to rooms.json; `ZombieManager` spawns correct typed variants.
4. ✅ Runner — 2.2× speed, forward lean rendered.
5. ✅ Brute — 1.35× scale, knockback on melee hit.
6. ✅ Armoured — visual armour plates; receive only 25% damage from fists.
7. ✅ Screamer — open-mouthed render; triggers scream alert radius on player detection.

**New files:** `Gameplay/ZombieVariant.cs`, `Gameplay/ZombieDefinition.cs`

---

## ✅ Completed — Phase 3: Boss & Level 1 Completion

1. ✅ `BossZombie` subclass — two-phase state machine, enrages to Phase 2 at 50% HP (1.6× speed, 1.5× damage, spawns add-Shambler).
2. ✅ Room-lock trigger: boss room entry spawns boss via `ZombieManager`; door requires `exit_keycard` dropped on boss death.
3. ✅ Full-width boss HP bar HUD — dark red Phase 1, bright orange Phase 2 enrage; label shows `[ENRAGED]` in Phase 2.
4. ✅ Authored all six Level 1 rooms (room_001 – room_006) in rooms.json; full chain: Security Office → Lobby Corridor → Staff Locker Room → Monitor Room → Emergency Exit Hall → Security Post (Boss).
5. ✅ Boss drops Exit Keycard + Fire Axe via `ItemManager.SpawnDrop()` on death.
6. ✅ Level exit portal drawn in room_006 (stairwell blue-glow portal); transition to `GameScreen.LevelComplete`.
7. ✅ Added Crowbar (70 dmg) and Fire Axe (95 dmg) to `WeaponRegistry`.
8. ✅ `DrawRoomDecor` extended with cases for room_003 (lockers), room_004 (monitors/servers), room_005 (EXIT sign + fire door), room_006 (stairwell portal + overturned desk).
9. ✅ `DrawWorldItems` dispatches `DrawWorldCrowbar` / `DrawWorldFireAxe` visuals.

**New files:** `Gameplay/BossZombie.cs`

---

## Current Sprint — Phase 4: Secrets & Lore Layer

1. Secret interactable (`SecretTrigger`) + lore text overlay.
2. `SecretManager` with per-room state in save data.
3. Bonus room unlock when all secrets in a level are found.

## Backlog — Phase 5+

1. Level 2 rooms (room_101 – room_106) and Chainsaw Mechanic boss.
2. Level 3 rooms (room_201 – room_206) and Twin Freezer boss.
3. Level 4 rooms (room_301 – room_306) and Mutated Lab boss.
4. Level 5 rooms (room_401 – room_405) and Director final boss.
5. Fog / visibility system for Level 3.
6. Horde wave system for Level 5.
7. Audio pass (footsteps, groans, hit sounds, boss music).
8. Achievement hooks (Steam/Xbox).
9. Optimisation pass + 60 FPS validation across all levels.
10. Store packaging (Steam + Microsoft Store).

## Technical Debt

1. Split `GameHost.cs` draw methods into a dedicated `RoomRenderer` class.
2. Add save schema versioning with migration helpers.
3. Expand debug panel with combat trace and item state views.
4. Introduce `LevelManager` to apply per-level difficulty multipliers (HP, speed, count).
