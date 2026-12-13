# v0.8c(2): 전진기지·항만 채움 소품 — 모래주머니, 방호벽, 상자 더미, 깃대, 가로등, 군용 트럭
# (build_port_props_v08c.py의 아틀라스·박스 도구 재사용)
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
    'olive': (0.33, 0.37, 0.24), 'olive_d': (0.22, 0.25, 0.17), 'sand': (0.72, 0.64, 0.46), 'ink': (0.12, 0.14, 0.20), 'glass': (0.55, 0.72, 0.80), 'lamp': (1.0, 0.93, 0.70),
}
NAMES = list(PAL.keys()); CELL = 16; AW = CELL * 4; AH = CELL * ((len(NAMES) + 3) // 4)

def atlas():
    img = bpy.data.images.new('base_atlas', AW, AH, alpha=False)
    px = [0.0] * (AW * AH * 4)
    for i, n in enumerate(NAMES):
        cx, cy = (i % 4) * CELL, (i // 4) * CELL; c = PAL[n]
        for y in range(cy, cy + CELL):
            for x in range(cx, cx + CELL):
                k = (y * AW + x) * 4; px[k:k + 4] = [c[0], c[1], c[2], 1]
    img.pixels = px
    p = os.path.join(OUT, 'base_atlas.png'); img.filepath_raw = p; img.file_format = 'PNG'; img.save(); return p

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
    m = bpy.data.materials.new('M_base'); m.use_nodes = True; nt = m.node_tree; b = nt.nodes.get('Principled BSDF')
    t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(p); t.interpolation = 'Closest'
    nt.links.new(t.outputs['Color'], b.inputs['Base Color']); b.inputs['Metallic'].default_value = 0; b.inputs['Roughness'].default_value = 1
    return m


def sandbag(name, mat):
    # 모래주머니 진지(4m, 3단, 살짝 휜 줄), 정면 -Y
    b = B()
    for row in range(3):
        n = 8 - row; z = 0.17 + row * 0.3
        for k in range(n):
            t = (k + 0.5) / n - 0.5; x = t * (4.0 - row * 0.3); y = (t * t) * 1.2
            b.box((x, y, z), (0.52, 0.34, 0.3), 'sand', rot=math.atan(2.4 * t) + (0.08 if (k + row) % 2 else -0.08))
    return b.build(name, mat)

def barrier(name, mat):
    # 콘크리트 방호벽(저지 배리어 3m), 청록 띠
    b = B(); L = 3.0
    b.box((0, 0, 0.2), (L, 0.62, 0.4), 'concrete_d')
    b.box((0, 0, 0.55), (L, 0.36, 0.3), 'concrete')
    b.box((0, 0, 0.88), (L, 0.24, 0.36), 'concrete')
    for sy in (-1, 1): b.box((0, sy * 0.125, 0.86), (L * 0.9, 0.02, 0.12), 'teal')
    return b.build(name, mat)

def crates(name, mat):
    # 팔레트 위 보급 상자 더미(2.4×2.0, 높이 ~1.9)
    b = B()
    b.box((0, 0, 0.07), (2.4, 2.0, 0.14), 'wood')
    for x, y, z, s, c in [(-0.6, -0.45, 0.14, 1.0, 'olive'), (0.55, -0.45, 0.14, 1.0, 'olive_d'), (-0.6, 0.5, 0.14, 0.95, 'wood'), (0.55, 0.5, 0.14, 0.9, 'olive'), (-0.2, 0.0, 1.14, 0.75, 'olive_d')]:
        b.box((x, y, z + s / 2), (s, s * 0.95, s), c)
        b.box((x, y - s * 0.48, z + s / 2), (s * 0.7, 0.02, 0.18), 'white')   # 표식 띠
    return b.build(name, mat)

def flagpole(name, mat):
    # 깃대 10m + 먹색 깃발(묵영 기지 표식)
    b = B()
    b.cyl((0, 0, 0), 0.6, 0.4, 'concrete_d', seg=8)
    b.cyl((0, 0, 0.4), 0.08, 9.6, 'steel', seg=8)
    b.cyl((0, 0, 10.0), 0.14, 0.2, 'yellow', seg=8)
    for k in range(6):   # 바람에 흔들린 모양(조각마다 살짝 꺾음)
        b.box((0.3 + k * 0.5, 0, 8.6 - k * 0.04), (0.52, 0.05 + 0.02 * (k % 2), 1.9), 'ink', rot=0.12 * math.sin(k * 1.3))
    b.box((1.6, -0.04, 8.6), (0.5, 0.02, 0.5), 'teal')
    return b.build(name, mat)

def lamp(name, mat):
    # 가로등 7m(팔이 -Y로)
    b = B()
    b.cyl((0, 0, 0), 0.22, 0.5, 'concrete_d', seg=8)
    b.cyl((0, 0, 0.5), 0.09, 6.4, 'c_dark', seg=8, r2=0.07)
    b.beam((0, 0, 6.7), (0, -1.6, 7.0), 0.1, 'c_dark')
    b.box((0, -1.75, 6.92), (0.4, 0.7, 0.18), 'c_dark'); b.box((0, -1.75, 6.8), (0.32, 0.6, 0.06), 'lamp')
    return b.build(name, mat)

def board(name, mat):
    # v0.9a 의뢰판 3m: 기둥 2, 나무 판, 작은 지붕, 붙은 종이 여러 장(정면 = -Y)
    b = B()
    for sx in (-1, 1): b.box((sx * 1.35, 0, 1.35), (0.16, 0.16, 2.7), 'wood')
    b.box((0, 0.02, 1.75), (2.6, 0.1, 1.5), 'wood')
    b.box((0, 0.0, 2.62), (3.0, 0.7, 0.12), 'teal', rx=0.25)
    import random; rnd = random.Random(5)
    for i in range(9):
        x = -1.0 + (i % 3) * 0.95 + rnd.uniform(-0.1, 0.1); z = 1.25 + (i // 3) * 0.45 + rnd.uniform(-0.05, 0.05)
        col = ['white', 'p_cream', 'yellow'][rnd.randrange(3)]
        b.box((x, -0.05, z), (0.6, 0.02, 0.36), col, rot=0, rx=0)
        b.box((x, -0.07, z + 0.14), (0.06, 0.02, 0.06), 'p_red')
    b.box((0, -0.06, 2.35), (1.6, 0.03, 0.14), 'c_dark')   # 제목 띠
    return b.build(name, mat)

def signal(name, mat):
    # v0.9a 침식 감시 신호기 5.5m: 기둥 + 사이렌 + 경고등 상자 + 태양판(정면 = -Y)
    b = B()
    b.cyl((0, 0, 0), 0.5, 0.3, 'concrete_d', seg=8)
    b.cyl((0, 0, 0.3), 0.1, 5.0, 'steel', seg=8)
    b.box((0, -0.25, 3.4), (0.7, 0.4, 0.9), 'white'); b.box((0, -0.46, 3.55), (0.5, 0.04, 0.35), 'p_red'); b.box((0, -0.46, 3.15), (0.5, 0.04, 0.2), 'teal')
    b.cyl((0, 0, 5.3), 0.32, 0.45, 'yellow', seg=10, r2=0.12)
    b.box((0.55, 0.1, 4.6), (0.9, 0.06, 0.6), 'c_blue', rx=-0.6)
    b.beam((0, 0, 4.5), (0.5, 0.1, 4.6), 0.06, 'steel')
    b.box((0, 0, 1.0), (0.36, 0.26, 0.5), 'c_dark')
    return b.build(name, mat)

def truck(name, mat):
    # 군용 트럭 7m(정면 = -Y), 짐칸 덮개
    b = B()
    b.box((0, 0.3, 0.95), (2.3, 6.4, 0.3), 'c_dark')   # 차대
    b.box((0, -2.35, 1.75), (2.3, 1.7, 1.5), 'olive')   # 운전석
    b.box((0, -3.25, 1.3), (2.2, 0.3, 0.9), 'olive_d'); b.box((0, -3.42, 1.25), (1.8, 0.05, 0.5), 'c_dark')   # 앞 그릴
    b.box((0, -3.21, 2.1), (2.0, 0.05, 0.7), 'glass')
    for sx in (-1, 1): b.box((sx * 1.16, -2.35, 2.05), (0.03, 1.0, 0.6), 'glass'); b.box((sx * 0.85, -3.42, 1.55), (0.3, 0.04, 0.2), 'lamp')
    b.box((0, 1.0, 1.35), (2.4, 4.4, 0.5), 'olive_d')   # 짐칸 바닥·옆판
    b.box((0, 1.0, 2.45), (2.4, 4.4, 1.8), 'olive')   # 덮개
    for k in range(4): b.box((0, -1.0 + k * 1.35, 3.36), (2.44, 0.08, 0.06), 'olive_d')
    for y in (-2.4, 0.7, 2.1):
        for sx in (-1, 1):
            M = Matrix.Translation(Vector((sx * 1.05, y, 0.5))) @ Matrix.Rotation(math.pi / 2, 4, 'Y')
            r = bmesh.ops.create_cone(b.bm, cap_ends=True, segments=14, radius1=0.5, radius2=0.5, depth=0.42, matrix=M)
            b.uvs.append((set(f for v in r['verts'] for f in v.link_faces), 'black'))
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
obs = [board('kr_board', mat), signal('kr_signal', mat)]
for o in obs: export(o)
for o in obs: render(o)
print('BASE_DONE')
