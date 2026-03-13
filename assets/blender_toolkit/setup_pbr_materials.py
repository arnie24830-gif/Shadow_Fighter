import bpy


TARGET_COLLECTION = "SF_Props_Generated"
AFFECT_SELECTED_ONLY = False


PROFILE_DEFAULTS = {
    "wood": {"base": (0.24, 0.15, 0.09, 1.0), "roughness": 0.72, "metallic": 0.0},
    "rust": {"base": (0.30, 0.14, 0.08, 1.0), "roughness": 0.86, "metallic": 0.2},
    "metal": {"base": (0.32, 0.32, 0.34, 1.0), "roughness": 0.34, "metallic": 0.95},
    "stain": {"base": (0.10, 0.07, 0.06, 1.0), "roughness": 0.90, "metallic": 0.0},
    "default": {"base": (0.45, 0.45, 0.45, 1.0), "roughness": 0.65, "metallic": 0.0},
}


def find_profile(name: str) -> str:
    low = name.lower()
    for key in ("wood", "rust", "metal", "stain"):
        if key in low:
            return key
    return "default"


def material_name_for_object(obj_name: str, profile: str) -> str:
    base = obj_name
    if base.startswith("SM_"):
        base = base[3:]
    return f"M_{profile.capitalize()}_{base}"


def ensure_principled_material(name: str, profile: str) -> bpy.types.Material:
    mat = bpy.data.materials.get(name)
    if mat is None:
        mat = bpy.data.materials.new(name)

    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    nodes.clear()

    output = nodes.new(type="ShaderNodeOutputMaterial")
    output.location = (500, 0)

    bsdf = nodes.new(type="ShaderNodeBsdfPrincipled")
    bsdf.location = (120, 0)

    tex_base = nodes.new(type="ShaderNodeTexImage")
    tex_base.name = "T_BaseColor"
    tex_base.label = "T_BaseColor"
    tex_base.location = (-400, 110)

    tex_normal = nodes.new(type="ShaderNodeTexImage")
    tex_normal.name = "T_Normal"
    tex_normal.label = "T_Normal"
    tex_normal.location = (-400, -100)

    normal_map = nodes.new(type="ShaderNodeNormalMap")
    normal_map.location = (-120, -100)

    defaults = PROFILE_DEFAULTS[profile]
    bsdf.inputs["Base Color"].default_value = defaults["base"]
    bsdf.inputs["Roughness"].default_value = defaults["roughness"]
    bsdf.inputs["Metallic"].default_value = defaults["metallic"]

    links.new(bsdf.outputs["BSDF"], output.inputs["Surface"])
    links.new(tex_base.outputs["Color"], bsdf.inputs["Base Color"])
    links.new(tex_normal.outputs["Color"], normal_map.inputs["Color"])
    links.new(normal_map.outputs["Normal"], bsdf.inputs["Normal"])

    return mat


def get_target_objects() -> list[bpy.types.Object]:
    if AFFECT_SELECTED_ONLY:
        return [obj for obj in bpy.context.selected_objects if obj.type == "MESH"]

    coll = bpy.data.collections.get(TARGET_COLLECTION)
    if coll is None:
        return []

    return [obj for obj in coll.objects if obj.type == "MESH"]


def ensure_uv_map(obj: bpy.types.Object) -> None:
    mesh = obj.data
    if not isinstance(mesh, bpy.types.Mesh):
        return

    if len(mesh.uv_layers) == 0:
        mesh.uv_layers.new(name="UV0")
    else:
        mesh.uv_layers[0].name = "UV0"


def apply_material(obj: bpy.types.Object) -> None:
    profile = find_profile(obj.name)
    mat_name = material_name_for_object(obj.name, profile)
    mat = ensure_principled_material(mat_name, profile)

    ensure_uv_map(obj)

    if len(obj.data.materials) == 0:
        obj.data.materials.append(mat)
    else:
        obj.data.materials[0] = mat

    obj["sf_material_profile"] = profile


def main() -> None:
    objects = get_target_objects()
    if not objects:
        print("[Shadow Fighter] No target mesh objects found for PBR setup.")
        return

    for obj in objects:
        apply_material(obj)

    print(f"[Shadow Fighter] Applied PBR setup to {len(objects)} objects.")


if __name__ == "__main__":
    main()
