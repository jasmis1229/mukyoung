import bpy, sys, os
fn = sys.argv[sys.argv.index('--') + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=fn)
print('ACTIONS', [(a.name, tuple(a.frame_range)) for a in bpy.data.actions])
arm = next(o for o in bpy.context.scene.objects if o.type == 'ARMATURE')
print('ARM', arm.name, arm.animation_data.action.name if arm.animation_data and arm.animation_data.action else None)
sc = bpy.context.scene
for f in range(1, 57, 5):
    sc.frame_set(f)
    h = arm.matrix_world @ arm.pose.bones['mixamorig:Hips'].head
    lf = arm.matrix_world @ arm.pose.bones['mixamorig:LeftFoot'].head
    rf = arm.matrix_world @ arm.pose.bones['mixamorig:RightFoot'].head
    print('F', f, [round(x, 2) for x in h], [round(x, 2) for x in lf], [round(x, 2) for x in rf])
