# v0.9b: 일반 이형 '게딱지' — 녹슨 등껍질 갑각류(앞은 단단, 뒤가 약점). 다리·집게는 따로(원점=관절) → 유니티에서 코드로 움직임
# v0.8c: 오픈월드 그레이박스 상자를 대신할 단순 소품(Blender 헤드리스)
# - 컨테이너 3색(12×2.6×2.5m, 골판 리브·문짝·잠금 막대), 항구 갠트리 크레인(노란 트러스), 해변 파라솔 2색, 기지 콘크리트 방벽(청록 띠)
# - 색은 아틀라스 칸에 UV를 모음(v0.7j 방식). 정면 = -Y(유니티 +Z), 원점 = 바닥 중앙, 단위 m, 금속 0
# 사용: blender --background --factory-startup --python build_port_props_v08c.py -- <출력폴더> <렌더폴더>
import bpy, bmesh, sys, os, math
from mathutils import Vector, Matrix

A = sys.argv[sys.argv.index('--') + 1:]
OUT, REN = A[0], A[1]
os.makedirs(OUT, exist_ok=True); os.makedirs(REN, exist_ok=True)

PAL = {  # sRGB
    'c_red': (0.66, 0.24, 0.18), 'c_blue': (0.20, 0.38, 0.58), 'c_green': (0.26, 0.50, 0.38), 'c_dark': (0.16, 0.16, 0.18),
    'rust': (0.48, 0.30, 0.20), 'yellow': (0.92, 0.70, 0.18), 'steel': (0.42, 0.44, 0.46), 'white': (0.92, 0.92, 0.90),
    'p_red': (0.86, 0.30, 0.26), 'p_teal': (0.24, 0.66, 0.66), 'p_cream': (0.96, 0.90, 0.74), 'wood': (0.55, 0.40, 0.26),
    'concrete': (0.66, 0.65, 0.62), 'concrete_d': (0.50, 0.50, 0.49), 'teal': (0.18, 0.56, 0.56), 'black': (0.10, 0.10, 0.10),
    'shell': (0.50, 0.24, 0.16), 'shell_d': (0.30, 0.14, 0.11), 'belly': (0.84, 0.70, 0.52), 'crimson': (0.95, 0.16, 0.26), 'barn': (0.72, 0.70, 0.62), 'leg': (0.58, 0.30, 0.19),
}
NAMES = list(PAL.keys()); CELL = 16; AW = CELL * 4; AH = CELL * ((len(NAMES) + 3) // 4)

def atlas():
    img = bpy.data.images.new('crab_atlas', AW, AH, alpha=False)
    px = [0.0] * (AW * AH * 4)
    for i, n in enumerate(NAMES):
        cx, cy = (i % 4) * CELL, (i // 4) * CELL; c = PAL[n]
        for y in range(cy, cy + CELL):
            for x in range(cx, cx + CELL):
                k = (y * AW + x) * 4; px[k:k + 4] = [c[0], c[1], c[2], 1]
    img.pixels = px
    p = os.path.join(OUT, 'crab_atlas.png'); img.filepath_raw = p; img.file_format = 'PNG'; img.save(); return p

def uvc(n):
    i = NAMES.index(n); return (((i % 4) + 0.5) * CELL / AW, ((i // 4) + 0.5) * CELL / AH)

class B:
    def __init__(s): s.bm = bmesh.new(); s.uvs = []
    def box(s, c, size, col, rot=0.0, rx=0.0):
        M = Matrix.Translation(Vector(c)) @ Matrix.Rotation(rot, 4, 'Z') @ Matrix.Rotation(rx, 4, 'X') @ Matrix.Diagonal((size[0], size[1], size[2], 1))
        r = bmesh.ops.create_cube(s.bm, size=1.0, matrix=M)
        s.uvs.append((set(f for v in r['verts'] for f in v.link_faces), col))
    def cyl(s, c, r, h, col, seg=12, r2=None):
        M = Matrix.Translation(Vector(c) + Vector((0, 0, h / 2)))
        res = bmesh.ops.create_cone(s.bm, cap_ends=True, segments=seg, radius1=r, radius2=r if r2 is None else r2, depth=h, matrix=M)
        s.uvs.append((set(f for v in res['verts'] for f in v.link_faces), col))
    def beam(s, p0, p1, w, col):
        p0, p1 = Vector(p0), Vector(p1); d = p1 - p0
        rot = Vector((0, 0, 1)).rotation_difference(d.normalized()).to_matrix().to_4x4()
        M = Matrix.Translation((p0 + p1) / 2) @ rot @ Matrix.Diagonal((w, w, d.length, 1))
        r = bmesh.ops.create_cube(s.bm, size=1.0, matrix=M)
        s.uvs.append((set(f for v in r['verts'] for f in v.link_faces), col))
    def build(s, name, mat):
        uvl = s.bm.loops.layers.uv.new('UVMap')
        for faces, col in s.uvs:
            u = uvc(col)
            for f in faces:
                for l in f.loops: l[uvl].uv = u
        me = bpy.data.meshes.new(name); s.bm.to_mesh(me); s.bm.free()
        for p in me.polygons: p.use_smooth = False
        me.materials.append(mat)
        ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob); return ob

def material(p):
    m = bpy.data.materials.new('M_crab'); m.use_nodes = True; nt = m.node_tree; b = nt.nodes.get('Principled BSDF')
    t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(p); t.interpolation = 'Closest'
    nt.links.new(t.outputs['Color'], b.inputs['Base Color']); b.inputs['Metallic'].default_value = 0; b.inputs['Roughness'].default_value = 1
    return m


import random
from mathutils import noise
rnd = random.Random(7)

def colorize(bm, uvl, fn):
    for f in bm.faces:
        u = uvc(fn(f))
        for l in f.loops: l[uvl].uv = u

def mk(name, bm, mat, origin, parent, smooth=True):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for p in me.polygons: p.use_smooth = smooth
    me.materials.append(mat)
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
    ob.location = origin
    if parent: ob.parent = parent
    return ob

def shell_body(mat, root):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=28, v_segments=16, radius=1.0)
    for v in bm.verts:
        x, y, z = v.co
        z = z * (0.55 if z > 0 else 0.32)
        y = y * 0.78
        # 앞(-Y) 가장자리를 톱니처럼, 위는 울퉁불퉁
        n = noise.noise(Vector((x * 2.3, y * 2.3, z * 2.3)))
        s = 1 + 0.07 * n
        if z > 0: z += 0.06 * max(0, noise.noise(Vector((x * 5, y * 5, 3))))
        v.co = Vector((x * s, y * s, z * s + 0.62))
    uvl = bm.loops.layers.uv.new('UVMap')
    def col(f):
        c = f.calc_center_median(); nz = f.normal.z
        if c.z < 0.55: return 'belly'
        if nz > 0.5 and noise.noise(c * 3.1) > 0.45: return 'crimson'   # 침식 균열
        if nz > 0.3 and noise.noise(c * 4.7 + Vector((9, 0, 0))) > 0.3: return 'barn'   # 따개비
        return 'shell' if noise.noise(c * 2.0) > -0.15 else 'shell_d'
    colorize(bm, uvl, col)
    ob = mk('Body', bm, mat, (0, 0, 0), root)
    # 등 가시(녹슨 쇠 조각 느낌)
    for i in range(9):
        a = rnd.uniform(0, 6.28); r = rnd.uniform(0.15, 0.7)
        p = Vector((math.cos(a) * r, math.sin(a) * r * 0.75, 0))
        p.z = 0.62 + 0.55 * math.sqrt(max(0, 1 - (p.x ** 2 + (p.y / 0.78) ** 2))) - 0.04
        bm2 = bmesh.new()
        M = Matrix.Translation(p) @ Matrix.Rotation(rnd.uniform(-0.4, 0.4), 4, 'X') @ Matrix.Rotation(rnd.uniform(-0.4, 0.4), 4, 'Y') @ Matrix.Translation((0, 0, 0.14))
        bmesh.ops.create_cone(bm2, cap_ends=True, segments=5, radius1=0.08, radius2=0.0, depth=0.28 + rnd.uniform(0, 0.15), matrix=M)
        uvl2 = bm2.loops.layers.uv.new('UVMap'); colorize(bm2, uvl2, lambda f: 'crimson' if i % 3 == 0 else 'shell_d')
        mk(f'Spike{i}', bm2, mat, (0, 0, 0), ob, smooth=False)
    # 눈자루
    for sx in (-1, 1):
        bm3 = bmesh.new()
        bmesh.ops.create_cone(bm3, cap_ends=True, segments=6, radius1=0.05, radius2=0.04, depth=0.22, matrix=Matrix.Translation((sx * 0.22, -0.68, 1.05)))
        bmesh.ops.create_uvsphere(bm3, u_segments=8, v_segments=6, radius=0.075, matrix=Matrix.Translation((sx * 0.22, -0.68, 1.18)))
        uvl3 = bm3.loops.layers.uv.new('UVMap'); colorize(bm3, uvl3, lambda f: 'crimson' if f.calc_center_median().z > 1.14 else 'leg')
        mk(f'Eye{"L" if sx < 0 else "R"}', bm3, mat, (0, 0, 0), ob)
    return ob

def leg(name, mat, root, hip, side, fwd):
    # 관절(원점) = hip. 두 마디: 바깥 위로 → 아래로 꺾여 땅에 닿음
    bm = bmesh.new()
    out = Vector((side * 0.62, fwd * 0.12, 0.28)); tip = Vector((side * 1.05, fwd * 0.25, -0.62))
    def seg(p0, p1, w0, w1):
        d = p1 - p0; rot = Vector((0, 0, 1)).rotation_difference(d.normalized()).to_matrix().to_4x4()
        M = Matrix.Translation((p0 + p1) / 2) @ rot
        bmesh.ops.create_cone(bm, cap_ends=True, segments=6, radius1=w0, radius2=w1, depth=d.length, matrix=M)
    seg(Vector((0, 0, 0)), out, 0.085, 0.07); seg(out, tip, 0.07, 0.02)
    bmesh.ops.create_uvsphere(bm, u_segments=6, v_segments=4, radius=0.08, matrix=Matrix.Translation(out))
    uvl = bm.loops.layers.uv.new('UVMap'); colorize(bm, uvl, lambda f: 'shell_d' if f.calc_center_median().z > 0.1 else 'leg')
    return mk(name, bm, mat, hip, root, smooth=True)

def claw(name, mat, root, side):
    # 큰 집게(어깨 원점): 팔 + 손바닥 + 위 집게(움직이는 손가락은 따로)
    sh = Vector((side * 0.55, -0.55, 0.7))
    bm = bmesh.new()
    arm1 = Vector((side * 0.35, -0.35, -0.05)); hand = Vector((side * 0.45, -0.85, 0.0))
    for p0, p1, w in ((Vector((0, 0, 0)), arm1, 0.11), (arm1, hand, 0.1)):
        d = p1 - p0; rot = Vector((0, 0, 1)).rotation_difference(d.normalized()).to_matrix().to_4x4()
        bmesh.ops.create_cone(bm, cap_ends=True, segments=7, radius1=w, radius2=w * 0.85, depth=d.length, matrix=Matrix.Translation((p0 + p1) / 2) @ rot)
    bmesh.ops.create_uvsphere(bm, u_segments=10, v_segments=8, radius=1.0, matrix=Matrix.Translation(hand + Vector((0, -0.22, 0))) @ Matrix.Diagonal((0.22, 0.36, 0.2, 1)))
    # 아래 고정 집게 끝
    bmesh.ops.create_cone(bm, cap_ends=True, segments=6, radius1=0.09, radius2=0.0, depth=0.42, matrix=Matrix.Translation(hand + Vector((0, -0.7, -0.08))) @ Matrix.Rotation(math.radians(90), 4, 'X'))
    uvl = bm.loops.layers.uv.new('UVMap'); colorize(bm, uvl, lambda f: 'crimson' if f.calc_center_median().y < hand.y - 0.6 else ('shell' if f.normal.z > 0 else 'shell_d'))
    ob = mk(name, bm, mat, sh, root)
    # 움직이는 위 집게(원점 = 손바닥 앞쪽 관절)
    bm2 = bmesh.new()
    bmesh.ops.create_cone(bm2, cap_ends=True, segments=6, radius1=0.08, radius2=0.0, depth=0.5, matrix=Matrix.Translation((0, -0.25, 0)) @ Matrix.Rotation(math.radians(90), 4, 'X'))
    uvl2 = bm2.loops.layers.uv.new('UVMap'); colorize(bm2, uvl2, lambda f: 'crimson' if f.calc_center_median().y < -0.3 else 'shell')
    mk(name + 'Pin', bm2, mat, hand + Vector((0, -0.45, 0.1)), ob)
    return ob

def export_all(root, name):
    bpy.ops.object.select_all(action='DESELECT')
    for o in bpy.context.scene.objects: o.select_set(True)
    p = os.path.join(OUT, name + '.glb')
    bpy.ops.export_scene.gltf(filepath=p, export_format='GLB', use_selection=True, export_apply=True, export_yup=True)
    tris = sum(len(o.data.polygons) for o in bpy.context.scene.objects if o.type == 'MESH')
    print('EXPORT', name, 'objs', len([o for o in bpy.context.scene.objects if o.type == 'MESH']), 'faces', tris, 'bytes', os.path.getsize(p))

def render(name):
    sc = bpy.context.scene; sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'TEXTURE'
    sc.render.resolution_x = sc.render.resolution_y = 600; sc.view_settings.view_transform = 'Standard'
    cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); sc.collection.objects.link(cam); sc.camera = cam
    for i, (az, el) in enumerate(((-35, 25), (150, 30))):
        a, e = math.radians(az), math.radians(el); d = 5.2
        cam.location = (d * math.sin(a) * math.cos(e), -d * math.cos(a) * math.cos(e), 0.6 + d * math.sin(e))
        cam.rotation_euler = (Vector((0, 0, 0.5)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = os.path.join(REN, f'{name}_{i}.png'); bpy.ops.render.render(write_still=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
mat = material(atlas())
root = bpy.data.objects.new('Crab', None); bpy.context.scene.collection.objects.link(root)
shell_body(mat, root)
k = 0
for side in (-1, 1):
    for j, fwd in enumerate((-0.35, 0.0, 0.35)):
        leg(f'Leg{"L" if side < 0 else "R"}{j}', mat, root, (side * 0.75, fwd * 1.1 + 0.05, 0.55), side, fwd)
for side in (-1, 1): claw(f'Claw{"L" if side < 0 else "R"}', mat, root, side)
export_all(root, 'kr_crab')
render('kr_crab')
print('CRAB_DONE')
