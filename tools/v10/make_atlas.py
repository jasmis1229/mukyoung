# v0.10b 한국 상가 건물 키트용 텍스처 아틀라스(2048²): 벽·창·셔터·옥상 색 칸 + 낡은 한글 간판
# 글꼴: Noto Sans CJK KR(OFL). 간판 이름은 지어낸 가게 이름(실제 상표 없음).
import random, json, math
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageEnhance
random.seed(7)
S = 2048; SH = 4096
A = Image.new('RGB', (S, SH), (128, 128, 128))
FB = '/usr/share/fonts/opentype/noto/NotoSansCJK-Black.ttc'
FBo = '/usr/share/fonts/opentype/noto/NotoSansCJK-Bold.ttc'
def font(sz, black=True): return ImageFont.truetype(FB if black else FBo, sz, index=1)   # index 1 = KR
cells = {}
def noise(im, amt=10):
    px = im.load(); w, h = im.size
    for y in range(0, h, 2):
        for x in range(0, w, 2):
            n = random.randint(-amt, amt); c = px[x, y]; v = tuple(max(0, min(255, k + n)) for k in c)
            for dy in (0, 1):
                for dx in (0, 1):
                    if x + dx < w and y + dy < h: px[x + dx, y + dy] = v
    return im
def stains(im, n=6, col=(60, 50, 40), alpha=60):
    ov = Image.new('RGBA', im.size, (0, 0, 0, 0)); d = ImageDraw.Draw(ov); w, h = im.size
    for _ in range(n):
        x = random.randint(0, w); wd = random.randint(2, max(3, w // 30)); top = random.randint(0, h // 3)
        d.rectangle((x, top, x + wd, top + random.randint(h // 4, h)), fill=col + (random.randint(alpha // 2, alpha),))
    ov = ov.filter(ImageFilter.GaussianBlur(max(1, w // 120)))
    return Image.alpha_composite(im.convert('RGBA'), ov).convert('RGB')
def put(name, im, x, y):
    A.paste(im, (x, y)); cells[name] = [x, y, im.size[0], im.size[1]]

# ---- 1) 색·재질 칸 128px (맨 위 2줄, 16칸씩) ----
mats = [
 ('wall_white', (206, 202, 192)), ('wall_beige', (198, 178, 146)), ('wall_pink', (204, 160, 150)), ('wall_sky', (150, 178, 192)),
 ('wall_mint', (150, 190, 170)), ('wall_grey', (150, 150, 150)), ('wall_brick', (150, 86, 66)), ('wall_yellow', (210, 186, 110)),
 ('glass_dark', (40, 52, 62)), ('glass_broken', (30, 34, 40)), ('frame_white', (220, 220, 214)), ('metal_dark', (60, 60, 64)),
 ('rust', (120, 70, 44)), ('roof_concrete', (150, 146, 138)), ('roof_green', (92, 136, 104)), ('tank_blue', (60, 110, 170)),
 ('tank_yellow', (214, 170, 60)), ('ac_white', (210, 208, 200)), ('pole_concrete', (170, 166, 158)), ('asphalt', (70, 72, 76)),
 ('sidewalk', (170, 150, 130)), ('line_white', (220, 218, 210)), ('line_yellow', (220, 180, 60)), ('car_red', (150, 60, 50)),
 ('car_white', (200, 200, 196)), ('car_blue', (70, 90, 130)), ('car_silver', (150, 152, 156)), ('tire', (34, 34, 36)),
 ('awning_red', (170, 60, 60)), ('awning_blue', (60, 90, 150)), ('awning_green', (60, 120, 80)), ('wire', (24, 24, 26)),
]
for i, (n, c) in enumerate(mats):
    im = Image.new('RGB', (128, 128), c); im = noise(im, 6)
    if n.startswith('wall') or n.startswith('roof') or n == 'pole_concrete': im = stains(im, 5)
    if n == 'glass_broken':
        d = ImageDraw.Draw(im)
        for _ in range(7): d.line((64, 64, random.randint(0, 128), random.randint(0, 128)), fill=(170, 180, 190), width=2)
    put(n, im, (i % 16) * 128, (i // 16) * 128)

# ---- 2) 셔터·가게 유리·창(256px 칸), 3번째 줄부터 ----
def shutter(seed):
    random.seed(seed); im = Image.new('RGB', (256, 256), (150, 150, 146)); d = ImageDraw.Draw(im)
    for y in range(0, 256, 10): d.line((0, y, 256, y), fill=(110, 110, 108), width=2)
    for _ in range(10):
        x = random.randint(0, 256); d.rectangle((x, random.randint(60, 200), x + random.randint(6, 30), 256), fill=(130, 80, 50))
    im = stains(im, 8, (110, 60, 30), 110)
    if random.random() < 0.6:   # 낙서(글자 아님, 선)
        for _ in range(3): d = ImageDraw.Draw(im); d.arc((random.randint(0, 150), random.randint(80, 180), random.randint(160, 250), 250), 0, 300, fill=random.choice([(60, 120, 200), (200, 60, 90), (40, 40, 40)]), width=5)
    return noise(im, 8)
def shopglass(seed):
    random.seed(seed); im = Image.new('RGB', (256, 256), (36, 46, 54)); d = ImageDraw.Draw(im)
    d.rectangle((0, 0, 255, 255), outline=(200, 200, 196), width=10); d.line((128, 0, 128, 256), fill=(200, 200, 196), width=8)
    d.line((0, 70, 256, 70), fill=(200, 200, 196), width=6)
    for _ in range(4): d.line((random.randint(20, 230), random.randint(80, 240), random.randint(20, 230), random.randint(80, 240)), fill=(150, 160, 170), width=2)
    for k in range(3): d.polygon([(random.randint(10, 240), 250), (random.randint(10, 240), 250), (random.randint(10, 240), random.randint(150, 230))], fill=(22, 26, 30))
    return noise(im, 6)
def window(seed, kind):
    random.seed(seed); im = Image.new('RGB', (256, 256), (205, 205, 200)); d = ImageDraw.Draw(im)
    d.rectangle((14, 14, 242, 242), fill=(38, 50, 60)); d.line((128, 14, 128, 242), fill=(205, 205, 200), width=8)
    if kind == 'broken':
        d.polygon([(20, 20), (120, 20), (60, 140), (20, 90)], fill=(14, 14, 18)); d.polygon([(140, 120), (236, 60), (236, 236), (160, 236)], fill=(14, 14, 18))
    elif kind == 'board':
        for y in range(30, 230, 46): d.rectangle((10, y, 246, y + 36), fill=(130, 100, 70)); d.line((10, y + 18, 246, y + 18), fill=(100, 76, 52), width=2)
    elif kind == 'curtain':
        d.rectangle((18, 18, 124, 238), fill=random.choice([(150, 120, 90), (120, 140, 160), (170, 150, 120)]))
    d.rectangle((0, 236, 256, 256), fill=(170, 168, 160))   # 창턱
    return stains(noise(im, 6), 3, (70, 60, 50), 70)
row = 2 * 128
tiles = [('shutter_%d' % i, shutter(100 + i)) for i in range(4)] + [('shop_%d' % i, shopglass(200 + i)) for i in range(2)] + \
        [('win_%d' % i, window(300 + i, k)) for i, k in enumerate(['plain', 'broken', 'curtain', 'board', 'plain', 'broken'])]
for i, (n, im) in enumerate(tiles):
    put(n, im, (i % 8) * 256, row + (i // 8) * 256)

# ---- 3) 가로 간판(1024×160) 16장, 세로 간판(128×512) 8장 ----
shops = [('제일약국', '처방조제'), ('행복미용실', '커트 · 펌 · 염색'), ('동래수학학원', '초 · 중 · 고'), ('해운노래방', '단체 환영'), ('바다PC방', '24시'),
         ('우리치킨', '배달 됩니다'), ('새마을슈퍼', '식료품 · 생활용품'), ('명성부동산', '아파트 · 상가 · 토지'), ('한빛안경', '안경 · 콘택트렌즈'),
         ('미소치과', '임플란트 · 교정'), ('튼튼내과', '내과 · 소아과'), ('용호태권도', '관원 모집'), ('푸른피아노', '음악학원'), ('광안횟집', '활어 · 매운탕'),
         ('옛날돼지갈비', '정육 · 식당'), ('할매국밥', '돼지국밥 · 수육'), ('세종문구', '학용품 · 복사'), ('동래한의원', '침 · 뜸 · 한약'), ('반찬가게', '매일 새 반찬'), ('별빛호프', '생맥주 · 치킨')]
names = [n for n, _ in shops]
pal = [((40, 80, 160), (255, 255, 255)), ((190, 40, 40), (255, 240, 200)), ((30, 120, 70), (255, 255, 255)), ((240, 200, 40), (40, 30, 20)),
       ((250, 250, 245), (40, 70, 150)), ((250, 250, 245), (190, 40, 40)), ((20, 20, 24), (250, 210, 60)), ((120, 50, 120), (255, 255, 255)), ((230, 120, 40), (255, 255, 255))]
def age(im, strong):
    im = ImageEnhance.Color(im).enhance(0.55 if strong else 0.75); im = ImageEnhance.Brightness(im).enhance(0.85)
    im = stains(im, 10, (70, 55, 40), 120 if strong else 70)
    d = ImageDraw.Draw(im); w, h = im.size
    for _ in range(random.randint(0, 2)):   # 떨어져 나간 판(불규칙한 조각, 판 뒤 녹슨 철판이 보임)
        x = random.randint(0, w - 40); y = random.randint(0, h - 20); r = random.randint(6, max(7, min(w, h) // 4))
        pts = [(x + r * math.cos(a) * random.uniform(0.5, 1.3), y + r * math.sin(a) * random.uniform(0.5, 1.3)) for a in [k * 0.9 for k in range(7)]]
        d.polygon(pts, fill=(96, 70, 52))
    for _ in range(4): d.line((random.randint(0, w), random.randint(0, h), random.randint(0, w), random.randint(0, h)), fill=(60, 58, 54), width=1)
    return noise(im, 8)
hy = row + 2 * 256
random.seed(11)
for i in range(16):
    n, sub = shops[i % len(shops)]; bg, fg = random.choice(pal)
    im = Image.new('RGB', (1024, 160), bg); d = ImageDraw.Draw(im)
    d.rectangle((0, 0, 1023, 159), outline=tuple(max(0, c - 50) for c in bg), width=8)
    f = font(104); tw = d.textlength(n, font=f)
    if tw > 760: f = font(int(104 * 760 / tw)); tw = d.textlength(n, font=f)
    x0 = 60 if random.random() < 0.5 else (1024 - tw) / 2 - 80
    d.text((x0, 18), n, font=f, fill=fg)
    if x0 + tw + 40 + d.textlength(sub, font=font(40, False)) < 1000: d.text((x0 + tw + 40, 60), sub, font=font(40, False), fill=fg)
    put('sign_h_%d' % i, age(im, i % 3 == 0), (i % 2) * 1024, hy + (i // 2) * 160)
vy = hy + 8 * 160
random.seed(12)
for i in range(8):
    n = names[(i * 3 + 1) % len(names)]; bg, fg = random.choice(pal)
    im = Image.new('RGB', (128, 512), bg); d = ImageDraw.Draw(im); d.rectangle((0, 0, 127, 511), outline=tuple(max(0, c - 50) for c in bg), width=6)
    chars = list(n)[:5]; fs = min(92, int(470 / len(chars)))
    for k, ch in enumerate(chars):
        cw = d.textlength(ch, font=font(fs)); d.text(((128 - cw) / 2, 16 + k * (470 / len(chars))), ch, font=font(fs), fill=fg)
    put('sign_v_%d' % i, age(im, i % 2 == 0), i * 128, vy)
# 창에 붙이는 시트 글자(학원·병원 위층용) 512×96 8장
wy = vy + 512
random.seed(13)
for i, n in enumerate(['수학 · 영어', '태권도', '피아노', '내과 · 소아과', '치과', '당구장', '독서실', '헬스']):
    im = Image.new('RGB', (512, 96), random.choice([(240, 240, 235), (250, 220, 60), (200, 40, 40), (40, 70, 150)])); d = ImageDraw.Draw(im)
    fg = (30, 30, 30) if sum(im.getpixel((5, 5))) > 500 else (255, 255, 255)
    f = font(66); tw = d.textlength(n, font=f); d.text(((512 - tw) / 2, 4), n, font=f, fill=fg)
    put('sign_w_%d' % i, age(im, False), (i % 4) * 512, wy + (i // 4) * 96)
# v0.10c 거리 소품용: 버스 행선판(LED), 정류장 이름판 — 지어낸 노선·이름
xy = wy + 192
im = Image.new('RGB', (512, 96), (18, 18, 20)); d = ImageDraw.Draw(im)
d.text((14, 6), '1003', font=font(70), fill=(255, 170, 40)); d.text((200, 14), '해운대 · 동래', font=font(52, False), fill=(255, 170, 40))
put('bus_route', age(im, False), 0, xy)
im = Image.new('RGB', (512, 96), (30, 80, 160)); d = ImageDraw.Draw(im)
f = font(56); n = '동래시장 정류장'; tw = d.textlength(n, font=f); d.text(((512 - tw) / 2, 12), n, font=f, fill=(250, 250, 250))
put('stop_sign', age(im, False), 512, xy)
# v0.10c 간판 12장 더(16~27) — 같은 가게가 줄줄이 반복되던 것. 앞 칸 자리는 그대로 두고 끝에 붙임
zy = xy + 96
random.seed(14)
more = shops[16:] + [('온천목욕탕', '사우나 · 찜질'), ('동래시장', '전통시장 입구'), ('밀면전문', '물밀면 · 비빔밀면'), ('씨앗공인중개', '매매 · 전세'),
                     ('대박분식', '떡볶이 · 김밥'), ('희망세탁소', '수선 · 드라이'), ('남포꽃집', '꽃 · 화분'), ('해맑은소아과', '소아 · 청소년')]
for j, (n, sub) in enumerate(more):
    i = 16 + j; bg, fg = random.choice(pal)
    im = Image.new('RGB', (1024, 160), bg); d = ImageDraw.Draw(im)
    d.rectangle((0, 0, 1023, 159), outline=tuple(max(0, c - 50) for c in bg), width=8)
    f = font(104); tw = d.textlength(n, font=f)
    if tw > 760: f = font(int(104 * 760 / tw)); tw = d.textlength(n, font=f)
    x0 = 60 if random.random() < 0.5 else (1024 - tw) / 2 - 80
    d.text((x0, 18), n, font=f, fill=fg)
    if x0 + tw + 40 + d.textlength(sub, font=font(40, False)) < 1000: d.text((x0 + tw + 40, 60), sub, font=font(40, False), fill=fg)
    put('sign_h_%d' % i, age(im, i % 3 == 0), (j % 2) * 1024, zy + (j // 2) * 160)
# v0.10d 침식·폐허용: 흙·이끼·부서진 콘크리트 색 칸, 아파트 동 번호(벽에 크게 칠한 글자)
qy = zy + 6 * 160
random.seed(15)
for k, (n, c) in enumerate([('dirt', (118, 98, 72)), ('moss', (78, 102, 56)), ('debris', (138, 132, 122)), ('apt_wall', (214, 208, 196))]):
    im = noise(Image.new('RGB', (128, 128), c), 14); im = stains(im, 4, (60, 50, 40), 50) if n != 'moss' else im
    put(n, im, k * 128, qy)
for k, n in enumerate(['101동', '102동', '103동']):
    im = Image.new('RGB', (256, 256), (214, 208, 196)); d = ImageDraw.Draw(im)
    f = font(66); tw = d.textlength(n, font=f); d.text(((256 - tw) / 2, 82), n, font=f, fill=(70, 90, 130))
    put('apt_num_%d' % k, age(im, False), 512 + k * 256, qy)
# v0.10d 갈라진 아스팔트 4장(2장은 틈에 풀) — 길 조각 30%에 씀
random.seed(16)
for k in range(4):
    im = noise(Image.new('RGB', (128, 128), (70, 72, 76)), 12); d = ImageDraw.Draw(im)
    if k % 2: d.polygon([(random.randint(20, 50), random.randint(15, 40)), (random.randint(80, 110), random.randint(20, 45)), (random.randint(85, 112), random.randint(75, 105)), (random.randint(15, 45), random.randint(80, 110))], fill=(58, 60, 64))   # 땜질 자국
    for c in range(random.randint(3, 5)):
        x, y = random.randint(20, 108), random.randint(20, 108); pts = [(x, y)]
        for st in range(random.randint(6, 12)):
            x = min(125, max(2, x + random.randint(-14, 14))); y = min(125, max(2, y + random.randint(-14, 14))); pts.append((x, y))
        d.line(pts, fill=(28, 28, 30), width=random.choice([1, 2, 2, 3]))
        if k >= 2:
            for (px, py) in pts[1::2]: d.ellipse((px - 3, py - 3, px + 3, py + 3), fill=(80, 112, 50))
    put('crack_%d' % k, im, k * 128, qy + 128)
print('used height', qy + 256)
A.save('sg_atlas.png')
json.dump({'size': S, 'h': SH, 'cells': cells}, open('sg_atlas.json', 'w'), ensure_ascii=False, indent=0)
A.resize((1024, 2048)).save('sg_atlas_prev.jpg', quality=85)
