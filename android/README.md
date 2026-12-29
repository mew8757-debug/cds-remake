# 안드로이드 판

원본 게임 소스(`CdsHelper.Game` 등)를 고치지 않고, WPF 를 SkiaSharp 로 다시 만든 호환 계층 위에서 컴파일합니다.

| 폴더 | 하는 일 |
|---|---|
| `Wpf/` | WPF 와 이름이 같은 호환 계층, EGL/GLES3, 패드(`Pads.cs`) |
| `Game/` | 게임 소스 + 윈도에 매인 파일만 바꾼 것(`Own/`, `Patched/`) |
| `App/` | 안드로이드 앱(화면 · 손가락 · 패드 · 소리 · 자료 받기) |
| `Desktop/` | 화면 없는 리눅스 시험판. 대본대로 누르고 사진을 찍습니다 |
| `tools/` | `patch.py` 가 `Patched/` 를 지어냅니다(원본이 바뀌면 다시 돌립니다) · `pack.py` 가 자료를 묶습니다 |

## 짓기

.NET 10 SDK, `dotnet workload install android`, Android SDK(platform 36, build-tools 36), JDK 21 이 필요합니다.

```bash
python3 tools/patch.py
python3 tools/pack.py App/Assets/data.zip
dotnet build App -c Release -p:AndroidSdkDirectory=<SDK> -p:JavaSdkDirectory=<JDK>
```

에뮬레이터용은 `-p:CdsAbi=android-x64` 를 붙입니다.
자료(`asset/`, `lang/` …)가 바뀌었으면 `App/Assets/` 를 지우고 다시 묶어야 합니다.
