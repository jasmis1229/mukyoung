# v0.10b 한국 상가 건물 키트: 3~6층 상가 건물을 무작위 변형으로 만들어 GLB로(아틀라스 sg_atlas.png 한 장 공유)
# 1층 셔터·가게 유리, 간판 띠, 돌출 세로 간판, 위층 창(깨짐·판자·커튼), 창 시트 글자, 층 띠, 실외기, 옥상 난간·물탱크·계단실
# 정면 = Blender -Y (유니티 +Z). 원점 = 바닥 가운데. 사용: blender -b --factory-startup -P build_sangga_v10.py -- <atlas.png> <atlas.json> <출력폴더> <렌더폴더> <개수>
import bpy, bmesh, sys, os, math, json, random
from mathutils import Vector
A = sys.argv[sys.argv.index('--') + 1:]
ATLAS, AJ, OUT, REN, N = A[0], A[1], A[2], A[3], int(A[4])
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

WALLS = ['wall_white', 'wall_beige', 'wall_pink', 'wall_sky', 'wall_mint', 'wall_grey', 'wall_brick', 'wall_yellow']
def building(i, rnd, mat):
    F = rnd.choice([3, 3, 4, 4, 5, 5, 6]); W = rnd.choice([7.5, 9, 10.5, 12, 13.5]); D = rnd.choice([9, 10, 12])
    H0, FH = 4.2, 3.1; H = H0 + (F - 1) * FH
    wall = rnd.choice(WALLS); WR = uvrect(wall, True); WD = uvrect('wall_grey' if wall != 'wall_grey' else 'wall_white', False)
    MET = uvrect('metal_dark', False); m = Mesh(); y0 = -D / 2
    m.box(-W / 2, W / 2, -D / 2, D / 2, 0, H, {'all': WR, 'bottom': None})
    nb = max(1, round(W / 4.5)); bw = W / nb
    # 1층: 셔터 / 가게 유리
    for b in range(nb):
        cx = -W / 2 + bw * (b + 0.5)
        k = rnd.choice(['shutter_0', 'shutter_1', 'shutter_2', 'shutter_3', 'shop_0', 'shop_1'])
        m.box(cx - bw / 2 + 0.25, cx + bw / 2 - 0.25, y0 - 0.04, y0, 0.05, 3.3, {'front': uvrect(k), 'left': MET, 'right': MET, 'top': MET})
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
    for f in range(2, F + 1):
        zb = H0 + (f - 2) * FH
        m.box(-W / 2 - 0.12, W / 2 + 0.12, y0 - 0.12, y0, zb - 0.12, zb + 0.05, {'all': WD, 'bottom': WD})
        for b in range(nb):
            cx = -W / 2 + bw * (b + 0.5); ww = min(bw * 0.66, 3.2)
            k = rnd.choices(['win_0', 'win_4', 'win_1', 'win_5', 'win_2', 'win_3'], [3, 3, 2, 2, 2, 1])[0]
            m.box(cx - ww / 2, cx + ww / 2, y0 - 0.03, y0, zb + 0.75, zb + 2.35, {'front': uvrect(k), 'top': WD})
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
    # 옥상
    roof = uvrect(rnd.choice(['roof_green', 'roof_concrete']), False)
    m.quad([(-W / 2 + 0.2, -D / 2 + 0.2, H + 0.02), (W / 2 - 0.2, -D / 2 + 0.2, H + 0.02), (W / 2 - 0.2, D / 2 - 0.2, H + 0.02), (-W / 2 + 0.2, D / 2 - 0.2, H + 0.02)], roof)
    t = 0.2
    for (a, b, c, d) in [(-W / 2, W / 2, -D / 2, -D / 2 + t), (-W / 2, W / 2, D / 2 - t, D / 2), (-W / 2, -W / 2 + t, -D / 2, D / 2), (W / 2 - t, W / 2, -D / 2, D / 2)]:
        m.box(a, b, c, d, H, H + 0.9, {'all': WR})
    top = H + 0.9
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
mat = material(); man = []; allo = []
for i in range(N):
    rnd = random.Random(1000 + i)
    ob, info = building(i, rnd, mat); man.append(info)
    bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True); bpy.context.view_layer.objects.active = ob
    p = os.path.join(OUT, info['name'] + '.glb')
    bpy.ops.export_scene.gltf(filepath=p, export_format='GLB', use_selection=True, export_materials='NONE',
                              export_texcoords=True, export_normals=True, export_tangents=False, export_animations=False, export_yup=True, export_apply=True)
    print('EXPORT', info['name'], 'tris', sum(len(p.vertices) - 2 for p in ob.data.polygons), 'h', info['h'])
    allo.append(ob)
x = 0
for ob, info in zip(allo, man): ob.location.x = x + info['w'] / 2; x += info['w'] + 2
render(allo, os.path.join(REN, 'sg_sheet.png'))
json.dump(man, open(os.path.join(OUT, 'sg_manifest.json'), 'w'), indent=1)
print('KIT_DONE', len(man))
