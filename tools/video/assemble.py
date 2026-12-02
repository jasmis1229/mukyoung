# 플레이 녹화(VideoRec: frames/f_000000.jpg… + audio.wav + rec_info.txt)를 Blender 동영상 편집기로 MP4로 합침.
# PC에 ffmpeg가 없어서 Blender에 들어 있는 인코더(H.264 + AAC)를 씀.
# blender --background --factory-startup --python assemble.py -- <녹화폴더> <출력.mp4> [--flip] [--start 초] [--end 초] [--res 1920x1080] [--crf HIGH]
import bpy, os, sys, time

a = sys.argv[sys.argv.index("--") + 1:]
src, out = a[0], a[1]
flip = "--flip" in a
def opt(k, d):
    return a[a.index(k) + 1] if k in a else d
t_start, t_end = float(opt("--start", "0")), float(opt("--end", "-1"))
res = opt("--res", "1920x1080"); crf = opt("--crf", "HIGH")

info = dict(l.strip().split("=", 1) for l in open(os.path.join(src, "rec_info.txt"), encoding="utf-8") if "=" in l)
fps = int(info["fps"]); nframes = int(info["frames"]); a_start = float(info["audio_start"])
fd = os.path.join(src, "frames")
first, last = int(t_start * fps), nframes - 1 if t_end < 0 else min(nframes - 1, int(t_end * fps))
print(f"ASM frames {first}..{last} of {nframes}, audio_start={a_start:.3f}s flip={flip}")

sc = bpy.context.scene
sc.render.fps, sc.render.fps_base = fps, 1.0
w, h = map(int, res.split("x"))
sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = w, h, 100
sc.render.use_sequencer = True
sc.view_settings.view_transform = "Standard"; sc.view_settings.look = "None"   # 게임 화면 그대로(AgX가 색을 바꾸지 않게)
sed = sc.sequence_editor_create()

files = [f"f_{i:06d}.jpg" for i in range(first, last + 1)]
missing = [f for f in files if not os.path.exists(os.path.join(fd, f))]
if missing: print("ASM_MISSING", len(missing), missing[:5])
st = sed.strips.new_image("game", os.path.join(fd, files[0]), 1, 1, fit_method="FIT")
for f in files[1:]:
    st.elements.append(f)
st.colorspace_settings.name = "sRGB"
if flip: st.use_flip_y = True

# 소리: 녹화 시작 후 a_start초에 첫 샘플 → 잘라 낸 앞부분만큼 당김
snd = sed.strips.new_sound("audio", os.path.join(src, "audio.wav"), 2, 1)
off = round((a_start - t_start) * fps)          # 영상 1프레임 기준 소리가 시작할 프레임
snd.frame_start = 1 + off
sc.frame_start, sc.frame_end = 1, len(files)

sc.render.image_settings.media_type = "VIDEO"
sc.render.image_settings.file_format = "FFMPEG"
ff = sc.render.ffmpeg
ff.format, ff.codec, ff.constant_rate_factor, ff.ffmpeg_preset = "MPEG4", "H264", crf, "GOOD"
ff.gopsize = fps * 2
ff.audio_codec, ff.audio_bitrate, ff.audio_channels, ff.audio_mixrate = "AAC", 192, "STEREO", 48000
sc.render.filepath = out
t0 = time.time()
bpy.ops.render.render(animation=True)
# Blender가 파일 이름 뒤에 프레임 범위를 붙이는 경우가 있어 결과 파일을 찾아 이름을 맞춤
if not os.path.exists(out):
    d = os.path.dirname(out) or "."; stem = os.path.splitext(os.path.basename(out))[0]
    cand = sorted([f for f in os.listdir(d) if f.startswith(stem) and f.endswith(".mp4")], key=lambda f: os.path.getmtime(os.path.join(d, f)))
    if cand: os.replace(os.path.join(d, cand[-1]), out)
print(f"ASM_DONE {out} {os.path.getsize(out)/1e6:.1f}MB frames={len(files)} secs={time.time()-t0:.0f}")
