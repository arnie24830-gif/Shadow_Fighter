import math
import bpy


ARMATURE_NAME = "SK_Zombie_01"
POSE_PRESET = "idle"  # Options: idle, attack, hit, death


def get_armature() -> bpy.types.Object | None:
    obj = bpy.data.objects.get(ARMATURE_NAME)
    if obj is None or obj.type != "ARMATURE":
        return None
    return obj


def ensure_pose_mode(arm_obj: bpy.types.Object) -> None:
    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="POSE")


def clear_pose(arm_obj: bpy.types.Object) -> None:
    for pbone in arm_obj.pose.bones:
        pbone.rotation_mode = "XYZ"
        pbone.location = (0.0, 0.0, 0.0)
        pbone.rotation_euler = (0.0, 0.0, 0.0)


def set_rot(arm_obj: bpy.types.Object, bone_name: str, x=0.0, y=0.0, z=0.0) -> None:
    pbone = arm_obj.pose.bones.get(bone_name)
    if pbone is None:
        return
    pbone.rotation_mode = "XYZ"
    pbone.rotation_euler = (math.radians(x), math.radians(y), math.radians(z))


def set_loc(arm_obj: bpy.types.Object, bone_name: str, x=0.0, y=0.0, z=0.0) -> None:
    pbone = arm_obj.pose.bones.get(bone_name)
    if pbone is None:
        return
    pbone.location = (x, y, z)


def apply_idle(arm_obj: bpy.types.Object) -> None:
    set_rot(arm_obj, "Hips", x=3)
    set_rot(arm_obj, "Spine", x=-4)
    set_rot(arm_obj, "Spine2", x=4)
    set_rot(arm_obj, "Head", x=-2)

    set_rot(arm_obj, "UpperArm_L", x=8, z=-7)
    set_rot(arm_obj, "LowerArm_L", x=-14)
    set_rot(arm_obj, "UpperArm_R", x=11, z=8)
    set_rot(arm_obj, "LowerArm_R", x=-11)

    set_rot(arm_obj, "Thigh_L", x=-2)
    set_rot(arm_obj, "Calf_L", x=4)
    set_rot(arm_obj, "Thigh_R", x=2)
    set_rot(arm_obj, "Calf_R", x=1)


def apply_attack(arm_obj: bpy.types.Object) -> None:
    set_rot(arm_obj, "Hips", x=-12)
    set_rot(arm_obj, "Spine", x=8)
    set_rot(arm_obj, "Spine2", x=14)
    set_rot(arm_obj, "Head", x=-8)

    set_rot(arm_obj, "UpperArm_L", x=-18, z=-24)
    set_rot(arm_obj, "LowerArm_L", x=-44)
    set_rot(arm_obj, "UpperArm_R", x=-14, z=20)
    set_rot(arm_obj, "LowerArm_R", x=-38)

    set_rot(arm_obj, "Thigh_L", x=15)
    set_rot(arm_obj, "Calf_L", x=-12)
    set_rot(arm_obj, "Thigh_R", x=-7)
    set_rot(arm_obj, "Calf_R", x=9)

    set_loc(arm_obj, "Root", y=0.08)


def apply_hit(arm_obj: bpy.types.Object) -> None:
    set_rot(arm_obj, "Hips", x=7, z=6)
    set_rot(arm_obj, "Spine", x=-16, z=10)
    set_rot(arm_obj, "Spine2", x=-10, z=12)
    set_rot(arm_obj, "Head", x=11, z=-16)

    set_rot(arm_obj, "UpperArm_L", x=20, z=-30)
    set_rot(arm_obj, "LowerArm_L", x=-20)
    set_rot(arm_obj, "UpperArm_R", x=30, z=22)
    set_rot(arm_obj, "LowerArm_R", x=-12)

    set_rot(arm_obj, "Thigh_L", x=-4)
    set_rot(arm_obj, "Calf_L", x=8)
    set_rot(arm_obj, "Thigh_R", x=10)
    set_rot(arm_obj, "Calf_R", x=-6)

    set_loc(arm_obj, "Root", x=-0.03)


def apply_death(arm_obj: bpy.types.Object) -> None:
    set_rot(arm_obj, "Root", x=85)
    set_rot(arm_obj, "Hips", x=-15, z=6)
    set_rot(arm_obj, "Spine", x=10)
    set_rot(arm_obj, "Spine2", x=20)
    set_rot(arm_obj, "Head", x=-18)

    set_rot(arm_obj, "UpperArm_L", x=-40, z=-30)
    set_rot(arm_obj, "LowerArm_L", x=-25)
    set_rot(arm_obj, "UpperArm_R", x=-30, z=24)
    set_rot(arm_obj, "LowerArm_R", x=-18)

    set_rot(arm_obj, "Thigh_L", x=22)
    set_rot(arm_obj, "Calf_L", x=-14)
    set_rot(arm_obj, "Thigh_R", x=12)
    set_rot(arm_obj, "Calf_R", x=8)

    set_loc(arm_obj, "Root", z=0.01)


def apply_pose_preset(arm_obj: bpy.types.Object, preset: str) -> None:
    preset = preset.lower().strip()
    if preset == "idle":
        apply_idle(arm_obj)
    elif preset == "attack":
        apply_attack(arm_obj)
    elif preset == "hit":
        apply_hit(arm_obj)
    elif preset == "death":
        apply_death(arm_obj)
    else:
        raise ValueError(f"Unsupported POSE_PRESET '{preset}'. Use idle/attack/hit/death.")


def main() -> None:
    arm_obj = get_armature()
    if arm_obj is None:
        print(f"[Shadow Fighter] Armature '{ARMATURE_NAME}' not found. Run generate_zombie_base.py first.")
        return

    ensure_pose_mode(arm_obj)
    clear_pose(arm_obj)
    apply_pose_preset(arm_obj, POSE_PRESET)
    bpy.ops.object.mode_set(mode="OBJECT")

    print(f"[Shadow Fighter] Applied zombie pose preset: {POSE_PRESET}")


if __name__ == "__main__":
    main()
