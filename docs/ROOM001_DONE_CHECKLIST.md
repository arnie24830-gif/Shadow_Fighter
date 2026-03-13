# Room001 Done Checklist

_Created: 2026-03-11 | Updated: 2026-03-11_

## Purpose

Use this as a hard quality gate. Do not start menu/settings implementation until this checklist passes completely.

## Gate Rule

1. Any failed blocker item means `ROOM001 = NOT DONE`.
2. Any failed major item means `ROOM001 = NOT DONE`.
3. Minor item failures are allowed only if documented in `Known Issues` with owner and target fix date.

## Test Build Definition

1. Build type: `Release` preferred, `Debug` acceptable for iteration checks.
2. Test platform: Windows desktop.
3. Input devices: keyboard + mouse.
4. Test duration baseline: 20 minutes continuous play.

## Blocker Criteria (Must Pass 100%)

1. Player can move, look, interact, punch, block, and transition room without crash.
2. Player cannot leave room bounds through walls, door frame, or collision glitches.
3. Closed door blocks passage, open door allows passage consistently.
4. Zombie exists in room_001, can chase and attack player.
5. Punches register consistently in intended range and angle.
6. Zombie stagger triggers on successful hit.
7. Player blocking reduces incoming damage.
8. No hard lock, freeze, or app crash in 20-minute run.
9. Save-critical game state is not corrupted by death/respawn loop.

Pass condition:

1. 9/9 blocker checks pass.

## Major Criteria (Must Pass 100%)

1. Hand viewmodel does not clip severely into camera in normal movement.
2. Hands remain readable in idle, punch, and block states.
3. Zombie silhouette is clearly humanoid and readable at gameplay distance.
4. Room visuals are consistent (windows/tables symmetry, prop placement sanity).
5. Creepy wall details are visibly recognizable in normal lighting.
6. Light flicker supports atmosphere without making gameplay unreadable.
7. Combat loop remains responsive under repeated interactions.
8. Respawn works and restores playable state.

Pass condition:

1. 8/8 major checks pass.

## Minor Criteria (Target Pass >= 80%)

1. Minor clipping artifacts are rare and non-disruptive.
2. Zombie animation feels reasonably natural for placeholder rig.
3. Hand presentation is acceptable for temporary no-weapon state.
4. Room prop aesthetics are coherent and non-distracting.
5. Camera feel and sensitivity are usable without custom tuning.

Pass condition:

1. At least 4/5 checks pass.

## Performance Gate

1. No visible frame hitch longer than 300ms during normal play.
2. No continuous stutter loop during movement/combat.
3. Input latency remains acceptable (subjective but consistent).

Pass condition:

1. All 3 checks pass.

## Regression Gate

Run these mini scenarios in order:

1. Spawn -> move -> punch zombie 5 times -> block 3 attacks.
2. Open/close door 5 cycles.
3. Transition room forward and back once.
4. Force respawn by taking damage.
5. Continue playing for 5 additional minutes.

Pass condition:

1. No blocker failure in any scenario.

## Evidence Required Before Marking Done

1. Date and tester name.
2. Build commit/version identifier.
3. Pass/fail table for all blocker and major checks.
4. List of minor failures (if any) with issue owner.
5. Short summary: `ROOM001 DONE` or `ROOM001 NOT DONE`.

## Sign-Off Template

Status: `ROOM001 DONE` or `ROOM001 NOT DONE`

Date:

Tester:

Build Version:

Blocker Result: `x/10`

Major Result: `x/8`

Minor Result: `x/5`

Performance Result: `x/3`

Regression Result: `PASS/FAIL`

Known Issues (if any):

Go/No-Go Decision For Menu Work:

1. `GO` only if all blocker + major + performance + regression gates pass.
2. Otherwise `NO-GO`.
