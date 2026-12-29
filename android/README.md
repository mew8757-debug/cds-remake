# 안드로이드 판

원본 게임 소스(`CdsHelper.Game` 등)를 고치지 않고, WPF 를 SkiaSharp 로 다시 만든 호환 계층 위에서 컴파일합니다.

| 폴더 | 하는 일 |
|---|---|
| `Wpf/` | WPF 와 이름이 같은 호환 계층, EGL/GLES3, 패드(`Pads.cs`) |
| `Game/` | 게임 소스 + 윈도에 매인 파일만 바꾼 것(`Own/`, `Patched/`) |
| `App/` | 안드로이드 앱(화면 · 손가락 · 패드 · 소리 · 자료 풀기) |
| `Desktop/` | 화면 없는 리눅스 시험판. 대본대로 누르고 사진을 찍습니다 |
| `tools/` | `patch.py` 가 `Patched/` 를 지어냅니다(원본이 바뀌면 다시 돌립니다) · `pack.py` 가 자료를 묶습니다 |

## 짓기

.NET 10 SDK, `dotnet workload install android`, Android SDK(platform 36, build-tools 36), JDK 21 이 필요합니다.

```bash
python3 tools/patch.py
python3 tools/pack.py App/Assets/data.zip
python3 tools/extra.py <받아 둔 폴더> App/Assets/extra.bin
dotnet build App -c Release -p:AndroidSdkDirectory=<SDK> -p:JavaSdkDirectory=<JDK>
```

에뮬레이터용은 `-p:CdsAbi=android-x64` 를 붙입니다.
자료(`asset/`, `lang/` …)가 바뀌었으면 `App/Assets/` 를 지우고 다시 묶어야 합니다.

PC 판이 켤 때 인터넷에서 받는 자료(지도 그림 · 배경음악 · 동영상 · 큰 초상화)는 `extra.bin` 으로 APK 에 넣습니다. 앱은 인터넷 없이 돕니다.
고화질 도시 그림은 `tools/cityhd.py` 로 줄여 넣습니다(800MB → 66MB), 큰 초상화는 `tools/portraithd.py` 로 무손실로 줄입니다.
폴더 꼴은 `tools/extra.py` 머리에 적혀 있습니다. 받은 자료와 `extra.bin` 은 저장소에 올리지 않습니다.
