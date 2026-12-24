# v0.12 풀·잡초 파일 안의 변형(따로 놓인 덩어리) 목록: 이름, 크기, 삼각형
import bpy, sys, os
A = sys.argv[sys.argv.index('--') + 1:]
for f in sorted(os.listdir(A[0])):
    if not f.endswith('.glb'): continue
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=os.path.join(A[0], f))
    tops = [o for o in bpy.context.scene.objects if o.parent is None]
    print('FILE', f, 'tops', len(tops))
    for i, o in enumerate(tops):
        ms = [o] + [c for c in o.children_recursive]
        vs = [(m.matrix_world @ v.co) for m in ms if m.type == 'MESH' for v in m.data.vertices]
        if not vs: continue
        mn = [min(v[k] for v in vs) for k in range(3)]; mx = [max(v[k] for v in vs) for k in range(3)]
        print('  PART', i, o.name, 'size %.2f %.2f %.2f' % tuple(mx[k] - mn[k] for k in range(3)), 'ctr %.2f %.2f' % ((mn[0] + mx[0]) / 2, (mn[1] + mx[1]) / 2), 'verts', len(vs))
