# 에셋 출처와 라이선스 (2026-11-30 기준)

| 용도 | 에셋 | 출처 | 라이선스·주의 |
|---|---|---|---|
| 주인공·빙의체·오니·재들개·작은 묵영·할머니 | 직접 생성한 3D 모델 | Tripo3D Studio | Tripo 요금제 조건(출시 전 상업 이용 조건 재확인) |
| 빙의체 통짜 모델 `PossFull` | 몸통 + 머리(가면·갈기) + 목을 Blender에서 합침 | 직접(`tools/blender/build_possfull8.py`) + Tripo | 위와 같음 |
| 한국 골목 소품·편의점 집기·상가 건물 5종·사당·도리이 | Tripo 텍스트→3D → Blender로 줄임 | Tripo3D Studio | 위와 같음 |
| 묵영파 발사 동작 | Blender에서 직접 키프레임 | 직접(`tools/blender/make_beam_anim.py`) | — |
| 도로·보도 텍스처 | asphalt_02, patterned_concrete_pavers | Poly Haven (polyhaven.com) | CC0 |
| 사람형 동작 | Universal Animation Library 1·2 | Quaternius (opengameart.org/content/universal-animation-library, …-2) | CC0 |
| 컨셉 아트·컷씬·타이틀 그림 | 직접 생성 | Google Gemini | Google 생성형 AI 약관 |
| 골목 뒤쪽 건물·차양 | City Kit Commercial 2.0 | Kenney | CC0 |
| 화면 글꼴 | 윈도우 '맑은 고딕'을 실행 중에만 불러 씀(게임에 포함 안 함) | OS | 배포판은 Noto Sans KR(OFL)로 교체 예정 |
| 엔진 | Unity 6.6, URP 17.6, Input System, glTFast | Unity | Unity 개인 라이선스 |

## 소리 (외부 음원은 전부 CC0) — `Assets/Resources/Audio/`

- `ult_charge` · `ult_fire` · `ult_beam` (묵영파): 외부 음원 없이 코드로 직접 합성 — `tools/sfx/make_ult.py`

| 쓰는 곳 | 원본 | 작가 · 주소 |
|---|---|---|
| 휘두르기·회피 | Swishes Sound Pack | artisticdude · opengameart.org/content/swishes-sound-pack |
| 칼날·타격 금속음 | 20 Sword Sound Effects | StarNinjas · opengameart.org/content/20-sword-sound-effects-attacks-and-clashes |
| 타격·피격 | 37 hits/punches | Independent.nu · opengameart.org/content/37-hitspunches |
| 내려찍기·바위 깨짐·침식 | 75 CC0 breaking/falling/hit sfx | rubberduck · opengameart.org/content/75-cc0-breaking-falling-hit-sfx |
| 재들개 | 80 CC0 creature SFX | rubberduck · opengameart.org/content/80-cc0-creature-sfx |
| 오니 포효 | Big Scary Troll Sounds / CC0 Deep Monster Roar | Darsycho / trazzz123 |
| 빙의·스킬·획득 | Magic Spell SFX | JaggedStone · opengameart.org/content/magic-spell-sfx |
| 발소리·문 | 50 RPG Sound Effects | Kenney · opengameart.org/content/50-rpg-sound-effects |
| 빗소리 / 밤 | Rain (loopable) / Rain and thunders | Ylmir / kindland |
| 경보 사이렌 | Storm Siren | TinyWorlds · opengameart.org/content/storm-siren |
| 배경음(평온) | Empty City | yd · opengameart.org/node/6681 |
| 배경음(추격) | Insistent | yd · opengameart.org/content/insistent-background-loop |
| 배경음(보스) | Epic Boss Battle | Juhani Junkala(SubspaceAudio) · opengameart.org/node/55649 |

AI 생성 콘텐츠(Tripo, Gemini)를 사용함.
