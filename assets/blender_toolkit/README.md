# Blender Toolkit (Shadow Fighter)

This toolkit gives you fast Blender automation for:

1. Procedural horror room props.
2. Quick PBR material slot setup with naming conventions.
3. FBX batch export into MonoGame content folders.
4. Quick zombie blockout mesh + armature generation.

## Naming Conventions

1. Static mesh objects: `SM_<Category>_<Variant>_<NN>`
2. Character root object: `CH_<Name>_<NN>`
3. Armature: `SK_<Name>_<NN>`
4. Materials: `M_<Profile>_<Name>`
5. Textures (external): `T_<Name>_<MapType>`

Examples:

1. `SM_Table_Wood_01`
2. `SM_Pipe_Rust_02`
3. `CH_Zombie_01`
4. `SK_Zombie_01`
5. `M_Wood_Table`

## How To Run In Blender

1. Open Blender.
2. Open `Scripting` tab.
3. Load one of the scripts from this folder.
4. Press `Run Script`.

## Script Order (Recommended)

1. Run `generate_zombie_base.py` when you want a quick character blockout (`CH_Zombie_01` + `SK_Zombie_01`).
2. Optional: run `pose_preview_zombie.py` with `POSE_PRESET = idle/attack/hit/death` for preview screenshots.
3. Run `bake_zombie_textures.py` to bake procedural materials into exportable texture maps.
4. Run `generate_room_props.py` for environment props.
5. Run `setup_pbr_materials.py`.
6. Run `export_fbx_batch.py`.

## Zombie Generator Notes

1. Script creates `CH_Zombie_01` mesh and `SK_Zombie_01` armature.
2. Includes authored face parts (eyes, nose, mouth, hair) and clothes materials.
3. Uses deterministic vertex groups per body part/bone for reliable arm and leg deformation after FBX export.
4. Output is intentionally blockout quality for rig/proportion testing.
5. You can sculpt/refine on top of this base before final texturing.
6. Height control: set `TARGET_CHARACTER_HEIGHT_METERS` in `generate_zombie_base.py` (for example `2.05`) to make the generated zombie equal or taller than player.

## Pose Preview Notes

1. Script name: `pose_preview_zombie.py`
2. Target rig: `SK_Zombie_01`
3. Presets: `idle`, `attack`, `hit`, `death`
4. Set the `POSE_PRESET` variable at top of script, then run.

## Bake Texture Notes

1. Script name: `bake_zombie_textures.py`
2. Target mesh: `CH_Zombie_01`
3. Output folder: `ShadowFighter.HorrorGame/Content/Characters/Generated/Textures`
4. Bakes per-material maps: `BaseColor`, `Normal`, `Roughness`.
5. Applies automatic dirt/blood overlay on baked base color for horror look.
6. Run this before `export_fbx_batch.py` when you need visible texture detail in MonoGame.

## Export Targets

The export script will write to:

1. `ShadowFighter.HorrorGame/Content/Props/Generated`
2. `ShadowFighter.HorrorGame/Content/Characters/Generated`

The script auto-detects repo root by searching for `ShadowFighter.HorrorGame`.
If auto-detection fails, set `PROJECT_ROOT_OVERRIDE` in `export_fbx_batch.py`.

## If `Generated` Is Still Empty

1. Run `generate_zombie_base.py` first in the same Blender scene.
2. Re-run `export_fbx_batch.py` and watch Blender console output.
3. If repo root detection fails, set:

```python
PROJECT_ROOT_OVERRIDE = r"F:\VSCodeProjects\Shadow_Fighter"
```

4. Ensure export objects are present and named `CH_...` or `SK_...` (fallback match).
5. Exporter uses `path_mode=RELATIVE` and `embed_textures=False` because MonoGame MGCB FBX import can fail on embedded-texture refs (`*0` source file error).
