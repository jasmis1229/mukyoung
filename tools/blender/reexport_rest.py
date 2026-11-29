# FBX를 불러와 애니메이션을 빼고 '정지(바인드) 자세'만으로 다시 내보낸다.
# Hero.fbx는 유니티에서 기본 자세가 첫 애니메이션 프레임으로 잡혀 휴머노이드 리타겟이 틀어졌다(팔이 위로).
import bpy, sys, os, shutil
src, dst = sys.argv[sys.argv.index("--") + 1:][:2]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
arm = next(o for o in bpy.context.scene.objects if o.type == 'ARMATURE')
if arm.animation_data: arm.animation_data.action = None
for a in list(bpy.data.actions): bpy.data.actions.remove(a)
for p in arm.pose.bones: p.matrix_basis.identity()
os.makedirs(os.path.dirname(dst), exist_ok=True)
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={'ARMATURE', 'MESH'}, add_leaf_bones=False,
                         bake_anim=False, path_mode='STRIP', mesh_smooth_type='FACE', primary_bone_axis='Y', secondary_bone_axis='X')
print("REEXPORTED", dst, os.path.getsize(dst), "mats", [m.name for m in bpy.data.materials])
