# Tripo로 만든 한국풍 소품(GLB, 20~30만 면)을 게임용으로 줄인다: 면 수 목표치까지 Decimate, 바닥 중앙 원점, 텍스처 유지.
import bpy, sys, os, math, mathutils
args = sys.argv[sys.argv.index("--") + 1:]
src_dir, dst_dir = args[0], args[1]
TARGET = {"kr_pole": 12000, "kr_pocha": 20000, "kr_scooter": 15000, "kr_aircon": 12000, "kr_trash": 12000}
os.makedirs(dst_dir, exist_ok=True)
for name, tgt in TARGET.items():
    src = os.path.join(src_dir, name + ".glb")
    if not os.path.exists(src): print("MISSING", name); continue
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=src)
    meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    for o in meshes:
        mw = o.matrix_world.copy(); o.parent = None; o.matrix_world = mw
    for o in [o for o in bpy.context.scene.objects if o.type != 'MESH']: bpy.data.objects.remove(o)
    bpy.ops.object.select_all(action='SELECT'); bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1: bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    f0 = len(ob.data.polygons)
    m = ob.modifiers.new("dec", 'DECIMATE'); m.ratio = min(1.0, tgt / max(f0, 1)); m.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier="dec")
    # 원점: 바닥 중앙
    vs = [ob.matrix_world @ v.co for v in ob.data.vertices]
    mn = mathutils.Vector((min(v.x for v in vs), min(v.y for v in vs), min(v.z for v in vs)))
    mx = mathutils.Vector((max(v.x for v in vs), max(v.y for v in vs), max(v.z for v in vs)))
    off = mathutils.Vector(((mn.x + mx.x) / 2, (mn.y + mx.y) / 2, mn.z))
    ob.data.transform(mathutils.Matrix.Translation(-off)); ob.location = (0, 0, 0)
    out = os.path.join(dst_dir, name + ".glb")
    bpy.ops.export_scene.gltf(filepath=out, export_format='GLB', use_selection=False, export_image_format='JPEG', export_jpeg_quality=88)
    print(f"PROP {name} faces {f0} -> {len(ob.data.polygons)} size {tuple(round(x,2) for x in (mx-mn))} {os.path.getsize(out)//1024}KB")
print("DONE")
