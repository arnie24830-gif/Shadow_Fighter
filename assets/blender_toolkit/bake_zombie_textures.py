from pathlib import Path
import random

import bpy


PROJECT_ROOT_OVERRIDE = r"F:\VSCodeProjects\Shadow_Fighter"
TARGET_OBJECT_NAME = "CH_Zombie_01"
TEXTURE_RESOLUTION = 1024
BAKE_SAMPLES = 32
DIRT_BLOOD_STRENGTH = 0.55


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

    return None


def sanitize(name: str) -> str:
    return "".join(c if c.isalnum() or c in "_-" else "_" for c in name)


def ensure_uv(obj: bpy.types.Object) -> None:
    if obj.type != "MESH":
        return

    mesh = obj.data
    if len(mesh.uv_layers) > 0:
        return

    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=1.1519, island_margin=0.02)
    bpy.ops.object.mode_set(mode="OBJECT")


def configure_cycles() -> None:
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.samples = BAKE_SAMPLES
    scene.render.bake.use_selected_to_active = False
    scene.render.bake.margin = 8


def create_bake_image(name: str, out_path: Path, is_data: bool = False) -> bpy.types.Image:
    normalized = str(out_path)

    # Avoid Blender shutdown/save conflicts from multiple image datablocks sharing one file path.
    for img in list(bpy.data.images):
        if img.filepath_raw == normalized or img.filepath == normalized:
            bpy.data.images.remove(img)

    if existing := bpy.data.images.get(name):
        bpy.data.images.remove(existing)

    image = bpy.data.images.new(name, width=TEXTURE_RESOLUTION, height=TEXTURE_RESOLUTION, alpha=False)
    image.filepath_raw = str(out_path)
    image.file_format = "PNG"
    image.colorspace_settings.name = "Non-Color" if is_data else "sRGB"
    return image


def _clamp01(v: float) -> float:
    return 0.0 if v < 0.0 else (1.0 if v > 1.0 else v)


def apply_dirt_blood_overlay(image: bpy.types.Image, seed: int) -> None:
    rnd = random.Random(seed)
    width = image.size[0]
    height = image.size[1]
    pixels = list(image.pixels)

    dirt_color = (0.10, 0.08, 0.06)
    blood_color = (0.32, 0.05, 0.04)

    splat_count = 34
    for i in range(splat_count):
        cx = rnd.randint(0, width - 1)
        cy = rnd.randint(0, height - 1)
        radius = rnd.randint(8, 46)
        color = blood_color if i % 5 == 0 else dirt_color
        strength = rnd.uniform(0.08, 0.20) * DIRT_BLOOD_STRENGTH

        min_x = max(0, cx - radius)
        max_x = min(width - 1, cx + radius)
        min_y = max(0, cy - radius)
        max_y = min(height - 1, cy + radius)

        rr = float(radius * radius)
        for y in range(min_y, max_y + 1):
            for x in range(min_x, max_x + 1):
                dx = x - cx
                dy = y - cy
                d2 = float(dx * dx + dy * dy)
                if d2 > rr:
                    continue

                falloff = 1.0 - (d2 / rr)
                blend = strength * falloff
                idx = (y * width + x) * 4
                pixels[idx + 0] = _clamp01(pixels[idx + 0] * (1.0 - blend) + color[0] * blend)
                pixels[idx + 1] = _clamp01(pixels[idx + 1] * (1.0 - blend) + color[1] * blend)
                pixels[idx + 2] = _clamp01(pixels[idx + 2] * (1.0 - blend) + color[2] * blend)

    image.pixels = pixels
    image.update()


def bake_to_image(
    obj: bpy.types.Object,
    slot_index: int,
    mat: bpy.types.Material,
    bake_type: str,
    image: bpy.types.Image,
    pass_filter=None,
) -> bool:
    nodes = mat.node_tree.nodes
    bake_node = nodes.new(type="ShaderNodeTexImage")
    bake_node.name = "SF_BakeTarget"
    bake_node.label = "SF_BakeTarget"
    bake_node.image = image
    nodes.active = bake_node

    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    obj.active_material_index = slot_index

    try:
        kwargs = {"type": bake_type}
        if pass_filter is not None:
            kwargs["pass_filter"] = pass_filter
        bpy.ops.object.bake(**kwargs)
    except RuntimeError as ex:
        print(f"[Shadow Fighter] Bake failed for {mat.name} ({bake_type}): {ex}")
        nodes.remove(bake_node)
        return False

    nodes.remove(bake_node)
    image.save()
    return True


def bake_material_slot(obj: bpy.types.Object, slot_index: int, out_dir: Path) -> dict[str, Path] | None:
    mat = obj.material_slots[slot_index].material
    if mat is None or not mat.use_nodes:
        return None

    mat_name = sanitize(mat.name)
    obj_name = sanitize(obj.name)
    base_name = f"T_{obj_name}_{mat_name}_BaseColor"
    normal_name = f"T_{obj_name}_{mat_name}_Normal"
    rough_name = f"T_{obj_name}_{mat_name}_Roughness"

    base_path = out_dir / f"{base_name}.png"
    normal_path = out_dir / f"{normal_name}.png"
    rough_path = out_dir / f"{rough_name}.png"

    base_img = create_bake_image(base_name, base_path, is_data=False)
    normal_img = create_bake_image(normal_name, normal_path, is_data=True)
    rough_img = create_bake_image(rough_name, rough_path, is_data=True)

    ok_base = bake_to_image(obj, slot_index, mat, "DIFFUSE", base_img, pass_filter={"COLOR"})
    ok_normal = bake_to_image(obj, slot_index, mat, "NORMAL", normal_img)
    ok_rough = bake_to_image(obj, slot_index, mat, "ROUGHNESS", rough_img)

    if not ok_base:
        bpy.data.images.remove(base_img)
        bpy.data.images.remove(normal_img)
        bpy.data.images.remove(rough_img)
        return None

    mat_name_l = mat.name.lower()
    # Skip dirt overlay on face features and things that already have blood/colour baked in
    skip_overlay = any(tag in mat_name_l for tag in ("eye", "mouth", "nose", "hair", "blood"))
    if not skip_overlay:
        apply_dirt_blood_overlay(base_img, seed=slot_index * 97 + 13)
    base_img.save()
    if ok_normal:
        normal_img.save()
    if ok_rough:
        rough_img.save()

    # Rebuild material as export-friendly image-based setup.
    nodes = mat.node_tree.nodes
    nodes.clear()
    links = mat.node_tree.links

    out = nodes.new(type="ShaderNodeOutputMaterial")
    out.location = (420, 0)

    bsdf = nodes.new(type="ShaderNodeBsdfPrincipled")
    bsdf.location = (120, 0)
    bsdf.inputs["Roughness"].default_value = 0.68
    bsdf.inputs["Metallic"].default_value = 0.03

    tex_base = nodes.new(type="ShaderNodeTexImage")
    tex_base.location = (-220, 120)
    tex_base.image = base_img

    tex_normal = nodes.new(type="ShaderNodeTexImage")
    tex_normal.location = (-220, -80)
    tex_normal.image = normal_img
    tex_normal.image.colorspace_settings.name = "Non-Color"

    tex_rough = nodes.new(type="ShaderNodeTexImage")
    tex_rough.location = (-220, -250)
    tex_rough.image = rough_img
    tex_rough.image.colorspace_settings.name = "Non-Color"

    normal_map = nodes.new(type="ShaderNodeNormalMap")
    normal_map.location = (0, -100)

    uv = nodes.new(type="ShaderNodeUVMap")
    uv.uv_map = "UVMap" if "UVMap" in obj.data.uv_layers else obj.data.uv_layers[0].name
    uv.location = (-450, 40)

    links.new(uv.outputs["UV"], tex_base.inputs["Vector"])
    links.new(uv.outputs["UV"], tex_normal.inputs["Vector"])
    links.new(uv.outputs["UV"], tex_rough.inputs["Vector"])
    links.new(tex_base.outputs["Color"], bsdf.inputs["Base Color"])
    links.new(tex_rough.outputs["Color"], bsdf.inputs["Roughness"])
    links.new(tex_normal.outputs["Color"], normal_map.inputs["Color"])
    links.new(normal_map.outputs["Normal"], bsdf.inputs["Normal"])
    links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    return {
        "base": base_path,
        "normal": normal_path,
        "roughness": rough_path,
    }


def main() -> None:
    repo_root = find_repo_root()
    if repo_root is None:
        print("[Shadow Fighter] Could not find repo root. Set PROJECT_ROOT_OVERRIDE.")
        return

    obj = bpy.data.objects.get(TARGET_OBJECT_NAME)
    if obj is None or obj.type != "MESH":
        print(f"[Shadow Fighter] Target mesh '{TARGET_OBJECT_NAME}' not found.")
        return

    ensure_uv(obj)
    configure_cycles()

    out_dir = repo_root / "ShadowFighter.HorrorGame" / "Content" / "Characters" / "Generated" / "Textures"
    out_dir.mkdir(parents=True, exist_ok=True)

    # Many joined meshes reuse the same material in multiple slots; bake each material once.
    slot_by_material = {}
    for i, slot in enumerate(obj.material_slots):
        mat = slot.material
        if mat is None:
            continue
        if mat.name not in slot_by_material:
            slot_by_material[mat.name] = i

    baked = []
    for mat_name, slot_index in slot_by_material.items():
        out = bake_material_slot(obj, slot_index, out_dir)
        if out is not None:
            baked.append(out)
        else:
            print(f"[Shadow Fighter] Skipped material slot bake for: {mat_name}")

    total_maps = len(baked) * 3
    print(f"[Shadow Fighter] Baked {total_maps} texture maps across {len(baked)} materials to: {out_dir}")


if __name__ == "__main__":
    main()
