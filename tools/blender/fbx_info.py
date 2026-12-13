import bpy, sys
p = sys.argv[sys.argv.index('--') + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=p)
for a in bpy.data.actions: print('ACTION', a.name, a.frame_range[:])
for o in bpy.data.objects:
    if o.type == 'MESH': print('MESH', o.name, len(o.data.polygons), [round(x,2) for x in o.dimensions])
    if o.type == 'ARMATURE': print('ARM', o.name, len(o.data.bones), [b.name for b in o.data.bones][:8])
