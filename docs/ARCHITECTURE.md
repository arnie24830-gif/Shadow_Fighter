# Architecture

_Created: 2026-03-11 | Updated: 2026-03-11_

## Stack

1. C# (.NET 8)
2. MonoGame DesktopGL (render loop, input, windowing)
3. BepuPhysics (collision and physics simulation)

## High-Level Modules

1. `GameHost`
   Runs initialization, game loop, update/draw order. Owns 3D primitive rendering, HUD, room decor, and world-item visuals.
2. `Rooms`
   Room definitions (JSON-driven), transitions, door interactions, room progression order.
3. `Gameplay`
   Player controller, zombie behavior tree, variants, boss fight, inventory, item management, weapon registry.
4. `Physics`
   Bepu world setup, colliders, and time stepping.
5. `UI`
   Menu system, `GameScreen` enum, settings, save/load menus.

## Gameplay Entities

- `ZombieEnemy` — base class (unsealed); all variants resolved from `ZombieDefinition` per `ZombieVariant`.
- `BossZombie : ZombieEnemy` — Phase 1/2 state machine; enrages at 50% HP; managed by `ZombieManager.Boss`.
- `ZombieManager` — spawns variants from `zombieVariants[]` in rooms.json; calls `TickBossPhase()` each frame.
- `WeaponRegistry` — fists, baseball_bat, crowbar, fire_axe.
- `ItemManager` — loads room items from JSON; supports `SpawnDrop()` for dynamic drops (boss loot).

## Level 1 Room Chain

room_001 (Security Office) → room_002 (Lobby Corridor) → room_003 (Staff Locker Room) → room_004 (Monitor Room) → room_005 (Emergency Exit Hall) → room_006 (Security Post — Boss) → level_complete

## Update Order

1. Read input
2. Process room transitions
3. Update gameplay entities
4. Step physics
5. Render frame

## Data Strategy

1. Keep systems code-first for first playable build.
2. Move room definitions and enemy spawns to JSON in milestone 2.
3. Keep deterministic room IDs for save compatibility.

## Folder Strategy

1. `/ShadowFighter.HorrorGame` - executable game project.
2. `/docs` - all documentation files.
3. Add `/assets` later for source art and audio files.
