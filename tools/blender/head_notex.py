import bpy, sys, os
src, dst = sys.argv[sys.argv.index("--")+1:][:2]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=src)
for o in bpy.context.scene.objects:
    if o.type == 'MESH': o.data.materials.clear()
bpy.ops.export_scene.gltf(filepath=dst, export_format='GLB', export_materials='NONE')
print("OUT", os.path.getsize(dst))
