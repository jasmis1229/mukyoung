# GLB 앞면 확인: Blender -Y(= 유니티 +Z, glTF +Z)에서 본 모습과 위에서 본 모습, 치수 출력
# 사용: blender --background --factory-startup --python check_glb_front.py -- <출력폴더> <glb...>
import bpy, sys, os, math
from mathutils import Vector
A = sys.argv[sys.argv.index('--') + 1:]
OUT = A[0]; os.makedirs(OUT, exist_ok=True)
for p in A[1:]:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=p)
    obs = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    lo = Vector((1e9,) * 3); hi = Vector((-1e9,) * 3)
    for o in obs:
        for c in o.bound_box:
            w = o.matrix_world @ Vector(c); lo = Vector(map(min, lo, w)); hi = Vector(map(max, hi, w))
    size = hi - lo; ctr = (lo + hi) / 2
    tris = sum(sum(len(f.vertices) - 2 for f in o.data.polygons) for o in obs)
    print('GLB', os.path.basename(p), 'size', [round(v, 3) for v in size], 'tris', tris)
    sc = bpy.context.scene; sc.render.engine = 'BLENDER_WORKBENCH'
    sc.display.shading.light = 'FLAT'; sc.display.shading.color_type = 'TEXTURE'
    sc.render.resolution_x = 400; sc.render.resolution_y = 400
    cd = bpy.data.cameras.new('c'); cd.type = 'ORTHO'; cd.ortho_scale = max(size) * 1.2
    cam = bpy.data.objects.new('c', cd); sc.collection.objects.link(cam); sc.camera = cam
    for tag, d in {'front': Vector((0, -1, 0.15)), 'top': Vector((0.001, -0.001, 1))}.items():
        d.normalize(); cam.location = ctr + d * max(size) * 4
        cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler(); cd.clip_end = max(size) * 20
        sc.render.filepath = os.path.join(OUT, os.path.basename(p)[:-4] + '_' + tag + '.png'); bpy.ops.render.render(write_still=True)
