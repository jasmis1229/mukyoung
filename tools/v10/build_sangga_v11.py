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

WALLS = ['wall_white', 'wall_beige', 'wall_pink', 'wall_sky', 'wall_mint', 'wall_grey', 'wall_brick', 'wall_yellow', 'wall_tile', 'wall_tile2', 'wall_peel']
def building(i, rnd, mat):
    F = rnd.choice([3, 3, 4, 4, 5, 5, 6]); W = rnd.choice([7.5, 9, 10.5, 12, 13.5]); D = rnd.choice([9, 10, 12])
    H0, FH = 4.2, 3.1; H = H0 + (F - 1) * FH
    wall = rnd.choice(WALLS); WR = P(wall, 2.6); WD = P('trim', 2.0)
    MET = P('metal', 1.5); m = Mesh(); y0 = -D / 2
    m.box(-W / 2, W / 2, -D / 2, D / 2, 0, H, {'all': WR, 'bottom': None})
    nb = max(1, round(W / 4.5)); bw = W / nb
    # 1층: 셔터 / 가게 유리
    for b in range(nb):
        cx = -W / 2 + bw * (b + 0.5)
        k = rnd.choice(['shutter', 'shutter', 'shutter_rust', 'shutter_rust', 'shop_0', 'shop_1'])
        fr = P(k, 2.4) if k.startswith('shutter') else uvrect(k)
        m.box(cx - bw / 2 + 0.25, cx + bw / 2 - 0.25, y0 - 0.04, y0, 0.05, 3.3, {'front': fr, 'left': MET, 'right': MET, 'top': MET})
    # 간판 띠(넓으면 둘로)
    signs = rnd.sample(range(28), 2)
    parts = [(-W / 2 - 0.05, W / 2 + 0.05)] if W < 11 or rnd.random() < 0.4 else [(-W / 2 - 0.05, -0.05), (0.05, W / 2 + 0.05)]
    for k, (a, b) in enumerate(parts):
        tilt = 0.0 if rnd.random() < 0.8 else rnd.uniform(-0.25, 0.25)   # 한쪽이 처진 간판
        z0, z1 = 3.35, 4.65
        m.box(a, b, y0 - 0.38, y0 - 0.02, z0 + (tilt if k == 0 else 0), z1, {'front': uvrect('sign_h_%d' % signs[k]), 'left': MET, 'right': MET, 'top': MET, 'bottom': MET})
    # 차양
    if rnd.random() < 0.5:
        b = rnd.randrange(nb); cx = -W / 2 + bw * (b + 0.5); col = uvrect(rnd.choice(['awning_red', 'awning_blue', 'awning_green']), False)
        x0, x1 = cx - bw / 2 + 0.2, cx + bw / 2 - 0.2
        m.quad([(x0, y0 - 1.3, 2.9), (x1, y0 - 1.3, 2.9), (x1, y0 - 0.02, 3.4), (x0, y0 - 0.02, 3.4)], col)
        m.quad([(x1, y0 - 1.3, 2.9), (x0, y0 - 1.3, 2.9), (x0, y0 - 1.3, 2.55), (x1, y0 - 1.3, 2.55)][::-1], col)
    # 위층 창·층 띠·실외기
    sheet_floor = rnd.choice([2, 3]) if rnd.random() < 0.45 else -1
    brnd = random.Random(5000 + i); balcony = brnd.random() < 0.3   # 따로 뽑음(앞 무작위 순서를 안 바꾸려고 — 건물 크기가 v0.10과 같게)
    for f in range(2, F + 1):
        zb = H0 + (f - 2) * FH
        m.box(-W / 2 - 0.12, W / 2 + 0.12, y0 - 0.12, y0, zb - 0.12, zb + 0.05, {'all': WD, 'bottom': WD})
        for b in range(nb):
            cx = -W / 2 + bw * (b + 0.5); ww = min(bw * 0.66, 3.2)
            k = rnd.choices(['win_0', 'win_4', 'win_1', 'win_5', 'win_2', 'win_3'], [3, 3, 2, 2, 2, 1])[0]
            m.box(cx - ww / 2, cx + ww / 2, y0 - 0.03, y0, zb + 0.75, zb + 2.35, {'front': uvrect(k), 'top': WD})
            # v0.11 창틀 깊이: 위 인방·아래 창턱(튀어나옴)·양옆 문설주 — 평평한 스티커 창이 '싸 보이는' 큰 이유
            m.box(cx - ww / 2 - 0.12, cx + ww / 2 + 0.12, y0 - 0.14, y0, zb + 2.35, zb + 2.5, {'all': WD, 'bottom': WD})
            m.box(cx - ww / 2 - 0.16, cx + ww / 2 + 0.16, y0 - 0.22, y0, zb + 0.62, zb + 0.75, {'all': WD, 'bottom': WD})
            for sx in (-1, 1):
                m.box(cx + sx * ww / 2 - (0.12 if sx < 0 else 0), cx + sx * ww / 2 + (0.12 if sx > 0 else 0), y0 - 0.1, y0, zb + 0.75, zb + 2.35, {'front': WD, 'left': WD, 'right': WD})
            if brnd.random() < 0.55:   # 창턱 밑 빗물 자국(벽에서 6mm 앞)
                hh = brnd.uniform(1.0, 2.2); u0 = brnd.uniform(0, 0.5)
                m.quad([(cx - ww / 2 - 0.1, y0 - 0.006, zb + 0.62 - hh), (cx + ww / 2 + 0.1, y0 - 0.006, zb + 0.62 - hh), (cx + ww / 2 + 0.1, y0 - 0.006, zb + 0.62), (cx - ww / 2 - 0.1, y0 - 0.006, zb + 0.62)], G(u0, 0.0, u0 + 0.5, 1.0))
            if balcony and f >= 2:   # 쇠 난간 발코니(빌라·상가 위층)
                m.box(cx - ww / 2 - 0.3, cx + ww / 2 + 0.3, y0 - 0.95, y0, zb + 0.1, zb + 0.25, {'all': WD, 'bottom': WD})
                m.box(cx - ww / 2 - 0.3, cx + ww / 2 + 0.3, y0 - 0.95, y0 - 0.9, zb + 1.1, zb + 1.16, {'all': MET})
                nbar = max(4, int(ww / 0.35))
                for q in range(nbar + 1):
                    bx = cx - ww / 2 - 0.25 + (ww + 0.5) * q / nbar
                    m.box(bx - 0.02, bx + 0.02, y0 - 0.94, y0 - 0.9, zb + 0.25, zb + 1.1, {'front': MET, 'left': MET, 'right': MET})
            if rnd.random() < 0.3:
                ax = cx + rnd.choice([-1, 1]) * (ww / 2 + 0.55)
                if abs(ax) < W / 2 - 0.5: m.box(ax - 0.4, ax + 0.4, y0 - 0.36, y0, zb + 0.2, zb + 0.75, {'all': uvrect('ac_white', False)})
        if f == sheet_floor:
            m.box(-W * 0.38, W * 0.38, y0 - 0.05, y0 - 0.03, zb + 2.45, zb + 2.95, {'front': uvrect('sign_w_%d' % rnd.randrange(8))})
        elif f <= 4 and rnd.random() < 0.45:   # 위층 가게 간판 띠(2~4층 학원·병원·호프 — 한국 상가는 층마다 간판)
            m.box(-W / 2 + 0.3, W / 2 - 0.3, y0 - 0.22, y0 - 0.02, zb + 0.08, zb + 0.72, {'front': uvrect('sign_h_%d' % rnd.randrange(28)), 'top': MET, 'bottom': MET, 'left': MET, 'right': MET})
    # 돌출 세로 간판
    if F >= 3 and rnd.random() < 0.65:
        sx = (W / 2 - 0.45) * rnd.choice([-1, 1]); vs = 'sign_v_%d' % rnd.randrange(8)
        za = H0 + 0.6; zb2 = za + min(4.6, (F - 1) * FH - 0.8)
        m.box(sx - 0.16, sx + 0.16, y0 - 1.35, y0 - 0.15, za, zb2, {'left': uvrect(vs), 'right': uvrect(vs), 'front': MET, 'back': MET, 'top': MET, 'bottom': MET})
        m.box(sx - 0.04, sx + 0.04, y0 - 0.2, y0, za + 0.3, za + 0.4, {'all': MET}); m.box(sx - 0.04, sx + 0.04, y0 - 0.2, y0, zb2 - 0.4, zb2 - 0.3, {'all': MET})
    # 옆·뒷면 창(줄마다 1~2개)
    side = rnd.choice([-1, 1])
    for f in range(2, F + 1):
        zb = H0 + (f - 2) * FH
        for yy in ([-D * 0.2, D * 0.2] if D > 9 else [0]):
            x = side * (W / 2 + 0.03); k = uvrect(rnd.choice(['win_0', 'win_1', 'win_2', 'win_4']))
            if side > 0: m.quad([(x, yy - 0.7, zb + 0.8), (x, yy + 0.7, zb + 0.8), (x, yy + 0.7, zb + 2.2), (x, yy - 0.7, zb + 2.2)], k)
            else: m.quad([(x, yy + 0.7, zb + 0.8), (x, yy - 0.7, zb + 0.8), (x, yy - 0.7, zb + 2.2), (x, yy + 0.7, zb + 2.2)], k)
        bx = rnd.uniform(-W / 4, W / 4); k = uvrect(rnd.choice(['win_0', 'win_3', 'win_4']))
        m.quad([(bx + 0.8, D / 2 + 0.03, zb + 0.8), (bx - 0.8, D / 2 + 0.03, zb + 0.8), (bx - 0.8, D / 2 + 0.03, zb + 2.2), (bx + 0.8, D / 2 + 0.03, zb + 2.2)], k)
    # v0.11 기둥·띠·모서리·처마·홈통(그림자가 생기는 요철)
    for b in range(nb + 1):
        px = -W / 2 + bw * b; px = min(max(px, -W / 2 + 0.2), W / 2 - 0.2)
        m.box(px - 0.2, px + 0.2, y0 - 0.16, y0, 0, 3.35, {'front': WD, 'left': WD, 'right': WD})
    m.box(-W / 2 - 0.05, W / 2 + 0.05, y0 - 0.06, y0, 0, 0.35, {'front': WD, 'top': WD})
    # 밑동 흙때(옆·뒤 벽, 1.6m) — 앞은 셔터가 가림
    for (pa, pb) in [((W / 2 + 0.006, -D / 2), (W / 2 + 0.006, D / 2)), ((W / 2, D / 2 + 0.006), (-W / 2, D / 2 + 0.006)), ((-W / 2 - 0.006, D / 2), (-W / 2 - 0.006, -D / 2))]:
        m.quad([(pa[0], pa[1], 0), (pb[0], pb[1], 0), (pb[0], pb[1], 1.6), (pa[0], pa[1], 1.6)], G(0, 1, 1, 0.35))
    # 옥상 난간 밑으로 흐른 큰 얼룩(앞면 맨 위층)
    if brnd.random() < 0.7:
        m.quad([(-W / 2 + 0.3, y0 - 0.006, H - 3.2), (W / 2 - 0.3, y0 - 0.006, H - 3.2), (W / 2 - 0.3, y0 - 0.006, H + 0.85), (-W / 2 + 0.3, y0 - 0.006, H + 0.85)], G(0, 0, 1, 1))
    for sx in (-1, 1):
        x = sx * W / 2
        m.box(x - (0.3 if sx > 0 else 0) - 0.02 * sx, x + (0.3 if sx < 0 else 0) - 0.02 * sx, y0 - 0.06, y0 + 0.3, 4.7, H, {'front': WD, 'left': WD, 'right': WD})
    m.box(-W / 2 - 0.15, W / 2 + 0.15, -D / 2 - 0.15, D / 2 + 0.15, H + 0.9, H + 1.02, {'all': WD, 'bottom': WD})
    if brnd.random() < 0.6:
        px = brnd.choice([-1, 1]) * (W / 2 - 0.5); m.cyl(px, y0 - 0.12, 0.3, H + 0.8, 0.06, 6, MET)
        m.box(px - 0.09, px + 0.09, y0 - 0.2, y0, H + 0.7, H + 0.9, {'all': MET})
    # 옥상
    roof = P(rnd.choice(['roof_green', 'roof']), 4.0)
    m.quad([(-W / 2 + 0.2, -D / 2 + 0.2, H + 0.02), (W / 2 - 0.2, -D / 2 + 0.2, H + 0.02), (W / 2 - 0.2, D / 2 - 0.2, H + 0.02), (-W / 2 + 0.2, D / 2 - 0.2, H + 0.02)], roof)
    t = 0.2
    for (a, b, c, d) in [(-W / 2, W / 2, -D / 2, -D / 2 + t), (-W / 2, W / 2, D / 2 - t, D / 2), (-W / 2, -W / 2 + t, -D / 2, D / 2), (W / 2 - t, W / 2, -D / 2, D / 2)]:
        m.box(a, b, c, d, H, H + 0.9, {'all': WR})
    top = H + 1.02
    if rnd.random() < 0.85:
        tx, ty = rnd.uniform(-W / 4, W / 4), rnd.uniform(0, D / 4)
        m.box(tx - 0.9, tx + 0.9, ty - 0.9, ty + 0.9, H, H + 0.6, {'all': MET})
        tr = 0.75 if rnd.random() < 0.6 else 0.55; tk = uvrect(rnd.choice(['tank_blue', 'tank_blue', 'tank_yellow']), False)
        m.cyl(tx, ty, H + 0.6, H + 0.6 + 1.5, tr, 12, tk); top = max(top, H + 2.1)
    if rnd.random() < 0.6:
        sx, sy = (W / 2 - 1.6) * rnd.choice([-1, 1]), D / 2 - 1.6
        m.box(sx - 1.3, sx + 1.3, sy - 1.3, sy + 1.3, H, H + 2.6, {'all': WR}); top = max(top, H + 2.6)
    ob = m.obj('kr_sg_%d' % i, mat)
    return ob, {'name': 'kr_sg_%d' % i, 'w': W, 'd': D, 'floors': F, 'h': round(top, 2), 'wall': wall}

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
mat = None; man = []; allo = []
for i in range(N):
    rnd = random.Random(1000 + i)
    ob, info = building(i, rnd, mat); man.append(info)
    bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True); bpy.context.view_layer.objects.active = ob
    p = os.path.join(OUT, info['name'] + '.glb')
    bpy.ops.export_scene.gltf(filepath=p, export_format='GLB', use_selection=True, export_materials='EXPORT', export_image_format='NONE',
                              export_texcoords=True, export_normals=True, export_tangents=True, export_animations=False, export_yup=True, export_apply=True)
    print('EXPORT', info['name'], 'tris', sum(len(p.vertices) - 2 for p in ob.data.polygons), 'h', info['h'])
    allo.append(ob)
x = 0
for ob, info in zip(allo, man): ob.location.x = x + info['w'] / 2; x += info['w'] + 2
render(allo, os.path.join(REN, 'sg11_sheet.png'))
json.dump(man, open(os.path.join(OUT, 'sg_manifest.json'), 'w'), indent=1)
print('KIT_DONE', len(man))
