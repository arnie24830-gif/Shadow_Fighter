# Game Menu And Settings Spec

_Created: 2026-03-11 | Updated: 2026-03-11_

## Purpose

Define the complete menu and settings scope to implement immediately after Room 001 is considered stable.

## Main Menu

Required options:

1. `New Game`
2. `Continue`
3. `Load Game`
4. `Settings`
5. `Credits`
6. `Quit`

Behavior:

1. `Continue` is disabled when no save exists.
2. `New Game` asks confirmation if save exists.
3. `Load Game` opens slot list.

## Pause Menu (In-Game)

Required options:

1. `Resume`
2. `Save Game`
3. `Load Game`
4. `Settings`
5. `Main Menu`

Behavior:

1. Pausing should freeze gameplay simulation.
2. Saving should show success/failure feedback.

## Save/Load System

## Save slots

1. Minimum 3 manual save slots.
2. 1 autosave slot.

## Save data fields (minimum)

1. Current room id.
2. Player position and facing.
3. Player health.
4. Inventory and key progression flags.
5. Room event states (doors unlocked, puzzle states, defeated enemies).
6. Timestamp and playtime for UI display.

## Save flow

1. Autosave on room transition.
2. Manual save through pause menu.
3. Save migration version field for future compatibility.

## Settings Menu Structure

## Audio

1. Master volume.
2. Music volume.
3. SFX volume.
4. Voice volume placeholder.

## Video/Graphics

1. Resolution.
2. Fullscreen/windowed.
3. VSync toggle.
4. Brightness/Gamma.
5. Shadow quality placeholder.
6. Effects quality placeholder.
7. FOV slider.

## Controls

1. Mouse sensitivity.
2. Invert Y toggle.
3. Rebind movement keys.
4. Rebind combat keys.
5. Rebind interaction key.

## Gameplay

1. Subtitles toggle.
2. Subtitle size.
3. Aim assist placeholder (if controller support is added).

## Accessibility Baseline

1. Subtitle background option.
2. High contrast UI mode.
3. Camera shake intensity slider.
4. Colorblind-safe highlight option for interactables.

## UX and Technical Requirements

1. All settings persist between sessions.
2. Apply/cancel flow for risky graphics changes.
3. Fallback to safe defaults when config file is corrupt.
4. Settings file versioning for future updates.

## Implementation Order

1. Create menu state machine and UI layer.
2. Implement save game schema and serialization.
3. Implement `New Game`, `Continue`, `Load` navigation flow.
4. Implement Audio and Controls settings first.
5. Add Graphics and Accessibility options.
6. Add polish (focus handling, keyboard/controller navigation, transitions).

## Definition Of Done

1. Main menu and pause menu fully functional.
2. Save/load works across app restarts.
3. Settings persist and apply correctly.
4. No blocker bugs in 30-minute UX test pass.
