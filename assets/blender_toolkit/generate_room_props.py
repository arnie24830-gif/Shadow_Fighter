import random
import bpy


SEED = 42
CLEAR_EXISTING_GENERATED = False
TARGET_COLLECTION = "SF_Props_Generated"


def get_or_create_collection(name: str) -> bpy.types.Collection:
    scene = bpy.context.scene
    coll = bpy.data.collections.get(name)
    if coll is None:
        coll = bpy.data.collections.new(name)
        scene.collection.children.link(coll)
    return coll


def clear_collection(coll: bpy.types.Collection) -> None:
    for obj in list(coll.objects):
        bpy.data.objects.remove(obj, do_unlink=True)


def link_only_to_collection(obj: bpy.types.Object, target: bpy.types.Collection) -> None:
    for parent in list(obj.users_collection):
        parent.objects.unlink(obj)
    target.objects.link(obj)


def add_box(name: str, location, scale, coll: bpy.types.Collection) -> bpy.types.Object:
    bpy.ops.mesh.primitive_cube_add(location=location)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = scale
    obj["sf_export"] = True
    link_only_to_collection(obj, coll)
    return obj


def add_cylinder(name: str, location, radius: float, depth: float, coll: bpy.types.Collection, rotation=(0.0, 0.0, 0.0)) -> bpy.types.Object:
    bpy.ops.mesh.primitive_cylinder_add(radius=radius, depth=depth, location=location, rotation=rotation)
    obj = bpy.context.active_object
    obj.name = name
    obj["sf_export"] = True
    link_only_to_collection(obj, coll)
    return obj


def create_table(index: int, coll: bpy.types.Collection, x: float, y: float, z: float) -> None:
    top = add_box(f"SM_Table_Wood_{index:02d}", (x, y, z + 0.75), (0.85, 0.45, 0.05), coll)
    leg_offsets = [(-0.75, -0.35), (0.75, -0.35), (-0.75, 0.35), (0.75, 0.35)]
    for i, (lx, ly) in enumerate(leg_offsets, start=1):
        leg = add_box(f"SM_TableLeg_Wood_{index:02d}_{i}", (x + lx, y + ly, z + 0.37), (0.04, 0.04, 0.37), coll)
        leg.parent = top


def create_shelf(index: int, coll: bpy.types.Collection, x: float, y: float, z: float) -> None:
    root = add_box(f"SM_Shelf_Wood_{index:02d}", (x, y, z + 1.0), (0.15, 0.5, 1.0), coll)
    for i in range(5):
        plank = add_box(f"SM_ShelfPlank_Wood_{index:02d}_{i + 1}", (x, y, z + 0.2 + i * 0.38), (0.14, 0.48, 0.02), coll)
        plank.parent = root


def create_crate(index: int, coll: bpy.types.Collection, x: float, y: float, z: float) -> None:
    crate = add_box(f"SM_Crate_Wood_{index:02d}", (x, y, z + 0.3), (0.3, 0.3, 0.3), coll)
    bevel = crate.modifiers.new("Bevel", "BEVEL")
    bevel.width = 0.01
    bevel.segments = 2


def create_pipe(index: int, coll: bpy.types.Collection, x: float, y: float, z: float, length: float) -> None:
    pipe = add_cylinder(
        f"SM_Pipe_Rust_{index:02d}",
        (x, y, z),
        radius=0.06,
        depth=length,
        coll=coll,
        rotation=(0.0, 1.5708, 0.0),
    )
    bends = random.randint(1, 2)
    for i in range(bends):
        bend = add_cylinder(
            f"SM_PipeJoint_Rust_{index:02d}_{i + 1}",
            (x + (i + 1) * 0.55, y, z),
            radius=0.08,
            depth=0.1,
            coll=coll,
        )
        bend.parent = pipe


def create_wall_plane(index: int, coll: bpy.types.Collection, x: float, y: float, z: float, sx: float, sy: float) -> None:
    bpy.ops.mesh.primitive_plane_add(size=1.0, location=(x, y, z), rotation=(1.5708, 0.0, 0.0))
    plane = bpy.context.active_object
    plane.name = f"SM_DecalWall_Stain_{index:02d}"
    plane.scale = (sx, sy, 1.0)
    plane["sf_export"] = True
    link_only_to_collection(plane, coll)


def main() -> None:
    random.seed(SEED)
    coll = get_or_create_collection(TARGET_COLLECTION)

    if CLEAR_EXISTING_GENERATED:
        clear_collection(coll)

    for i in range(1, 4):
        create_table(i, coll, x=-5.0 + i * 2.5, y=-2.5, z=0.0)

    for i in range(1, 3):
        create_shelf(i, coll, x=-6.0 + i * 5.5, y=3.0, z=0.0)

    for i in range(1, 7):
        create_crate(
            i,
            coll,
            x=random.uniform(-6.5, 6.5),
            y=random.uniform(-4.0, 4.0),
            z=0.0,
        )

    for i in range(1, 4):
        create_pipe(
            i,
            coll,
            x=-5.5 + i * 3.5,
            y=4.2,
            z=2.4 + random.uniform(-0.2, 0.2),
            length=3.6,
        )

    for i in range(1, 5):
        create_wall_plane(
            i,
            coll,
            x=random.uniform(-7.0, 7.0),
            y=4.8,
            z=random.uniform(0.8, 2.2),
            sx=random.uniform(0.3, 1.1),
            sy=random.uniform(0.2, 0.8),
        )

    print(f"[Shadow Fighter] Generated props in collection: {TARGET_COLLECTION}")


if __name__ == "__main__":
    main()
