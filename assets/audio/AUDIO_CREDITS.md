# Audio Credits & License Information

All audio files used in Shadow Fighter are sourced from Freesound.org under open licenses.
Full license texts are available at https://creativecommons.org/licenses/

---

## horror_one  —  Main Menu Background Music

| Field        | Detail |
|---|---|
| **File (source)** | `horror_one.mpthree` (place in `ShadowFighter.HorrorGame/Content/Audio/` as `horror_one.mp3`) |
| **Title**    | Creepy Atmosphere for Horror Games |
| **Author**   | Matio888 |
| **Source**   | https://freesound.org/s/789278/ |
| **License**  | Creative Commons Attribution 4.0 International (CC BY 4.0) |
| **License URL** | https://creativecommons.org/licenses/by/4.0/ |
| **Usage in game** | Looped background music on the Main Menu screen |

**Attribution notice (required by CC BY 4.0):**
> "Creepy Atmosphere for Horror Games" by Matio888 is licensed under CC BY 4.0.
> https://freesound.org/s/789278/

---

## horror_two  —  In-Game Background Music

| Field        | Detail |
|---|---|
| **File (source)** | `horror_two.wav` (place in `ShadowFighter.HorrorGame/Content/Audio/` as `horror_two.wav`) |
| **Title**    | Game: Horror Genre - Sci Fi - We Are Not Alone Here (Alien Inspired) |
| **Author**   | Mark_Murray |
| **Source**   | https://freesound.org/s/592758/ |
| **License**  | Creative Commons Attribution 4.0 International (CC BY 4.0) |
| **License URL** | https://creativecommons.org/licenses/by/4.0/ |
| **Usage in game** | Looped background music during gameplay (Playing / Paused states) |

**Attribution notice (required by CC BY 4.0):**
> "Game: Horror Genre - Sci Fi - We Are Not Alone Here (Alien Inspired)" by Mark_Murray
> is licensed under CC BY 4.0.
> https://freesound.org/s/592758/

---

## hit_one  —  Weapon Hit Sound (Metal)

| Field        | Detail |
|---|---|
| **File**     | `hit_one.wav` → `ShadowFighter.HorrorGame/Content/Audio/hit_one.wav` |
| **Title**    | Hitting a tin can |
| **Author**   | ryanconway |
| **Source**   | https://freesound.org/s/240800/ |
| **License**  | Creative Commons Attribution 4.0 International (CC BY 4.0) |
| **License URL** | https://creativecommons.org/licenses/by/4.0/ |
| **Usage in game** | Played on every other zombie hit — metal weapons (crowbar, fire axe) and alternating fist hits |

**Attribution notice (required by CC BY 4.0):**
> "Hitting a tin can" by ryanconway is licensed under CC BY 4.0.
> https://freesound.org/s/240800/

---

## hit_two  —  Weapon Hit Sound (Blunt / Racquet)

| Field        | Detail |
|---|---|
| **File**     | `hit_two.wav` → `ShadowFighter.HorrorGame/Content/Audio/hit_two.wav` |
| **Title**    | racquet.wav |
| **Author**   | MAbdurrahman |
| **Source**   | https://freesound.org/s/361300/ |
| **License**  | Creative Commons 0 (CC0 — Public Domain) |
| **License URL** | https://creativecommons.org/publicdomain/zero/1.0/ |
| **Usage in game** | Played on alternating zombie hits — blunt/bat hits and alternating fist hits |

*No attribution required for CC0, included here for completeness.*

---

## lock_open  —  Lock / Key Sound

| Field        | Detail |
|---|---|
| **File**     | `lock_open.wav` → `ShadowFighter.HorrorGame/Content/Audio/lock_open.wav` |
| **Title**    | Metal Latch Sound Effect 2 |
| **Author**   | deleted_user_7146007 |
| **Source**   | https://freesound.org/s/383800/ |
| **License**  | Creative Commons 0 (CC0 — Public Domain) |
| **License URL** | https://creativecommons.org/publicdomain/zero/1.0/ |
| **Usage in game** | Plays when the player unlocks a locked door with a key |

*No attribution required for CC0, included here for completeness.*

---

## door_open  —  Door Opening Sound

| Field        | Detail |
|---|---|
| **File**     | `door_open.wav` → `ShadowFighter.HorrorGame/Content/Audio/door_open.wav` |
| **Title**    | dorm door opening.wav |
| **Author**   | pagancow |
| **Source**   | https://freesound.org/s/15419/ |
| **License**  | Creative Commons 0 (CC0 — Public Domain) |
| **License URL** | https://creativecommons.org/publicdomain/zero/1.0/ |
| **Usage in game** | Plays when any door (forward or back) begins swinging open |

*No attribution required for CC0, included here for completeness.*

---

## Setup Instructions

1. Rename / copy `horror_one.mpthree` → `horror_one.mp3`  
   (MonoGame content pipeline requires a `.mp3` extension)
2. Copy all audio files into `ShadowFighter.HorrorGame/Content/Audio/`:
   - `horror_one.mp3`
   - `horror_two.wav`
   - `hit_one.wav`
   - `hit_two.wav`
   - `lock_open.wav`
   - `door_open.wav`
3. Open `ShadowFighter.HorrorGame/Content/Content.mgcb` and **uncomment** the
   audio lines at the bottom of the file.
4. Run `dotnet build` — the MonoGame content pipeline will compile them into `.xnb`
   files automatically, and all sounds will play in-game.

> **Until the files are placed the game runs silently** — the audio loading uses
> a `try/catch` so missing tracks never cause a crash.

---

## Planned Future Audio (not yet added)

| Purpose       | Status |
|---|---|
| Zombie growl       | Pending |
| Item pickup        | Pending |


---

## Planned Future Audio (not yet added)

| Purpose       | Status |
|---|---|
| Punch / hit impact | Pending |
| Door open / creak  | Pending |
| Zombie growl       | Pending |
| Item pickup        | Pending |
