# v0.9d 기름통 kr_drum (build_base_props_v09a.py 도구 재사용)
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
    p = os.path.join(OUT, 'drum_atlas.png'); img.filepath_raw = p; img.file_format = 'PNG'; img.save(); return p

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



def drum(name, mat):
    # v0.9d 부두 기름통(지름 0.6, 높이 0.9m): 빨간 몸통, 고리 2줄, 노랑·검정 위험 띠, 뚜껑과 마개 — 불가사리전에서 눈에 띄게
    b = B(); R = 0.3; Hh = 0.9
    b.cyl((0, 0, 0), R, Hh, 'p_red', seg=16)
    for z in (0.28, 0.6): b.cyl((0, 0, z), R + 0.015, 0.04, 'c_dark', seg=16)
    b.cyl((0, 0, 0.38), R + 0.008, 0.16, 'yellow', seg=16)
    for k in range(8):   # 검은 빗금(띠 위 작은 판)
        a = k / 8 * math.pi * 2; x, y = math.cos(a) * (R + 0.012), math.sin(a) * (R + 0.012)
        b.box((x, y, 0.46), (0.06, 0.012, 0.15), 'black', rot=a + math.pi / 2)
    b.cyl((0, 0, Hh), R - 0.02, 0.02, 'c_dark', seg=16)
    b.cyl((0.12, 0.05, Hh + 0.02), 0.04, 0.04, 'steel', seg=8)
    b.box((0, -R - 0.005, 0.75), (0.22, 0.01, 0.12), 'white')   # 표식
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
obs = [drum('kr_drum', mat)]
for o in obs: export(o)
for o in obs: render(o)
print('DRUM_DONE')
