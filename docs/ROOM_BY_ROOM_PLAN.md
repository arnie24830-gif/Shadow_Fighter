# Room-by-Room Plan

_Created: 2026-03-11 | Updated: 2026-03-11_

Rooms are grouped into **Levels**. Each level ends with a boss room.
Difficulty multipliers are applied by `LevelManager` at runtime.

---

## Level 1 - Security Wing

_Tone: quiet dread, first zombie encounter, learn the controls._
_Difficulty: HP x1.0 | Speed x1.0 | 1-2 zombies/room_

| Room | Name | Key Objectives | Zombie Types | Notes |
|---|---|---|---|---|
| room_001 | Security Office | Find Maintenance Key | 1 Shambler | Baseball Bat spawn on desk |
| room_002 | Lobby Corridor | Collect Security Badge | 1 Shambler, 1 Runner | Door needs Maintenance Key from room_001 |
| room_003 | Staff Locker Room | Find Stairwell Keycard | 2 Shamblers | Secret #1 behind loose locker |
| room_004 | Monitor Room | Power switch puzzle (optional shortcut) | 1 Armoured | Crowbar spawn |
| room_005 | Emergency Exit Hall | Reach boss door | 1 Runner, 1 Shambler | Secret #2 in ventilation hatch |
| room_006 | BOSS: Security Post | Kill Security Guard Boss | Boss + 1 Shambler at 50% HP | Drops Exit Keycard + Fire Axe |

**Level 1 Secrets total:** 2
**Bonus room:** Storage Vault (accessible from room_003 with both secrets) - contains Shotgun.

---

## Level 2 - Maintenance Tunnels

_Tone: industrial claustrophobia, heavier threat._
_Difficulty: HP x1.3 | Speed x1.2 | 2-4 zombies/room_

| Room | Name | Key Objectives | Zombie Types | Notes |
|---|---|---|---|---|
| room_101 | Pipe Junction | Find Bolt Cutter | 2 Shamblers | Entry from Level 1 exit |
| room_102 | Generator Bay | Restore partial power | 1 Brute, 1 Shambler | Bolt Cutter needed to cut chain door |
| room_103 | Maintenance Storage | Find Fuse Box Key | 2 Runners | Secret #1 inside oil drum stack |
| room_104 | Boiler Room | Fuse puzzle - restores lights | 1 Brute, 2 Shamblers | Katana spawn |
| room_105 | Underground Corridor | Reach boss door | 3 Shamblers, 1 Runner | Secret #2 behind false wall panel |
| room_106 | BOSS: Workshop | Kill Chainsaw Mechanic | Boss | Charges in straight line; phase 2 throws barrels. Drops Level 2 exit key + Pistol. |

**Level 2 Secrets total:** 2
**Bonus room:** Tool Cabinet room - full health station + ammo crate.

---

## Level 3 - Cold Storage

_Tone: fog, reduced visibility, twin boss._
_Difficulty: HP x1.6 | Speed x1.4 | 3-5 zombies/room_

| Room | Name | Key Objectives | Zombie Types | Notes |
|---|---|---|---|---|
| room_201 | Receiving Dock | Find Cold Storage ID | 3 Shamblers | |
| room_202 | Freezer A | Power switch #1 | 2 Shamblers, 1 Runner | Fog effect on |
| room_203 | Freezer B | Power switch #2 | 1 Screamer, 2 Shamblers | Screamer introduced; Secret #1 inside crate stack |
| room_204 | Prep Kitchen | Find Twin-Room Master Key | 2 Brutes | Shotgun ammo crate |
| room_205 | Cold Corridor | Reach boss door | 3 Runners, 1 Screamer | Secret #2 behind frozen body prop |
| room_206 | BOSS: Cryo Chamber | Kill Twin Freezer Zombies | 2 Bosses simultaneously | One slow+tanky, one fast+fragile. Drops Level 3 exit key + Katana upgrade. |

**Level 3 Secrets total:** 2
**Bonus room:** Hidden lab alcove - full armour pickup (temporary damage reduction).

---

## Level 4 - Research Lab / Generator

_Tone: lights-out horror, high pressure._
_Difficulty: HP x2.0 | Speed x1.5 | 4-6 zombies/room | 1 respawn/room_

| Room | Name | Key Objectives | Zombie Types | Notes |
|---|---|---|---|---|
| room_301 | Lab Entrance | Find Lab Keycard | 2 Armoured, 1 Shambler | Lights out until generator fixed |
| room_302 | Specimen Hall | Restore generator (switch puzzle) | 3 Shamblers, 1 Runner | Secret #1 hidden behind specimen tank |
| room_303 | Chemical Storage | Find Elevator Key | 1 Brute, 2 Armoured | Crowbar required to open chemical locker |
| room_304 | Server Room | 3-switch sequence puzzle | 2 Screamers, 2 Runners | Secret #2 inside server rack |
| room_305 | Observation Deck | Reach elevator / boss door | 3 Armoured, 2 Brutes | Secret #3 in ceiling vent |
| room_306 | BOSS: Core Lab | Kill Mutated Lab Zombie | Boss (3 phases) | Phase 1: melee; Phase 2: acid spit; Phase 3: rage charge. Drops Level 4 exit key + Shotgun. |

**Level 4 Secrets total:** 3
**Bonus room (all 3 secrets):** Director's Office - lore cutscene + max ammo top-up.

---

## Level 5 - Rooftop Escape

_Tone: full horde pressure, desperate survival, finale._
_Difficulty: HP x2.5 | Speed x1.7 | Horde waves (8+) | 2 respawns/room_

| Room | Name | Key Objectives | Zombie Types | Notes |
|---|---|---|---|---|
| room_401 | Stairwell Top | Fight through horde to roof access | 6 Shamblers, 2 Runners | |
| room_402 | Roof Section A | Disable antenna (objective) | 4 Armoured, 2 Brutes | |
| room_403 | Mechanical Roof | Find Beacon Activation Key | 3 Runners, 2 Screamers | Secret #1 behind ventilation unit |
| room_404 | Helipad Approach | Activate beacon | Horde wave of 8 | Timed wave - survive 90 seconds |
| room_405 | BOSS: Helipad | Kill the Director (final boss) | 4-phase boss + summoned Runners | Phase 4 triggers helicopter arrival. Drops final escape key. |

**Post-boss:** Escape cutscene / win screen displayed.
**Level 5 Secrets total:** 1

---

## Implementation Rules

1. Do not start full implementation of the next room until the current room has a playable start-to-exit flow with no crash bugs.
2. Boss rooms are always authored last within their level.
3. Secrets are placed after room layout is locked to prevent rework.
4. Zombie variant assignments are tuned during per-level balance passes, not during initial room build.
