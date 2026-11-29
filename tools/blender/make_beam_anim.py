# v0.7f 묵영파 발사 동작을 Blender에서 직접 만든다(PossBody의 Mixamo 뼈대 그대로).
# Tripo 'AI 애니메이션'(글→동작)을 2번 시도했지만 두 손을 앞으로 내미는 동작이 제대로 안 나와서(허리춤 자세만 반복) 직접 키를 잡음.
# 키 자세(30fps): 0 준비 → 12 충전(다리 넓게·허리 낮춤·상체 오른쪽으로 틀고 뒤로, 두 손을 오른쪽 허리에 겹침) → 36 충전 유지(떨림)
#               → 40 발사(상체 정면·앞으로 숙임, 두 팔 앞으로 쭉, 손목 붙임) → 84 유지(반동 떨림) → 96 준비로 복귀
# 팔·다리는 2관절 해석식으로 계산(유니티 ArmAim과 같은 식)해서 회전 키로 넣음. 결과: Characters/PossBeam/PossBeam.fbx (클립 'beam')
import bpy, mathutils, math, os, sys
from mathutils import Vector, Matrix, Quaternion
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
P = dict(a.split("=") for a in argv)
ROOT = r"C:\Users\USER\Documents\Mukyoung"; A = ROOT + r"\MukyoungUnity\Assets\Characters"
OUT = ROOT + r"\blend_poss"
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=A + r"\PossBody\PossBody.fbx")
arm = next(o for o in bpy.context.scene.objects if o.type == 'ARMATURE')
body = next(o for o in bpy.context.scene.objects if o.type == 'MESH')
for a in list(bpy.data.actions): bpy.data.actions.remove(a)
pb = arm.pose.bones; MW = arm.matrix_world; MWi = MW.inverted()
def B(n): return pb["mixamorig:" + n]
for p in pb: p.rotation_mode = 'QUATERNION'
def upd(): bpy.context.view_layer.update()
def W(p, tail=False): return MW @ (p.tail if tail else p.head)          # 월드 위치(포즈 반영)
def rest(): 
    for p in pb: p.location = (0, 0, 0); p.rotation_quaternion = (1, 0, 0, 0); p.scale = (1, 1, 1)
    upd()
rest()
# 몸 방향: 얼굴 앞 = 월드 -Y 로 가정하고 확인(손 위치로 오른쪽 결정)
f = Vector((0, -1, 0)); up = Vector((0, 0, 1))
r = (W(B("RightHand")) - W(B("LeftHand"))); r.z = 0; r.normalize()
print("RIGHT_DIR", tuple(round(x, 3) for x in r), "fwd x right", tuple(round(x, 3) for x in f.cross(up)))
H = W(B("Head")).z; S = (W(B("RightArm")) - W(B("LeftArm"))).length
feetL0, feetR0 = W(B("LeftFoot")), W(B("RightFoot"))
print("H %.3f shoulderW %.3f" % (H, S))

def rot_world(p, q):
    """뼈를 머리 위치 기준으로 월드 회전 q만큼 돌림"""
    m = MW @ p.matrix; h = m.translation.copy()
    m2 = Matrix.Translation(h) @ q.to_matrix().to_4x4() @ Matrix.Translation(-h) @ m
    p.matrix = MWi @ m2; upd()

def aim(p, child_pos_fn, target):
    cur = child_pos_fn() - W(p); want = target - W(p)
    if cur.length < 1e-6 or want.length < 1e-6: return
    rot_world(p, cur.rotation_difference(want))

def two_bone(up_b, lo_b, end_b, target, pole):
    a = (W(lo_b) - W(up_b)).length; b = (W(end_b) - W(lo_b)).length
    to = target - W(up_b); d = max(abs(a - b) + 1e-4, min(to.length, (a + b) * 0.999)); dr = to.normalized()
    cosA = (a * a + d * d - b * b) / (2 * a * d)
    side = pole - dr * pole.dot(dr)
    if side.length < 1e-6: side = Vector((0, 0, -1)) - dr * (-dr.z)
    side.normalize()
    elbow = W(up_b) + dr * (cosA * a) + side * (math.sqrt(max(0, 1 - cosA * cosA)) * a)
    aim(up_b, lambda: W(lo_b), elbow)
    aim(lo_b, lambda: W(end_b), W(up_b) + dr * d)

def pose(drop=0.0, spread=0.0, twist=0.0, lean=0.0, hands=None, gap=0.04, poleL=None, poleR=None, hold_feet=True):
    rest()
    hip = B("Hips")
    # 허리 낮추기(뼈대 공간에서 위치 이동)
    m = MW @ hip.matrix; m.translation = m.translation + Vector((0, 0, -drop)); hip.matrix = MWi @ m; upd()
    # 상체: 비틀기(+면 오른쪽으로) 와 앞뒤 기울기(+면 앞으로)
    for n, k in [("Spine", 0.35), ("Spine1", 0.35), ("Spine2", 0.3)]:
        rot_world(B(n), Quaternion(up, -math.radians(twist) * k * (1 if r.x < 0 else -1)) @ Quaternion(f.cross(up), -math.radians(lean) * k))
    # 머리는 정면 유지(목·머리로 비틀기 되돌림)
    rot_world(B("Neck"), Quaternion(up, math.radians(twist) * 0.5 * (1 if r.x < 0 else -1)))
    # 다리: 발을 좌우로 벌려 바닥에 붙임
    if hold_feet:
        fl = feetL0 - r * spread; fr = feetR0 + r * spread
        two_bone(B("LeftUpLeg"), B("LeftLeg"), B("LeftFoot"), fl, f - r * 0.3)
        two_bone(B("RightUpLeg"), B("RightLeg"), B("RightFoot"), fr, f + r * 0.3)
    if hands:
        tl, tr = hands()
        two_bone(B("LeftArm"), B("LeftForeArm"), B("LeftHand"), tl, poleL)
        two_bone(B("RightArm"), B("RightForeArm"), B("RightHand"), tr, poleR)

def key(frame):
    for p in pb:
        p.keyframe_insert("rotation_quaternion", frame=frame)
    B("Hips").keyframe_insert("location", frame=frame)

def chest(): return W(B("Spine2"))
def hipC(): return W(B("Hips"))
DROP = H * 0.07; SPR = S * 0.35
def h_ready():
    c = hipC(); return c - r * S * 0.55 + f * S * 0.25 + up * S * 0.15, c + r * S * 0.55 + f * S * 0.25 + up * S * 0.15
def h_charge():
    c = hipC() + r * S * 0.62 - f * S * 0.15 + up * S * 0.2
    return c + up * gapv(), c - up * gapv()
def h_fire(push=1.0):
    c = chest() + f * S * 1.55 * push + up * S * 0.05
    return c - r * S * 0.06, c + r * S * 0.06
_g = [0.04]
def gapv(): return S * 0.12
poleArmChargeL = -f * 0.4 - up * 0.6 + r * 0.3; poleArmChargeR = -f * 0.2 - up * 0.6 + r * 0.8
poleFire = -up
seq = [
    (0,  dict(drop=0, spread=0, twist=0, lean=0, hands=h_ready, poleL=-up - r * 0.5, poleR=-up + r * 0.5)),
    (12, dict(drop=DROP, spread=SPR, twist=32, lean=-8, hands=h_charge, poleL=poleArmChargeL, poleR=poleArmChargeR)),
    (24, dict(drop=DROP * 1.1, spread=SPR, twist=36, lean=-10, hands=h_charge, poleL=poleArmChargeL, poleR=poleArmChargeR)),
    (36, dict(drop=DROP * 1.15, spread=SPR, twist=38, lean=-11, hands=h_charge, poleL=poleArmChargeL, poleR=poleArmChargeR)),
    (40, dict(drop=DROP, spread=SPR, twist=-4, lean=12, hands=lambda: h_fire(1.0), poleL=poleFire - r * 0.6, poleR=poleFire + r * 0.6)),
    (48, dict(drop=DROP * 0.95, spread=SPR, twist=0, lean=8, hands=lambda: h_fire(0.97), poleL=poleFire - r * 0.6, poleR=poleFire + r * 0.6)),
    (66, dict(drop=DROP, spread=SPR, twist=0, lean=9, hands=lambda: h_fire(1.0), poleL=poleFire - r * 0.6, poleR=poleFire + r * 0.6)),
    (84, dict(drop=DROP * 0.9, spread=SPR, twist=0, lean=7, hands=lambda: h_fire(0.96), poleL=poleFire - r * 0.6, poleR=poleFire + r * 0.6)),
    (96, dict(drop=0, spread=0, twist=0, lean=0, hands=h_ready, poleL=-up - r * 0.5, poleR=-up + r * 0.5)),
]
sc = bpy.context.scene; sc.render.fps = 30; sc.frame_start = 0; sc.frame_end = 96
for fr, kw in seq:
    pose(**kw); key(fr)
act = arm.animation_data.action; act.name = "beam"
try:
    fcs = act.fcurves if hasattr(act, "fcurves") and len(act.fcurves) else act.layers[0].strips[0].channelbags[0].fcurves
except Exception: fcs = []
for fc in fcs:
    for k in fc.keyframe_points: k.interpolation = 'BEZIER'
print("KEYS", len(fcs))

# 점검 렌더: 3/4 앞에서 프레임 0, 20, 38, 42, 60
sc.render.engine = 'BLENDER_WORKBENCH'; sc.render.resolution_x = 360; sc.render.resolution_y = 480
wd = bpy.data.worlds.new('bg'); wd.color = (0.45, 0.47, 0.52); sc.world = wd
sc.display.shading.color_type = 'TEXTURE'; sc.display.shading.light = 'STUDIO'
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
cam.data.type = 'ORTHO'; cam.data.ortho_scale = 1.6
for fr in [0, 20, 38, 42, 60]:
    sc.frame_set(fr)
    for name, loc, rotz in [("q", (-1.8, -2.4, 0.75), -37), ("side", (-3.0, 0, 0.75), -90)]:
        cam.location = loc; cam.rotation_euler = (math.radians(88), 0, math.radians(rotz))
        sc.render.filepath = os.path.join(OUT, f"beam_{fr:02d}_{name}.png"); bpy.ops.render.render(write_still=True)

if P.get("export", "0") == "1":
    D = A + r"\PossBeam"; os.makedirs(D, exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT'); arm.select_set(True); body.select_set(True)
    bpy.ops.export_scene.fbx(filepath=D + r"\PossBeam.fbx", use_selection=True, object_types={'ARMATURE', 'MESH'},
                             add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False,
                             bake_anim_force_startend_keying=True, path_mode='STRIP', primary_bone_axis='Y', secondary_bone_axis='X')
    print("EXPORTED", os.path.getsize(D + r"\PossBeam.fbx"))
print("DONE")
