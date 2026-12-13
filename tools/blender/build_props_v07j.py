# v0.7j: 임시 상자로 만들던 개척청 드론·자판기를 Blender에서 모델링 → GLB(텍스처 아틀라스 1장)
# 색은 아틀라스의 색 견본 칸에 UV를 모아 칠함(툰 셰이더 + 외곽선이 형태를 살림), 자판기 앞면은 진열창 그림
# 정면 = Blender -Y (유니티 +Z). 금속 0, 거칠기 1(아트 바이블 7장).
# 사용: blender --background --factory-startup --python build_props_v07j.py -- <텍스처폴더> <출력폴더> <렌더폴더>
import bpy, bmesh, sys, os, math
from mathutils import Vector

A = sys.argv[sys.argv.index('--') + 1:]
TEX, OUT, REN = A[0], A[1], A[2]
os.makedirs(OUT, exist_ok=True); os.makedirs(REN, exist_ok=True)

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)

def material(name, img_path):
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; bsdf = nt.nodes.get('Principled BSDF')
    tex = nt.nodes.new('ShaderNodeTexImage'); tex.image = bpy.data.images.load(img_path); tex.interpolation = 'Closest'
    nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
    bsdf.inputs['Metallic'].default_value = 0.0; bsdf.inputs['Roughness'].default_value = 1.0
    return m

def finish(ob, mat, bevel=0.0, seg=2, smooth_angle=35):
    """모디파이어 적용, 재질, 각도 기준 부드러운 음영"""
    if bevel > 0:
        md = ob.modifiers.new('bv', 'BEVEL'); md.width = bevel; md.segments = seg; md.limit_method = 'ANGLE'
    bpy.context.view_layer.objects.active = ob
    for md in list(ob.modifiers): bpy.ops.object.modifier_apply(modifier=md.name)
    ob.data.materials.clear(); ob.data.materials.append(mat)
    ob.data.shade_smooth(); ob.data.set_sharp_from_angle(angle=math.radians(smooth_angle))
    return ob

def uv_cell(ob, W, H, x, y, size, inset=0.3):
    """모든 UV를 아틀라스의 한 색 칸(px) 가운데로"""
    me = ob.data
    if not me.uv_layers: me.uv_layers.new(name='UVMap')
    uv = me.uv_layers.active.data
    cx, cy = (x + size / 2) / W, 1 - (y + size / 2) / H; r = size * (0.5 - inset) / W
    for i, l in enumerate(uv): l.uv = (cx + r * ((i % 3) - 1) * 0.3, cy + r * (((i // 3) % 3) - 1) * 0.3)

def add(kind, name, loc=(0, 0, 0), scale=(1, 1, 1), rot=(0, 0, 0), **kw):
    f = {'cube': bpy.ops.mesh.primitive_cube_add, 'cyl': bpy.ops.mesh.primitive_cylinder_add,
         'sph': bpy.ops.mesh.primitive_uv_sphere_add, 'torus': bpy.ops.mesh.primitive_torus_add}[kind]
    f(location=loc, rotation=rot, **kw)
    ob = bpy.context.active_object; ob.name = name; ob.scale = scale
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    return ob

def tris(objs): return sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in objs if o.type == 'MESH')

def export(name, objs):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    p = os.path.join(OUT, name + '.glb')
    bpy.ops.export_scene.gltf(filepath=p, export_format='GLB', use_selection=True, export_materials='EXPORT',
                              export_image_format='AUTO', export_texcoords=True, export_normals=True,
                              export_tangents=False, export_animations=False, export_yup=True, export_apply=True)
    print('EXPORT', name, 'tris', tris(objs), 'bytes', os.path.getsize(p))

def render(name, objs, views):
    sc = bpy.context.scene; sc.render.engine = 'BLENDER_WORKBENCH'
    sh = sc.display.shading; sh.light = 'STUDIO'; sh.color_type = 'TEXTURE'; sh.show_object_outline = True
    sc.render.resolution_x = 900; sc.render.resolution_y = 900
    lo = Vector((1e9,) * 3); hi = Vector((-1e9,) * 3)
    for o in objs:
        for c in o.bound_box:
            w = o.matrix_world @ Vector(c); lo = Vector(map(min, lo, w)); hi = Vector(map(max, hi, w))
    ctr = (lo + hi) / 2; span = (hi - lo).length
    cd = bpy.data.cameras.new('c'); cd.type = 'ORTHO'; cd.ortho_scale = span * 1.05
    cam = bpy.data.objects.new('c', cd); sc.collection.objects.link(cam); sc.camera = cam
    for tag, (az, el) in views.items():
        a, e = math.radians(az), math.radians(el)
        d = Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e)))
        cam.location = ctr + d * span * 3; cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler(); cd.clip_end = span * 10
        sc.render.filepath = os.path.join(REN, f'{name}_{tag}.png'); bpy.ops.render.render(write_still=True)

# =============== 드론 ===============
reset()
mat = material('M_kr_drone', os.path.join(TEX, 'drone_atlas.png'))
C = lambda ob, i: uv_cell(ob, 256, 256, (i % 4) * 64, (i // 4) * 64, 64)
LIGHT, DARK, ORANGE, LENS, SPOT, RED, MID, NAVY = range(8)
parts = []
b = add('cube', 'Body', (0, 0, 0), (0.30, 0.36, 0.085)); C(b, LIGHT); parts.append(finish(b, mat, 0.03, 3))
t = add('cube', 'Top', (0, 0.02, 0.085), (0.20, 0.25, 0.03)); C(t, DARK); parts.append(finish(t, mat, 0.015, 2))
s = add('cube', 'Stripe', (0, -0.36, 0.0), (0.24, 0.012, 0.03)); C(s, ORANGE); parts.append(finish(s, mat, 0.005, 1))
nose = add('cube', 'Nose', (0, -0.33, -0.02), (0.12, 0.05, 0.05)); C(nose, DARK); parts.append(finish(nose, mat, 0.015, 2))
for k, (sx, sy) in enumerate([(1, 1), (-1, 1), (1, -1), (-1, -1)]):
    mx, my = sx * 0.52, sy * 0.52
    ang = math.atan2(my, mx); L = math.hypot(mx, my) - 0.18
    arm = add('cube', f'Arm_{k}', (math.cos(ang) * (0.18 + L / 2), math.sin(ang) * (0.18 + L / 2), 0.01), (L / 2, 0.028, 0.022), (0, 0, ang))
    C(arm, DARK); parts.append(finish(arm, mat, 0.01, 1))
    mot = add('cyl', f'Motor_{k}', (mx, my, 0.03), (0.055, 0.055, 0.045), vertices=16); C(mot, MID); parts.append(finish(mot, mat, 0.008, 1))
    g = add('torus', f'Guard_{k}', (mx, my, 0.04), (1, 1, 1), major_radius=0.23, minor_radius=0.014, major_segments=32, minor_segments=6)
    C(g, ORANGE if k < 2 else LIGHT); parts.append(finish(g, mat))
    # 프로펠러: 원점이 모터 중심이어야 유니티에서 그 자리에서 돎
    pr = add('cube', f'Prop_{k}', (0, 0, 0), (0.20, 0.022, 0.004)); C(pr, DARK); finish(pr, mat, 0.003, 1)
    pr.location = (mx, my, 0.085); parts.append(pr)
    hub = add('cyl', f'Hub_{k}', (mx, my, 0.08), (0.02, 0.02, 0.012), vertices=10); C(hub, LIGHT); parts.append(finish(hub, mat))
gim = add('sph', 'Gimbal', (0, -0.16, -0.12), (0.075, 0.075, 0.075), segments=16, ring_count=8); C(gim, DARK); parts.append(finish(gim, mat))
lens = add('cyl', 'Lens', (0, -0.225, -0.125), (0.035, 0.035, 0.02), (math.radians(90), 0, 0), vertices=14); C(lens, LENS); parts.append(finish(lens, mat))
spot = add('cyl', 'Spot', (0, 0.12, -0.095), (0.09, 0.09, 0.025), vertices=20); C(spot, MID); parts.append(finish(spot, mat, 0.008, 1))
spl = add('cyl', 'SpotLens', (0, 0.12, -0.122), (0.072, 0.072, 0.004), vertices=20); C(spl, SPOT); parts.append(finish(spl, mat))
led = add('sph', 'Led', (0, -0.36, 0.05), (0.022, 0.022, 0.022), segments=10, ring_count=6); C(led, RED); parts.append(finish(led, mat))
for sx in (1, -1):   # 착륙 다리
    sk = add('cube', f'Skid_{sx}', (sx * 0.2, 0, -0.2), (0.015, 0.3, 0.015)); C(sk, DARK); parts.append(finish(sk, mat, 0.006, 1))
    for sy in (1, -1):
        lg = add('cube', f'Leg_{sx}_{sy}', (sx * 0.18, sy * 0.16, -0.14), (0.012, 0.012, 0.065), (0, sx * math.radians(-18), 0)); C(lg, DARK); parts.append(finish(lg, mat, 0.004, 1))
export('kr_drone', parts)
render('kr_drone', parts, {'front': (0, 12), 'q': (40, 28), 'under': (20, -40), 'back': (180, 20)})

# =============== 자판기 ===============
reset()
mat = material('M_kr_vending', os.path.join(TEX, 'vending_atlas.png'))
VW, VH = 1024, 1024
Cv = lambda ob, i: uv_cell(ob, VW, VH, (i % 4) * 128, (i // 4) * 128, 128)
WHITE, NAVYV, BLACK, GREY, LGREY, REDV, CREAM, DGREY = range(8)
W, D, H = 1.0, 0.72, 1.85   # 폭(x)·깊이(y)·높이(z)
parts = []
body = add('cube', 'Body', (0, 0, H / 2 + 0.05), (W / 2, D / 2, H / 2)); Cv(body, NAVYV); parts.append(finish(body, mat, 0.02, 2))
frame = add('cube', 'Frame', (0, -D / 2 - 0.015, H / 2 + 0.05), (W / 2 - 0.02, 0.02, H / 2 - 0.02)); Cv(frame, WHITE); parts.append(finish(frame, mat, 0.012, 2))
base = add('cube', 'Base', (0, 0.02, 0.025), (W / 2 - 0.03, D / 2 - 0.03, 0.025)); Cv(base, BLACK); parts.append(finish(base, mat))
roof = add('cube', 'Roof', (0, -0.03, H + 0.07), (W / 2 + 0.02, D / 2 + 0.05, 0.025)); Cv(roof, WHITE); parts.append(finish(roof, mat, 0.01, 1))

def panel(name, x0, z0, x1, z1, y, px):
    """앞면 그림 판: px = (u0,v0,u1,v1) 픽셀(위→아래)"""
    bm = bmesh.new(); vs = [bm.verts.new(v) for v in [(x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1)]]
    f = bm.faces.new(vs); uvl = bm.loops.layers.uv.new('UVMap')
    u0, v0, u1, v1 = px[0] / VW, 1 - px[3] / VH, px[2] / VW, 1 - px[1] / VH
    for lp, uv in zip(f.loops, [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]): lp[uvl].uv = uv
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
    ob.data.materials.append(mat); ob.data.shade_flat()
    return ob

fy = -D / 2 - 0.04   # 앞면보다 살짝 앞
parts.append(panel('Display', -0.42, 0.78, 0.42, 1.83, fy, (518, 6, 1018, 634)))
parts.append(panel('Header', -0.42, 1.84, 0.42, 1.92, fy, (512, 640, 1024, 768)))
parts.append(panel('Lower', -0.42, 0.12, 0.42, 0.74, fy, (512, 768, 1024, 1024)))
# 진열창 테두리(입체감): 위·아래·좌·우 얇은 틀
for n, loc, sc in [('RimT', (0, fy - 0.02, 1.84), (0.44, 0.02, 0.012)), ('RimB', (0, fy - 0.02, 0.77), (0.44, 0.02, 0.012)),
                   ('RimL', (-0.43, fy - 0.02, 1.3), (0.012, 0.02, 0.54)), ('RimR', (0.43, fy - 0.02, 1.3), (0.012, 0.02, 0.54))]:
    r = add('cube', n, loc, sc); Cv(r, LGREY); parts.append(finish(r, mat, 0.004, 1))
# 꺼내는 곳 덮개(살짝 튀어나온 판)
flap = add('cube', 'Flap', (-0.12, fy - 0.025, 0.36), (0.25, 0.02, 0.1), (math.radians(-8), 0, 0)); Cv(flap, DGREY); parts.append(finish(flap, mat, 0.006, 1))
# 옆면 통풍구 줄
for sx in (1, -1):
    for k in range(5):
        v = add('cube', f'Vent_{sx}_{k}', (sx * (W / 2 + 0.005), 0.12, 0.25 + k * 0.05), (0.006, 0.18, 0.008)); Cv(v, BLACK); parts.append(finish(v, mat))
export('kr_vending', parts)
render('kr_vending', parts, {'front': (0, 6), 'q': (35, 15), 'side': (90, 10)})
print('DONE')
