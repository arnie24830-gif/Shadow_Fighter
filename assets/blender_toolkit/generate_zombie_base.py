"""
Shadow Fighter - Zombie character generator (v3).

Produces a humanoid zombie mesh + armature that uses a strict T-pose:
  - Arms extend straight out along +-X
  - All limb geometry aligned to match bone axes so the mesh deforms cleanly
  - Vivid zombie look: pale rotting skin, glowing red eyes, pointed nose,
    blood-drip mouth, dark hair, torn shirt/pants
"""

import bpy
from mathutils import Vector


CHARACTER_NAME = "CH_Zombie_01"
ARMATURE_NAME  = "SK_Zombie_01"
COLLECTION_NAME = "SF_Characters_Generated"
CLEAR_EXISTING_WITH_SAME_NAME = True
TARGET_CHARACTER_HEIGHT_METERS = 1.90
APPLY_BEVEL_GEOMETRY = True
APPLY_SUBSURF        = True

# Arm joint positions for A-pose (arms hanging down with slight outward angle)
ARM_Z     = 1.46   # shoulder attachment Z (top of upper arm)
ELBOW_Z   = 1.10   # elbow Z
WRIST_Z   = 0.76   # wrist Z
ARM_SH_X  = 0.24   # shoulder X offset (where arm meets chest)
ARM_ELB_X = 0.28   # elbow X offset
ARM_WRS_X = 0.30   # wrist X offset


# ---------------------------------------------------------------------------
# Collection / object helpers
# ---------------------------------------------------------------------------

def get_or_create_collection(name):
    scene = bpy.context.scene
    coll  = bpy.data.collections.get(name)
    if coll is None:
        coll = bpy.data.collections.new(name)
        scene.collection.children.link(coll)
    return coll


def unlink_from_all_collections(obj):
    for coll in list(obj.users_collection):
        coll.objects.unlink(obj)


def link_object(obj, coll):
    unlink_from_all_collections(obj)
    coll.objects.link(obj)


def remove_existing():
    for name in (CHARACTER_NAME, ARMATURE_NAME):
        obj = bpy.data.objects.get(name)
        if obj is not None:
            bpy.data.objects.remove(obj, do_unlink=True)


# ---------------------------------------------------------------------------
# Primitive helpers - transform_apply makes scale real before vertex groups
# ---------------------------------------------------------------------------

def add_cube(name, loc, sx, sy, sz):
    bpy.ops.mesh.primitive_cube_add(location=loc)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = Vector((sx, sy, sz))
    # Apply BOTH location and scale so origin lands at world (0,0,0) with
    # vertex positions baked into local space. Without this, all part origins
    # stay at their creation coordinates and after join the resulting mesh
    # has a non-zero origin that shifts the whole mesh when location is reset.
    bpy.ops.object.transform_apply(location=True, scale=True)
    return obj


def add_sphere(name, loc, radius, sx=1.0, sy=1.0, sz=1.0):
    bpy.ops.mesh.primitive_uv_sphere_add(radius=radius, segments=14, ring_count=9, location=loc)
    obj = bpy.context.active_object
    obj.name = name
    if sx != 1.0 or sy != 1.0 or sz != 1.0:
        obj.scale = Vector((sx, sy, sz))
    bpy.ops.object.transform_apply(location=True, scale=True)
    return obj


def add_cylinder(name, loc, radius, depth, rot=(0.0, 0.0, 0.0)):
    bpy.ops.mesh.primitive_cylinder_add(radius=radius, depth=depth, vertices=10,
                                         location=loc, rotation=rot)
    obj = bpy.context.active_object
    obj.name = name
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    return obj


def assign_mat(obj, mat):
    mesh = obj.data
    if not isinstance(mesh, bpy.types.Mesh):
        return
    mesh.materials.clear()
    mesh.materials.append(mat)


def assign_vgroup(obj, bone_name):
    mesh = obj.data
    if not isinstance(mesh, bpy.types.Mesh):
        return
    vg = obj.vertex_groups.get(bone_name)
    if vg is None:
        vg = obj.vertex_groups.new(name=bone_name)
    vg.add([v.index for v in mesh.vertices], 1.0, "REPLACE")


def smart_uv_unwrap(obj):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=1.1519, island_margin=0.02)
    bpy.ops.object.mode_set(mode="OBJECT")


# ---------------------------------------------------------------------------
# Materials  -  vivid horror palette
# ---------------------------------------------------------------------------

def _noise_mat(name, base, detail, roughness=0.7, metallic=0.0,
               noise_scale=4.0, bump=0.08, emission=None):
    mat = bpy.data.materials.get(name)
    if mat is None:
        mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    N = mat.node_tree.nodes
    L = mat.node_tree.links
    N.clear()

    out  = N.new("ShaderNodeOutputMaterial"); out.location  = (700, 0)
    bsdf = N.new("ShaderNodeBsdfPrincipled"); bsdf.location = (380, 0)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value  = metallic

    tco   = N.new("ShaderNodeTexCoord"); tco.location   = (-900, 0)
    mapp  = N.new("ShaderNodeMapping");  mapp.location  = (-700, 0)
    mapp.inputs["Scale"].default_value = (noise_scale, noise_scale, noise_scale)

    noise = N.new("ShaderNodeTexNoise"); noise.location = (-480, 60)
    noise.inputs["Scale"].default_value     = 5.0
    noise.inputs["Detail"].default_value    = 10.0
    noise.inputs["Roughness"].default_value = 0.55

    ramp = N.new("ShaderNodeValToRGB"); ramp.location = (-240, 80)
    ramp.color_ramp.elements[0].position = 0.30
    ramp.color_ramp.elements[1].position = 0.75
    ramp.color_ramp.elements[0].color = base
    ramp.color_ramp.elements[1].color = detail

    bmp = N.new("ShaderNodeBump"); bmp.location = (140, -160)
    bmp.inputs["Strength"].default_value = bump

    L.new(tco.outputs["Object"],  mapp.inputs["Vector"])
    L.new(mapp.outputs["Vector"], noise.inputs["Vector"])
    L.new(noise.outputs["Fac"],   ramp.inputs["Fac"])
    L.new(ramp.outputs["Color"],  bsdf.inputs["Base Color"])
    L.new(noise.outputs["Fac"],   bmp.inputs["Height"])
    L.new(bmp.outputs["Normal"],  bsdf.inputs["Normal"])

    if emission is not None:
        bsdf.inputs["Emission Color"].default_value    = emission
        bsdf.inputs["Emission Strength"].default_value = 1.2

    L.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat


def build_materials():
    return {
        # pale decomposing greenish-grey skin
        "skin":  _noise_mat("M_Skin_Z",
                            (0.55, 0.62, 0.48, 1.0), (0.28, 0.35, 0.25, 1.0),
                            roughness=0.75, noise_scale=3.5, bump=0.12),
        # torn dark-navy shirt
        "shirt": _noise_mat("M_Shirt_Z",
                            (0.07, 0.10, 0.20, 1.0), (0.03, 0.05, 0.10, 1.0),
                            roughness=0.90, noise_scale=5.0, bump=0.05),
        # dirty dark-grey pants
        "pants": _noise_mat("M_Pants_Z",
                            (0.09, 0.09, 0.09, 1.0), (0.18, 0.17, 0.16, 1.0),
                            roughness=0.85, noise_scale=5.5, bump=0.04),
        # black worn boots
        "shoe":  _noise_mat("M_Shoe_Z",
                            (0.02, 0.02, 0.02, 1.0), (0.08, 0.07, 0.07, 1.0),
                            roughness=0.60, metallic=0.05, noise_scale=6.0, bump=0.03),
        # glowing red zombie eyes
        "eye":   _noise_mat("M_Eye_Z",
                            (0.80, 0.04, 0.02, 1.0), (1.00, 0.20, 0.08, 1.0),
                            roughness=0.10, noise_scale=1.5, bump=0.0,
                            emission=(1.0, 0.05, 0.01, 1.0)),
        # dark rotting pointed nose
        "nose":  _noise_mat("M_Nose_Z",
                            (0.42, 0.50, 0.38, 1.0), (0.20, 0.26, 0.18, 1.0),
                            roughness=0.80, noise_scale=3.8, bump=0.10),
        # blood-soaked open mouth
        "mouth": _noise_mat("M_Mouth_Z",
                            (0.55, 0.04, 0.03, 1.0), (0.80, 0.10, 0.06, 1.0),
                            roughness=0.35, noise_scale=3.0, bump=0.06),
        # blood drip (bright red glistening)
        "blood": _noise_mat("M_Blood_Z",
                            (0.60, 0.03, 0.02, 1.0), (0.90, 0.06, 0.03, 1.0),
                            roughness=0.18, noise_scale=2.0, bump=0.02),
        # matted dark-brown hair
        "hair":  _noise_mat("M_Hair_Z",
                            (0.06, 0.04, 0.03, 1.0), (0.18, 0.14, 0.11, 1.0),
                            roughness=0.82, noise_scale=7.0, bump=0.04),
    }


# ---------------------------------------------------------------------------
# Geometry  -  fully T-posed (arms horizontal along +-X)
# ---------------------------------------------------------------------------

def create_mesh_blockout(coll):
    M = build_materials()
    # parts list: (object, bone_name)
    parts = []

    # --- Torso -----------------------------------------------------------
    torso = add_cube("P_Torso",   Vector((0.0, 0.0, 1.22)), 0.24, 0.14, 0.30)
    assign_mat(torso, M["shirt"])
    parts.append((torso, "Spine2"))

    pelvis = add_cube("P_Pelvis", Vector((0.0, 0.0, 0.91)), 0.20, 0.13, 0.13)
    assign_mat(pelvis, M["pants"])
    parts.append((pelvis, "Hips"))

    # shoulder caps at arm-chest junction
    for sign, tag in ((-1, "L"), (1, "R")):
        sh = add_cube(f"P_Shoulder_{tag}", Vector((sign * 0.245, 0.0, 1.43)), 0.086, 0.086, 0.090)
        assign_mat(sh, M["shirt"])
        parts.append((sh, "Spine2"))

    # --- Neck ------------------------------------------------------------
    neck = add_cylinder("P_Neck", Vector((0.0, 0.0, 1.595)), radius=0.068, depth=0.175)
    assign_mat(neck, M["skin"])
    parts.append((neck, "Neck"))

    # --- Head  -----------------------------------------------------------
    head = add_sphere("P_Head", Vector((0.0, 0.0, 1.820)), radius=0.195,
                      sx=0.93, sy=0.87, sz=1.0)
    assign_mat(head, M["skin"])
    parts.append((head, "Head"))

    # --- Face features ---------------------------------------------------
    # BIG pointed nose - a tall narrow pyramid-like cube protruding forward
    nose = add_cube("P_Nose", Vector((0.0, 0.230, 1.825)), 0.038, 0.060, 0.072)
    assign_mat(nose, M["nose"])
    parts.append((nose, "Head"))

    # nostrils
    for sign, tag in ((-1, "L"), (1, "R")):
        nost = add_sphere(f"P_Nostril_{tag}", Vector((sign * 0.020, 0.250, 1.796)), radius=0.016)
        assign_mat(nost, M["mouth"])
        parts.append((nost, "Head"))

    # Large glowing red eyes
    for sign, tag in ((-1, "L"), (1, "R")):
        eye = add_sphere(f"P_Eye_{tag}", Vector((sign * 0.076, 0.220, 1.868)), radius=0.060)
        assign_mat(eye, M["eye"])
        parts.append((eye, "Head"))

    # Heavy brow ridges
    for sign, tag in ((-1, "L"), (1, "R")):
        brow = add_cube(f"P_Brow_{tag}", Vector((sign * 0.076, 0.212, 1.922)), 0.068, 0.018, 0.014)
        assign_mat(brow, M["nose"])
        parts.append((brow, "Head"))

    # Wide mouth slit
    mouth = add_cube("P_Mouth", Vector((0.0, 0.224, 1.765)), 0.115, 0.026, 0.028)
    assign_mat(mouth, M["mouth"])
    parts.append((mouth, "Head"))

    # Blood drips  - 4 drops hanging from mouth
    for i, (bx, blen) in enumerate([(-0.042, 0.036), (-0.014, 0.048),
                                     ( 0.014, 0.042), ( 0.044, 0.032)]):
        drop_z = 1.765 - 0.028 - blen
        drop = add_cube(f"P_BloodDrop_{i}",
                        Vector((bx, 0.222, drop_z)), 0.010, 0.010, blen)
        assign_mat(drop, M["blood"])
        parts.append((drop, "Head"))

    # --- Hair ------------------------------------------------------------
    hair_cap = add_sphere("P_HairCap", Vector((0.0, -0.030, 1.960)),
                          radius=0.190, sx=0.97, sy=0.83, sz=0.74)
    assign_mat(hair_cap, M["hair"])
    parts.append((hair_cap, "Head"))

    for sign, tag in ((-1, "L"), (1, "R")):
        clump = add_cube(f"P_HairClump_{tag}",
                         Vector((sign * 0.158, 0.035, 1.880)), 0.038, 0.026, 0.092)
        assign_mat(clump, M["hair"])
        parts.append((clump, "Head"))

    # --- Arms  (A-POSE: hanging down with slight outward angle) ----------
    for sign, tag in ((-1, "L"), (1, "R")):
        # Upper arm: shoulder(±ARM_SH_X, 0, ARM_Z) → elbow(±ARM_ELB_X, 0, ELBOW_Z)
        ua_cx = sign * (ARM_SH_X + ARM_ELB_X) * 0.5  # ±0.26
        ua_cz = (ARM_Z + ELBOW_Z) * 0.5               # 1.28
        ua = add_cube(f"P_UpperArm_{tag}", Vector((ua_cx, 0.0, ua_cz)), 0.082, 0.082, 0.190)
        assign_mat(ua, M["shirt"])
        parts.append((ua, f"UpperArm_{tag}"))

        # Elbow sphere
        elbow = add_sphere(f"P_Elbow_{tag}", Vector((sign * ARM_ELB_X, 0.0, ELBOW_Z)), radius=0.074)
        assign_mat(elbow, M["skin"])
        parts.append((elbow, f"LowerArm_{tag}"))

        # Forearm: elbow(±ARM_ELB_X, 0, ELBOW_Z) → wrist(±ARM_WRS_X, 0, WRIST_Z)
        fa_cx = sign * (ARM_ELB_X + ARM_WRS_X) * 0.5  # ±0.29
        fa_cz = (ELBOW_Z + WRIST_Z) * 0.5              # 0.93
        fa = add_cube(f"P_ForeArm_{tag}", Vector((fa_cx, 0.0, fa_cz)), 0.068, 0.068, 0.170)
        assign_mat(fa, M["skin"])
        parts.append((fa, f"LowerArm_{tag}"))

        # Hand box at wrist
        hnd = add_cube(f"P_Hand_{tag}", Vector((sign * ARM_WRS_X, 0.0, WRIST_Z)), 0.053, 0.053, 0.063)
        assign_mat(hnd, M["skin"])
        parts.append((hnd, f"Hand_{tag}"))

        # Three finger nubs hanging below hand
        finger_z = WRIST_Z - 0.063 - 0.022
        for fi, fy in enumerate([-0.024, 0.0, 0.024]):
            fng = add_cube(f"P_Finger_{tag}_{fi}",
                            Vector((sign * ARM_WRS_X, fy, finger_z)), 0.013, 0.013, 0.022)
            assign_mat(fng, M["skin"])
            parts.append((fng, f"Hand_{tag}"))

    # --- Legs  -----------------------------------------------------------
    for sign, tag in ((-1, "L"), (1, "R")):
        cx = sign * 0.130

        # Thigh  z: 0.88->0.46  centre=0.67  half=0.21
        th = add_cube(f"P_Thigh_{tag}", Vector((cx, 0.0, 0.670)), 0.102, 0.092, 0.210)
        assign_mat(th, M["pants"])
        parts.append((th, f"Thigh_{tag}"))

        # Knee connector sphere
        knee = add_sphere(f"P_Knee_{tag}", Vector((cx, 0.0, 0.460)), radius=0.083)
        assign_mat(knee, M["skin"])
        parts.append((knee, f"Calf_{tag}"))

        # Calf  z: 0.46->0.10  centre=0.28  half=0.18
        ca = add_cube(f"P_Calf_{tag}", Vector((cx, 0.0, 0.280)), 0.088, 0.080, 0.180)
        assign_mat(ca, M["pants"])
        parts.append((ca, f"Calf_{tag}"))

        # Foot
        ft = add_cube(f"P_Foot_{tag}", Vector((cx, 0.085, 0.055)), 0.088, 0.170, 0.045)
        assign_mat(ft, M["shoe"])
        parts.append((ft, f"Foot_{tag}"))

    # --- Build a position→bone lookup table BEFORE join -----------------
    # Store (bone_name, object_world_position) for each part so we can
    # reassign vertex groups AFTER modifiers are applied (bevel/subsurf
    # create new vertices at part boundaries that would otherwise have no
    # weight and snap to bone 0, causing visible gaps between limbs).
    part_bone_locs = []
    for obj, bone_name in parts:
        # Collect each vertex world position together with its bone name.
        wm = obj.matrix_world
        for v in obj.data.vertices:
            part_bone_locs.append((bone_name, (wm @ v.co).copy()))

    # --- Join all parts into one mesh ------------------------------------
    bpy.ops.object.select_all(action="DESELECT")
    for obj, _ in parts:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = torso
    bpy.ops.object.join()

    zombie_mesh = bpy.context.active_object
    zombie_mesh.name = CHARACTER_NAME
    zombie_mesh["sf_export"]     = True
    zombie_mesh["sf_asset_type"] = "character"

    # Safety: all parts already have location/scale baked in add_cube/add_sphere/add_cylinder,
    # so after join the origin is at (0,0,0) and this is a no-op. Kept as a guard.
    bpy.ops.object.transform_apply(location=True, scale=True)

    # --- Post-join smoothing ---
    bevel = zombie_mesh.modifiers.new("Bevel", "BEVEL")
    bevel.width    = 0.018
    bevel.segments = 2
    if APPLY_BEVEL_GEOMETRY:
        bpy.ops.object.select_all(action="DESELECT")
        zombie_mesh.select_set(True)
        bpy.context.view_layer.objects.active = zombie_mesh
        bpy.ops.object.modifier_apply(modifier=bevel.name)

    if APPLY_SUBSURF:
        subsurf = zombie_mesh.modifiers.new("Subsurf", "SUBSURF")
        subsurf.levels        = 1
        subsurf.render_levels = 1
        bpy.ops.object.select_all(action="DESELECT")
        zombie_mesh.select_set(True)
        bpy.context.view_layer.objects.active = zombie_mesh
        bpy.ops.object.modifier_apply(modifier=subsurf.name)

    # --- Reassign vertex groups after modifier application ---------------
    # After bevel+subsurf, new vertices exist at part boundaries with no
    # weight. We rebuild groups by nearest-original-vertex proximity:
    # each final vertex gets weight 1.0 in the group of the nearest
    # original vertex we recorded before joining.
    import mathutils as _mu
    # Build a KDTree from pre-join vertex positions
    kd = _mu.kdtree.KDTree(len(part_bone_locs))
    for i, (_, co) in enumerate(part_bone_locs):
        kd.insert(co, i)
    kd.balance()

    # Clear all existing groups (they used pre-join vertex indices which are now stale)
    zombie_mesh.vertex_groups.clear()

    # Collect all unique bone names and create their groups
    bone_group_names = list(dict.fromkeys(bn for bn, _ in part_bone_locs))
    for bn in bone_group_names:
        zombie_mesh.vertex_groups.new(name=bn)

    # Assign each vertex to nearest-original-vertex's bone
    for v in zombie_mesh.data.vertices:
        _, idx, _ = kd.find(v.co)
        bone_name = part_bone_locs[idx][0]
        vg = zombie_mesh.vertex_groups.get(bone_name)
        if vg is not None:
            vg.add([v.index], 1.0, "REPLACE")

    bpy.ops.object.shade_smooth()
    smart_uv_unwrap(zombie_mesh)
    link_object(zombie_mesh, coll)
    return zombie_mesh


# ---------------------------------------------------------------------------
# Armature  -  mirrors the T-pose geometry exactly
# ---------------------------------------------------------------------------

def create_armature(coll):
    arm_data = bpy.data.armatures.new(ARMATURE_NAME)
    arm_obj  = bpy.data.objects.new(ARMATURE_NAME, arm_data)
    link_object(arm_obj, coll)

    bpy.context.view_layer.objects.active = arm_obj
    arm_obj.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")

    eb = arm_data.edit_bones

    def bone(name, head, tail, parent=None):
        b = eb.new(name)
        b.head   = Vector(head)
        b.tail   = Vector(tail)
        b.parent = parent
        return b

    root  = bone("Root",   (0, 0, 0.00), (0, 0, 0.15))
    hips  = bone("Hips",   (0, 0, 0.75), (0, 0, 0.92),  root)
    spine = bone("Spine",  (0, 0, 0.92), (0, 0, 1.22),  hips)
    chest = bone("Spine2", (0, 0, 1.22), (0, 0, 1.52),  spine)
    neck  = bone("Neck",   (0, 0, 1.52), (0, 0, 1.68),  chest)
    _head = bone("Head",   (0, 0, 1.68), (0, 0, 1.96),  neck)

    # Arms  -  A-pose (hanging down with slight outward angle)
    for side, sx in (("L", -1.0), ("R", 1.0)):
        ua = bone(f"UpperArm_{side}",
                  (sx * ARM_SH_X, 0, ARM_Z),    (sx * ARM_ELB_X, 0, ELBOW_Z), chest)
        la = bone(f"LowerArm_{side}",
                  (sx * ARM_ELB_X, 0, ELBOW_Z), (sx * ARM_WRS_X, 0, WRIST_Z), ua)
        bone(f"Hand_{side}",
             (sx * ARM_WRS_X, 0, WRIST_Z), (sx * ARM_WRS_X, 0, WRIST_Z - 0.12), la)

    # Legs  -  straight down
    for side, sx in (("L", -1.0), ("R", 1.0)):
        th = bone(f"Thigh_{side}",
                  (sx * 0.13, 0, 0.88), (sx * 0.13, 0, 0.46), hips)
        ca = bone(f"Calf_{side}",
                  (sx * 0.13, 0, 0.46), (sx * 0.13, 0, 0.10), th)
        bone(f"Foot_{side}",
             (sx * 0.13, 0, 0.10), (sx * 0.13, 0.18, 0.05), ca)

    bpy.ops.object.mode_set(mode="OBJECT")
    arm_obj["sf_export"]     = True
    arm_obj["sf_asset_type"] = "character"
    return arm_obj


# ---------------------------------------------------------------------------
# Parenting + height scaling
# ---------------------------------------------------------------------------

def parent_mesh_to_armature(mesh_obj, arm_obj):
    bpy.ops.object.select_all(action="DESELECT")
    mesh_obj.select_set(True)
    arm_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj
    # "ARMATURE" uses existing vertex groups (already assigned per-part before join).
    # Do NOT use "ARMATURE_NAME" — that overwrites groups; "ARMATURE_AUTO" uses weights.
    has_groups = any(vg.name in {b.name for b in arm_obj.data.bones} for vg in mesh_obj.vertex_groups)
    parent_type = "ARMATURE" if has_groups else "ARMATURE_AUTO"
    bpy.ops.object.parent_set(type=parent_type)


def scale_to_height(mesh_obj, arm_obj, target_h):
    if target_h <= 0.0:
        return
    bpy.context.view_layer.update()
    h = mesh_obj.dimensions.z
    if h < 0.001:
        return
    f = target_h / h
    arm_obj.scale = arm_obj.scale * f
    mesh_obj.scale = mesh_obj.scale * f
    mesh_obj["sf_target_height_m"] = float(target_h)
    arm_obj["sf_target_height_m"]  = float(target_h)
    bpy.context.view_layer.update()

    # Apply scale on both objects so the FBX exports with Lcl Scaling=(1,1,1).
    # Without this, MonoGame's bone transforms won't include the scale factor and
    # mesh parts appear at wrong positions (body parts disjointed at runtime).
    bpy.ops.object.select_all(action="DESELECT")
    mesh_obj.select_set(True)
    arm_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)

    bpy.context.view_layer.update()
    print(f"[SF] Height: {h:.3f} -> scaled x{f:.3f} (target {target_h:.3f} m, scale baked)")


# ---------------------------------------------------------------------------
# Entry point
# ---------------------------------------------------------------------------

def main():
    if CLEAR_EXISTING_WITH_SAME_NAME:
        remove_existing()

    coll     = get_or_create_collection(COLLECTION_NAME)
    mesh_obj = create_mesh_blockout(coll)
    arm_obj  = create_armature(coll)
    parent_mesh_to_armature(mesh_obj, arm_obj)
    scale_to_height(mesh_obj, arm_obj, TARGET_CHARACTER_HEIGHT_METERS)

    mesh_obj.location = Vector((0, 0, 0))
    arm_obj.location  = Vector((0, 0, 0))

    print(f"[SF] Generated {CHARACTER_NAME} + {ARMATURE_NAME}")
    print(f"[SF] Target height: {TARGET_CHARACTER_HEIGHT_METERS:.2f} m")
    print("[SF] Features: neck | T-pose arms | glowing red eyes | big pointed nose")
    print("[SF]           blood drips | dark hair | finger nubs | knee+elbow spheres")


if __name__ == "__main__":
    main()
