import re
from pathlib import Path

import bpy


PROJECT_ROOT_OVERRIDE = r"F:\VSCodeProjects\Shadow_Fighter"
EXPORT_SELECTED_ONLY = False
ONLY_WITH_EXPORT_TAG = True
FALLBACK_TO_CHARACTER_PREFIX = True
PREFER_GENERATED_ZOMBIE_PAIR = True
GENERATED_ZOMBIE_OBJECTS = {"CH_Zombie_01", "SK_Zombie_01"}
GENERATED_COLLECTION_NAME = "SF_Characters_Generated"


_LOG_LINES: list[str] = []


def log(msg: str) -> None:
    print(msg)
    _LOG_LINES.append(msg)


def write_run_log(repo_root: Path | None) -> None:
    if repo_root is None:
        return
    log_path = repo_root / "assets" / "blender_toolkit" / "export_fbx_batch.last.log"
    log_path.parent.mkdir(parents=True, exist_ok=True)
    log_path.write_text("\n".join(_LOG_LINES) + "\n", encoding="utf-8")


def find_repo_root() -> Path | None:
    if PROJECT_ROOT_OVERRIDE:
        root = Path(PROJECT_ROOT_OVERRIDE)
        if (root / "ShadowFighter.HorrorGame").exists():
            return root

    script_path = Path(__file__).resolve() if "__file__" in globals() else None
    if script_path is not None:
        for parent in [script_path.parent] + list(script_path.parent.parents):
            if (parent / "ShadowFighter.HorrorGame").exists():
                return parent

    blend_path = Path(bpy.data.filepath)
    if blend_path.exists():
        for parent in [blend_path.parent] + list(blend_path.parent.parents):
            if (parent / "ShadowFighter.HorrorGame").exists():
                return parent

    cwd = Path.cwd()
    for parent in [cwd] + list(cwd.parents):
        if (parent / "ShadowFighter.HorrorGame").exists():
            return parent

    return None


def sanitize_name(name: str) -> str:
    return re.sub(r"[^A-Za-z0-9_\-]", "_", name)


def is_character_object(obj: bpy.types.Object) -> bool:
    name = obj.name.lower()
    if name.startswith("ch_") or name.startswith("sk_"):
        return True

    for child in obj.children_recursive:
        if child.type == "ARMATURE":
            return True

    return False


def target_export_dir(repo_root: Path, obj: bpy.types.Object) -> Path:
    content_root = repo_root / "ShadowFighter.HorrorGame" / "Content"
    if is_character_object(obj):
        return content_root / "Characters" / "Generated"
    return content_root / "Props" / "Generated"


def is_generated_zombie_object(obj: bpy.types.Object) -> bool:
    if obj.name not in GENERATED_ZOMBIE_OBJECTS:
        return False

    if obj.get("sf_asset_type") != "character":
        return False

    return any(coll.name == GENERATED_COLLECTION_NAME for coll in obj.users_collection)


def candidate_objects() -> list[bpy.types.Object]:
    base = bpy.context.selected_objects if EXPORT_SELECTED_ONLY else bpy.data.objects
    tagged = []
    fallback = []

    for obj in base:
        if obj.type not in {"MESH", "ARMATURE"}:
            continue

        has_tag = bool(obj.get("sf_export", False))
        is_named_character = obj.name.lower().startswith("ch_") or obj.name.lower().startswith("sk_")

        if has_tag:
            tagged.append(obj)
            continue

        if FALLBACK_TO_CHARACTER_PREFIX and is_named_character:
            fallback.append(obj)

    if ONLY_WITH_EXPORT_TAG:
        if tagged:
            if PREFER_GENERATED_ZOMBIE_PAIR:
                preferred = [obj for obj in tagged if is_generated_zombie_object(obj)]
                if preferred:
                    log("[Shadow Fighter] Using strict generated zombie objects from sf_export tags + generated collection.")
                    return preferred
            return tagged
        if fallback:
            if PREFER_GENERATED_ZOMBIE_PAIR:
                preferred = [obj for obj in fallback if is_generated_zombie_object(obj)]
                if preferred:
                    log("[Shadow Fighter] No sf_export tags found; using strict generated zombie fallback objects from generated collection.")
                    return preferred
            log("[Shadow Fighter] No sf_export tags found; using CH_/SK_ fallback objects.")
            return fallback
        return []

    return tagged + fallback


def root_export_objects(objects: list[bpy.types.Object]) -> list[bpy.types.Object]:
    object_set = set(objects)
    roots = []

    for obj in objects:
        # If a mesh is parented to an armature also in set, export armature root only.
        if obj.type == "MESH" and obj.parent is not None and obj.parent in object_set and obj.parent.type == "ARMATURE":
            continue

        # If parent is another export object, let the parent carry this hierarchy.
        if obj.parent is not None and obj.parent in object_set:
            continue

        roots.append(obj)

    return roots


def gather_export_set(root: bpy.types.Object) -> set[bpy.types.Object]:
    out = {root}
    for child in root.children_recursive:
        if child.type in {"MESH", "ARMATURE", "EMPTY"}:
            out.add(child)
    return out


def export_object_fbx(obj: bpy.types.Object, export_path: Path) -> None:
    export_path.parent.mkdir(parents=True, exist_ok=True)

    bpy.ops.object.select_all(action="DESELECT")

    export_set = gather_export_set(obj)
    for item in export_set:
        item.hide_viewport = False
        item.hide_set(False)
        item.select_set(True)

    bpy.context.view_layer.objects.active = obj
    is_character = is_character_object(obj)

    log(f"[Shadow Fighter] Exporting {obj.name} -> {export_path}")
    bpy.ops.export_scene.fbx(
        filepath=str(export_path),
        use_selection=True,
        use_active_collection=False,
        path_mode="RELATIVE",
        embed_textures=False,
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_UNITS",
        bake_space_transform=False,
        object_types={"MESH", "ARMATURE", "EMPTY"},
        # Keep skinning data for characters; props can safely use evaluated modifiers.
        use_mesh_modifiers=not is_character,
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        use_armature_deform_only=True,
        bake_anim=False,
        axis_forward="-Z",
        axis_up="Y",
    )


def main() -> None:
    repo_root = find_repo_root()
    if repo_root is None:
        print("[Shadow Fighter] Could not find repository root. Set PROJECT_ROOT_OVERRIDE.")
        print(f"[Shadow Fighter] Blend path: {bpy.data.filepath or '<unsaved>'}")
        print(f"[Shadow Fighter] CWD: {Path.cwd()}")
        return

    log(f"[Shadow Fighter] Repo root: {repo_root}")

    objects = candidate_objects()
    if not objects:
        log("[Shadow Fighter] No objects matched export filters.")
        log("[Shadow Fighter] Hint: run generate_zombie_base.py first or set sf_export=True on objects.")
        write_run_log(repo_root)
        return

    roots = root_export_objects(objects)
    if not roots:
        log("[Shadow Fighter] No root export objects found after hierarchy filtering.")
        write_run_log(repo_root)
        return

    log(f"[Shadow Fighter] Candidate objects: {len(objects)} | Root exports: {len(roots)}")
    log("[Shadow Fighter] Candidate names: " + ", ".join(sorted(obj.name for obj in objects)))
    log("[Shadow Fighter] Root export names: " + ", ".join(sorted(obj.name for obj in roots)))
    for obj in roots:
        coll_names = ",".join(sorted(c.name for c in obj.users_collection))
        log(
            "[Shadow Fighter] Root detail: "
            f"name={obj.name} type={obj.type} sf_export={bool(obj.get('sf_export', False))} "
            f"sf_asset_type={obj.get('sf_asset_type', '<none>')} collections=[{coll_names}]"
        )

    exported = 0
    for obj in roots:
        safe_name = sanitize_name(obj.name)
        out_dir = target_export_dir(repo_root, obj)
        out_path = out_dir / f"{safe_name}.fbx"
        if out_path.exists():
            out_path.unlink()
        export_object_fbx(obj, out_path)
        if out_path.exists():
            log(f"[Shadow Fighter] Wrote {out_path.name} ({out_path.stat().st_size} bytes)")
        exported += 1

    log(f"[Shadow Fighter] Exported {exported} FBX files.")
    write_run_log(repo_root)


if __name__ == "__main__":
    main()
