import bpy, sys
argv = sys.argv[sys.argv.index("--") + 1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=argv[0])
for a in bpy.data.actions:
    try: n = len(a.fcurves)
    except Exception: n = sum(len(cb.fcurves) for l in a.layers for s in l.strips for cb in s.channelbags)
    print("ACTION", a.name, tuple(a.frame_range), "fcurves", n)
arm = next(o for o in bpy.context.scene.objects if o.type == 'ARMATURE')
sc = bpy.context.scene
for f in (0, 20, 50):
    sc.frame_set(f); p = arm.pose.bones.get("mixamorig:RightForeArm")
    print("FRAME", f, tuple(round(x, 3) for x in p.matrix.translation), tuple(round(x,3) for x in p.rotation_quaternion))
