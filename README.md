# 묵영 (墨影) — 개발 기록

한국 웹툰 감성의 3D 액션 RPG를 1인 + AI(Claude)로 기획부터 만들어 보고 있는 개인 프로젝트예요. 아직 출시용이 아니라 "이런 걸 만들어 보고 있어요" 기록입니다.

- **개발 기록 사이트**: https://jasmis1229.github.io/mukyoung/
- **플레이**: 사이트의 '브라우저에서 플레이' 또는 [Releases](https://github.com/jasmis1229/mukyoung/releases)에서 윈도우 버전 내려받기
- **현재 버전**: 프롤로그 v0.7f (Unity 6.6 + URP)

## 조작
WASD 이동 · Shift 달리기 · Space 회피 · 좌클릭/J 공격 · Q 결정 가시 · E 부식 돌진 · R 필살기 '묵영파' · F 대화 · Esc 메뉴

## 폴더
| 폴더 | 내용 |
|---|---|
| `docs/` | 개발 기록 사이트(GitHub Pages). `docs/play/`는 웹 빌드 |
| `unity/` | Unity 프로젝트(Assets·Packages·ProjectSettings). 씬은 `MukSetup.RunAndBuild`가 스크립트로 다시 만듦 |
| `tools/` | 빌드·자동 플레이 검사(`cycle2.ps1`, `unity_run.ps1`, `test_save.ps1`), Blender 스크립트, 이 저장소 갱신 스크립트(`publish.ps1`) |
| `notes/` | 에셋 출처·라이선스 |

## 직접 빌드
1. Unity 6.6(6000.6.11f1)으로 `unity/` 열기
2. 메뉴 대신 배치 실행: `Unity.exe -batchmode -projectPath unity -executeMethod MukSetup.RunAndBuild`
3. 결과: `unity/Build/Mukyoung.exe` · 자동 플레이 검사: `Mukyoung.exe -autoplay -shotdir shots`

## 웹 빌드 (브라우저 플레이)
```powershell
Unity.exe -batchmode -buildTarget WebGL -projectPath unity -executeMethod MukWebBuild.Build -websetup
```
결과는 `Documents\Mukyoung\web_build` → `publish.ps1 -Web`이 `docs/play/`로 복사. GitHub는 파일 하나 100MB 제한이라 데이터 파일(현재 약 99MB)을 확인할 것.

## 업데이트하는 법 (작업 PC)
```powershell
powershell -ExecutionPolicy Bypass -File tools\publish.ps1 -Web -Message "v0.8: 무엇을 바꿨는지"
```
Unity 프로젝트·도구·사이트 그림을 복사하고 커밋·푸시합니다. 개발 일지 내용은 `docs/devlog.html`에 버전을 하나 추가하면 됩니다.

에셋 출처는 [notes/CREDITS.md](notes/CREDITS.md). AI 생성 콘텐츠(Tripo3D, Google Gemini)를 사용했습니다.
