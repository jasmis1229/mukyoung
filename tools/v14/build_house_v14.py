# v0.14h 산복도로 집 키트(PBR) — build_sangga_v11.py의 Mesh·재질 틀을 그대로 씀. 아래는 원래 상가 키트 설명
# v0.11 한국 상가 건물 키트(PBR): v0.10b 키트와 모양은 같고, 면마다 재질 슬롯을 나눔
#   pbr_<이름>: 벽·몰딩·셔터·지붕·금속 — 실제 크기 UV(1m 단위 ÷ 반복 크기), 유니티에서 Poly Haven(CC0) 재질을 씌움
#   atlas / atlas_glass: 간판·차양·물탱크 / 창·가게 유리 — 아틀라스 UV(유리는 매끄럽게 반사)
#   이유: v0.10은 128px 색 칸을 늘려 붙인 툰 셰이딩이라 '2천원짜리 게임' 같았음(사용자 12/24). 원신도 배경은 PBR
# 1층 셔터·가게 유리, 간판 띠, 돌출 세로 간판, 위층 창(깨짐·판자·커튼), 창 시트 글자, 층 띠, 실외기, 옥상 난간·물탱크·계단실
# 정면 = Blender -Y (유니티 +Z). 원점 = 바닥 가운데. 사용: blender -b --factory-startup -P build_sangga_v10.py -- <atlas.png> <atlas.json> <출력폴더> <렌더폴더> <개수>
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


# v0.14h 산복도로 집 키트: 부산 감천·초량 같은 언덕 마을 — 2~3층 상자 집, 파스텔 벽, 초록 방수 옥상, 파란 물탱크, 옥상 난간, 바깥 계단
#   예전 마을 집 = Tripo 집 3종을 무작위로 70채(툰 재질, 같은 모양 반복) → 상가 키트(PBR 재질 슬롯)와 같은 방식으로 12종
HWALLS = ['wall_pink', 'wall_sky', 'wall_mint', 'wall_yellow', 'wall_white', 'wall_beige', 'wall_sky', 'wall_pink', 'wall_peel', 'wall_brick']
def house(i, rnd):
    F = rnd.choice([2, 2, 3, 3, 3]); W = rnd.choice([6.0, 7.0, 8.0, 9.0]); D = rnd.choice([6.5, 7.5, 8.5])
    FH = 2.9; H = F * FH
    wall = rnd.choice(HWALLS); WR = P(wall, 2.6); WD = P('trim', 2.0); MET = P('metal', 1.5)
    m = Mesh(); y0 = -D / 2
    m.box(-W / 2, W / 2, -D / 2, D / 2, 0, H, {'all': WR, 'bottom': None})
    m.box(-W / 2 - 0.05, W / 2 + 0.05, -D / 2 - 0.05, D / 2 + 0.05, 0, 0.45, {'all': WD, 'top': WD})   # 밑동(시멘트)
    nb = max(1, round(W / 3.4)); bw = W / nb
    door_b = rnd.randrange(nb)
    for f in range(1, F + 1):
        zb = (f - 1) * FH
        if f > 1: m.box(-W / 2 - 0.1, W / 2 + 0.1, y0 - 0.1, y0, zb - 0.1, zb + 0.04, {'all': WD, 'bottom': WD})
        for b in range(nb):
            cx = -W / 2 + bw * (b + 0.5)
            if f == 1 and b == door_b:   # 대문(칠한 철문)
                m.box(cx - 0.55, cx + 0.55, y0 - 0.06, y0, 0.45, 2.45, {'front': P(rnd.choice(['paint_blue', 'paint_red', 'paint_silver']), 1.2), 'left': WD, 'right': WD, 'top': WD})
                m.box(cx - 0.75, cx + 0.75, y0 - 0.55, y0, 2.45, 2.58, {'all': WD, 'bottom': WD})   # 문 위 차양 판
                continue
            ww = min(bw * 0.6, 1.9)
            k = rnd.choices(['win_0', 'win_4', 'win_1', 'win_5', 'win_2', 'win_3'], [3, 3, 2, 2, 1, 1])[0]
            m.box(cx - ww / 2, cx + ww / 2, y0 - 0.03, y0, zb + 0.9, zb + 2.2, {'front': uvrect(k), 'top': WD})
            m.box(cx - ww / 2 - 0.1, cx + ww / 2 + 0.1, y0 - 0.12, y0, zb + 2.2, zb + 2.32, {'all': WD, 'bottom': WD})
            m.box(cx - ww / 2 - 0.14, cx + ww / 2 + 0.14, y0 - 0.18, y0, zb + 0.78, zb + 0.9, {'all': WD, 'bottom': WD})
            if rnd.random() < 0.45:   # 방범창(쇠창살)
                for q in range(6):
                    bx = cx - ww / 2 + ww * (q + 0.5) / 6
                    m.box(bx - 0.015, bx + 0.015, y0 - 0.12, y0 - 0.09, zb + 0.9, zb + 2.2, {'front': MET, 'left': MET, 'right': MET})
            if rnd.random() < 0.5:
                hh = rnd.uniform(0.8, 1.8); u0 = rnd.uniform(0, 0.5)
                m.quad([(cx - ww / 2 - 0.1, y0 - 0.006, zb + 0.78 - hh), (cx + ww / 2 + 0.1, y0 - 0.006, zb + 0.78 - hh), (cx + ww / 2 + 0.1, y0 - 0.006, zb + 0.78), (cx - ww / 2 - 0.1, y0 - 0.006, zb + 0.78)], G(u0, 0.0, u0 + 0.5, 1.0))
            if f > 1 and rnd.random() < 0.3:
                ax = cx + rnd.choice([-1, 1]) * (ww / 2 + 0.5)
                if abs(ax) < W / 2 - 0.45: m.box(ax - 0.38, ax + 0.38, y0 - 0.34, y0, zb + 0.25, zb + 0.78, {'all': uvrect('ac_white', False)})
    # 옆·뒤 창
    for f in range(1, F + 1):
        zb = (f - 1) * FH
        for sx in (-1, 1):
            if rnd.random() < 0.6:
                x = sx * (W / 2 + 0.03); yy = rnd.uniform(-D / 4, D / 4); k = uvrect(rnd.choice(['win_0', 'win_1', 'win_4']))
                if sx > 0: m.quad([(x, yy - 0.6, zb + 1.0), (x, yy + 0.6, zb + 1.0), (x, yy + 0.6, zb + 2.1), (x, yy - 0.6, zb + 2.1)], k)
                else: m.quad([(x, yy + 0.6, zb + 1.0), (x, yy - 0.6, zb + 1.0), (x, yy - 0.6, zb + 2.1), (x, yy + 0.6, zb + 2.1)], k)
        bx = rnd.uniform(-W / 4, W / 4); k = uvrect(rnd.choice(['win_0', 'win_3', 'win_4']))
        m.quad([(bx + 0.6, D / 2 + 0.03, zb + 1.0), (bx - 0.6, D / 2 + 0.03, zb + 1.0), (bx - 0.6, D / 2 + 0.03, zb + 2.1), (bx + 0.6, D / 2 + 0.03, zb + 2.1)], k)
    # 바깥 계단(옆벽을 따라 2층 → 옥상)
    if rnd.random() < 0.6:
        sx = rnd.choice([-1, 1]); xs = sx * (W / 2); nst = int(FH / 0.2)
        top_f = min(F, 2)
        for s in range(nst * top_f):
            z = s * 0.2; yy = -D / 2 + 0.4 + (D - 0.8) * (s % nst) / nst
            lvl = s // nst; yy = yy if lvl % 2 == 0 else D / 2 - 0.4 - (D - 0.8) * (s % nst) / nst
            a, b = (xs, xs + sx * 1.0) if sx > 0 else (xs + sx * 1.0, xs)
            m.box(a, b, yy - 0.14, yy + 0.14, z + 0.0, z + 0.2, {'all': WD, 'bottom': WD})
        a, b = (xs + sx * 0.95, xs + sx * 1.0) if sx > 0 else (xs + sx * 1.0, xs + sx * 0.95)
        m.box(min(a, b), max(a, b), -D / 2 + 0.3, D / 2 - 0.3, FH * top_f + 0.9, FH * top_f + 0.95, {'all': MET})
    # 옥상: 초록 방수 페인트(대부분), 낮은 난간 + 쇠 난간, 파란 물탱크, 장독·빨랫줄 대신 작은 창고
    roof = P('roof_green' if rnd.random() < 0.75 else 'roof', 4.0)
    m.quad([(-W / 2 + 0.15, -D / 2 + 0.15, H + 0.02), (W / 2 - 0.15, -D / 2 + 0.15, H + 0.02), (W / 2 - 0.15, D / 2 - 0.15, H + 0.02), (-W / 2 + 0.15, D / 2 - 0.15, H + 0.02)], roof)
    t = 0.15
    for (a, b, c, d) in [(-W / 2, W / 2, -D / 2, -D / 2 + t), (-W / 2, W / 2, D / 2 - t, D / 2), (-W / 2, -W / 2 + t, -D / 2, D / 2), (W / 2 - t, W / 2, -D / 2, D / 2)]:
        m.box(a, b, c, d, H, H + 0.5, {'all': WR})
    m.box(-W / 2 - 0.08, W / 2 + 0.08, -D / 2 - 0.08, D / 2 + 0.08, H + 0.5, H + 0.58, {'all': WD, 'bottom': WD})
    if rnd.random() < 0.6:
        for q in range(int(W / 0.5) + 1):
            bx = -W / 2 + 0.1 + (W - 0.2) * q / int(W / 0.5)
            m.box(bx - 0.02, bx + 0.02, y0 + 0.05, y0 + 0.09, H + 0.58, H + 1.3, {'front': MET, 'left': MET, 'right': MET})
        m.box(-W / 2 + 0.05, W / 2 - 0.05, y0 + 0.04, y0 + 0.1, H + 1.3, H + 1.36, {'all': MET})
    top = H + 0.6
    if rnd.random() < 0.9:
        tx, ty = rnd.uniform(-W / 4, W / 4), rnd.uniform(0, D / 4)
        m.box(tx - 0.7, tx + 0.7, ty - 0.7, ty + 0.7, H, H + 0.45, {'all': MET})
        tk = uvrect(rnd.choice(['tank_blue', 'tank_blue', 'tank_blue', 'tank_yellow']), False)
        m.cyl(tx, ty, H + 0.45, H + 1.75, 0.62, 12, tk); top = max(top, H + 1.75)
    if rnd.random() < 0.45:
        sx2, sy2 = (W / 2 - 1.2) * rnd.choice([-1, 1]), D / 2 - 1.2
        m.box(sx2 - 1.0, sx2 + 1.0, sy2 - 1.0, sy2 + 1.0, H, H + 2.1, {'all': WR}); m.box(sx2 - 1.1, sx2 + 1.1, sy2 - 1.1, sy2 + 1.1, H + 2.1, H + 2.2, {'all': P('metal', 1.5)}); top = max(top, H + 2.2)
    # 밑동 흙때·처마 밑 얼룩
    for (pa, pb) in [((W / 2 + 0.006, -D / 2), (W / 2 + 0.006, D / 2)), ((W / 2, D / 2 + 0.006), (-W / 2, D / 2 + 0.006)), ((-W / 2 - 0.006, D / 2), (-W / 2 - 0.006, -D / 2)), ((-W / 2, -D / 2 - 0.006), (W / 2, -D / 2 - 0.006))]:
        m.quad([(pa[0], pa[1], 0), (pb[0], pb[1], 0), (pb[0], pb[1], 1.3), (pa[0], pa[1], 1.3)], G(0, 1, 1, 0.35))
    if rnd.random() < 0.6:
        m.quad([(-W / 2 + 0.2, y0 - 0.006, H - 2.4), (W / 2 - 0.2, y0 - 0.006, H - 2.4), (W / 2 - 0.2, y0 - 0.006, H + 0.5), (-W / 2 + 0.2, y0 - 0.006, H + 0.5)], G(0, 0, 1, 1))
    name = 'kr_sgh_%d' % i
    ob = m.obj(name)
    return ob, {'name': name, 'w': W, 'd': D, 'floors': F, 'h': round(top, 2), 'wall': wall}

def render(objs, path):
    sc = bpy.context.scene; sc.render.engine = 'BLENDER_WORKBENCH'
    sh = sc.display.shading; sh.light = 'STUDIO'; sh.color_type = 'TEXTURE'; sh.show_object_outline = True
    sc.render.resolution_x = 1800; sc.render.resolution_y = 700
    cd = bpy.data.cameras.new('c'); cd.type = 'ORTHO'; cam = bpy.data.objects.new('c', cd); sc.collection.objects.link(cam); sc.camera = cam
    span = max(o.location.x for o in objs) - min(o.location.x for o in objs) + 16
    cd.ortho_scale = span; ctr = Vector(((max(o.location.x for o in objs) + min(o.location.x for o in objs)) / 2, 0, 9))
    d = Vector((math.sin(math.radians(25)), -math.cos(math.radians(25)), math.sin(math.radians(12)))).normalized()
    cam.location = ctr + d * 200; cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler(); cd.clip_end = 1000
    sc.render.filepath = path; bpy.ops.render.render(write_still=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
man = []; allo = []
for i in range(N):
    rnd = random.Random(7000 + i)
    ob, info = house(i, rnd); man.append(info)
    bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True); bpy.context.view_layer.objects.active = ob
    p = os.path.join(OUT, info['name'] + '.glb')
    bpy.ops.export_scene.gltf(filepath=p, export_format='GLB', use_selection=True, export_materials='EXPORT', export_image_format='NONE',
                              export_texcoords=True, export_normals=True, export_tangents=True, export_animations=False, export_yup=True, export_apply=True)
    print('EXPORT', info['name'], 'tris', sum(len(p.vertices) - 2 for p in ob.data.polygons), 'w', info['w'], 'd', info['d'], 'h', info['h'])
    allo.append(ob)
x = 0
for ob, info in zip(allo, man): ob.location.x = x + info['w'] / 2; x += info['w'] + 2
render(allo, os.path.join(REN, 'house14_sheet.png'))
json.dump(man, open(os.path.join(OUT, 'house_manifest.json'), 'w'), indent=1)
print('KIT_DONE', len(man))
