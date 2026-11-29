import bpy, sys
for f in sys.argv[sys.argv.index("--")+1:]:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=f)
    arm = [o for o in bpy.context.scene.objects if o.type=='ARMATURE']
    print("FILE", f, "bones", len(arm[0].data.bones) if arm else 0, [b.name for b in arm[0].data.bones][:8] if arm else '')
    print("ACTS", " | ".join(f"{a.name}:{int(a.frame_range[1]-a.frame_range[0])}" for a in bpy.data.actions))
