# v0.9f: Mixamo 동작 FBX의 길이와 '타격 순간'(손·발이 몸에서 가장 멀리 뻗는 프레임)을 잰다
import bpy, sys, json, os
from mathutils import Vector
d = sys.argv[sys.argv.index('--') + 1]
out = {}
for fn in sorted(os.listdir(d)):
    if not fn.endswith('.fbx'): continue
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=os.path.join(d, fn))
    arm = next(o for o in bpy.context.scene.objects if o.type == 'ARMATURE')
    act = arm.animation_data.action
    f0, f1 = [int(x) for x in act.frame_range]
    sc = bpy.context.scene; fps = sc.render.fps
    bones = ['mixamorig:LeftHand', 'mixamorig:RightHand', 'mixamorig:LeftFoot', 'mixamorig:RightFoot']
    rows = []
    for f in range(f0, f1 + 1):
        sc.frame_set(f)
        hip = arm.matrix_world @ arm.pose.bones['mixamorig:Hips'].head
        r = [f]
        for b in bones:
            p = arm.matrix_world @ arm.pose.bones[b].head
            v = p - hip
            r.append(round((Vector((v.x, v.y, 0))).length, 3)); r.append(round(p.z, 2))
        r.append(round(hip.z, 2))
        rows.append(r)
    out[fn] = {'f0': f0, 'f1': f1, 'fps': fps, 'rows': rows}
json.dump(out, open(os.path.join(d, 'probe.json'), 'w'))
print('PROBE_OK', list(out))
