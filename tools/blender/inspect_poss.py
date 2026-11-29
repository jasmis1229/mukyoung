# 빙의체 몸통(FBX)과 머리(GLB)를 불러와 뼈·크기·방향을 출력하고 정면/옆 렌더
import bpy, mathutils, os, sys
OUT = r"C:\Users\USER\Documents\Mukyoung\blend_poss"
os.makedirs(OUT, exist_ok=True)
A = r"C:\Users\USER\Documents\Mukyoung\MukyoungUnity\Assets\Characters"
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=A + r"\PossBody\PossBody.fbx")
body = set(bpy.context.scene.objects)
bpy.ops.import_scene.gltf(filepath=A + r"\PossHead\PossHead.glb")
head = set(bpy.context.scene.objects) - body
def bb(objs):
    mn = mathutils.Vector((1e9,)*3); mx = -mn
    for o in objs:
        if o.type != 'MESH': continue
        for c in o.bound_box:
            w = o.matrix_world @ mathutils.Vector(c)
            mn = mathutils.Vector(map(min, mn, w)); mx = mathutils.Vector(map(max, mx, w))
    return mn, mx
for o in body: print("BODY", o.type, o.name, tuple(round(v,3) for v in o.scale), o.rotation_euler[:] , len(o.data.vertices) if o.type=='MESH' else '')
for o in head: print("HEAD", o.type, o.name, tuple(round(v,3) for v in o.scale), o.rotation_euler[:], len(o.data.vertices) if o.type=='MESH' else '')
print("BODY_BB", bb(body)); print("HEAD_BB", bb(head))
arm = next(o for o in body if o.type == 'ARMATURE')
for b in arm.data.bones:
    if any(k in b.name.lower() for k in ['head','neck','spine2','hips','shoulder']):
        print("BONE", b.name, tuple(round(v,3) for v in (arm.matrix_world @ b.head_local)), tuple(round(v,3) for v in (arm.matrix_world @ b.tail_local)))
# 머리 메쉬의 정면 방향 추정: 아래 55% 이하 제외, 가장 튀어나온 쪽
import numpy as np
for o in head:
    if o.type!='MESH': continue
    v = np.array([o.matrix_world @ x.co for x in o.data.vertices])
    c = v.mean(0); print("HEAD_CENTER", c.round(3), "ext x", v[:,0].min().round(3), v[:,0].max().round(3), "y", v[:,1].min().round(3), v[:,1].max().round(3))
# 렌더
sc = bpy.context.scene; sc.render.engine = 'BLENDER_WORKBENCH'; sc.render.resolution_x = 600; sc.render.resolution_y = 800
sc.display.shading.color_type = 'TEXTURE'; sc.display.shading.light = 'STUDIO'
mn, mx = bb(body | head); ctr = (mn + mx) / 2; h = (mx - mn).z
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
cam.data.type = 'ORTHO'; cam.data.ortho_scale = h * 1.15
for name, d in [("front", (0, -1, 0)), ("side", (1, 0, 0)), ("back", (0, 1, 0))]:
    dv = mathutils.Vector(d); cam.location = ctr + dv * h * 3
    cam.rotation_euler = (-dv).to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = os.path.join(OUT, f"v_{name}.png"); bpy.ops.render.render(write_still=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "inspect.blend"))
print("DONE")
