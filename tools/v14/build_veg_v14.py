# v0.12 식물 키트: 가로수·덤불·키 큰 풀 — 잎 카드(알파 자르기) + 줄기 관. 둥근 덩어리 나무(Tripo/툰)를 바꾸려고
#   잎 = Poly Haven(CC0) jacaranda_tree 잎 아틀라스(깃털 모양 잎 3장), 껍질 = jacaranda_tree 줄기, 풀잎 = grass_bermuda_01 아틀라스
#   잎 꼭짓점 노멀은 수관 가운데에서 바깥으로(카드 하나하나가 납작하게 빛나지 않고 덩어리로 부드럽게 보이게 — 게임 나무에서 흔히 쓰는 방법)
# 사용: blender -b --factory-startup -P build_veg_v12.py -- <polyhaven_models 폴더> <출력 폴더> <렌더 폴더>
import bpy, bmesh, sys, os, math, random
from mathutils import Vector, Matrix
A = sys.argv[sys.argv.index('--') + 1:]
SRC, OUT, REN = A[0], A[1], A[2]
os.makedirs(OUT, exist_ok=True); os.makedirs(REN, exist_ok=True)
T = lambda *p: os.path.join(SRC, *p)

def img(path, noncolor=False, size=1024):
    im = bpy.data.images.load(path, check_existing=True)
    if noncolor: im.colorspace_settings.name = 'Non-Color'
    if im.size[0] > size: im.scale(size, size)   # 저장소·빌드 크기 때문에 1K로
    return im

def mat_leaf(name, diff, alpha, nor):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; b = nt.nodes['Principled BSDF']
    d = nt.nodes.new('ShaderNodeTexImage'); d.image = img(diff); nt.links.new(d.outputs['Color'], b.inputs['Base Color'])
    a = nt.nodes.new('ShaderNodeTexImage'); a.image = img(alpha, True)
    g = nt.nodes.new('ShaderNodeMath'); g.operation = 'GREATER_THAN'; g.inputs[1].default_value = 0.5
    nt.links.new(a.outputs['Color'], g.inputs[0]); nt.links.new(g.outputs[0], b.inputs['Alpha'])
    if nor:
        n = nt.nodes.new('ShaderNodeTexImage'); n.image = img(nor, True); nm = nt.nodes.new('ShaderNodeNormalMap')
        nt.links.new(n.outputs['Color'], nm.inputs['Color']); nt.links.new(nm.outputs['Normal'], b.inputs['Normal'])
    b.inputs['Roughness'].default_value = 0.75; m.use_backface_culling = False
    return m

def mat_bark(name, diff, nor):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; b = nt.nodes['Principled BSDF']
    d = nt.nodes.new('ShaderNodeTexImage'); d.image = img(diff); nt.links.new(d.outputs['Color'], b.inputs['Base Color'])
    n = nt.nodes.new('ShaderNodeTexImage'); n.image = img(nor, True); nm = nt.nodes.new('ShaderNodeNormalMap')
    nt.links.new(n.outputs['Color'], nm.inputs['Color']); nt.links.new(nm.outputs['Normal'], b.inputs['Normal'])
    b.inputs['Roughness'].default_value = 0.9
    return m

JT = 'jacaranda_tree/textures/jacaranda_tree_'
M_LEAF = mat_leaf('leaf_frond', T(JT + 'leaves_diff_2k.jpg'), T(JT + 'leaves_alpha_2k.png'), T(JT + 'leaves_nor_gl_2k.jpg'))
M_BARK = mat_bark('bark', T(JT + 'trunk_diff_2k.jpg'), T(JT + 'trunk_nor_gl_2k.jpg'))
GT = 'grass_bermuda_01/textures/grass_bermuda_01_'
M_GRASS = mat_leaf('leaf_grass', T(GT + 'diff_2k.jpg'), T(GT + 'alpha_2k.png'), None)
# 아틀라스 안 잎 자리(2048px, 위에서부터 y): (x0, y0, x1, y1, 줄기 쪽: 0=왼쪽 1=오른쪽)
FRONDS = [(324, 40, 2031, 973, 0), (0, 658, 884, 1431, 1), (494, 1201, 2048, 2045, 1)]
BLADES = [(465, 1284, 795, 2024), (1423, 1355, 1777, 2034), (91, 1389, 355, 2027), (860, 1398, 1265, 2035), (724, 54, 970, 644), (1586, 652, 1922, 1128)]

class Mesh:
    def __init__(s): s.bm = bmesh.new(); s.uv = s.bm.loops.layers.uv.new('UVMap'); s.mats = []; s.nrm = []; s.wts = []
    def mi(s, m):
        if m not in s.mats: s.mats.append(m)
        return s.mats.index(m)
    def face(s, pts, uvs, m, nrms, wts=None):
        vs = [s.bm.verts.new(Vector(p)) for p in pts]; f = s.bm.faces.new(vs); f.material_index = s.mi(m)
        for l, uv in zip(f.loops, uvs): l[s.uv].uv = uv
        s.nrm.extend(nrms); s.wts.extend(wts if wts else [0.0] * len(pts))
    def obj(s, name):
        me = bpy.data.meshes.new(name); s.bm.to_mesh(me); s.bm.free()
        for m in s.mats: me.materials.append(m)
        ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
        me.normals_split_custom_set_from_vertices([Vector(n).normalized() for n in s.nrm])
        # v0.14: 바람 무게(정점 색 R) — 0 = 안 흔들림(줄기·풀 뿌리), 1 = 많이(잎 끝·풀 끝). 유니티 Muk/Foliage가 읽음(정적 배칭에도 남음)
        ca = me.color_attributes.new('Col', 'BYTE_COLOR', 'POINT')
        for i, w in enumerate(s.wts): ca.data[i].color = (w, w, w, 1.0)
        me.color_attributes.active_color = ca
        return ob

def tube(m, pts, r0, r1, sides=7):
    """굵기가 줄어드는 관(줄기·가지). UV: 가로 = 둘레 1바퀴 1, 세로 = 길이 1.5m마다 1"""
    rings = []; acc = 0
    for i, p in enumerate(pts):
        t = i / (len(pts) - 1); r = r0 + (r1 - r0) * t
        d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        a = d.orthogonal().normalized(); b = d.cross(a)
        if i > 0: acc += (pts[i] - pts[i - 1]).length
        rings.append([(p + (a * math.cos(2 * math.pi * k / sides) + b * math.sin(2 * math.pi * k / sides)) * r, (a * math.cos(2 * math.pi * k / sides) + b * math.sin(2 * math.pi * k / sides)), acc) for k in range(sides)])
    for i in range(len(rings) - 1):
        for k in range(sides):
            k2 = (k + 1) % sides
            q = [rings[i][k], rings[i][k2], rings[i + 1][k2], rings[i + 1][k]]
            uvs = [(k / sides, q[0][2] / 1.5), ((k + 1) / sides, q[1][2] / 1.5), ((k + 1) / sides, q[2][2] / 1.5), (k / sides, q[3][2] / 1.5)]
            m.face([v[0] for v in q], uvs, M_BARK, [v[1] for v in q])

def card(m, base, d, up, length, rect, mat, ctr, wscale=1.0):
    """base에서 d 방향으로 뻗는 잎 카드(사각형). rect = 아틀라스 자리, 노멀은 수관 가운데(ctr)에서 바깥"""
    x0, y0, x1, y1 = rect[:4]; stem_right = len(rect) > 4 and rect[4] == 1
    w = length * (y1 - y0) / (x1 - x0) * wscale
    side = d.cross(up).normalized() * (w / 2)
    tip = base + d * length
    pts = [base - side, tip - side, tip + side, base + side]
    u0, u1 = x0 / 2048, x1 / 2048; v0, v1 = 1 - y1 / 2048, 1 - y0 / 2048
    if stem_right: u0, u1 = u1, u0
    uvs = [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]
    ns = [((p - ctr).normalized() + Vector((0, 0, 0.5))) for p in pts]
    hz = max(ctr.z, 0.5); wts = [min(1.0, (0.45 if i in (0, 3) else 1.0) * (0.55 + 0.45 * min(1.0, p.z / (hz * 1.4)))) for i, p in enumerate(pts)]
    m.face(pts, uvs, mat, ns, wts)

def blade(m, base, yaw, lean, h, rect, ctr):
    """풀잎 묶음 카드(세로)"""
    x0, y0, x1, y1 = rect; w = h * (x1 - x0) / (y1 - y0)
    side = Vector((math.cos(yaw), math.sin(yaw), 0)) * (w / 2); top = base + Vector((math.sin(yaw) * lean, -math.cos(yaw) * lean, h))
    pts = [base - side, base + side, top + side, top - side]
    uvs = [(x0 / 2048, 1 - y1 / 2048), (x1 / 2048, 1 - y1 / 2048), (x1 / 2048, 1 - y0 / 2048), (x0 / 2048, 1 - y0 / 2048)]
    ns = [((p - ctr).normalized() * 0.25 + Vector((0, 0, 1.0))) for p in pts]   # v0.12b: 풀은 거의 위로 — 땅과 같은 밝기(옆을 보면 카드 뒷면이 시커멨음)
    m.face(pts, uvs, M_GRASS, ns, [0.0, 0.0, 1.0, 1.0])

def tree(rnd, H, crown, lean=0.15, nb=9, leaves=14, clear=0.45):
    m = Mesh(); up = Vector((0, 0, 1))
    # 줄기: 살짝 휘어 올라감
    pts = []; p = Vector((0, 0, 0)); dirv = Vector((rnd.uniform(-lean, lean), rnd.uniform(-lean, lean), 1)).normalized()
    for i in range(7):
        pts.append(p.copy()); dirv = (dirv + Vector((rnd.uniform(-0.12, 0.12), rnd.uniform(-0.12, 0.12), 0.2))).normalized(); p = p + dirv * (H * 0.62 / 6)
    r0 = 0.12 + H * 0.022
    tube(m, pts, r0, r0 * 0.35, 8)
    ctr = pts[-1] + Vector((0, 0, crown * 0.25))
    tips = []
    for b in range(nb):
        t = clear + (1 - clear) * (b + rnd.random() * 0.7) / nb
        i = min(int(t * 6), 5); s = t * 6 - i; start = pts[i].lerp(pts[i + 1], s)
        az = b * 2.4 + rnd.uniform(-0.4, 0.4); el = math.radians(rnd.uniform(25, 60))
        d = Vector((math.cos(az) * math.cos(el), math.sin(az) * math.cos(el), math.sin(el)))
        L = crown * rnd.uniform(0.45, 0.7); bp = [start]; q = start.copy()
        for k in range(4):
            d = (d + Vector((0, 0, 0.12)) + Vector((rnd.uniform(-0.15, 0.15), rnd.uniform(-0.15, 0.15), 0))).normalized(); q = q + d * (L / 4); bp.append(q.copy())
        tube(m, bp, r0 * 0.45 * (1 - t * 0.5), 0.015, 5)
        tips.append((bp, d))
        if rnd.random() < 0.7:   # 잔가지 하나
            j = rnd.randint(1, 3); d2 = (d + Vector((rnd.uniform(-0.8, 0.8), rnd.uniform(-0.8, 0.8), 0.3))).normalized(); q2 = bp[j]; sp = [q2]
            for k in range(3): q2 = q2 + d2 * (L * 0.18); sp.append(q2.copy())
            tube(m, sp, 0.03, 0.01, 4); tips.append((sp, d2))
    for bp, d in tips:   # 잎: 가지 끝 쪽 60%에 카드
        n = max(4, int(leaves * (len(bp) / 5)))
        for k in range(n):
            t = rnd.uniform(0.35, 1.0); i = min(int(t * (len(bp) - 1)), len(bp) - 2); s = t * (len(bp) - 1) - i
            base = bp[i].lerp(bp[i + 1], s) + Vector((rnd.uniform(-0.15, 0.15), rnd.uniform(-0.15, 0.15), rnd.uniform(-0.1, 0.1)))
            dd = (d + Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-0.6, 0.2)))).normalized()
            upv = Vector((rnd.uniform(-0.5, 0.5), rnd.uniform(-0.5, 0.5), 1)).normalized()
            if abs(dd.dot(upv)) > 0.95: upv = Vector((1, 0, 0))
            card(m, base, dd, upv, rnd.uniform(0.9, 1.5) * crown / 5, FRONDS[rnd.randrange(3)], M_LEAF, ctr)
    return m

def bush(rnd, R, n=40):
    m = Mesh(); ctr = Vector((0, 0, R * 0.5))
    for k in range(n):
        a = rnd.uniform(0, 6.28); r = rnd.uniform(0, R * 0.5); base = Vector((math.cos(a) * r, math.sin(a) * r, rnd.uniform(0, R * 0.35)))
        dd = Vector((math.cos(a) * rnd.uniform(0.3, 1), math.sin(a) * rnd.uniform(0.3, 1), rnd.uniform(0.3, 1.1))).normalized()
        card(m, base, dd, Vector((rnd.uniform(-0.3, 0.3), rnd.uniform(-0.3, 0.3), 1)).normalized() if abs(dd.z) < 0.9 else Vector((1, 0, 0)), rnd.uniform(0.6, 1.0) * R, FRONDS[rnd.randrange(3)], M_LEAF, ctr)
    return m

def grass(rnd, H, n=14, R=0.35):
    m = Mesh(); ctr = Vector((0, 0, 0))
    for k in range(n):
        a = rnd.uniform(0, 6.28); r = rnd.uniform(0, R); base = Vector((math.cos(a) * r, math.sin(a) * r, -0.02))
        blade(m, base, rnd.uniform(0, 6.28), rnd.uniform(0.0, 0.2) * H, H * rnd.uniform(0.6, 1.1), BLADES[rnd.randrange(len(BLADES))], ctr)
    return m

items = []
for k, (H, cr, nb, lv) in enumerate([(9.0, 6.0, 11, 26), (7.0, 5.0, 10, 22), (11.0, 7.0, 13, 28), (5.0, 3.6, 8, 18)]):   # 잎 수: 첫 렌더에서 듬성듬성해 1.8배
    items.append(('veg_tree_%d' % k, tree(random.Random(100 + k), H, cr, nb=nb, leaves=lv)))
for k, R in enumerate([1.6, 1.0]): items.append(('veg_bush_%d' % k, bush(random.Random(200 + k), R, 70 if k == 0 else 44)))
for k, (H, n) in enumerate([(0.7, 26), (1.0, 32), (0.45, 18)]): items.append(('veg_grass_%d' % k, grass(random.Random(300 + k), H, n)))   # 첫 렌더에서 듬성해 약 2배
man = []; allo = []
for name, m in items:
    ob = m.obj(name)
    bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True); bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, name + '.glb'), export_format='GLB', use_selection=True, export_materials='EXPORT', export_image_format='AUTO',
                              export_texcoords=True, export_normals=True, export_vertex_color='ACTIVE', export_tangents=True, export_animations=False, export_yup=True, export_apply=True)
    zs = [v.co.z for v in ob.data.vertices]; xs = [v.co.x for v in ob.data.vertices]
    tri = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    print('VEG', name, 'tris', tri, 'h %.2f w %.2f' % (max(zs) - min(zs), max(xs) - min(xs)), '%dKB' % (os.path.getsize(os.path.join(OUT, name + '.glb')) // 1024))
    man.append((name, max(zs) - min(zs))); allo.append(ob)
# 미리보기: EEVEE로 풀·나무를 나란히
sc = bpy.context.scene; sc.render.engine = 'BLENDER_EEVEE'; sc.render.resolution_x = 1800; sc.render.resolution_y = 800
x = 0
for ob in allo:
    w = max(v.co.x for v in ob.data.vertices) - min(v.co.x for v in ob.data.vertices); ob.location.x = x + w / 2; x += w + 1.0
w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (0.55, 0.62, 0.72, 1); w.node_tree.nodes['Background'].inputs[1].default_value = 1.0
sun = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN')); sun.data.energy = 3.5; sun.rotation_euler = (math.radians(50), 0, math.radians(30)); sc.collection.objects.link(sun)
bpy.ops.mesh.primitive_plane_add(size=200, location=(x / 2, 0, 0))
cd = bpy.data.cameras.new('c'); cam = bpy.data.objects.new('c', cd); sc.collection.objects.link(cam); sc.camera = cam; cd.lens = 35
cam.location = (x / 2, -x * 0.95, 6.5); cam.rotation_euler = (math.radians(85), 0, 0)
sc.render.filepath = os.path.join(REN, 'veg_sheet.png'); bpy.ops.render.render(write_still=True)
print('VEG_DONE', man)
