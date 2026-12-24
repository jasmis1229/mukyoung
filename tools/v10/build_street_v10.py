# v0.10c 한국 거리 소품 키트: 전봇대, 신호등, 버려진 차 4대, 시내버스, 버스 정류장 — 상가 키트와 같은 아틀라스(sg_atlas.png)
# 앞 = Blender -Y(유니티 +Z), 원점 = 바닥 가운데. 사용: blender -b --factory-startup -P build_street_v10.py -- <atlas.png> <atlas.json> <출력폴더> <렌더폴더>
import bpy, bmesh, sys, os, math, json, random
from mathutils import Vector
A = sys.argv[sys.argv.index('--') + 1:]
ATLAS, AJ, OUT, REN = A[0], A[1], A[2], A[3]
os.makedirs(OUT, exist_ok=True); os.makedirs(REN, exist_ok=True)
meta = json.load(open(AJ, encoding='utf-8')); CW, CH = meta['size'], meta['h']; CELLS = meta['cells']

def uvrect(name, full=True):
    x, y, w, h = CELLS[name]
    if not full:   # 색 칸: 가운데 작은 부분만(번짐 방지)
        cx, cy = x + w / 2, y + h / 2; x, y, w, h = cx - w * 0.2, cy - h * 0.2, w * 0.4, h * 0.4
    else:
        x, y, w, h = x + 2, y + 2, w - 4, h - 4
    return (x / CW, 1 - (y + h) / CH, (x + w) / CW, 1 - y / CH)   # u0, v0(아래), u1, v1(위)

class Mesh:
    def __init__(s): s.bm = bmesh.new(); s.uv = s.bm.loops.layers.uv.new('UVMap')
    def quad(s, p, r):
        """p = 네 꼭짓점(왼아래, 오른아래, 오른위, 왼위 — 바깥에서 볼 때 반시계), r = uv 사각형"""
        vs = [s.bm.verts.new(Vector(q)) for q in p]; f = s.bm.faces.new(vs)
        u0, v0, u1, v1 = r
        for l, (u, v) in zip(f.loops, [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]): l[s.uv].uv = (u, v)
    def box(s, x0, x1, y0, y1, z0, z1, faces):
        """faces: dict front(-y) back(+y) left(-x) right(+x) top bottom → uv 사각형(없으면 'all')"""
        g = lambda k: faces.get(k, faces.get('all'))
        if g('front'): s.quad([(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)], g('front'))
        if g('back'): s.quad([(x1, y1, z0), (x0, y1, z0), (x0, y1, z1), (x1, y1, z1)], g('back'))
        if g('left'): s.quad([(x0, y1, z0), (x0, y0, z0), (x0, y0, z1), (x0, y1, z1)], g('left'))
        if g('right'): s.quad([(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)], g('right'))
        if g('top'): s.quad([(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], g('top'))
        if g('bottom'): s.quad([(x0, y1, z0), (x1, y1, z0), (x1, y0, z0), (x0, y0, z0)], g('bottom'))
    def cyl(s, cx, cy, z0, z1, r, n, rect, top=None):
        for i in range(n):
            a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            p0 = (cx + r * math.cos(a0), cy + r * math.sin(a0)); p1 = (cx + r * math.cos(a1), cy + r * math.sin(a1))
            s.quad([(p0[0], p0[1], z0), (p1[0], p1[1], z0), (p1[0], p1[1], z1), (p0[0], p0[1], z1)], rect)
        vs = [s.bm.verts.new((cx + r * math.cos(2 * math.pi * i / n), cy + r * math.sin(2 * math.pi * i / n), z1)) for i in range(n)]
        f = s.bm.faces.new(vs); rr = top or rect
        for l in f.loops: l[s.uv].uv = ((rr[0] + rr[2]) / 2, (rr[1] + rr[3]) / 2)
    def obj(s, name, mat):
        me = bpy.data.meshes.new(name); s.bm.normal_update(); s.bm.to_mesh(me); s.bm.free()
        ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
        me.materials.append(mat); return ob

def material():
    m = bpy.data.materials.new('M_kr_sg'); m.use_nodes = True
    nt = m.node_tree; bsdf = nt.nodes.get('Principled BSDF')
    t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(ATLAS)
    nt.links.new(t.outputs['Color'], bsdf.inputs['Base Color'])
    bsdf.inputs['Metallic'].default_value = 0; bsdf.inputs['Roughness'].default_value = 1
    return m

def render(objs, path):
    sc = bpy.context.scene; sc.render.engine = 'BLENDER_WORKBENCH'
    sh = sc.display.shading; sh.light = 'STUDIO'; sh.color_type = 'TEXTURE'; sh.show_object_outline = True
    sc.render.resolution_x = 1800; sc.render.resolution_y = 700
    cd = bpy.data.cameras.new('c'); cd.type = 'ORTHO'; cam = bpy.data.objects.new('c', cd); sc.collection.objects.link(cam); sc.camera = cam
    span = max(o.location.x for o in objs) - min(o.location.x for o in objs) + 6
    cd.ortho_scale = span; ctr = Vector(((max(o.location.x for o in objs) + min(o.location.x for o in objs)) / 2, 0, 3))
    d = Vector((math.sin(math.radians(25)), -math.cos(math.radians(25)), math.sin(math.radians(18)))).normalized()
    cam.location = ctr + d * 200; cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler(); cd.clip_end = 1000
    sc.render.filepath = path; bpy.ops.render.render(write_still=True)


def C(n): return uvrect(n, False)
def F(n): return uvrect(n, True)

def pole(m):   # 전봇대 10m: 콘크리트 기둥, 가로대, 애자, 변압기, 붙은 전단지
    P = C('pole_concrete'); MET = C('metal_dark')
    m.cyl(0, 0, 0, 10, 0.17, 10, P)
    m.box(-1.2, 1.2, -0.07, 0.07, 8.9, 9.05, {'all': MET})
    for x in (-1.05, -0.35, 0.35, 1.05): m.box(x - 0.05, x + 0.05, -0.05, 0.05, 9.05, 9.3, {'all': C('frame_white')})
    m.box(-0.9, 0.9, -0.06, 0.06, 7.6, 7.72, {'all': MET})
    m.cyl(0.55, 0.0, 6.4, 7.5, 0.3, 10, C('wall_grey'), MET)   # 변압기(옆으로 둬서 모델 상자 가운데 = 기둥)
    for k, z in enumerate((1.6, 2.3)):
        m.box(-0.19, 0.19, -0.19, -0.17, z, z + 0.55, {'front': F('sign_w_%d' % (k * 3 % 8))})
    for z in (2.8, 3.3, 3.8, 4.3, 4.8, 5.3): m.box(-0.28, 0.28, -0.02, 0.02, z, z + 0.04, {'all': MET})
    return 10.0

def tlight(m):   # 신호등: 기둥 6m, 길 쪽(+x)으로 뻗은 팔 4.5m, 3구 등, 보행자 신호
    MET = C('metal_dark')
    m.cyl(0, 0, 0, 6.2, 0.12, 8, MET)
    m.box(0, 4.6, -0.06, 0.06, 5.7, 5.82, {'all': MET})
    m.box(3.0, 4.5, -0.22, 0.22, 5.25, 5.7, {'all': MET})
    for x, c in ((3.25, 'car_red'), (3.75, 'tank_yellow'), (4.25, 'wall_mint')):
        m.box(x - 0.16, x + 0.16, -0.25, -0.22, 5.32, 5.63, {'front': C(c)})
    m.box(-0.2, 0.2, -0.32, -0.12, 2.5, 3.3, {'all': MET})
    m.box(-0.13, 0.13, -0.34, -0.32, 2.95, 3.2, {'front': C('car_red')}); m.box(-0.13, 0.13, -0.34, -0.32, 2.6, 2.85, {'front': C('glass_dark')})
    return 6.2

def car(m, rnd, col):   # 버려진 승용차(앞 = -y): 바퀴 하나 빠짐, 녹, 깨진 유리
    B = C(col); G = C('glass_dark'); GB = F('glass_broken'); T = C('tire'); R = C('rust')
    L, W = 4.5, 1.8
    m.box(-W / 2, W / 2, -L / 2, L / 2, 0.32, 0.92, {'all': B, 'bottom': None})
    m.box(-W / 2 + 0.12, W / 2 - 0.12, -0.95, 0.9, 0.92, 1.42, {'left': G, 'right': G, 'top': B, 'back': G})
    m.quad([(-W / 2 + 0.12, -0.95, 0.92), (W / 2 - 0.12, -0.95, 0.92), (W / 2 - 0.2, -0.55, 1.42), (-W / 2 + 0.2, -0.55, 1.42)], GB)   # 앞유리(비스듬)
    m.box(-W / 2 + 0.1, W / 2 - 0.1, -L / 2 - 0.03, -L / 2, 0.45, 0.62, {'front': C('metal_dark')})
    for sx in (-1, 1):
        for sy in (-1, 1):
            if (sx, sy) == (1, 1) and rnd.random() < 0.6: continue
            x = sx * (W / 2 - 0.05); y = sy * 1.45
            m.box(x - 0.13, x + 0.13, y - 0.33, y + 0.33, 0.0, 0.64, {'all': T})
    for k in range(3):   # 녹 얼룩(지붕·보닛)
        rx, ry = rnd.uniform(-0.5, 0.4), rnd.uniform(-2.0, 1.6); s = rnd.uniform(0.3, 0.6)
        z = 1.425 if -0.55 < ry < 0.9 else 0.925
        m.quad([(rx, ry, z), (rx + s, ry, z), (rx + s, ry + s, z), (rx, ry + s, z)], R)
    return 1.42

def bus(m):   # 시내버스(앞 = -y) 11m
    B = C('car_blue'); WH = C('frame_white'); G = C('glass_dark'); GB = F('glass_broken'); T = C('tire')
    L, W, H = 11, 2.5, 3.1
    m.box(-W / 2, W / 2, -L / 2, L / 2, 0.35, 1.3, {'all': B, 'bottom': None})
    m.box(-W / 2, W / 2, -L / 2, L / 2, 1.3, 2.35, {'all': G, 'top': WH})
    m.box(-W / 2, W / 2, -L / 2, L / 2, 2.35, H, {'all': WH})
    m.box(-W / 2 + 0.1, W / 2 - 0.1, -L / 2 - 0.03, -L / 2, 1.3, 2.5, {'front': GB})
    m.box(-1.0, 1.0, -L / 2 - 0.04, -L / 2 - 0.02, 2.58, 2.96, {'front': F('bus_route')})
    for x in (-W / 2 + 0.05, W / 2 - 0.05):
        for y in (-3.6, 3.4):
            m.box(x - 0.15, x + 0.15, y - 0.5, y + 0.5, 0.0, 1.0, {'all': T})
    for k in range(5): m.box(-W / 2 - 0.01, W / 2 + 0.01, -L / 2 + 1.6 + k * 1.9, -L / 2 + 1.7 + k * 1.9, 1.3, 2.35, {'left': WH, 'right': WH})
    return H

def busstop(m):   # 버스 정류장(앞 = -y): 지붕, 뒤 유리, 기둥, 의자, 노선 안내판
    MET = C('metal_dark'); G = C('glass_dark'); GB = F('glass_broken')
    m.box(-2.1, 2.1, -0.75, 0.75, 2.55, 2.7, {'all': MET})
    for x in (-1.95, 1.95): m.box(x - 0.06, x + 0.06, 0.5, 0.62, 0, 2.55, {'all': MET})
    m.box(-1.9, 0.0, 0.54, 0.58, 0.3, 2.4, {'front': G, 'back': G}); m.box(0.0, 1.9, 0.54, 0.58, 0.3, 2.4, {'front': GB, 'back': GB})
    m.box(-1.6, 1.0, 0.05, 0.45, 0.42, 0.5, {'all': C('wall_sky')})
    m.box(1.25, 1.85, 0.3, 0.5, 0.9, 2.2, {'front': F('sign_v_3'), 'all': MET})
    m.box(-1.6, 1.6, -0.77, -0.75, 2.7, 3.3, {'front': F('stop_sign'), 'back': F('stop_sign')})
    m.box(-0.05, 0.05, -0.76, -0.7, 2.7, 3.3, {'all': MET})
    return 3.3

bpy.ops.wm.read_factory_settings(use_empty=True)
mat = material(); man = []; allo = []
items = [('kr_st_pole', lambda m: pole(m)), ('kr_st_tlight', lambda m: tlight(m)), ('kr_st_bus', lambda m: bus(m)), ('kr_st_busstop', lambda m: busstop(m))]
for i, col in enumerate(['car_red', 'car_white', 'car_silver', 'car_blue']):
    items.append(('kr_st_car_%d' % i, (lambda c, s: (lambda m: car(m, random.Random(s), c)))(col, 70 + i)))
for name, fn in items:
    m = Mesh(); h = fn(m); ob = m.obj(name, mat)
    bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True); bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, name + '.glb'), export_format='GLB', use_selection=True, export_materials='NONE',
                              export_texcoords=True, export_normals=True, export_tangents=False, export_animations=False, export_yup=True, export_apply=True)
    xs = [v.co.x for v in ob.data.vertices]; ys = [v.co.y for v in ob.data.vertices]
    info = {'name': name, 'w': round(max(xs) - min(xs), 2), 'd': round(max(ys) - min(ys), 2), 'h': round(max(v.co.z for v in ob.data.vertices), 2)}
    print('EXPORT', name, 'tris', sum(len(p.vertices) - 2 for p in ob.data.polygons), info)
    man.append(info); allo.append(ob)
x = 0
for ob, info in zip(allo, man): ob.location.x = x + info['w'] / 2; x += info['w'] + 1.5
render(allo, os.path.join(REN, 'st_sheet.png'))
json.dump(man, open(os.path.join(OUT, 'st_manifest.json'), 'w'), indent=1)
print('ST_DONE', len(man))
