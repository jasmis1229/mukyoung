# v0.12 Poly Haven(CC0) 모델 → 게임용 GLB(텍스처 넣음). 식물은 알파 맵을 색 텍스처의 알파로 묶고 '알파 자르기'(glTF MASK)로
# 사용: blender -b --factory-startup -P prep_ph_models.py -- <polyhaven_models 폴더> <출력 폴더>
# 출력 이름: ph_<원래 이름>.glb (유니티 MukWorld.Prop은 'ph_'·'veg_'로 시작하면 glTF 재질을 그대로 씀)
import bpy, sys, os, math
A = sys.argv[sys.argv.index('--') + 1:]
SRC, OUT = A[0], A[1]
os.makedirs(OUT, exist_ok=True)
FOLIAGE = {'grass_bermuda_01', 'weed_plant_02', 'shrub_04', 'shrub_03', 'fern_02', 'nettle_plant', 'dandelion_01', 'grass_medium_02'}
MAXTRI = {'dandelion_01': 12000, 'nettle_plant': 12000, 'shrub_04': 14000, 'shrub_03': 10000, 'weed_plant_02': 10000, 'grass_medium_02': 6000}

def tris(objs): return sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in objs if o.type == 'MESH')

for name in sorted(os.listdir(SRC)):
    g = os.path.join(SRC, name, name + '.gltf')
    if not os.path.exists(g): continue
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=g)
    objs = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    t0 = tris(objs)
    if name in FOLIAGE:
        al = None
        for ext in ('.png', '.jpg'):
            p = os.path.join(SRC, name, 'textures', name + '_alpha_2k' + ext)
            if os.path.exists(p): al = bpy.data.images.load(p); al.colorspace_settings.name = 'Non-Color'
        for m in bpy.data.materials:
            if not m.use_nodes: continue
            nt = m.node_tree; bsdf = next((n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'), None)
            if not bsdf or not al: continue
            ti = nt.nodes.new('ShaderNodeTexImage'); ti.image = al
            uvsrc = next((n for n in nt.nodes if n.type == 'TEX_IMAGE' and n is not ti), None)
            if uvsrc and uvsrc.inputs['Vector'].is_linked: nt.links.new(uvsrc.inputs['Vector'].links[0].from_socket, ti.inputs['Vector'])
            mth = nt.nodes.new('ShaderNodeMath'); mth.operation = 'GREATER_THAN'; mth.inputs[1].default_value = 0.5   # glTF 내보내기가 이걸 '알파 자르기'로 읽음
            nt.links.new(ti.outputs['Color'], mth.inputs[0]); nt.links.new(mth.outputs[0], bsdf.inputs['Alpha'])
            m.use_backface_culling = False
            m.name = 'leaf_' + name
    if name in MAXTRI and t0 > MAXTRI[name]:
        for o in objs:
            d = o.modifiers.new('dec', 'DECIMATE'); d.ratio = MAXTRI[name] / t0
            bpy.context.view_layer.objects.active = o; bpy.ops.object.modifier_apply(modifier='dec')
    for o in objs: o.select_set(True)
    out = os.path.join(OUT, 'ph_' + name + '.glb')
    bpy.ops.export_scene.gltf(filepath=out, export_format='GLB', use_selection=True, export_materials='EXPORT', export_image_format='AUTO',
                              export_texcoords=True, export_normals=True, export_tangents=True, export_animations=False, export_yup=True, export_apply=True)
    xs = [(o.matrix_world @ v.co) for o in objs for v in o.data.vertices]
    h = max(v.z for v in xs) - min(v.z for v in xs); w = max(v.x for v in xs) - min(v.x for v in xs); dd = max(v.y for v in xs) - min(v.y for v in xs)
    print('PH_EXPORT', name, 'tris', t0, '->', tris(objs), 'size %.2f x %.2f x %.2f' % (w, dd, h), '%dKB' % (os.path.getsize(out) // 1024))
print('PH_DONE')
