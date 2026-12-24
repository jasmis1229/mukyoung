# v0.11 거리 소품 키트(PBR 슬롯): 전봇대·신호등·차 4대(옆 윤곽을 밀어 만든 차체, 유광 도장)·시내버스·정류장
# 사용: blender -b --factory-startup -P build_street_v11.py -- <atlas.png> <atlas.json> <출력폴더> <렌더폴더> 0 <PolyHaven폴더>
import bpy, bmesh, sys, os, math, json, random
from mathutils import Vector
A = sys.argv[sys.argv.index('--') + 1:]
ATLAS, AJ, OUT, REN, N, PH = A[0], A[1], A[2], A[3], int(A[4]), A[5]   # PH = Poly Haven 텍스처 폴더(미리보기 렌더용)
os.makedirs(OUT, exist_ok=True); os.makedirs(REN, exist_ok=True)
meta = json.load(open(AJ, encoding='utf-8')); CW, CH = meta['size'], meta['h']; CELLS = meta['cells']

class R(tuple):
    """uv 사각형 + 재질 이름. pbr이면 tile(m) 크기로 실제 크기 UV를 만듦"""
    mat = 'atlas'; tile = 0.0
def P(mat, tile):
    r = R((0, 0, 1, 1)); r.mat = 'pbr_' + mat; r.tile = tile; return r
GLASS = ('win_', 'shop_', 'glass_')
def G(u0, v0, u1, v1):   # v0.11 빗물 얼룩(grime.png, 반투명) — 창턱 밑으로 흘러내린 자국, 건물 밑동 흙때
    r = R((u0, v0, u1, v1)); r.mat = 'grime'; return r

def uvrect(name, full=True):
    r = R(_uvrect(name, full)); r.mat = 'atlas_glass' if name.startswith(GLASS) else 'atlas'; return r

def _uvrect(name, full=True):
    x, y, w, h = CELLS[name]
    if not full:   # 색 칸: 가운데 작은 부분만(번짐 방지)
        cx, cy = x + w / 2, y + h / 2; x, y, w, h = cx - w * 0.2, cy - h * 0.2, w * 0.4, h * 0.4
    else:
        x, y, w, h = x + 2, y + 2, w - 4, h - 4
    return (x / CW, 1 - (y + h) / CH, (x + w) / CW, 1 - y / CH)   # u0, v0(아래), u1, v1(위)

class Mesh:
    def __init__(s): s.bm = bmesh.new(); s.uv = s.bm.loops.layers.uv.new('UVMap'); s.mats = []
    def mi(s, r):
        n = getattr(r, 'mat', 'atlas')
        if n not in s.mats: s.mats.append(n)
        return s.mats.index(n)
    def quad(s, p, r):
        """p = 네 꼭짓점(왼아래, 오른아래, 오른위, 왼위 — 바깥에서 볼 때 반시계), r = uv 사각형(R) 또는 P(재질, 반복 m)"""
        vs = [s.bm.verts.new(Vector(q)) for q in p]; f = s.bm.faces.new(vs); f.material_index = s.mi(r)
        if getattr(r, 'tile', 0) > 0:
            a, b, d = Vector(p[0]), Vector(p[1]), Vector(p[3]); n = (b - a).cross(d - a)
            n = n.normalized() if n.length > 1e-9 else Vector((0, 0, 1))
            T = r.tile
            if abs(n.z) > 0.7: uvs = [(q[0] / T, q[1] / T) for q in p]
            else:
                t = Vector((-n.y, n.x, 0)).normalized()
                uvs = [((q[0] * t.x + q[1] * t.y) / T, q[2] / T) for q in p]
            for l, uv in zip(f.loops, uvs): l[s.uv].uv = uv
            return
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
        f = s.bm.faces.new(vs); rr = top or rect; f.material_index = s.mi(rr)
        for l in f.loops: l[s.uv].uv = ((rr[0] + rr[2]) / 2, (rr[1] + rr[3]) / 2) if getattr(rr, 'tile', 0) == 0 else (l.vert.co.x / rr.tile, l.vert.co.y / rr.tile)
    def obj(s, name, mat=None):
        me = bpy.data.meshes.new(name); s.bm.normal_update(); s.bm.to_mesh(me); s.bm.free()
        ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
        for n in s.mats: me.materials.append(material(n))
        return ob

# 미리보기 렌더(Workbench 텍스처)용 Blender 재질. 유니티는 이름만 보고 자기 재질로 바꿔 끼움(MukWorld.KitMat)
PH_TEX = {'wall_white': 'painted_plaster_wall', 'wall_beige': 'beige_wall_001', 'wall_pink': 'plastered_wall_02', 'wall_sky': 'plastered_wall_02',
          'wall_mint': 'plastered_wall_02', 'wall_grey': 'grey_plaster', 'wall_brick': 'red_brick_03', 'wall_yellow': 'painted_plaster_wall',
          'wall_tile': 'rectangular_facade_tiles', 'wall_tile2': 'concrete_tile_facade', 'wall_peel': 'peeling_painted_wall',
          'trim': 'concrete_wall_008', 'roof': 'rough_concrete', 'roof_green': 'concrete_floor_painted', 'shutter': 'painted_metal_shutter',
          'shutter_rust': 'rusted_shutter', 'metal': 'metal_plate', 'rust': 'rusty_metal_02'}
_mats = {}
def material(n):
    if n in _mats: return _mats[n]
    m = bpy.data.materials.new(n); m.use_nodes = True
    nt = m.node_tree; bsdf = nt.nodes.get('Principled BSDF')
    path = os.path.join(os.path.dirname(ATLAS), 'grime.png') if n == 'grime' else ATLAS if not n.startswith('pbr_') else os.path.join(PH, PH_TEX.get(n[4:], 'rough_concrete') + '_Diffuse.jpg')
    if os.path.exists(path):
        t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(path, check_existing=True)
        nt.links.new(t.outputs['Color'], bsdf.inputs['Base Color'])
    bsdf.inputs['Metallic'].default_value = 0; bsdf.inputs['Roughness'].default_value = 0.1 if n == 'atlas_glass' else 0.8
    _mats[n] = m; return m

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

def wheel(m, cx, cy, cz, r, w, T, HUB):   # x축으로 누운 바퀴(10각) + 휠캡
    n = 10
    for i in range(n):
        a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        p0 = (cy + r * math.cos(a0), cz + r * math.sin(a0)); p1 = (cy + r * math.cos(a1), cz + r * math.sin(a1))
        m.quad([(cx - w / 2, p0[0], p0[1]), (cx - w / 2, p1[0], p1[1]), (cx + w / 2, p1[0], p1[1]), (cx + w / 2, p0[0], p0[1])], T)
    for sx in (-1, 1):
        x = cx + sx * w / 2
        vs = [(x, cy + r * 0.62 * math.cos(2 * math.pi * i / n), cz + r * 0.62 * math.sin(2 * math.pi * i / n)) for i in range(n)]
        if sx < 0: vs = vs[::-1]
        f = m.bm.faces.new([m.bm.verts.new(Vector(v)) for v in vs]); f.material_index = m.mi(HUB)
        for l in f.loops: l[m.uv].uv = (l.vert.co.y / HUB.tile, l.vert.co.z / HUB.tile)

def car(m, rnd, col):   # v0.11 버려진 승용차(앞 = -y): 옆 윤곽을 밀어 만든 차체(보닛·앞유리·지붕·트렁크), 유광 도장(PBR), 녹, 깨진 유리, 바퀴 하나 빠짐
    PAINT = P('paint_' + col, 1.5); GL = uvrect('glass_dark', False); GB = uvrect('glass_broken'); T = uvrect('tire', False); HUB = P('metal', 0.5); RU = P('rust', 0.8)
    W = 1.8; hw = W / 2
    prof = [(-2.25, 0.36), (-2.27, 0.74), (-1.95, 0.9), (-0.95, 0.98), (-0.42, 1.42), (0.72, 1.44), (1.42, 1.0), (2.2, 0.93), (2.26, 0.42)]
    mats = [PAINT, PAINT, PAINT, GB, PAINT, GL, PAINT, PAINT]
    for k in range(len(prof) - 1):   # 위·앞·뒤 띠
        (y0, z0), (y1, z1) = prof[k], prof[k + 1]
        w = hw - (0.12 if 3 <= k <= 5 else 0)
        w0 = hw - (0.12 if 4 <= k <= 5 else 0); w1 = hw - (0.12 if 3 <= k <= 4 else 0)
        m.quad([(-w0, y0, z0), (w0, y0, z0), (w1, y1, z1), (-w1, y1, z1)], mats[k])
    m.quad([(hw, prof[0][0], prof[0][1]), (-hw, prof[0][0], prof[0][1]), (-hw, prof[-1][0], prof[-1][1]), (hw, prof[-1][0], prof[-1][1])], PAINT)   # 밑
    for sx in (-1, 1):   # 옆면: 아래 몸통(사각) + 창 둘레(지붕 기둥)
        x = sx * hw
        lower = [(x, -2.25, 0.36), (x, 2.26, 0.42), (x, 2.2, 0.93), (x, 1.42, 1.0), (x, -0.95, 0.98), (x, -1.95, 0.9), (x, -2.27, 0.74)]
        if sx < 0: lower = lower[::-1]
        f = m.bm.faces.new([m.bm.verts.new(Vector(v)) for v in lower]); f.material_index = m.mi(PAINT)
        for l in f.loops: l[m.uv].uv = (l.vert.co.y / 1.5, l.vert.co.z / 1.5)
        xi = sx * (hw - 0.12)
        win = [(xi, -0.95, 0.98), (xi, 1.42, 1.0), (xi, 0.72, 1.44), (xi, -0.42, 1.42)]
        if sx < 0: win = win[::-1]
        f = m.bm.faces.new([m.bm.verts.new(Vector(v)) for v in win]); f.material_index = m.mi(GL if rnd.random() < 0.6 else GB)
        for l, uv in zip(f.loops, [(GL[0], GL[1]), (GL[2], GL[1]), (GL[2], GL[3]), (GL[0], GL[3])]): l[m.uv].uv = uv
        m.box(x - 0.01 * sx - (0.02 if sx > 0 else 0), x - 0.01 * sx + (0.02 if sx < 0 else 0), -2.0, 2.0, 0.55, 0.62, {'left': HUB, 'right': HUB})   # 옆 몰딩
    m.box(-0.7, -0.35, -2.29, -2.27, 0.62, 0.72, {'front': uvrect('frame_white', False)}); m.box(0.35, 0.7, -2.29, -2.27, 0.62, 0.72, {'front': uvrect('frame_white', False)})
    m.box(-0.75, -0.4, 2.26, 2.28, 0.7, 0.82, {'back': uvrect('car_red', False)}); m.box(0.4, 0.75, 2.26, 2.28, 0.7, 0.82, {'back': uvrect('car_red', False)})
    m.box(-0.85, 0.85, -2.33, -2.25, 0.36, 0.5, {'all': HUB}); m.box(-0.85, 0.85, 2.25, 2.33, 0.36, 0.5, {'all': HUB})   # 범퍼
    for sx in (-1, 1):
        for sy in (-1, 1):
            if (sx, sy) == (1, 1) and rnd.random() < 0.6: continue
            wheel(m, sx * (hw - 0.08), sy * 1.45, 0.33, 0.33, 0.24, T, HUB)
    for k in range(3):   # 녹(지붕·보닛·문)
        rx, ry = rnd.uniform(-0.6, 0.3), rnd.uniform(-1.9, 1.7); s = rnd.uniform(0.25, 0.5)
        z = 1.445 if -0.4 < ry < 0.7 else 0.95
        m.quad([(rx, ry, z), (rx + s, ry, z), (rx + s, ry + s, z), (rx, ry + s, z)], RU)
    return 1.44

def bus(m):   # 시내버스(앞 = -y) 11m
    B = P('paint_blue', 2.0); WH = P('paint_white', 2.0); G = C('glass_dark'); GB = F('glass_broken'); T = C('tire')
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
mat = None; man = []; allo = []
items = [('kr_st_pole', lambda m: pole(m)), ('kr_st_tlight', lambda m: tlight(m)), ('kr_st_bus', lambda m: bus(m)), ('kr_st_busstop', lambda m: busstop(m))]
for i, col in enumerate(['red', 'white', 'silver', 'blue']):
    items.append(('kr_st_car_%d' % i, (lambda c, s: (lambda m: car(m, random.Random(s), c)))(col, 70 + i)))
for name, fn in items:
    m = Mesh(); h = fn(m); ob = m.obj(name, mat)
    bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True); bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, name + '.glb'), export_format='GLB', use_selection=True, export_materials='EXPORT', export_image_format='NONE',
                              export_texcoords=True, export_normals=True, export_tangents=True, export_animations=False, export_yup=True, export_apply=True)
    xs = [v.co.x for v in ob.data.vertices]; ys = [v.co.y for v in ob.data.vertices]
    info = {'name': name, 'w': round(max(xs) - min(xs), 2), 'd': round(max(ys) - min(ys), 2), 'h': round(max(v.co.z for v in ob.data.vertices), 2)}
    print('EXPORT', name, 'tris', sum(len(p.vertices) - 2 for p in ob.data.polygons), info)
    man.append(info); allo.append(ob)
x = 0
for ob, info in zip(allo, man): ob.location.x = x + info['w'] / 2; x += info['w'] + 1.5
render(allo, os.path.join(REN, 'st11_sheet.png'))
json.dump(man, open(os.path.join(OUT, 'st_manifest.json'), 'w'), indent=1)
print('ST_DONE', len(man))
