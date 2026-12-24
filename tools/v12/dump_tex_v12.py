# v0.12b: GLB(ph_/veg_/tp_) 재질 텍스처 → 유니티가 압축할 PNG로 꺼냄
#   까닭: glTFast는 GLB 안 텍스처를 압축 없이 들여와(2K 한 장 ≈ 21MB) v0.12a 빌드가 648MB → 1115MB로 커짐
#   유니티 MukWorld.GltfLit가 재질 이름으로 이 PNG를 찾아 URP Lit 재질(압축 텍스처, 같은 이름은 같이 씀)을 만듦
# 출력(키 = veg_는 재질 이름만(나무·풀이 잎·껍질을 같이 씀), 그 밖은 '<파일>__<재질>'):
#   <키>_d.png  색(+알파)   <키>_n.png  노멀(OpenGL)   <키>_ms.png  R=금속, A=매끄러움(1-거칠기)   <키>.clip  알파 자르기 표시
# 사용: blender -b --factory-startup -P dump_tex_v12.py -- <출력 폴더> <glb...>
import bpy, sys, os, re
import numpy as np
A = sys.argv[sys.argv.index('--') + 1:]
OUT = A[0]; os.makedirs(OUT, exist_ok=True)
MAX = 1024
san = lambda s: re.sub(r'[^A-Za-z0-9]', '_', s)

def src_img(sock):
    """소켓으로 들어오는 링크를 거슬러 처음 만나는 이미지 노드"""
    seen = 0
    while sock and sock.is_linked and seen < 8:
        n = sock.links[0].from_node; seen += 1
        if n.type == 'TEX_IMAGE': return n.image
        nxt = None
        for i in n.inputs:
            if i.is_linked: nxt = i; break
        sock = nxt
    return None

def pix(im):
    im = im.copy() if False else im
    w, h = im.size
    if w > MAX or h > MAX: im.scale(min(w, MAX), min(h, MAX)); w, h = im.size
    a = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(a)
    return a.reshape(h, w, 4), w, h

def save(arr, path, srgb):
    h, w = arr.shape[:2]
    im = bpy.data.images.new('o', w, h, alpha=True, float_buffer=False)
    im.colorspace_settings.name = 'sRGB' if srgb else 'Non-Color'
    im.pixels.foreach_set(arr.astype(np.float32).ravel())
    im.filepath_raw = path; im.file_format = 'PNG'; im.save(); bpy.data.images.remove(im)

done = set()
for g in A[1:]:
    file = os.path.splitext(os.path.basename(g))[0]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=g)
    for m in bpy.data.materials:
        if not m.use_nodes: continue
        b = next((n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None)
        if not b: continue
        mn = re.sub(r'\.\d{3}$', '', m.name)
        key = san(mn) if file.startswith('veg_') else file + '__' + san(mn)
        if key in done: continue
        done.add(key)
        info = []
        bc = src_img(b.inputs['Base Color'])
        if bc:
            a, w, h = pix(bc)
            clip = float((a[..., 3] < 0.5).mean()) > 0.01
            save(a, os.path.join(OUT, key + '_d.png'), True)
            if clip: open(os.path.join(OUT, key + '.clip'), 'w').write('1')
            info.append('d %dx%d clip=%s' % (w, h, clip))
        nm = next((n for n in m.node_tree.nodes if n.type == 'NORMAL_MAP'), None)
        ni = src_img(nm.inputs['Color']) if nm else None
        if ni:
            a, w, h = pix(ni); a[..., 3] = 1; save(a, os.path.join(OUT, key + '_n.png'), False); info.append('n')
        ri = src_img(b.inputs['Roughness'])
        if ri:
            a, w, h = pix(ri); o = np.zeros_like(a)
            mi = src_img(b.inputs['Metallic'])
            o[..., 0] = a[..., 2] if mi is ri else 0.0   # glTF 금속·거칠기 한 장: G = 거칠기, B = 금속
            o[..., 3] = 1.0 - a[..., 1]
            save(o, os.path.join(OUT, key + '_ms.png'), False); info.append('ms')
        print('DUMP', key, ' '.join(info), 'rough=%.2f' % b.inputs['Roughness'].default_value)
print('DUMP_DONE', len(done))
