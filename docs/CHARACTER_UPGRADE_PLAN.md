# Character Upgrade Plan

_Created: 2026-03-11 | Updated: 2026-03-11_

## Purpose

Move from prototype code-drawn characters to realistic animated zombie and player-hand characters without restarting the project.

## Success Definition

1. Zombie and hands are imported as real skinned meshes.
2. Zombie states play the correct animations (`Idle`, `Walk`, `Attack`, `Hit`, `Death`).
3. Combat uses animation timing windows (hit frames) instead of only logic timers.
4. Room 001 stays at playable frame rate and passes the existing stability checklist.

## Engine and File-Level Changes (Exact Targets)

### 1. Add content pipeline support for model assets

Target files:

1. `ShadowFighter.HorrorGame/ShadowFighter.HorrorGame.csproj`
2. `ShadowFighter.HorrorGame/Content/Content.mgcb` (new)
3. `ShadowFighter.HorrorGame/Content/Characters/**` (new)

Planned changes:

1. Add `MonoGame.Content.Builder.Task` package to compile model/textures at build time.
2. Add mgcb content reference in csproj so assets are copied and available at runtime.
3. Store zombie and hand assets under `Content/Characters/Zombie/` and `Content/Characters/Hands/`.

Suggested csproj additions:

```xml
<ItemGroup>
  <PackageReference Include="MonoGame.Content.Builder.Task" Version="3.8.1.303" />
</ItemGroup>

<ItemGroup>
  <MonoGameContentReference Include="Content/Content.mgcb" />
</ItemGroup>
```

### 2. Introduce model rendering and animation runtime layer

Target files:

1. `ShadowFighter.HorrorGame/GameHost.cs`
2. `ShadowFighter.HorrorGame/Gameplay/ZombieEnemy.cs`
3. `ShadowFighter.HorrorGame/Gameplay/ZombieManager.cs`
4. `ShadowFighter.HorrorGame/Rendering/DebugPrimitiveRenderer.cs` (keep for debug fallback)
5. `ShadowFighter.HorrorGame/Rendering/CharacterRenderer.cs` (new)
6. `ShadowFighter.HorrorGame/Gameplay/AnimationStateMachine.cs` (new)

Planned changes:

1. `GameHost.cs`: load model assets and delegate draw calls to `CharacterRenderer`.
2. `ZombieEnemy.cs`: add `ZombieAnimState` field and trigger transitions based on behavior.
3. `ZombieManager.cs`: map gameplay events to state changes (`TakePunchHit` -> `Hit`, lethal -> `Death`).
4. `CharacterRenderer.cs`: draw skinned meshes with current animation pose and world transform.
5. `AnimationStateMachine.cs`: centralize transition rules and blend durations.

### 3. Separate gameplay collision from visual skeleton

Target files:

1. `ShadowFighter.HorrorGame/Gameplay/ZombieEnemy.cs`
2. `ShadowFighter.HorrorGame/Physics/PhysicsWorld.cs`

Planned changes:

1. Keep current gameplay collider capsules/boxes for deterministic combat.
2. Visual mesh follows gameplay transform (root bone aligned to collider center).
3. Add per-animation root offsets so feet stay grounded.

## Recommended Asset Specs

Use these as acceptance limits for first realistic pass (Room 001 scope).

### Zombie

1. Triangle budget: `25k-45k` per LOD0 zombie.
2. Texture set: `2K` albedo/normal/roughness/metallic/ao (RGBA where possible).
3. Rig: humanoid skeleton, max `90` bones total.
4. Skinning influences: max `4` bones per vertex.
5. Animation clips: `Idle`, `Walk`, `AttackA`, `AttackB`, `HitFront`, `Death`.

### First-person hands

1. Triangle budget: `8k-20k` for hand+forearm model.
2. Texture set: `2K` albedo/normal/roughness.
3. Rig: wrist/finger bones with consistent rest pose across all clips.
4. Animation clips: `Idle`, `PunchLeft`, `PunchRight`, `BlockStart`, `BlockLoop`, `BlockEnd`.

### Material conventions

1. Use physically based texture naming: `_BaseColor`, `_Normal`, `_Roughness`, `_Metallic`, `_AO`.
2. Prefer tangent-space normal maps in OpenGL-safe format (`+Y` vs `-Y` handled in import checklist).
3. Keep all character textures power-of-two.

## Safe Commercial-Use Asset Source Shortlist

Use this order to minimize legal and pipeline risk for Steam/MS Store release.

### Tier 1 (Recommended First)

1. Fab (Epic) - Standard License assets
2. Unity Asset Store - assets without "Restricted" tag and without non-standard blocking terms

Why Tier 1:

1. Clear commercial-use language for shipping games.
2. Commonly used by indie teams for shipped products.
3. Usually straightforward proof of purchase and license records.

### Tier 2 (Good, but check each item carefully)

1. Sketchfab Store - only "Standard" licensed assets (never "Editorial")
2. CGTrader - use Royalty Free license assets and verify "Incorporated Product" compliance

Why Tier 2:

1. Strong options and quality variety.
2. Per-asset and per-seller license details vary more, so manual verification is mandatory.

### Tier 3 (Use for animation support)

1. Mixamo - use for rigging/animation support workflow; confirm current Adobe terms at download time.

Why Tier 3:

1. Great for fast animation setup and retargeting.
2. Licensing text can be referenced via Adobe legal/FAQ pages, so snapshot terms when acquiring assets.

## Purchase Safety Checklist (Do This Every Time)

1. License type is explicitly commercial-use compatible.
2. Asset is not marked `Editorial`, `Restricted`, or `Reference-Only` for your intended use.
3. Asset can be redistributed only as part of your game build (not standalone source files).
4. Product page + invoice are saved in `docs/licenses/` as proof.
5. Any attribution requirement is captured in your credits checklist.
6. Seller identity and asset page URL are archived.

## Fast Recommendation for This Project

1. Start with one realistic zombie from Fab Standard License.
2. Retarget 3-5 animations (walk/attack/hit/death/idle) using Mixamo or Blender.
3. Use our static-model fallback path first, then enable full skinned animation.

## Rig and Naming Conventions

1. Root bone name: `Root`.
2. Humanoid hips bone: `Hips`.
3. Left/right hand anchors: `Hand_L`, `Hand_R`.
4. Attach point for blood FX: `Chest` or `Spine2`.
5. Animation clips use stable names exactly matching runtime enum labels.

Example clip naming:

1. `Zombie_Idle`
2. `Zombie_Walk`
3. `Zombie_AttackA`
4. `Zombie_HitFront`
5. `Zombie_Death`

## Import and Export Checklist

### DCC export (Blender/Maya)

1. Apply transforms before export (scale `1,1,1`; rotation `0,0,0`).
2. Ensure skeleton and mesh share one unit convention (meters).
3. Bake animations at `30 FPS`.
4. Export one FBX for mesh + full clip pack, or one mesh FBX and per-clip FBX files.
5. Verify no non-deforming helper bones are accidentally weighted.

### MonoGame content import

1. Add FBX files to `Content/Characters/...`.
2. In `Content/Content.mgcb`, set:
   - Importer: `FbxImporter`
   - Processor: `ModelProcessor`
3. Turn on tangent generation if missing from source model.
4. Keep texture processing in linear space where possible.
5. Build content and confirm `.xnb` generation.

### Runtime validation

1. Spawn zombie model in Room 001 at existing spawn point.
2. Confirm scale roughly matches collision capsule height.
3. Walk/attack/hit/death transitions run with no T-pose pops.
4. Confirm punch-hit windows align to animation contact frames.
5. Run 20-minute stability test.

## Animation and State Machine Integration Tasks

Implement in this order.

### Task Group A - Runtime skeleton support

1. Create `AnimationClip`, `AnimationPose`, and `AnimationPlayer` runtime classes.
2. Build `CharacterRenderer` to render pose matrices per mesh part.
3. Add a debug command to display current animation state on screen.

### Task Group B - Zombie behavior mapping

1. Add `ZombieAnimState` enum (`Idle`, `Walk`, `Attack`, `Hit`, `Death`).
2. Transition rules:
   - `Idle` -> `Walk` when chasing.
   - `Walk` -> `Attack` inside attack range.
   - any -> `Hit` on successful player punch if alive.
   - any -> `Death` when health <= 0.
3. Add blend times:
   - locomotion transitions: `0.12s`
   - hit react: `0.06s`
   - death: `0.08s`

### Task Group C - Combat timing alignment

1. Move hit registration to animation event windows for punch and zombie attacks.
2. Keep gameplay fallback timer if animation events fail to fire.
3. Add logs for mismatch between expected and actual hit frame windows.

### Task Group D - First-person hands

1. Replace geometric hands in `GameHost.cs` with hand model render path.
2. Keep existing logic-driven `punchBlend` and `blockBlend`, but use them to select clips and blend weights.
3. Preserve FOV/viewmodel scale controls for tuning.

## Fallback Paths (Licensing, Format, or Pipeline Failure)

### If asset license is unclear

1. Do not import into repo.
2. Store candidate asset metadata in a local spreadsheet: source URL, license, permitted use, attribution needs.
3. Use only assets with explicit commercial redistribution rights.

### If FBX import breaks in MonoGame

1. Convert to a known-good FBX version using Blender re-export.
2. Simplify rig (remove constraints/non-deforming bones).
3. Split mesh and animations into separate files.
4. Temporary fallback: use a static mesh with logic-driven pose states while animation pipeline is repaired.

### If skinned animation delivery slips schedule

1. Keep current collision/gameplay code unchanged.
2. Upgrade to static high-quality zombie mesh first.
3. Add 2-state fake animation (`Idle bob`, `Attack lunge`) using transform offsets.
4. Continue to full skinned path in next sprint.

## Definition of Done (Character Upgrade Milestone)

1. Realistic zombie and hand assets visible in Room 001.
2. No prototype primitive character rendering in normal gameplay mode.
3. All zombie core states animate correctly.
4. Punch/block gameplay remains responsive and stable.
5. Performance target maintained for Room 001 baseline hardware.

## Suggested Sprint Breakdown

1. Sprint 1 (2-3 days): content pipeline + static mesh replacement.
2. Sprint 2 (3-5 days): animation runtime + zombie state machine.
3. Sprint 3 (2-3 days): hand model integration + combat timing alignment.
4. Sprint 4 (1-2 days): polish, bug fixes, and Room001 checklist rerun.