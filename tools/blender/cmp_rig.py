import bpy, sys
A = r"C:\Users\USER\Documents\Mukyoung\MukyoungUnity\Assets\Characters"
for n in ["Hero", "PossBody"]:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=f"{A}\\{n}\\{n}.fbx")
    arm = next(o for o in bpy.context.scene.objects if o.type == 'ARMATURE')
    meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    print("RIG", n, "bones", len(arm.data.bones), "meshes", [(m.name, m.parent.name if m.parent else None, [md.type for md in m.modifiers]) for m in meshes], "armscale", tuple(round(x,3) for x in arm.scale), "armrot", tuple(round(x,3) for x in arm.rotation_euler))
    for b in ["mixamorig:LeftArm", "mixamorig:LeftForeArm", "mixamorig:LeftShoulder", "mixamorig:Spine2", "mixamorig:Head"]:
        bb = arm.data.bones.get(b)
        if not bb: print(" missing", b); continue
        M = arm.matrix_world @ bb.matrix_local
        print(" ", b, "head", tuple(round(x,3) for x in (arm.matrix_world @ bb.head_local)), "Y", tuple(round(x,2) for x in M.col[1][:3]), "X", tuple(round(x,2) for x in M.col[0][:3]))
    names = [b.name for b in arm.data.bones]
    print(" extra", [x for x in names if not x.startswith("mixamorig:")][:20])
