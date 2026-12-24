# v0.11 폐허 키트(PBR): 무너진 복도식 아파트 3동, 잔해 더미 3개 — 벽·잔해·녹은 Poly Haven 재질 슬롯(pbr_*), 창·동 번호는 아틀라스
# 사용: blender -b --factory-startup -P build_ruins_v11.py -- <atlas.png> <atlas.json> <출력폴더> <렌더폴더> 0 <PolyHaven폴더>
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
    path = ATLAS if not n.startswith('pbr_') else os.path.join(PH, PH_TEX.get(n[4:], 'rough_concrete') + '_Diffuse.jpg')
    if os.path.exists(path):
        t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(path, check_existing=True)
        nt.links.new(t.outputs['Color'], bsdf.inputs['Base Color'])
    bsdf.inputs['Metallic'].default_value = 0; bsdf.inputs['Roughness'].default_value = 0.1 if n == 'atlas_glass' else 0.8
    _mats[n] = m; return m

def C(n): return uvrect(n, False)
def F(n): return uvrect(n, True)

def tower(m, rnd, k):   # 무너진 아파트(15층, 복도식): 앞 = -y 발코니 면, 옆 벽에 동 번호, 위쪽은 칸마다 높이가 들쭉날쭉(부서짐)
    NF = rnd.choice([13, 15, 15, 17]); FH = 2.8; NB = 10; BW = 3.4; W = NB * BW; D = 11.0
    WALL = P(['wall_white', 'wall_grey', 'wall_beige'][k % 3], 3.0); DEB = P('debris', 2.5); MET = P('metal', 1.5); RU = P('rust', 1.0)
    tops = []
    for b in range(NB):
        lost = 0
        if rnd.random() < 0.55: lost = rnd.choice([1, 2, 3, 4, 6])
        if b in (3, 4, 5) and rnd.random() < 0.7: lost = max(lost, rnd.choice([4, 6, 8]))   # 가운데가 크게 무너짐
        tops.append(NF - lost)
    y0 = -D / 2
    for b in range(NB):
        x0 = -W / 2 + b * BW; x1 = x0 + BW; Hc = tops[b] * FH
        faces = {'front': WALL, 'back': WALL, 'top': DEB}
        if b == 0: faces['left'] = WALL
        if b == NB - 1: faces['right'] = WALL
        # 이웃보다 높은 칸은 옆면이 드러남(부서진 단면)
        if b > 0 and tops[b - 1] < tops[b]: faces['left'] = DEB
        if b < NB - 1 and tops[b + 1] < tops[b]: faces['right'] = DEB
        m.box(x0, x1, -D / 2, D / 2, 0, Hc, faces)
        for f in range(tops[b]):
            zb = f * FH
            if f > 0:   # 발코니 판 + 난간
                m.box(x0 + 0.05, x1 - 0.05, y0 - 1.1, y0, zb - 0.12, zb + 0.02, {'all': WALL, 'bottom': WALL})
                if rnd.random() < 0.9: m.box(x0 + 0.05, x1 - 0.05, y0 - 1.12, y0 - 1.02, zb + 0.02, zb + 1.0, {'front': WALL, 'back': WALL, 'top': WALL})
            wk = rnd.choices(['win_0', 'win_1', 'win_2', 'win_3', 'win_4', 'win_5'], [2, 3, 3, 1, 2, 2])[0]
            m.box(x0 + 0.5, x1 - 0.5, y0 - 0.03, y0, zb + 0.5, zb + 2.3, {'front': F(wk)})
            # 뒤(복도 쪽) 창
            if rnd.random() < 0.7: m.quad([(x1 - 0.9, D / 2 + 0.03, zb + 0.9), (x0 + 0.9, D / 2 + 0.03, zb + 0.9), (x0 + 0.9, D / 2 + 0.03, zb + 2.0), (x1 - 0.9, D / 2 + 0.03, zb + 2.0)], F('win_1'))
        if tops[b] < NF:   # 끊긴 철근
            for r in range(rnd.randint(2, 5)):
                rx = rnd.uniform(x0 + 0.3, x1 - 0.3); ry = rnd.uniform(-D / 2 + 0.5, D / 2 - 0.5); hh = rnd.uniform(0.6, 2.2)
                m.box(rx - 0.04, rx + 0.04, ry - 0.04, ry + 0.04, Hc, Hc + hh, {'all': RU})
    # 옆 벽 동 번호(왼쪽 끝 칸이 높을 때만 보이는 위치)
    zt = min(tops[0], tops[-1]) * FH - 4.5
    if zt > 6:
        n = F('apt_num_%d' % (k % 3))
        m.quad([(-W / 2 - 0.03, D / 2 - 1.5, zt - 3.5), (-W / 2 - 0.03, -D / 2 + 1.5, zt - 3.5), (-W / 2 - 0.03, -D / 2 + 1.5, zt + 3.5), (-W / 2 - 0.03, D / 2 - 1.5, zt + 3.5)], n)
        m.quad([(W / 2 + 0.03, -D / 2 + 1.5, zt - 3.5), (W / 2 + 0.03, D / 2 - 1.5, zt - 3.5), (W / 2 + 0.03, D / 2 - 1.5, zt + 3.5), (W / 2 + 0.03, -D / 2 + 1.5, zt + 3.5)], n)
    # 옥상 물탱크(남은 칸 위)
    hb = max(range(NB), key=lambda b: tops[b])
    if tops[hb] == NF:
        cx = -W / 2 + (hb + 0.5) * BW; m.box(cx - 1.2, cx + 1.2, -1.2, 1.2, NF * FH, NF * FH + 2.4, {'all': WALL})
    # 무너진 칸 아래 잔해 더미(바닥)
    for b in range(NB):
        if tops[b] <= NF - 4:
            cx = -W / 2 + (b + 0.5) * BW
            for r in range(5):
                s = rnd.uniform(0.8, 1.8); px = cx + rnd.uniform(-2, 2); py = y0 - rnd.uniform(1.5, 4.5)
                m.box(px - s, px + s * 0.8, py - s * 0.7, py + s * 0.6, 0, s * 0.7, {'all': DEB, 'bottom': None})
    return max(tops) * FH + (2.4 if tops[hb] == NF else 2.2)

def rubble(m, rnd):   # 잔해 더미: 콘크리트·벽 조각 + 녹슨 철근
    cells = ['debris', 'debris', 'debris', 'wall_beige', 'wall_white', 'rust', 'debris']; top = 0
    for i in range(rnd.randint(12, 18)):
        r = 2.0 * (1 - i / 22); a = rnd.uniform(0, 6.28); d = rnd.uniform(0, r)
        cx, cy = math.cos(a) * d, math.sin(a) * d; s = rnd.uniform(0.25, 0.7); z0 = max(0, (1 - d / 2.2) * 0.9 - s * 0.5) * rnd.uniform(0.6, 1)
        m.box(cx - s, cx + s * rnd.uniform(0.6, 1.4), cy - s * rnd.uniform(0.5, 1), cy + s, z0, z0 + s * rnd.uniform(0.5, 1.1), {'all': P(rnd.choice(cells), 1.5), 'bottom': None})
        top = max(top, z0 + s * 1.1)
    for i in range(rnd.randint(2, 4)):
        rx, ry = rnd.uniform(-1, 1), rnd.uniform(-1, 1); hh = rnd.uniform(0.8, 1.6)
        m.box(rx - 0.03, rx + 0.03, ry - 0.03, ry + 0.03, 0.3, 0.3 + hh, {'all': P('rust', 1.0)}); top = max(top, 0.3 + hh)
    return top

def render2(objs, path):
    sc = bpy.context.scene; sc.render.engine = 'BLENDER_WORKBENCH'
    sh = sc.display.shading; sh.light = 'STUDIO'; sh.color_type = 'TEXTURE'; sh.show_object_outline = True
    sc.render.resolution_x = 1800; sc.render.resolution_y = 800
    cd = bpy.data.cameras.new('c'); cd.type = 'ORTHO'; cam = bpy.data.objects.new('c', cd); sc.collection.objects.link(cam); sc.camera = cam
    xs = [o.location.x for o in objs]; cd.ortho_scale = max(xs) - min(xs) + 45
    ctr = Vector(((max(xs) + min(xs)) / 2, 0, 20))
    d = Vector((math.sin(math.radians(25)), -math.cos(math.radians(25)), math.sin(math.radians(14)))).normalized()
    cam.location = ctr + d * 300; cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler(); cd.clip_end = 2000
    sc.render.filepath = path; bpy.ops.render.render(write_still=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
mat = None; man = []; allo = []
items = [('kr_tower_%d' % k, (lambda k: lambda m: tower(m, random.Random(300 + k), k))(k)) for k in range(3)]
items += [('kr_st_rubble_%d' % k, (lambda k: lambda m: rubble(m, random.Random(400 + k)))(k)) for k in range(3)]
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
for ob, info in zip(allo, man): ob.location.x = x + info['w'] / 2; x += info['w'] + 3
render2(allo, os.path.join(REN, 'ruin11_sheet.png'))
json.dump(man, open(os.path.join(OUT, 'ruin_manifest.json'), 'w'), indent=1)
print('RUIN_DONE', len(man))
