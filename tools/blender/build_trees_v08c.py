# v0.8c: 오픈월드 나무·덤불(툰용) — Blender 헤드리스 생성
# - 소나무(해송) 2종, 둥근 활엽수(느티나무풍) 2종, 덤불 2종, 침식 고목 1종
# - 잎 덩어리는 '덩어리 중심에서 바깥으로 향하는 법선'(custom normal)을 넣어 툰 음영이 구름처럼 부드럽게 나뉘게(스타일라이즈드 나무에서 흔히 쓰는 방법)
# - 색은 아틀라스 한 장: 칸마다 세로 그러데이션(아래 어둡고 위 밝음) — 잎 정점의 UV.y = 덩어리 안 높이
# - 정면 = -Y(유니티 +Z), 원점 = 뿌리 바닥 중앙, 단위 m, 금속 0
# 사용: blender --background --factory-startup --python build_trees_v08c.py -- <출력폴더> <렌더폴더>
import bpy, bmesh, sys, os, math, random
from mathutils import Vector, Matrix, noise

A = sys.argv[sys.argv.index('--') + 1:]
OUT, REN = A[0], A[1]
os.makedirs(OUT, exist_ok=True); os.makedirs(REN, exist_ok=True)

# ---------- 아틀라스(128×256): 열 16px씩 ----------
COLS = {  # 이름: (아래색, 위색) sRGB 0~1
    'bark':   ((0.30, 0.22, 0.17), (0.46, 0.34, 0.25)),
    'pinebark': ((0.36, 0.20, 0.15), (0.62, 0.36, 0.24)),
    'pine':   ((0.10, 0.24, 0.16), (0.36, 0.55, 0.30)),
    'broad':  ((0.17, 0.33, 0.12), (0.58, 0.74, 0.32)),
    'broad2': ((0.22, 0.34, 0.12), (0.6, 0.7, 0.3)),
    'bush':   ((0.14, 0.28, 0.12), (0.46, 0.64, 0.28)),
    'dead':   ((0.10, 0.05, 0.07), (0.32, 0.12, 0.15)),
    'deadglow': ((0.55, 0.10, 0.16), (0.85, 0.22, 0.28)),
}
NAMES = list(COLS.keys()); AW, AH = 128, 256; CW = AW // 8
def make_atlas():
    img = bpy.data.images.new('tree_atlas', AW, AH, alpha=False)
    px = [0.0] * (AW * AH * 4)
    def lin(c): return [((x + 0.055) / 1.055) ** 2.4 if x > 0.04045 else x / 12.92 for x in c]
    for ci, n in enumerate(NAMES):
        lo, hi = COLS[n]
        for y in range(AH):
            t = y / (AH - 1); t = t * t * (3 - 2 * t)
            c = [lo[k] + (hi[k] - lo[k]) * t for k in range(3)]
            for x in range(ci * CW, (ci + 1) * CW):
                i = (y * AW + x) * 4; px[i:i + 4] = [c[0], c[1], c[2], 1.0]
    img.pixels = px   # Blender 이미지 픽셀은 sRGB 이미지면 그대로 저장
    p = os.path.join(OUT, 'tree_atlas.png'); img.filepath_raw = p; img.file_format = 'PNG'; img.save()
    return p

def ucell(name): return (NAMES.index(name) * CW + CW / 2) / AW

class TB:
    def __init__(s):
        s.bm = bmesh.new(); s.nrm = {}; s.uv = {}
    def _add(s, geom_verts, nfun, u, vfun):
        s.bm.verts.index_update()   # BMVert 파이썬 객체는 매번 새로 만들어져 키로 못 씀 → 번호로
        for v in geom_verts:
            s.nrm[v.index] = nfun(v.co); s.uv[v.index] = (u, vfun(v.co))
    def limb(s, p0, p1, r0, r1, col='bark', seg=7):
        d = p1 - p0; L = d.length
        rot = Vector((0, 0, 1)).rotation_difference(d.normalized()).to_matrix().to_4x4()
        M = Matrix.Translation((p0 + p1) / 2) @ rot
        r = bmesh.ops.create_cone(s.bm, cap_ends=False, cap_tris=False, segments=seg, radius1=r0, radius2=r1, depth=L, matrix=M)
        axis = d.normalized()
        def nf(co):
            q = co - p0; q = q - axis * q.dot(axis); return q.normalized() if q.length > 1e-6 else Vector((0, 0, 1))
        s._add(r['verts'], nf, ucell(col), lambda co: 0.25 + 0.5 * max(0, min(1, (co - p0).dot(axis) / L)))
    def blob(s, c, rx, ry, rz, col, sub=2, lump=0.06, seed=0, flat_bottom=0.0):
        M = Matrix.Translation(c) @ Matrix.Diagonal((rx, ry, rz, 1))
        r = bmesh.ops.create_icosphere(s.bm, subdivisions=sub, radius=1.0, matrix=M)
        vs = r['verts']
        for v in vs:
            q = v.co - c
            n = noise.noise(Vector((v.co.x * 0.9 + seed * 7.1, v.co.y * 0.9, v.co.z * 0.9))) * 0.6 + noise.noise(v.co * 2.3) * 0.4
            v.co = c + q * (1 + lump * n)
            if flat_bottom > 0 and v.co.z < c.z - rz * flat_bottom: v.co.z = c.z - rz * flat_bottom + (v.co.z - (c.z - rz * flat_bottom)) * 0.25
        zmin = min(v.co.z for v in vs); zmax = max(v.co.z for v in vs)
        def nf(co):
            q = co - c; q = Vector((q.x / rx, q.y / ry, q.z / rz * 0.85 + 0.15)); return q.normalized()
        s._add(vs, nf, ucell(col), lambda co: 0.06 + 0.9 * (co.z - zmin) / max(zmax - zmin, 1e-3))
    def build(s, name, mat):
        me = bpy.data.meshes.new(name)
        uvl = s.bm.loops.layers.uv.new('UVMap')
        for f in s.bm.faces:
            for l in f.loops: l[uvl].uv = s.uv[l.vert.index]
        s.bm.verts.index_update()
        nl = [None] * len(s.bm.verts)
        for v in s.bm.verts: nl[v.index] = s.nrm[v.index]
        s.bm.to_mesh(me); s.bm.free()
        me.shade_smooth()
        me.normals_split_custom_set_from_vertices([tuple(n) for n in nl])
        me.materials.append(mat)
        ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
        return ob

def material(atlas):
    m = bpy.data.materials.new('M_tree'); m.use_nodes = True
    nt = m.node_tree; b = nt.nodes.get('Principled BSDF')
    t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(atlas); t.interpolation = 'Linear'
    nt.links.new(t.outputs['Color'], b.inputs['Base Color'])
    b.inputs['Metallic'].default_value = 0; b.inputs['Roughness'].default_value = 1
    return m

def tris(o): return sum(len(p.vertices) - 2 for p in o.data.polygons)

def export(ob):
    bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True); bpy.context.view_layer.objects.active = ob
    p = os.path.join(OUT, ob.name + '.glb')
    bpy.ops.export_scene.gltf(filepath=p, export_format='GLB', use_selection=True, export_materials='EXPORT', export_texcoords=True,
                              export_normals=True, export_tangents=False, export_animations=False, export_yup=True, export_apply=True)
    print('EXPORT', ob.name, 'tris', tris(ob), 'h', round(ob.dimensions.z, 2), 'bytes', os.path.getsize(p))

# ---------- 모양 ----------
def pine(name, seed, mat):
    rnd = random.Random(seed); t = TB()
    H = rnd.uniform(9, 12); lean = Vector((rnd.uniform(-0.25, 0.25), rnd.uniform(-0.25, 0.25), 1)).normalized()
    pts = [Vector((0, 0, -0.3))]; p = Vector((0, 0, 0)); d = lean
    for i in range(4):
        d = (d + Vector((rnd.uniform(-0.35, 0.35), rnd.uniform(-0.35, 0.35), 0.15))).normalized()
        if d.z < 0.55: d.z = 0.55; d.normalize()
        p = p + d * (H * 0.7 / 4); pts.append(p.copy())
    rs = [0.42, 0.34, 0.27, 0.2, 0.14]
    for i in range(len(pts) - 1): t.limb(pts[i], pts[i + 1], rs[i], rs[i + 1], 'pinebark' if i >= 1 else 'bark')
    top = pts[-1]
    # 가지 + 납작한 잎 판(층층이)
    n = rnd.randint(3, 5)
    for k in range(n):
        f = 0.45 + 0.5 * k / max(n - 1, 1)
        idx = min(int(f * 4), 3); q = pts[idx].lerp(pts[idx + 1], f * 4 - idx)
        a = rnd.uniform(0, 6.283) + k * 2.2
        out = Vector((math.cos(a), math.sin(a), rnd.uniform(0.15, 0.45))).normalized()
        L = rnd.uniform(1.6, 2.8) * (1.15 - f * 0.5)
        e = q + out * L
        t.limb(q, e, 0.13, 0.07, 'pinebark', seg=5)
        t.blob(e + Vector((0, 0, 0.25)), L * 0.9 + 0.6, L * 0.8 + 0.6, 0.62, 'pine', sub=3, lump=0.06, seed=seed * 10 + k, flat_bottom=0.35)
    t.blob(top + Vector((0, 0, 0.35)), 2.4, 2.2, 0.95, 'pine', sub=3, lump=0.2, seed=seed, flat_bottom=0.3)
    return t.build(name, mat)

def broad(name, seed, mat, col='broad'):
    rnd = random.Random(seed); t = TB()
    H = rnd.uniform(6.5, 8.0)
    base = Vector((0, 0, -0.3)); mid = Vector((rnd.uniform(-0.3, 0.3), rnd.uniform(-0.3, 0.3), H * 0.38))
    t.limb(base, mid, 0.55, 0.36)
    crown = Vector((mid.x, mid.y, H * 0.62))
    for k in range(3):
        a = k * 2.094 + rnd.uniform(-0.3, 0.3)
        e = crown + Vector((math.cos(a) * 1.6, math.sin(a) * 1.6, rnd.uniform(-0.2, 0.5)))
        t.limb(mid, e, 0.26, 0.12, seg=6)
    t.blob(crown + Vector((0, 0, 0.5)), 3.3, 3.1, 2.5, col, sub=3, lump=0.06, seed=seed, flat_bottom=0.55)
    n = rnd.randint(7, 9)
    for k in range(n):
        a = k / n * 6.283 + rnd.uniform(-0.3, 0.3); el = rnd.uniform(-0.15, 0.75)
        r = 2.7
        c = crown + Vector((0, 0, 0.5)) + Vector((math.cos(a) * math.cos(el) * r, math.sin(a) * math.cos(el) * r * 0.95, math.sin(el) * r * 0.75))
        s_ = rnd.uniform(1.3, 1.9)
        t.blob(c, s_, s_ * 0.95, s_ * 0.85, col, sub=3, lump=0.06, seed=seed * 7 + k, flat_bottom=0.5)
    return t.build(name, mat)

def bush(name, seed, mat):
    rnd = random.Random(seed); t = TB()
    for k in range(rnd.randint(3, 4)):
        a = rnd.uniform(0, 6.283); r = rnd.uniform(0, 0.6); s_ = rnd.uniform(0.6, 0.9)
        t.blob(Vector((math.cos(a) * r, math.sin(a) * r, s_ * 0.6)), s_ * 1.1, s_, s_ * 0.8, 'bush', sub=3, lump=0.06, seed=seed * 5 + k, flat_bottom=0.6)
    return t.build(name, mat)

def dead(name, seed, mat):
    rnd = random.Random(seed); t = TB()
    p0 = Vector((0, 0, -0.3)); p1 = Vector((0.3, 0.1, 3.2)); p2 = Vector((0.1, -0.2, 6.0))
    t.limb(p0, p1, 0.4, 0.28, 'dead'); t.limb(p1, p2, 0.28, 0.08, 'dead')
    for k in range(5):
        q = p1.lerp(p2, rnd.uniform(0, 0.8)); a = rnd.uniform(0, 6.283)
        e = q + Vector((math.cos(a) * rnd.uniform(1.2, 2.4), math.sin(a) * rnd.uniform(1.2, 2.4), rnd.uniform(0.4, 1.6)))
        t.limb(q, e, 0.12, 0.03, 'dead', seg=5)
        if k % 2 == 0: t.blob(e, 0.22, 0.22, 0.32, 'deadglow', sub=1, lump=0.1, seed=k)   # 붉은 침식 결정 돋음
    return t.build(name, mat)

def render(ob):
    sc = bpy.context.scene; sc.render.engine = 'BLENDER_WORKBENCH'
    sh = sc.display.shading; sh.light = 'STUDIO'; sh.color_type = 'TEXTURE'; sh.show_object_outline = True
    sc.render.resolution_x = 600; sc.render.resolution_y = 600
    for o in bpy.data.objects: o.hide_render = (o != ob and o.type == 'MESH')
    span = max(ob.dimensions) * 1.3; ctr = ob.location + Vector((0, 0, ob.dimensions.z / 2))
    cd = bpy.data.cameras.get('c') or bpy.data.cameras.new('c'); cd.type = 'ORTHO'; cd.ortho_scale = span
    cam = bpy.data.objects.get('c') or bpy.data.objects.new('c', cd)
    if cam.name not in sc.collection.objects: sc.collection.objects.link(cam)
    sc.camera = cam
    for tag, (az, el) in {'front': (0, 8), 'top': (30, 60)}.items():
        a, e = math.radians(az), math.radians(el)
        d = Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e)))
        cam.location = ctr + d * span * 3; cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler(); cd.clip_end = span * 10
        sc.render.filepath = os.path.join(REN, f'{ob.name}_{tag}.png'); bpy.ops.render.render(write_still=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
mat = material(make_atlas())
obs = [pine('kr_pine_a', 3, mat), pine('kr_pine_b', 8, mat), broad('kr_tree_a', 5, mat), broad('kr_tree_b', 12, mat, 'broad2'),
       bush('kr_bush_a', 2, mat), bush('kr_bush_b', 9, mat), dead('kr_deadtree', 4, mat)]
for ob in obs:
    export(ob)
for ob in obs: render(ob)
print('TREES_DONE')
