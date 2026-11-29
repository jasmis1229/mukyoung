# 빙의체: 해태 가면 머리(GLB)를 몸통(FBX, Mixamo 뼈) 목에 맞춰 붙이고 뼈 가중치를 줘서 한 몸으로 내보낸다.
# 머리 = Head 뼈 100%, 갈기(머리 뒤로 늘어진 털)는 높이에 따라 Neck → Spine2 → Spine1 → Spine 으로 넘어가게.
# v0.7e: 사람 목 모양(neck=1). 결과: Characters/PossFull/PossFull.fbx (메쉬+뼈만, 애니메이션은 기존 PossBody 클립을 휴머노이드로 재사용)
import bpy, mathutils, os, sys, math, shutil
import numpy as np
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
P = dict(a.split("=") for a in argv)
S = float(P.get("s", 0.53)); CHIN = float(P.get("chin", 0.546)); SKY = float(P.get("sky", -0.065))
TCHIN = float(P.get("tchin", 0.945)); TY = float(P.get("ty", -0.02)); EXPORT = P.get("export", "0") == "1"
TILT = float(P.get("tilt", 0))
ROOT = r"C:\Users\USER\Documents\Mukyoung"
A = ROOT + r"\MukyoungUnity\Assets\Characters"
OUT = ROOT + r"\blend_poss"; os.makedirs(OUT, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=A + r"\PossBody\PossBody.fbx")
arm = next(o for o in bpy.context.scene.objects if o.type == 'ARMATURE')
body = next(o for o in bpy.context.scene.objects if o.type == 'MESH')
print("ACTIONS", [a.name for a in bpy.data.actions])
before = set(bpy.context.scene.objects)
bpy.ops.import_scene.gltf(filepath=P.get("head", A + r"\PossHead\PossHead.glb"))
head = next(o for o in set(bpy.context.scene.objects) - before if o.type == 'MESH')
# 머리 노드의 부모(빈 오브젝트) 제거, 변환 적용
mw = head.matrix_world.copy(); head.parent = None; head.matrix_world = mw
for o in list(set(bpy.context.scene.objects) - before - {head}): bpy.data.objects.remove(o)
bpy.ops.object.select_all(action='DESELECT'); head.select_set(True); bpy.context.view_layer.objects.active = head
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

# 배치: 턱 끝(0, SKY, CHIN) → (목x, TY, TCHIN), 크기 S, 앞뒤 기울기 TILT(도)
hb = arm.data.bones["mixamorig:Head"]; neckx = (arm.matrix_world @ hb.head_local).x
M = (mathutils.Matrix.Translation((neckx, TY, TCHIN)) @ mathutils.Matrix.Rotation(math.radians(TILT), 4, 'X')
     @ mathutils.Matrix.Scale(S, 4) @ mathutils.Matrix.Translation((0, -SKY, -CHIN)))
head.data.transform(M); head.data.update()

# 재질 이름 정리 + 머리 텍스처 저장
for o, nm in [(body, "PossBody"), (head, "PossHead")]:
    for slot in o.material_slots:
        if slot.material: slot.material.name = nm
img = None
for n in head.material_slots[0].material.node_tree.nodes:
    if n.type == 'TEX_IMAGE' and n.image and ('base' in n.image.name.lower() or img is None):
        if img is None or 'base' in n.image.name.lower(): img = n.image
print("HEAD_IMG", img.name if img else None, img.size[:] if img else None)

# 가면 영역(얼굴 앞쪽 + 뿔)을 별도 재질 'PossMask'로 → 유니티에서 청동색으로 칠함(콘셉트: 청동 해태 가면 + 먹 검정 갈기)
import bmesh
hc = mathutils.Vector((neckx, TY, TCHIN + 0.09))     # 머리 중심 근사
mmat = head.material_slots[0].material.copy(); mmat.name = "PossMask"; head.data.materials.append(mmat)
mi_ = len(head.data.materials) - 1; nmask = 0
for p in head.data.polygons:
    c = p.center
    dx = abs(c.x - neckx)
    front = c.y < hc.y - 0.015 and dx < 0.125 and TCHIN - 0.01 < c.z < TCHIN + float(P.get("brow", 0.11))
    horn = c.z >= TCHIN + float(P.get("brow", 0.11)) and 0.03 < dx < 0.15 and c.y < hc.y - 0.035 and c.z < TCHIN + 0.4
    if (front or horn) and P.get("mask", "1") == "1": p.material_index = mi_; nmask += 1
if nmask == 0: head.data.materials.pop(index=mi_)   # v0.7c: 다시 입힌 텍스처(가면 회백색 + 남색 갈기)를 그대로 쓰므로 가면 재질 분리 안 함
print("MASK faces", nmask, "of", len(head.data.polygons))

# 가중치
names = ["mixamorig:Head", "mixamorig:Neck", "mixamorig:Spine2", "mixamorig:Spine1", "mixamorig:Spine"]
zb = {n: (arm.matrix_world @ arm.data.bones[n].head_local).z for n in names}
print("BONE_Z", {k: round(v, 3) for k, v in zb.items()})
for n in names:
    if n not in head.vertex_groups: head.vertex_groups.new(name=n)
# 높이별 구간(위→아래): Head 시작점 위는 Head 100%, 아래로 내려가며 다음 뼈로 선형 보간
keys = [(zb["mixamorig:Head"] - 0.035, "mixamorig:Head"), (zb["mixamorig:Neck"], "mixamorig:Neck"),
        (zb["mixamorig:Spine2"], "mixamorig:Spine2"), (zb["mixamorig:Spine1"], "mixamorig:Spine1"), (zb["mixamorig:Spine"], "mixamorig:Spine")]
cnt = {}
for v in head.data.vertices:
    z = v.co.z
    if z >= keys[0][0]: w = {keys[0][1]: 1.0}
    elif z <= keys[-1][0]: w = {keys[-1][1]: 1.0}
    else:
        for (z0, b0), (z1, b1) in zip(keys, keys[1:]):
            if z1 <= z <= z0:
                t = (z0 - z) / max(z0 - z1, 1e-6); w = {b0: 1 - t, b1: t}; break
    for b, x in w.items():
        if x > 0.001: head.vertex_groups[b].add([v.index], x, 'REPLACE')
    k = max(w, key=w.get); cnt[k] = cnt.get(k, 0) + 1
print("WEIGHTS", cnt)
# UV 이름을 몸통과 맞춰야 합칠 때 같은 UV 층으로 들어감(이름이 다르면 머리 UV가 2번째 층으로 밀려 단색이 됨)
print("UV names body", [u.name for u in body.data.uv_layers], "head", [u.name for u in head.data.uv_layers])
if body.data.uv_layers and head.data.uv_layers: head.data.uv_layers[0].name = body.data.uv_layers.active.name

# v0.7d: 목 기둥 — 가면 턱 아래가 비어 머리가 떠 보이던 것을 메움. 몸통 재질(어두운 천 부분 UV)을 써서 재질 수를 늘리지 않음
if P.get("neck", "1") == "1":
    zN = zb["mixamorig:Neck"]; zH = zb["mixamorig:Head"]; zS2 = zb["mixamorig:Spine2"]
    nb = arm.data.bones["mixamorig:Neck"]; yN = (arm.matrix_world @ nb.head_local).y; yH = (arm.matrix_world @ hb.head_local).y
    print("NECK_BONES zS2 %.3f zN %.3f zH %.3f yN %.3f yH %.3f TCHIN %.3f TY %.3f" % (zS2, zN, zH, yN, yH, TCHIN, TY))
    # 어두운 천 UV 고르기: 목둘레(Neck 뼈 높이 근처) 몸통 면 중 텍스처가 어둡지만 완전 검정은 아닌 곳
    bimg = None
    for n in body.material_slots[0].material.node_tree.nodes:
        if n.type == 'TEX_IMAGE' and n.image: bimg = n.image; break
    px = np.array(bimg.pixels[:]).reshape(bimg.size[1], bimg.size[0], 4) if bimg else None
    uvl = body.data.uv_layers.active.data; best = None
    bmw = body.matrix_world
    for p in body.data.polygons:
        c = bmw @ p.center
        if abs(c.x - neckx) < 0.06 and zN - 0.07 < c.z < zN + 0.02:
            u, v = uvl[p.loop_start].uv
            if px is None: best = (0, (u, v)); break
            col = px[min(int(v * bimg.size[1]), bimg.size[1]-1), min(int(u * bimg.size[0]), bimg.size[0]-1)]
            lum = 0.3*col[0] + 0.59*col[1] + 0.11*col[2]
            tl = float(P.get('lumt', 0.11))
            if lum > 0.03 and (best is None or abs(lum - tl) < abs(best[0] - tl)): best = (lum, (u, v), tuple(round(float(x),3) for x in col[:3]))
    print("NECK_UV", best, "body scale", tuple(round(x,4) for x in body.matrix_world.to_scale()))
    # v0.7e: 나무 기둥 같던 원통 대신 사람 목 모양 — 타원 단면, 아래는 승모근처럼 퍼지고 위는 턱 안쪽으로 들어감,
    #        앞쪽에 디자인 그림의 V자 천 주름(홈), 매끈한 음영. 텍스처는 몸통 가슴의 어두운 천을 앞에서 투영해 가져옴.
    from mathutils.bvhtree import BVHTree
    from mathutils.interpolate import poly_3d_calc
    seg, nr = 40, 14
    z0 = zS2 + float(P.get("nz0", 0.03)); z1 = TCHIN + float(P.get("nz1", 0.025))
    yb = yN + float(P.get("ny0", 0.012)); yt = TY + float(P.get("ny1", 0.05))
    def prof(t):   # (반지름 x, 반지름 y) — 아래(0)에서 위(1)
        # v0.7f: 위쪽 앞뒤 폭을 키워 턱 밑~갈기 사이를 완전히 메움(옆에서 틈이 보였음)
        rx = 0.105 - 0.055 * min(1, t / 0.5) ** 0.8                 # 어깨 쪽은 넓게(칼라 안에 묻힘) → 목 0.05
        ry = 0.085 - 0.03 * min(1, t / 0.5) ** 0.8 + float(P.get("rytop", 0.012)) * max(0, (t - 0.6) / 0.4)   # 위 끝은 앞뒤로 조금 더 두껍게
        return rx * float(P.get("nsx", 1)), ry * float(P.get("nsy", 1))
    nm = bpy.data.meshes.new("Neck"); bm = bmesh.new(); rings = []; info = []
    for k in range(nr + 1):
        t = k / nr; z = z0 + (z1 - z0) * t
        yc = yb + (yt - yb) * (t * t * (3 - 2 * t))                    # 위로 갈수록 살짝 앞으로(턱 쪽)
        rx, ry = prof(t); ring = []
        for i in range(seg):
            th = 2 * math.pi * i / seg                                   # th=0 이 앞(-y)
            sx, sy = math.sin(th), -math.cos(th)
            r = 1.0
            # 앞쪽 V자 주름: 가운데에서 아래로 모이는 홈 3쌍(위쪽일수록 바깥)
            if sy < -0.2:
                for g, amp in [(0.10, 0.10), (0.26, 0.08), (0.42, 0.06)]:
                    cx_ = g * (0.35 + 0.65 * t)                           # 홈의 가로 위치(정규화 x): 아래로 갈수록 가운데로
                    for sgn in (-1, 1):
                        d = (sx - sgn * cx_) / 0.05
                        r -= amp * 0.6 * math.exp(-d * d) * (0.3 + 0.7 * (1 - abs(2 * t - 1)))
            ring.append(bm.verts.new((neckx + sx * rx * r, yc + sy * ry * r, z)))
        rings.append(ring)
    faces = []
    for a_, b_ in zip(rings, rings[1:]):
        for i in range(seg): faces.append(bm.faces.new((a_[i], a_[(i+1)%seg], b_[(i+1)%seg], b_[i])))
    cap = bm.faces.new(rings[-1]); bm.faces.new(list(reversed(rings[0])))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    for f in bm.faces: f.smooth = True
    # UV: 몸통 앞 가슴(목 아래)의 어두운 천을 앞에서 쏘아 맞힌 자리의 UV
    dg = bpy.context.evaluated_depsgraph_get()
    bvh = BVHTree.FromObject(body, dg); inv = body.matrix_world.inverted(); bmw = body.matrix_world
    uvl = body.data.uv_layers.active.data; me = body.data
    zA = zS2 + float(P.get("srcz0", -0.12)); zB = zS2 + float(P.get("srcz1", -0.02)); SW = float(P.get("srcw", 0.09))
    uvb = bm.loops.layers.uv.new(body.data.uv_layers.active.name)
    lums = []; miss = 0; nrep = [0]
    def src_uv(th, t):
        x = neckx + max(-1, min(1, th / math.pi * 1.6)) * SW
        z = zA + (zB - zA) * t
        o = inv @ mathutils.Vector((x, -1.0, z)); d = (inv.to_3x3() @ mathutils.Vector((0, 1, 0))).normalized()
        loc, nrm, fi, dist = bvh.ray_cast(o, d)
        if fi is None: return None
        poly = me.polygons[fi]; vs = [me.vertices[v].co for v in poly.vertices]
        w = poly_3d_calc(vs, loc); u = mathutils.Vector((0, 0))
        for wi, li in zip(w, poly.loop_indices): u += wi * uvl[li].uv
        return u
    for f in bm.faces:
        for l in f.loops:
            v = l.vert.co; th = math.atan2(v.x - neckx, -(v.y - (yb + yt) / 2))
            t = max(0, min(1, (v.z - z0) / (z1 - z0)))
            u = src_uv(th, t) if P.get('proj', '0') == '1' else None   # 투영하면 장식 무늬가 섞여 지저분 → 기본은 어두운 천 한 색 + 주름 굴곡
            if u is None: miss += 1; u = mathutils.Vector(best[1])
            if px is not None:
                c = px[min(int(u.y * bimg.size[1]), bimg.size[1]-1) % bimg.size[1], min(int(u.x * bimg.size[0]), bimg.size[0]-1) % bimg.size[0]]
                lm = 0.3*c[0] + 0.59*c[1] + 0.11*c[2]
                if lm > float(P.get("lummax", 0.13)): u = mathutils.Vector(best[1]); lm = best[0]; nrep[0] += 1   # 갑옷(밝은 회색) 자리를 찍으면 어두운 천으로
                lums.append(lm)
            l[uvb].uv = u
    if lums: print("NECK_TEX lum mean %.3f max %.3f frac_bright %.3f miss %d replaced %d" % (np.mean(lums), np.max(lums), np.mean(np.array(lums) > 0.25), miss, nrep[0]))
    bm.to_mesh(nm); bm.free()
    neckobj = bpy.data.objects.new("Neck", nm); sc0 = bpy.context.scene; sc0.collection.objects.link(neckobj)
    nm.materials.append(body.material_slots[0].material)
    for n in ["mixamorig:Head", "mixamorig:Neck", "mixamorig:Spine2"]: neckobj.vertex_groups.new(name=n)
    for v in nm.vertices:
        z = v.co.z
        if z >= zH: w = {"mixamorig:Head": 1.0}
        elif z >= zN: t = (z - zN) / max(zH - zN, 1e-6); w = {"mixamorig:Head": t, "mixamorig:Neck": 1 - t}
        else: t = (z - z0) / max(zN - z0, 1e-6); w = {"mixamorig:Neck": max(t, 0), "mixamorig:Spine2": 1 - max(t, 0)}
        for b, x in w.items():
            if x > 0.001: neckobj.vertex_groups[b].add([v.index], x, 'REPLACE')
    bpy.ops.object.select_all(action='DESELECT'); neckobj.select_set(True); body.select_set(True)
    bpy.context.view_layer.objects.active = body; bpy.ops.object.join()
    print("NECK added", len(nm.vertices) if nm.users else 'joined')
# 몸통에 합치기 (몸통의 Armature 모디파이어가 그대로 적용됨)
bpy.ops.object.select_all(action='DESELECT'); head.select_set(True); body.select_set(True)
bpy.context.view_layer.objects.active = body; bpy.ops.object.join()
for m, col in [("PossBody", (0.5, 0.5, 0.5, 1)), ("PossHead", (0.1, 0.1, 0.1, 1)), ("PossMask", (0.9, 0.6, 0.2, 1))]:
    if m in bpy.data.materials: bpy.data.materials[m].diffuse_color = col
print("JOINED verts", len(body.data.vertices), "mats", [m.name for m in body.data.materials])

# 렌더 점검: 정지 자세 정면·옆 + 동작 프레임
sc = bpy.context.scene; sc.render.engine = 'BLENDER_WORKBENCH'; sc.render.resolution_x = 500; sc.render.resolution_y = 700
sc.display.shading.color_type = P.get('shade','TEXTURE').upper(); sc.display.shading.light = 'STUDIO'
wd = bpy.data.worlds.new('bg'); wd.color = (0.45, 0.47, 0.52); sc.world = wd
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
cam.data.type = 'ORTHO'
def shot(tag, view, scale=0.75, cz=0.85):
    cam.data.ortho_scale = scale
    if view == "front": cam.location = (0, -3, cz); cam.rotation_euler = (math.pi/2, 0, 0)
    elif view == "side": cam.location = (3, 0, cz); cam.rotation_euler = (math.pi/2, 0, math.pi/2)
    else: cam.location = (2.1, -2.1, cz + 0.4); cam.rotation_euler = (math.radians(80), 0, math.radians(45))
    sc.render.filepath = os.path.join(OUT, f"f_{tag}_{view}.png"); bpy.ops.render.render(write_still=True)
ad = arm.animation_data
keep = ad.action if ad else None
if ad: ad.action = None
for p in arm.pose.bones: p.matrix_basis = mathutils.Matrix()
shot("rest", "front"); shot("rest", "side"); shot("rest", "q", 1.3, 0.7)
shot("head", "front", 0.42, 1.0); shot("head", "side", 0.42, 1.0); shot("head", "q", 0.6, 0.95)
for a in bpy.data.actions:
    low = a.name.lower()
    if any(k in low for k in ["chop", "kick", "idle", "angry"]):
        arm.animation_data_create(); arm.animation_data.action = a
        try: arm.animation_data.action_slot = a.slots[0]
        except Exception: pass
        f0, f1 = a.frame_range; sc.frame_set(int(f0 + (f1 - f0) * 0.45))
        tag = next(k for k in ["chop", "kick", "idle", "angry"] if k in low)
        shot(tag, "q", 1.6, 0.6)
if arm.animation_data: arm.animation_data.action = None
for p in arm.pose.bones: p.matrix_basis = mathutils.Matrix()
sc.frame_set(1)

if EXPORT:
    D = A + r"\PossFull"; os.makedirs(D + r"\Textures", exist_ok=True)
    if img:
        img.filepath_raw = D + r"\Textures\PossFull_Head_BaseColor.png"; img.file_format = 'PNG'; img.save()
    shutil.copy(A + r"\PossBody\Textures\PossBody_BaseColor.png", D + r"\Textures\PossFull_BaseColor.png")
    for a in list(bpy.data.actions): bpy.data.actions.remove(a)
    bpy.ops.object.select_all(action='DESELECT'); arm.select_set(True); body.select_set(True)
    bpy.ops.export_scene.fbx(filepath=D + r"\PossFull.fbx", use_selection=True, object_types={'ARMATURE', 'MESH'},
                             add_leaf_bones=False, bake_anim=False, path_mode='STRIP', mesh_smooth_type='FACE',
                             primary_bone_axis='Y', secondary_bone_axis='X')
    print("EXPORTED", os.path.getsize(D + r"\PossFull.fbx"))
print("DONE")
