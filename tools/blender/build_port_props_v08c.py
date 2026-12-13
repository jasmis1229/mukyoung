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
}
NAMES = list(PAL.keys()); CELL = 16; AW = CELL * 4; AH = CELL * 4

def atlas():
    img = bpy.data.images.new('prop_atlas', AW, AH, alpha=False)
    px = [0.0] * (AW * AH * 4)
    for i, n in enumerate(NAMES):
        cx, cy = (i % 4) * CELL, (i // 4) * CELL; c = PAL[n]
        for y in range(cy, cy + CELL):
            for x in range(cx, cx + CELL):
                k = (y * AW + x) * 4; px[k:k + 4] = [c[0], c[1], c[2], 1]
    img.pixels = px
    p = os.path.join(OUT, 'port_atlas.png'); img.filepath_raw = p; img.file_format = 'PNG'; img.save(); return p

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
    m = bpy.data.materials.new('M_port'); m.use_nodes = True; nt = m.node_tree; b = nt.nodes.get('Principled BSDF')
    t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(p); t.interpolation = 'Closest'
    nt.links.new(t.outputs['Color'], b.inputs['Base Color']); b.inputs['Metallic'].default_value = 0; b.inputs['Roughness'].default_value = 1
    return m

def container(name, col, mat):
    b = B(); L, W, H = 12.0, 2.5, 2.6
    b.box((0, 0, H / 2), (L - 0.1, W - 0.12, H - 0.1), col)
    # 골판 리브(양옆)
    n = 22
    for i in range(n):
        x = -L / 2 + 0.4 + i * (L - 0.8) / (n - 1)
        for sy in (-1, 1): b.box((x, sy * (W / 2 - 0.03), H / 2), (0.16, 0.08, H - 0.35), col)
    # 모서리 기둥·위아래 테
    for sx in (-1, 1):
        for sy in (-1, 1): b.box((sx * (L / 2 - 0.08), sy * (W / 2 - 0.08), H / 2), (0.16, 0.16, H), 'c_dark')
        b.box((sx * (L / 2 - 0.02), 0, H / 2), (0.06, W - 0.3, H - 0.3), col)   # 문짝 면
        for k in (-1, 1): b.box((sx * (L / 2 + 0.01), k * 0.35, H / 2), (0.05, 0.05, H - 0.4), 'steel')   # 잠금 막대
    for z in (0.08, H - 0.08):
        for sy in (-1, 1): b.box((0, sy * (W / 2 - 0.06), z), (L, 0.12, 0.16), 'c_dark')
    return b.build(name, mat)

def crane(name, mat):
    b = B(); H = 30.0; span = 16.0
    for sx in (-1, 1):
        for sy in (-1, 1):
            b.beam((sx * span / 2, sy * 3, 0), (sx * span / 2, sy * 3, H), 0.8, 'yellow')
        for z in range(4, int(H), 6):   # 다리 사이 가로·대각 트러스
            b.beam((sx * span / 2, -3, z), (sx * span / 2, 3, z), 0.35, 'yellow')
            b.beam((sx * span / 2, -3, z), (sx * span / 2, 3, z + 6), 0.25, 'yellow')
    b.beam((-span / 2, -3, H), (span / 2, -3, H), 0.9, 'yellow'); b.beam((-span / 2, 3, H), (span / 2, 3, H), 0.9, 'yellow')
    # 바다 쪽으로 뻗은 붐(-Y), 뒤쪽 균형추
    b.box((0, -18, H + 1.2), (3.2, 46, 2.2), 'yellow')
    for k in range(10): b.beam((-1.4, -38 + k * 4.4, H + 0.2), (1.4, -36 + k * 4.4, H + 2.2), 0.2, 'steel')
    b.box((0, 6.5, H + 1.6), (6, 5, 3.2), 'steel')
    b.box((0, -1.5, H - 2.6), (4.2, 3.6, 3.2), 'white')   # 운전실
    b.box((0, -2.2, H - 2.6), (3.6, 2.4, 1.4), 'black')
    for sx in (-1, 1):
        for sy in (-1, 1): b.box((sx * span / 2, sy * 3, 0.4), (1.6, 2.4, 0.8), 'steel')   # 바퀴 대차
    b.beam((0, -30, H), (0, -30, 8), 0.06, 'black'); b.box((0, -30, 7.6), (2.6, 1.4, 0.8), 'c_dark')   # 줄과 집게
    return b.build(name, mat)

def parasol(name, col, mat):
    b = B()
    b.cyl((0, 0, 0), 0.04, 2.5, 'white', seg=8)
    b.cyl((0, 0, 2.0), 1.6, 0.55, col, seg=12, r2=0.05)
    b.cyl((0, 0, 0), 0.25, 0.08, 'concrete_d', seg=10)
    # 파라솔 아래 접이식 의자
    b.box((0.9, 0.4, 0.22), (1.6, 0.6, 0.06), 'p_cream', rx=0.0)
    b.box((1.55, 0.4, 0.45), (0.3, 0.6, 0.06), 'p_cream', rx=0.0)
    for x in (0.3, 1.4):
        b.box((x, 0.15, 0.11), (0.05, 0.05, 0.22), 'wood'); b.box((x, 0.65, 0.11), (0.05, 0.05, 0.22), 'wood')
    return b.build(name, mat)

def wall(name, mat):
    b = B(); L, H, T = 12.0, 4.5, 1.2
    b.box((0, 0, H / 2), (L, T, H), 'concrete')
    b.box((0, 0, H + 0.15), (L + 0.1, T + 0.3, 0.3), 'concrete_d')
    b.box((0, -T / 2 - 0.01, H * 0.62), (L, 0.04, 0.35), 'teal'); b.box((0, T / 2 + 0.01, H * 0.62), (L, 0.04, 0.35), 'teal')
    for x in (-L / 2 + 0.3, L / 2 - 0.3): b.box((x, 0, H / 2), (0.6, T + 0.2, H + 0.1), 'concrete_d')
    for k in range(5): b.box((-L / 2 + 1.5 + k * 2.25, 0, H + 0.55), (0.9, T + 0.1, 0.5), 'concrete')   # 성가퀴
    return b.build(name, mat)

def bridge_seg(name, mat):
    # 다리 한 칸(12m, 폭 8m, 원점 = 상판 윗면 중앙): 상판 + 가장자리 연석 + 난간 기둥·손잡이 + 아래 교각
    b = B(); L, W = 12.0, 8.0
    b.box((0, 0, -0.4), (W, L, 0.8), 'concrete')
    for sx in (-1, 1):
        b.box((sx * (W / 2 - 0.2), 0, 0.15), (0.4, L, 0.3), 'concrete_d')
        for k in range(6): b.box((sx * (W / 2 - 0.2), -L / 2 + 1 + k * 2, 0.7), (0.15, 0.15, 1.1), 'white')
        b.box((sx * (W / 2 - 0.2), 0, 1.25), (0.18, L, 0.12), 'teal')
        b.box((sx * (W / 2 - 0.2), 0, 0.75), (0.08, L, 0.08), 'white')
    b.box((0, 0, -0.95), (W - 1.2, 1.4, 0.3), 'concrete_d')
    for sx in (-1, 1): b.box((sx * 2.4, 0, -5.8), (1.2, 1.2, 9.4), 'concrete_d')   # 교각(물 밑까지)
    return b.build(name, mat)

def boardwalk(name, mat):
    # 해변 나무 데크 한 칸(10m × 4m, 원점 = 윗면 중앙)
    b = B(); L, W = 10.0, 4.0
    n = 25
    for k in range(n): b.box((0, -L / 2 + (k + 0.5) * L / n, -0.06), (W, L / n - 0.05, 0.12), 'wood')
    for sx in (-1, 1):
        b.box((sx * (W / 2 - 0.15), 0, -0.2), (0.15, L, 0.15), 'rust')
        for k in range(3): b.box((sx * (W / 2 - 0.15), -L / 2 + 1 + k * 4, -0.5), (0.2, 0.2, 0.8), 'rust')
    return b.build(name, mat)

def tris(o): return sum(len(p.vertices) - 2 for p in o.data.polygons)

def export(ob):
    bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True); bpy.context.view_layer.objects.active = ob
    p = os.path.join(OUT, ob.name + '.glb')
    bpy.ops.export_scene.gltf(filepath=p, export_format='GLB', use_selection=True, export_materials='EXPORT', export_texcoords=True,
                              export_normals=True, export_tangents=False, export_animations=False, export_yup=True, export_apply=True)
    print('EXPORT', ob.name, 'tris', tris(ob), 'dims', [round(v, 2) for v in ob.dimensions], 'bytes', os.path.getsize(p))

def render(ob):
    sc = bpy.context.scene; sc.render.engine = 'BLENDER_WORKBENCH'
    sh = sc.display.shading; sh.light = 'STUDIO'; sh.color_type = 'TEXTURE'; sh.show_object_outline = True
    sc.render.resolution_x = 500; sc.render.resolution_y = 500
    for o in bpy.data.objects: o.hide_render = (o != ob and o.type == 'MESH')
    span = max(ob.dimensions) * 1.3; ctr = Vector((0, 0, ob.dimensions.z / 2))
    cd = bpy.data.cameras.get('c') or bpy.data.cameras.new('c'); cd.type = 'ORTHO'; cd.ortho_scale = span
    cam = bpy.data.objects.get('c') or bpy.data.objects.new('c', cd)
    if cam.name not in sc.collection.objects: sc.collection.objects.link(cam)
    sc.camera = cam; d = Vector((0.6, -1, 0.5)).normalized()
    cam.location = ctr + d * span * 3; cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler(); cd.clip_end = span * 10
    sc.render.filepath = os.path.join(REN, ob.name + '.png'); bpy.ops.render.render(write_still=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
mat = material(atlas())
obs = [container('kr_cont_red', 'c_red', mat), container('kr_cont_blue', 'c_blue', mat), container('kr_cont_green', 'c_green', mat),
       crane('kr_crane', mat), parasol('kr_parasol_red', 'p_red', mat), parasol('kr_parasol_teal', 'p_teal', mat), wall('kr_basewall', mat), bridge_seg('kr_bridge_seg', mat), boardwalk('kr_boardwalk', mat)]
for o in obs: export(o)
for o in obs: render(o)
print('PORT_DONE')
