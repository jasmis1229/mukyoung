# v0.13: 먼 나무 임포스터 — veg_tree_0~3을 옆에서 찍은 알파 그림 4칸(가로 4 × 512) 아틀라스
#   먼 산의 팔면체 덩어리 나무(사용자: "나무가 둥글기만 해서 짜친다")를 교차 판 2장으로 바꾸려고
#   빛은 유니티에서 주므로 색(알베도)만 굽는다: 재질을 '텍스처 색 → 방출'로 바꿔 렌더
# 사용: blender -b --factory-startup -P render_impostors.py -- <veg 폴더> <출력 png>
import bpy, sys, os
import numpy as np
from mathutils import Vector
A = sys.argv[sys.argv.index('--') + 1:]
SRC, OUT = A[0], A[1]
C = 512
names = ['veg_tree_0', 'veg_tree_1', 'veg_tree_2', 'veg_tree_3']
atlas = np.zeros((C, C * len(names), 4), np.float32)
info = []
for k, nm in enumerate(names):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=os.path.join(SRC, nm + '.glb'))
    for m in bpy.data.materials:
        if not m.use_nodes: continue
        nt = m.node_tree; b = next((n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'), None)
        if not b: continue
        img = None
        for l in nt.links:
            if l.to_socket == b.inputs['Base Color'] and l.from_node.type == 'TEX_IMAGE': img = l.from_node
        out = next(n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL')
        em = nt.nodes.new('ShaderNodeEmission'); tr = nt.nodes.new('ShaderNodeBsdfTransparent'); mx = nt.nodes.new('ShaderNodeMixShader')
        if img:
            nt.links.new(img.outputs['Color'], em.inputs['Color'])
            gt = nt.nodes.new('ShaderNodeMath'); gt.operation = 'GREATER_THAN'; gt.inputs[1].default_value = 0.5
            nt.links.new(img.outputs['Alpha'], gt.inputs[0]); nt.links.new(gt.outputs[0], mx.inputs[0])
        else:
            em.inputs['Color'].default_value = b.inputs['Base Color'].default_value; mx.inputs[0].default_value = 1
        nt.links.new(tr.outputs[0], mx.inputs[1]); nt.links.new(em.outputs[0], mx.inputs[2]); nt.links.new(mx.outputs[0], out.inputs['Surface'])
    obs = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    vs = [o.matrix_world @ v.co for o in obs for v in o.data.vertices]
    mn = Vector((min(v.x for v in vs), min(v.y for v in vs), min(v.z for v in vs))); mx_ = Vector((max(v.x for v in vs), max(v.y for v in vs), max(v.z for v in vs)))
    w = max(mx_.x - mn.x, mx_.y - mn.y); h = mx_.z - mn.z; s = max(w, h) * 1.02
    sc = bpy.context.scene; sc.render.engine = 'BLENDER_EEVEE'; sc.render.resolution_x = sc.render.resolution_y = C
    sc.render.film_transparent = True; sc.view_settings.view_transform = 'Standard'
    cd = bpy.data.cameras.new('c'); cd.type = 'ORTHO'; cd.ortho_scale = s
    cam = bpy.data.objects.new('c', cd); sc.collection.objects.link(cam); sc.camera = cam
    cx, cy = (mn.x + mx_.x) / 2, (mn.y + mx_.y) / 2
    cam.location = (cx, mn.y - 50, mn.z + s / 2); cam.rotation_euler = (1.5708, 0, 0)
    p = os.path.join(os.path.dirname(OUT), nm + '_imp.png'); sc.render.filepath = p; bpy.ops.render.render(write_still=True)
    im = bpy.data.images.load(p); a = np.empty(C * C * 4, np.float32); im.pixels.foreach_get(a); a = a.reshape(C, C, 4)
    # 투명한 곳에 가장자리 색을 번지게(밉맵에서 검은 테두리가 생기지 않게)
    col = a[..., :3].copy(); msk = (a[..., 3] > 0.5).astype(np.float32)
    for _ in range(24):
        acc = np.zeros_like(col); cnt = np.zeros(msk.shape, np.float32)
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            acc += np.roll(np.roll(col * msk[..., None], dy, 0), dx, 1); cnt += np.roll(np.roll(msk, dy, 0), dx, 1)
        fill = (msk == 0) & (cnt > 0)
        col[fill] = acc[fill] / cnt[fill][:, None]; msk = np.maximum(msk, fill.astype(np.float32))
    a[..., :3] = col; a[..., 3] = (a[..., 3] > 0.5).astype(np.float32)
    atlas[:, k * C:(k + 1) * C] = a
    info.append((nm, round(s, 3), round(h, 3)))
    print('IMP', nm, 'frame=%.2f h=%.2f w=%.2f' % (s, h, w))
im = bpy.data.images.new('atlas', C * len(names), C, alpha=True)
im.pixels.foreach_set(atlas.ravel()); im.filepath_raw = OUT; im.file_format = 'PNG'; im.save()
print('IMP_DONE', info)
