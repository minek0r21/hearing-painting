# 들리는 그림 (Hearing Paintings)

그림 속 물체가 있는 자리에서 그 물체의 소리가 들리는 AR 그림 감상 앱입니다.
폰으로 명화를 비추면 AI가 정한 소리원이 그림 속 위치와 깊이에 맞춰 3D 공간 음향으로 재생되고, 어디서 무슨 소리가 나는지 화면에 보입니다.

![Galaxy S23 앱 화면 4장: 그림 스캔, 소리 하나만 듣기, 그림 두 장, 그림 속 공간 꺼내기](docs/images/app_final.jpg)

*Galaxy S23 화면. 왼쪽부터 그림을 인식해 스캔, 소리 하나만 듣기, 그림 두 장을 함께 비추기, 그림 속 공간 꺼내기*

지금 버전에는 **명화 23장, 소리원 82개**가 들어 있습니다.

- **AI 파이프라인 (PC)**: 그림과 제목·작가·연도를 넣으면 로컬 AI가 소리원(이름, 유형, 위치)을 정하고, 깊이를 추정하고, 소리를 만들어 하나의 "소리 묶음"으로 묶습니다.
- **Unity 등록 (에디터)**: 소리 묶음을 앱에 자동으로 등록합니다 (인식용 이미지, 재질, 프리팹, 카탈로그).
- **AR 앱 (Android)**: 그림을 인식해 그림마다 소리 세계를 만들고, 공간 음향·음파 링·상호작용을 보여 줍니다.

대학 수업(지능형증강현실시스템) 텀 프로젝트입니다. 설계 과정과 결정 근거는 [docs/텀_아키텍처_결정사항.md](docs/텀_아키텍처_결정사항.md)에 있습니다.

---

## 목차

1. [폴더 구조](#폴더-구조)
2. [실행 환경](#실행-환경)
3. [앱 실행하기 (명화 23장이 이미 들어 있음)](#앱-실행하기)
4. [AI 파이프라인 설치](#ai-파이프라인-설치)
5. [새 그림 만들기](#새-그림-만들기)
6. [평가 다시 하기](#평가-다시-하기)
7. [앱 테스트와 AR 측정](#앱-테스트와-ar-측정)
8. [앱 조작법](#앱-조작법)
9. [구조와 소리 묶음 형식](#구조와-소리-묶음-형식)
10. [알려진 한계](#알려진-한계)
11. [라이선스](#라이선스)

---

## 폴더 구조

```
hearing-painting/
├─ unity/        Unity 6 프로젝트 (AR 앱 + 에디터 등록 도구)
│  └─ Assets/
│     ├─ HearingPainting/      장면, 프리팹, 인식용 이미지(ReferenceImages), 글꼴
│     │  ├─ Scripts/   앱 코드 (어셈블리 HearingPainting)
│     │  ├─ Editor/    "새 그림 만들기" 창, 등록 도구, 명령줄 APK 빌드(AppBuilder)·UnityPackage 내보내기(PackageExporter)
│     │  └─ Tests/     PlayMode 테스트 20개 (앱 장면을 띄워 확인)
│     └─ Resources/HearingPainting/   그림별 소리 묶음 (scene.json, depth.bytes, sounds, layers)
├─ pipeline/     AI 파이프라인 (Python)
│  ├─ pipeline.py       그림 1장 → 소리 묶음 (명령 하나)
│  ├─ layers.py         그림 꺼내기용 층 PNG (가려진 곳 채우기)
│  ├─ eval_*.py         평가 스크립트
│  ├─ appset_*.py       앱 그림 받기(Wikimedia Commons)·한꺼번에 만들기
│  ├─ ar_measure.py     폰이 저장한 AR 측정 기록 → 목표 수치 표
│  ├─ fix_sources.py    만든 그림의 소리원 손질 (이름, 바꾸기, 더하기) + 다시 채점
│  ├─ display_page.py   모니터에 그림을 띄우는 페이지(paintings/display.html) 만들기
│  └─ experiments/      모델 비교 실험 스크립트 (기록용, 그대로 실행되지 않을 수 있음)
├─ paintings/    퍼블릭 도메인 그림 (평가셋 30장, 화풍별 새 그림 9장, 앱 그림 appset), display.html(그림 띄우기)
├─ eval/         평가 결과와 판정 기록 (발표 수치를 다시 계산할 수 있음)
└─ docs/         결정 문서, AR 측정 절차, 폰 세션 체크리스트, 리서치 보고서
```

**저장소는 짧은 경로에 받으세요** (예: `C:\dev\hearing-painting`). Unity 프로젝트 경로(`…\hearing-painting\unity`)가 131자를 넘으면 Android 빌드의 CMake 단계가 실패합니다(147자 경로에서 실제로 실패, 40자 경로에서 성공 확인).

`pipeline/`과 `unity/`는 서로 옆 폴더에 있어야 합니다. 파이프라인은 `../unity`에 결과를 넣고, Unity 창은 `../pipeline`을 찾습니다. 다른 곳에 두려면 환경 변수 `HP_UNITY`로 Unity 폴더를 지정하고, Unity 창에서 파이프라인 폴더를 직접 입력합니다.

## 실행 환경

확인한 환경입니다. 다른 환경은 시험하지 않았습니다.

| 항목 | 버전 |
|---|---|
| OS | Windows 10 |
| Unity | **6000.3.9f1** + Android Build Support |
| AR | AR Foundation / ARCore XR Plugin 6.3.5, URP 17.3 |
| 기기 | Galaxy S23 (ARCore 지원 Android 기기) |
| Python | 3.11 |
| GPU | NVIDIA, VRAM 12GB (RTX 3060). 모델을 단계마다 하나씩 올렸다 내려 12GB 안에서 돕니다 |

## 앱 실행하기

AI 파이프라인 없이도 됩니다. 명화 23장의 소리 묶음이 이미 들어 있습니다. 모두 ARCore 인식 점수(arcoreimg, 권장 75 이상) 75점 이상인 그림입니다.

<details>
<summary><b>들어 있는 그림 23장 보기</b></summary>

"사람이 고침"은 AI 결과에서 어색한 이름이나, Gemini 답지 기준으로 지어내거나 놓친 소리원을 사람이 바꾼 개수입니다. 고친 내용은 `pipeline/fixes_appset.json`과 각 `scene.json`의 `manual_fixes`에 있습니다(먼저 만든 p002, p004는 기록이 없습니다).

| # | 그림 | 소리원 | 날씨 | 인식 점수 | 답지 기준 필수 (고치기 전 → 후) | 사람이 고침 | 소리 묶음 |
|---|---|---|---|---|---|---|---|
| 1 | 귀스타브 카유보트 「파리의 거리, 비 오는 날」(1877) | 4 | 비 | 80 | — | 중간 발표 때 사람이 설계 | `Resources/HearingPainting/` |
| 2 | 피터르 브뤼헐 「눈 속의 사냥꾼」(1565) | 6 | 눈 | 100 | — | 중간 발표 때 사람이 설계 | `hunters/` |
| 3 | 신윤복 「단오풍정」 | 5 |  | 100 | 3/3 | 이름 2 | `p002/` |
| 4 | 베로 「몽마르트르 대로」 | 3 |  | 100 | 2/2 |  | `p003/` |
| 5 | 르누아르 「물랭 드 라 갈레트의 무도회」(1876) | 3 |  | 100 | 2/4 | 이름 1 | `p004/` |
| 6 | 조르주 쇠라 「그랑드자트 섬의 일요일 오후」(1884) | 6 |  | 100 | 4/5 | 이름 3 | `p006/` |
| 7 | 르누아르 「뱃놀이 일행의 점심」(1881) | 4 |  | 100 | 2/2 | 이름 2 | `p007/` |
| 8 | 렘브란트 「야경」(1642) | 4 |  | 100 | 2/3 | 이름 1 | `p008/` |
| 9 | 외젠 들라크루아 「민중을 이끄는 자유의 여신」(1830) | 4 |  | 100 | 2/2 | 이름 1 | `p009/` |
| 10 | 피터르 브뤼헐 「아이들의 놀이」(1560) | 5 |  | 100 | 1/2 → 2/2 | 이름 3, 소리원 1 | `p010/` |
| 11 | 피터르 브뤼헐 「바벨탑」(1563) | 4 |  | 100 | 2/4 | 이름 4 | `p011/` |
| 12 | 테오도르 제리코 「메두사호의 뗏목」(1819) | 5 |  | 100 | 3/4 | 이름 2 | `p012/` |
| 13 | 자크루이 다비드 「알프스를 넘는 나폴레옹」(1801) | 3 |  | 100 | 2/2 |  | `p013/` |
| 14 | 에드가 드가 「발레 수업」(1874) | 3 |  | 100 | 2/3 | 이름 1 | `p014/` |
| 15 | 산드로 보티첼리 「비너스의 탄생」(1485) | 2 |  | 95 | 2/2 |  | `p015/` |
| 16 | 프란시스코 고야 「1808년 5월 3일」(1814) | 3 |  | 85 | 1/2 → 2/2 | 소리원 1 | `p016/` |
| 17 | 클로드 모네 「수련 연못 위의 다리」(1899) | 2 |  | 90 | 1/2 → 2/2 | 소리원 1 | `p017/` |
| 18 | 요하네스 페르메이르 「작은 거리」(1658) | 3 |  | 95 | 0/2 → 2/2 | 이름 1, 소리원 2 | `p018/` |
| 19 | 피터르 브뤼헐 「농민의 결혼식」(1567) | 4 |  | 100 | 3/4 → 4/4 | 이름 2, 소리원 1 | `p019/` |
| 20 | 에두아르 마네 「튈르리 공원의 음악회」(1862) | 3 |  | 100 | 2/2 | 이름 2 | `p020/` |
| 21 | 정선 「인왕제색도」(1751) | 2 |  | 80 | 2/2 | 이름 2 | `p021/` |
| 22 | 요하네스 페르메이르 「우유 따르는 여인」(1658) | 1 |  | 75 | 1/1 |  | `p022/` |
| 23 | 빈센트 반 고흐 「별이 빛나는 밤」(1889) | 3 |  | 85 | 1/2 → 2/2 | 이름 2, 소리원 1 | `p023/` |

</details>

1. **Unity 설치**: Unity Hub → Installs → Install Editor → `6000.3.9f1` (Archive에서 찾기). 모듈에서 **Android Build Support**(OpenJDK, Android SDK & NDK 포함)를 켭니다.
2. **프로젝트 열기**: Unity Hub → Add → `unity/` 폴더. 처음 열 때 패키지를 받느라 몇 분 걸립니다.
3. **장면 열기**: Project 창에서 `Assets/HearingPainting/HearingPainting.unity`를 더블클릭합니다.
4. **에디터에서 미리 보기 (폰 없이)**: ▶ Play를 누르면 그림 23장이 카메라 앞에 뜹니다. 마우스가 손가락 역할을 합니다(길게 누르기 = 그림 꺼내기, 휠 = 깊이). Scene 창에서 시점을 돌리면 층이 펼쳐진 모습을 옆에서 볼 수 있습니다.
5. **폰에서 실행**: 폰을 USB로 연결하고 USB 디버깅을 허용합니다. **File → Build Profiles → Android → Switch Platform** 후 **Build And Run**. ARCore 설정과 빌드 장면은 이미 맞춰져 있습니다.
6. **그림 비추기**: `paintings/display.html`을 Chrome으로 열어 모니터에 그림을 띄우고(F 전체 화면, ← → 넘기기, T 두 장 나란히, B 직전 그림과 바꾸기) 폰으로 비춥니다. 띄우는 이미지는 앱이 인식하는 `unity/Assets/HearingPainting/ReferenceImages/`의 jpg입니다. 인쇄해도 됩니다.

**명령줄 빌드와 UnityPackage** (Unity를 끄고, 저장소 맨 위 폴더에서):

```bat
"C:\Program Files\Unity\Hub\Editor\6000.3.9f1\Editor\Unity.exe" -batchmode -nographics -quit -projectPath unity -executeMethod AppBuilder.BuildApk -logFile build.log
"C:\Program Files\Unity\Hub\Editor\6000.3.9f1\Editor\Unity.exe" -batchmode -nographics -quit -projectPath unity -executeMethod PackageExporter.Export -logFile export.log
```

결과는 `unity/Builds/HearingPainting.apk`(약 265MB)와 `unity/Builds/HearingPainting.unitypackage`(약 244MB)입니다. UnityPackage에는 앱, 소리 묶음 23개, XR·URP·TextMesh Pro 설정과 프로젝트 설정이 들어 있습니다. AR Foundation 같은 패키지는 들어가지 않으므로, 빈 6000.3.9f1 프로젝트에 `unity/Packages/manifest.json`을 먼저 복사한 뒤 **Assets → Import Package → Custom Package**로 가져옵니다. 이렇게 가져온 빈 프로젝트에서 PlayMode 테스트 20개가 모두 통과하는 것을 확인했습니다.

## AI 파이프라인 설치

```bat
cd pipeline
py -3.11 -m venv .venv
.venv\Scripts\activate

:: 1) PyTorch (CUDA 11.8)
pip install torch==2.7.1 torchvision==0.22.1 torchaudio==2.7.1 --index-url https://download.pytorch.org/whl/cu118
:: 2) 나머지 패키지
pip install -r requirements.txt
:: 3) Stable Audio 3 (PyPI에 없어 git 커밋으로 고정)
pip install "stable-audio-3 @ git+https://github.com/Stability-AI/stable-audio-3@790793b89ddceea612be9ce42ff6830d18f6fa57"

:: 4) 키 설정
copy .env.example .env
```

`.env`에 넣는 값:

| 키 | 필요 여부 | 받는 법 |
|---|---|---|
| `HF_TOKEN` | **필수** | [Stable Audio 3 medium](https://huggingface.co/stabilityai/stable-audio-3-medium) 페이지에서 사용 동의 → [Hugging Face 토큰](https://huggingface.co/settings/tokens)에서 Read 토큰 발급 |
| `GEMINI_API_KEY` | 선택 | 답지 만들기·품질 채점용 ([Google AI Studio](https://aistudio.google.com/apikey)). 없으면 채점 없이 소리 묶음만 만듭니다 |

**모델은 처음 실행할 때 자동으로 내려받습니다**(Hugging Face 캐시). Qwen3.5-9B, Depth Anything 3(ONNX)·V2-Large, Stable Audio 3 medium, big-lama입니다. 수십 GB의 디스크 여유가 필요합니다(정확한 합계는 재지 않았음).

**무시해도 되는 경고**: 소리 생성 중 `No module named 'triton'`, `flash_attn not installed`가 나옵니다. Windows에는 triton이 없어 Stable Audio 3의 `torch.compile`이 일반 실행으로 바뀌는 것이고, 소리는 정상적으로 만들어집니다.

**ARCore 인식 점수**: 파이프라인은 인식용 이미지의 ARCore 점수를 `arcoreimg.exe`로 잽니다. 이 도구는 Unity가 패키지를 받을 때 `unity/Library/PackageCache/com.unity.xr.arcore@*/Tools~/Windows/`에 생기므로, **Unity로 프로젝트를 한 번 연 뒤에** 파이프라인을 돌리세요. 없으면 점수만 건너뜁니다(환경 변수 `ARCOREIMG`로 경로 지정 가능).

## 새 그림 만들기

### 방법 1: Unity 창 (권장)

1. Unity 메뉴 **Hearing Painting → 새 그림 만들기**
2. 창 위쪽의 Python 경로가 `pipeline/.venv/Scripts/python.exe`인지 확인합니다.
3. **그림 추가…** → 그림 파일을 고르고 **제목, 작가, 연도**를 적습니다. 제목과 작가를 정확히 적을수록 소리 설계가 정확해집니다. 파일 이름이 `제목_작가_연도.jpg`면 칸이 미리 채워집니다.
4. **모두 만들기**. RTX 3060에서 그림 한 장에 약 4~5분 걸리고, 끝나면 앱에 자동 등록됩니다.
5. **결과 보기**로 보고서(소리 듣기, 품질 점수, 경고)를 확인하고, 마음에 안 드는 소리는 **↻** 버튼으로 그 소리만 다시 만듭니다.

### 방법 2: 명령줄

```bat
cd pipeline
.venv\Scripts\activate
python pipeline.py 그림.jpg --key p024 --title "그림 제목" --artist "작가" --year 1876 --to-unity
```

`--key`에는 아직 안 쓴 이름을 넣으세요. 이미 있는 이름(`p002`~`p023` 등)을 넣으면 그 그림을 덮어씁니다.

그다음 Unity 메뉴 **Hearing Painting → 새 그림 등록 (Resources 훑기)**를 누르면 앱에 등록됩니다.

| 옵션 | 뜻 |
|---|---|
| `--depth auto` (기본) | DA3와 DA2-L을 함께 돌려 깊이 순서 일치도가 0.5 미만이면 DA2-L (풍경화에서 DA3가 하늘을 앞으로 내는 문제) |
| `--audio sa3m` (기본) | Stable Audio 3 medium. `sa3s`(small-sfx, 빠름), `sao1`(Stable Audio Open 1.0)도 가능 |
| `--regen <소리원 id>` 또는 `all` | 만든 그림의 소리만 새 시드로 다시 만들기 |
| `--effect auto` (기본) | 날씨 효과. 소리원에 비(`rain`)가 있으면 비, 소리 설명 2개 이상에 눈(snow)이 나오면 눈, 아니면 없음. `rain`, `snow`, `none`으로 직접 정할 수도 있음 |

**만든 그림의 날씨만 바꾸기**: `python pipeline.py --key hunters --effect snow --to-unity` (그림 경로 없이). Unity 창에서는 끝난 그림 줄의 효과 칸을 바꾸면 됩니다.

결과는 `pipeline/out_<key>/`에 생기고(`report.html`에서 확인), `--to-unity`면 `unity/Assets/Resources/HearingPainting/<key>/`로 복사됩니다.

**소리원 손으로 고치기**: 같은 모델은 같은 그림에 늘 같은 답을 내서, 지어내거나 놓친 소리원은 다시 돌려도 그대로입니다. `fixes.json`에 이름 바꾸기(`rename`), 소리원 바꾸기(`replace`), 더하기(`add`)를 적고

```bat
python fix_sources.py fixes_appset.json --regen
```

를 돌리면 바꾼 소리원만 소리를 새로 만들고(깊이는 기존 소리원 배치에 맞춤), 같은 Gemini 답지로 다시 채점해 Unity 사본까지 고칩니다. 앱 그림 23장에 쓴 내용이 `fixes_appset.json`입니다.

**층만 다시 만들기**: 예전 그림에 그림 꺼내기용 층을 추가하려면

```bat
python layers.py ..\unity\Assets\HearingPainting\ReferenceImages\hunters.jpg out_hunters --to-unity hunters
```

### 파이프라인 단계

| 단계 | 모델 | 하는 일 |
|---|---|---|
| 1 소리 설계 | Qwen3.5-9B (4bit NF4) | 소리원 이름·유형·설명·생성 프롬프트·위치. 그림 제목·작가·연도를 참고 정보로 줌 |
| 2 답지 | Gemini (선택) | 같은 그림의 정답지를 따로 만듦 (검사용, 소리를 정하지는 않음) |
| 3 깊이 · 층 | DA3 Mono-Large / DA2-Large, big-lama | 깊이 지도(depth.bytes), 같은 소리 합치기(최대 6개), 그림 꺼내기용 층 4장(앞 층에 가려진 곳을 LaMa로 채움) |
| 4 품질 채점 | Gemini (선택) | 답지 기준 필수 소리·지어낸 소리 → 기준 미달이면 "확인 필요" |
| 5 소리 생성 | Stable Audio 3 medium | 12초 모노, 이음매 없는 반복, -28 LUFS로 음량 맞춤 (키우는 폭 +20dB 상한) |

## 평가 다시 하기

발표에 쓴 수치는 **저장된 모델 출력과 판정 기록으로 GPU·API 키 없이 다시 계산**됩니다.

```bat
cd pipeline
python eval_baseline.py qwen35_9b_nf4 --prompt v3t --score-only
```

| 지표 (평가셋 30장, 정답지 v2) | 결과 | 목표 |
|---|---|---|
| 필수 소리 찾기 | 70.7% (53/75) | 70% 이상 |
| 지어낸 소리 | 8.1% (9/111) | 15% 이하 |
| 위치 (대각선 10% 이내) | 89.3% (50/56) | — |
| JSON 성공 | 30/30 | — |
| 평균 시간 / 최대 VRAM | 31.5초 / 9.1GB | — |

- 채점은 Gemini가 그림을 보며 뜻으로 짝짓습니다. 6장을 따로 판정해 비교한 결과 자기 답에 유리한 편향은 없었고, 판정 흔들림 때문에 모든 수치에 **±5%p** 오차를 둡니다.
- 모델부터 다시 돌리려면 `--score-only`를 빼세요 (GPU, 그리고 새로 판정할 때 `GEMINI_API_KEY` 필요).
- 평가셋 밖 화풍별 9장: `python eval_newset.py score` (제목 없는 v3: 필수 78%, 지어냄 22%) / `python eval_newset.py score t` (제목을 준 v3, 지금 파이프라인과 같은 방식). 모델부터 다시 돌리려면 `run`, Gemini 답지는 `gemini`
- 정답지: `paintings/evalset/answers_claude/answers_claude_v2.json` (필수 75개, 허용 43개), `paintings/newset/answers_claude.json`

## 앱 테스트와 AR 측정

**PlayMode 테스트** (폰 없이, 에디터에서): Unity 메뉴 **Window → General → Test Runner → PlayMode → Run All**. 테스트 20개가 앱 장면을 띄워 그림마다 소리 세계가 생기는지, 날씨 효과, 숨기기, 사라짐·다시 나타남, 꺼내기, 리셋, 층·창문이 정면에서 맞물리는지, 화면 UI(첫 실행 안내, 버튼 줄, 확인 창, 도움 손가락, 글자·누르는 곳 크기)를 확인합니다. 화면 캡처 테스트는 장면별 화면을 `unity/Builds/ui_snapshots`에 저장합니다. 명령줄로는 (Unity를 끄고, 저장소 맨 위 폴더에서)

```bat
"C:\Program Files\Unity\Hub\Editor\6000.3.9f1\Editor\Unity.exe" -batchmode -projectPath unity -runTests -testPlatform PlayMode -testResults results.xml
```

테스트에는 `-nographics`를 붙이지 마세요. 빈 프로젝트에서 선을 그리다 Unity가 멈춘 적이 있습니다.

**AR 목표 수치 (실기기)**: 앱에서 세 손가락으로 탭하면 측정 기록이 CSV로 저장됩니다. PC에서 `python ar_measure.py pull` → `python ar_measure.py`를 돌리면 목표(정지 떨림 5mm 이하, 튐 분당 0회, 등장 2초 이내, 두 그림 동시 추적 80% 이상, 교체 2초 이내, 꺼냈을 때 30fps 이상)와 비교한 표가 나옵니다. 시험 6가지의 순서는 [docs/AR_측정_절차.md](docs/AR_측정_절차.md)에 있습니다.

## 앱 조작법

처음 켜면 사용법 안내 4장이 나옵니다(건너뛰기 가능, 도움말에서 다시 보기). 처음 그림이 나타나면 손가락 그림이 누를 곳을 한 번 알려 줍니다. UI 설계 기준은 전 연령: 본문 21, 가장 작은 글자 15, 누르는 곳 64 이상(폭 360 기준), 아이콘에는 항상 글자.

| 동작 | 결과 |
|---|---|
| 그림 비추기 | 인식 → 깊이 격자 스캔 → 소리원 등장 |
| 소리원 탭 | 그 소리만 듣기 (솔로) |
| 소리원 끌기 | 위치 옮기기. 옆 그림에 놓으면 그 그림으로 이동 |
| 다른 소리원 위에 놓기 | 두 소리 섞기 |
| 두 손가락 | 깊이 조절 |
| 그림 길게 누르기 (1초) | 그림 속 공간 꺼내기 / 돌아가기 |
| 소리원 쪽으로 다가가기 | 강조 + 진동 |
| 아래 [처음으로] → 확인 창 [네] | 처음 상태로 리셋 |
| 아래 [이름 끄기] / [이름 켜기] | 소리원 표시(링·이름·소리 입자) 숨기기 / 보이기. 소리는 계속 남 |
| 아래 [도움말] | 소리 색 뜻과 조작 한 장, [안내 다시 보기] |
| 그림 속에서 [그림 밖으로 나가기] | 꺼낸 그림 접기 (그림 꾹 누르기와 같음) |
| 소리 하나만 들을 때 [모든 소리 듣기] | 솔로 풀기 (같은 소리원 다시 탭과 같음) |
| Android 뒤로 가기 | 열린 창 닫기 → 그림 밖으로 → 모든 소리 |
| 세 손가락 탭 | 추적 측정 표시 + **측정 기록(CSV) 시작·끝** ([측정 절차](docs/AR_측정_절차.md)) |
| 네 손가락 탭 | 추적 안정화 켜기·끄기 (같은 빌드에서 전후 비교) |

**화면 효과**: 소리원마다 소리 크기에 맞춰 빛 입자가 폰 쪽으로 흘러나오고(소리의 흐름), 음파 링 모양이 소리 유형마다 다릅니다(자연 = 물결, 음악 = 빠르고 도는 꽃잎, 탈것 = 겹 링, 동물 = 짧고 작은 링, 사람 = 원). 비나 눈이 있는 그림은 그림 앞에 비·눈이 내리고, 그 소리가 커질수록 세집니다.

**같은 자리에서 그림 바꾸기**: 그림이 1.5초 넘게 안 보이고 그 자리를 폰이 보고 있거나(사라진 그림), 새 그림이 옛 그림과 절반 넘게 겹치면 옛 그림의 소리 세계가 0.5초에 걸쳐 사라집니다. 다시 비추면 그 자리로 돌아옵니다. 그림 위치는 ARCore 앵커에 묶여 공간 추적이 보정될 때 함께 움직입니다.

여러 그림 앞에서는 화면 가운데 그림의 소리만 또렷하고 나머지는 25%로 줄어듭니다(집중 모드). 조절값은 장면의 `SoundWorldManager`(PaintingSoundWorld) Inspector에 있습니다.

## 구조와 소리 묶음 형식

| Unity 클래스 | 역할 |
|---|---|
| `PaintingSoundWorld` | 매니저: 설정, 리셋, 버튼, 측정 표시 (`PaintingSoundWorld.cs`) |
| ├ `.Tracking.cs` | 이미지 추적, 등장 대기, 교체 규칙(사라짐·겹침), 앵커, 측정 기록 |
| ├ `.Catalog.cs` | 카탈로그 읽기, 그림마다 프리팹 생성, 에디터 미리 보기 |
| ├ `.Input.cs` | 탭·끌기·섞기·두 손가락·길게 누르기·여러 손가락 탭 |
| └ `.Mix.cs` | 가운데 그림 고르기, 집중 모드 음량 |
| `PaintingWorld` | 그림 하나의 소리 세계. 그림 기준 좌표계, 소리원 배치, 추적 안정화, 꺼내기, 사라짐, 날씨 |
| `DepthWindow` | 깊이 메시 입체 창, 스캔 격자, 팝업 층 (미리 만든 층 PNG가 있으면 사용) |
| `SoundSource` / `SoundRing` | 3D 소리, 충돌로 섞기, 소리 입자 흐름 / 소리 유형별 음파 링 |
| `WeatherEffect` | 비·눈 입자 (`scene.json`의 `effect`) |
| `MeasureRecorder` | 측정 기록 CSV (폰의 `files/measure/`) |
| `AppUI` / `Onboarding` / `UiKit` | 화면 UI: 제목·안내 카드, 아래 버튼 줄, 확인 창, 도움말, 도움 손가락, 첫 실행 안내 4장, 코드로 그린 아이콘 |
| `Editor/PaintingMakerWindow` | "새 그림 만들기" 창 (파이프라인 실행 + 자동 등록) |
| `Editor/PaintingRegistrar` | 소리 묶음 → 인식 이미지, 재질, 프리팹, 카탈로그 |

소리 묶음 (`Resources/HearingPainting/<key>/`):

| 파일 | 내용 |
|---|---|
| `scene.json` | 제목·작가·연도, 날씨 `effect`(rain / snow / none), 소리원 목록 `{id, label, type, u, v, depth, file, volume, prompt, …}`. `u, v`는 그림 속 비율 좌표(0~1, 왼쪽 위 0), `depth`는 0(가까움)~1(멂) |
| `depth.bytes` | 가로·세로(각 uint16) + 칸마다 먼 정도 uint8, 그림 위쪽 줄부터 (160칸) |
| `sounds/*.wav` | 소리원마다 12초 반복 소리 |
| `layers/layer0~3.png`, `layers.bytes` | 그림 꺼내기 층 (0 = 가장 가까움, 마지막 = 불투명 배경판)과 층 지도 (`depth.bytes`와 같은 구조) |

## 알려진 한계

- **추적 떨림**: 안정화 코드는 넣었지만 실기기 수치는 아직 재지 않았습니다. 재는 법은 [docs/AR_측정_절차.md](docs/AR_측정_절차.md)에 있습니다.
- **그림 꺼내기**: Galaxy S23에서 동작합니다. 다만 층이 정면에서 정확히 맞물리는지는 에디터 테스트와 PC 투영 시뮬레이션으로만 확인했습니다. 가장 먼 층은 80% 넘게 가려져 있어 옆으로 크게 움직이면 뭉개진 곳이 보입니다.
- **소리 설계**: 우키요에처럼 학습 자료가 적은 화풍에서 잘못 읽는 경우가 있습니다(예: 날리는 종이를 연으로). 소리 이름이 어색하게 나오기도 해(예: "잔소리", 러시아어 "крик") 사람이 고쳤습니다. 같은 모델은 같은 그림에 늘 같은 답을 내서 다시 돌려도 바뀌지 않으므로, 답지 기준으로 지어내거나 놓친 소리원도 `fix_sources.py`로 사람이 바꿨습니다(위 표 "사람이 고침").
- **필수 소리 70.7%**는 목표 70%의 경계선입니다(±5%p).
- Windows에서만 확인했습니다 (Unity 창의 Python 경로가 `.venv/Scripts/python.exe` 기준).

## 라이선스

**코드**는 [MIT](LICENSE)입니다. 코드 외의 것은 각자의 라이선스를 따릅니다.

| 항목 | 라이선스 | 비고 |
|---|---|---|
| 그림 (`paintings/`, `ReferenceImages/`) | 퍼블릭 도메인 | 출처는 `paintings/evalset/evalset.json`, `paintings/newset/newset.json`, `paintings/appset/appset.json`(위키미디어 공용) |
| Qwen3.5-9B | Apache-2.0 | 내려받아 씀, 저장소에 없음 |
| Depth Anything 3 Mono-Large (ONNX 변환본, Jens-Duttke) | Apache-2.0 | 〃 |
| **Depth Anything V2 Large** | **CC-BY-NC-4.0 (비상업)** | 〃 `--depth auto`가 일부 그림에서 사용 |
| big-lama (LaMa) | Apache-2.0 | 〃 |
| Stable Audio 3 medium / Stable Audio Open 1.0 | Stability AI 라이선스 (사용 동의 필요) | 〃 앱에 든 소리(`sounds/*.wav`)는 이 모델들로 생성 |
| Gemini API | Google 약관 | 선택 기능 |
| Noto Sans KR | SIL Open Font License 1.1 | `Assets/HearingPainting/Fonts` |
| TextMesh Pro, Unity 패키지 | Unity 약관 | |

모델 라이선스는 2026-11 기준 Hugging Face 모델 카드에서 확인한 것입니다. 사용 전에 각 모델 페이지를 다시 확인하세요.
