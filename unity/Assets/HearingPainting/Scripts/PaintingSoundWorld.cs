using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using TMPro;
using Unity.XR.CoreUtils;

// 들리는 그림의 중심 스크립트 (씬에 하나).
// 인식한 그림마다 이름에 맞는 프리팹(PaintingWorld)을 생성하고, 모든 그림의 소리원을 함께 조작한다.
// 조작: 탭 = 솔로, 끌기 = 옮기기(옆 그림으로도), 다른 소리원 위에 놓기 = 섞기,
//       두 손가락 = 깊이 조절, 소리원 쪽으로 다가가기 = 강조 + 진동
// 코드는 책임별 partial 파일로 나뉨 (G39): 이 파일(설정·시작·리셋·화면 표시), .Tracking(추적·C6·앵커),
// .Catalog(그림 목록·생성), .Input(탭·끌기·핀치·꺼내기), .Mix(집중 모드·다가가기·솔로 음량). 장면의 컴포넌트는 그대로 하나
public partial class PaintingSoundWorld : MonoBehaviour
{
    // 12/04 UI 설계: 기본 조작은 "누르기"와 "꾹 누르기"만 안내 (끌기·두 손가락은 도움말에)
    // 한 줄에 큰 글자 13자·작은 글자 17자 안쪽 (폭 360 화면에서 줄이 넘어가지 않게)
    const string DefaultHint = "동그라미를 눌러 보세요\n<size=75%>그 소리만 들려요 · 그림은 꾹 누르기</size>";
    const string PulledHint = "그림 속에 들어왔어요\n<size=75%>소리 쪽으로 걸어가 보세요</size>";

    [Header("AR")]
    public ARTrackedImageManager imageManager;
    [Tooltip("그림마다 프리팹 하나. 프리팹의 Image Name이 Reference Image Library의 이름과 같아야 함")]
    public PaintingWorld[] paintingPrefabs;
    [Tooltip("그림 목록 에셋. 넣으면 위 배열 대신 이 목록을 씀 (Hearing Painting 메뉴로 새 그림을 등록하면 자동으로 추가됨)")]
    public PaintingCatalog catalog;

    [Header("모양")]
    public Material coreMaterial;
    public Material lineMaterial;
    public TMP_FontAsset koreanFont;

    [Header("UI")]
    public TMP_Text titleText;
    public TMP_Text hintText;

    [Header("크기·배치 (모두 그림 너비에 대한 비율)")]
    [Tooltip("처음 깊이 배율. 두 손가락으로 그림마다 바뀜")]
    public float depthScale = 1.0f;
    public float minDepthScale = 0.2f;
    public float maxDepthScale = 2.5f;
    [Tooltip("깊이 배율 1일 때 가장 먼 곳이 그림 뒤로 들어가는 거리 (그림 너비 배)")]
    public float depthRatio = 0.35f;
    [Tooltip("정면에서 이 거리(그림 너비 배)로 볼 때 원래 그림과 똑같이 보이도록 깊이를 보정")]
    public float viewDistance = 1.5f;
    [Tooltip("켜면 위 기준 거리 대신 그림이 나타날 때·꺼낼 때의 실제 폰과 그림 사이 거리를 씀. 12/04 실기기: 기준(1.5배)보다 " +
             "멀리서 꺼내면 정면에서도 층의 가장자리가 겹겹이 드러남. 계속 따라가게 하면 창문 모양이 흔들려 보여서 그 순간에만 잼")]
    public bool adaptiveEye = true;
    [Tooltip("그림 뒤 공간(입체 창문)을 그림 테두리 안에서만 보이게 (스텐실). 끄면 비스듬히 볼 때 테두리 밖으로 삐져나와 옆 그림과 겹침")]
    public bool windowAperture = true;
    [Tooltip("기준 거리 범위 (그림 너비 배)")]
    public float minEye = 0.8f;
    public float maxEye = 8f;
    public float minDepth = 0.05f;
    public float coreSize = 0.035f;
    public float ringSize = 0.15f;
    public float labelSize = 0.05f;
    [Tooltip("이 거리 안에서는 소리가 최대 크기. 멀어지면 줄어듦")]
    public float minDistance = 0.6f;
    public bool showRings = true;
    [Tooltip("클수록 그림을 빠르게 따라감. 작을수록 떨림이 적음")]
    public float followSharpness = 10f;

    [Header("추적 안정화 (결정사항 4장 C1·C2·C4·C5, 실기기: 네 손가락 탭으로 켜기·끄기)")]
    public bool stabilize = true;
    [Tooltip("C1: 처음 인식 후 이 프레임 수 동안 위치가 안정되면 생성")]
    public int warmupFrames = 10;
    [Tooltip("C1: 준비 시간 동안 허용하는 위치 흔들림 (그림 폭 비율)")]
    public float warmupTolerance = 0.01f;
    [Tooltip("C4: 이보다 작은 차이(그림 폭 비율)는 무시")]
    public float deadbandPosition = 0.02f;
    [Tooltip("C4: 이보다 작은 각도 차이(도)는 무시")]
    public float deadbandAngle = 3f;
    [Tooltip("C4: 차이가 이 시간(초) 이어질 때만 따라감")]
    public float deadbandHold = 0.5f;
    [Tooltip("C5: 한 번에 이보다 크게(그림 폭 비율) 뛰면 튐으로 보고 무시")]
    public float jumpReject = 0.10f;
    [Tooltip("C5: 큰 차이가 이 시간(초) 이어지면 실제 이동으로 인정")]
    public float jumpHold = 0.5f;
    [Tooltip("C2: 추정 크기가 이 비율 넘게 다른 상태가 sizeHold초 이어지면 천천히 보정")]
    public float sizeTolerance = 0.05f;
    public float sizeHold = 1f;
    [Tooltip("측정 표시 (실기기: 세 손가락 탭으로 켜기·끄기)")]
    public bool showStats = false;
    [Tooltip("측정 표시를 켜는 동안 CSV로 기록 (폰 Android/data/<패키지>/files/measure, pipeline/ar_measure.py로 분석)")]
    public bool recordMeasure = true;

    [Header("앵커 (C3): 생성 위치에 ARAnchor를 두고 공간 보정을 따라감. 추적 안정화를 끄면 함께 꺼짐")]
    public bool useAnchors = true;
    [Tooltip("추적 보정으로 그림이 앵커에서 이만큼(그림 폭 비율) 옮겨지면 새 위치에 앵커를 다시 둠")]
    public float reanchorDistance = 0.1f;

    [Header("사라짐·교체 규칙 (C6, 결정 4-5 규칙 1·2)")]
    public bool replaceRules = true;
    [Tooltip("규칙 1: 그림이 화면 안에 다 들어와 있는데도 추적이 안 되는 상태가 이 시간(초) 이어지면 사라짐")]
    public float lostHold = 1.5f;
    [Tooltip("규칙 1: 이보다 가까우면(그림 폭 배) 다가가 본 것으로 보고 유지")]
    public float lostMinDistance = 0.5f;
    [Tooltip("규칙 1: 그림을 이 각도(도)보다 비스듬히 보면 유지")]
    public float lostMaxAngle = 60f;
    [Tooltip("규칙 2: 두 그림 중심이 이 거리(큰 그림 폭 비율) 안이면 같은 자리 → 최근에 나타난 그림만 남김")]
    public float overlapRatio = 0.5f;
    [Tooltip("규칙 2를 새 그림이 생기기 전에: 같은 자리에서 새 그림이 이 프레임 수만큼 연속 추적되면 이전 그림을 바로 내림")]
    public int earlyReplaceFrames = 5;
    [Tooltip("그림을 이 시간(초) 넘게 못 찾으면 '폰을 좌우로 천천히 움직여 보세요'를 덧붙임")]
    public float searchTipDelay = 4f;
    [Tooltip("사라지거나 다시 나타나는 시간(초). 소리도 함께 줄고 커짐")]
    public float vanishFade = 0.5f;

    [Header("집중 모드: 화면 가운데 그림의 소리만 또렷하게 (F1~F4, 실기기에서 값 조정)")]
    public bool focusMode = true;
    [Tooltip("가운데가 아닌 그림의 음량 배율 (0.25 = 약 -12dB). 링도 함께 흐려짐")]
    public float focusOthersVolume = 0.25f;
    [Tooltip("화면 가운데에서 이 각도(도) 안에 그림이 없으면 모두 원래 크기")]
    public float focusMaxAngle = 35f;
    [Tooltip("새 그림이 지금 그림보다 이 각도(도) 이상 가운데에 가까워야 전환")]
    public float focusSwitchAngle = 5f;
    [Tooltip("그 상태가 이 시간(초) 이어져야 전환 (두 그림 사이에서 왔다 갔다 방지)")]
    public float focusSwitchHold = 0.3f;

    [Header("화면 UI (12/04 UI 설계: 첫 실행 안내·아래 버튼 줄·확인 창·도움말·도움 손가락, AppUI)")]
    [Tooltip("끄면 장면의 제목·안내 글자만 씀 (버튼 없음)")]
    public bool showAppUI = true;
    [Tooltip("처음 한 번 사용법 안내 4장 (도움말의 '안내 다시 보기'로 다시)")]
    public bool showOnboarding = true;
    [Tooltip("처음 그림이 나타나면 가까운 동그라미에, 그다음엔 그림에 손가락으로 누르는 곳을 알려 줌 (한 번만)")]
    public bool showCoachMarks = true;

    [Header("처음 상태로 리셋 (아래 '처음으로' 버튼 → 확인 창)")]
    [Tooltip("비우면 씬에서 자동으로 찾음")]
    public ARSession arSession;
    [Tooltip("리셋할 때 소리를 줄이며 끝내는 시간(초)")]
    public float resetFadeTime = 0.3f;
    [Tooltip("리셋할 때 AR 세션도 초기화. 12/04 실기기: 초기화하면 ARCore가 방의 모양을 처음부터 다시 익혀야 해서 " +
             "그림 인식이 앱을 처음 켰을 때처럼 느려짐 → 기본은 소리 세계만 지우고 세션은 유지 (보이는 그림은 바로 다시 나타남)")]
    public bool resetArSession = false;

    [Header("표시 (G37 숨기기 버튼, R5 유형별 링, V2 소리 입자, G36 날씨)")]
    [Tooltip("링·이름·소리 입자 보이기. 아래 '이름 끄기' 버튼으로 바꿈")]
    public bool showMarkers = true;
    [Tooltip("소리 유형(자연·사람·동물·탈것·음악)마다 링 모양과 리듬을 다르게")]
    public bool typeStyles = true;
    [Tooltip("소리원에서 듣는 사람 쪽으로 작은 빛 입자가 소리 크기만큼 흘러나옴")]
    public bool showFlow = true;
    [Tooltip("소리가 가장 클 때 초당 입자 수")]
    public float flowRate = 14f;
    [Tooltip("입자가 사는 시간(초)")]
    public float flowLife = 1.6f;
    [Tooltip("입자가 듣는 사람까지 거리의 몇 배만큼 흘러가는지 (1 = 폰까지)")]
    public float flowReach = 0.45f;
    [Tooltip("scene.json effect에 따라 비·눈")]
    public bool showWeather = true;

    [Header("기능 켜기·끄기")]
    [Tooltip("AI 깊이 지도로 그림을 입체로 열기")]
    public bool showDepthWindow = true;
    [Tooltip("그림이 열리는 데 걸리는 시간(초)")]
    public float openDuration = 2f;
    [Tooltip("소리원 쪽으로 폰을 가까이 가져가면 강조 + 진동")]
    public bool enableFocus = true;
    [Tooltip("이 거리 안으로 다가가면 강조 (그림 너비 배)")]
    public float focusDistance = 1.2f;
    [Tooltip("화면 가운데에서 이 각도 안에 있어야 강조")]
    public float focusAngle = 10f;
    public bool enableDrag = true;
    [Tooltip("손가락이 이만큼(픽셀) 움직이면 탭이 아니라 끌기로 봄")]
    public float dragThreshold = 25f;
    [Tooltip("끌던 소리원을 다른 소리원에 겹쳐 놓으면 섞기")]
    public bool enableMerge = true;

    [Header("AI 스캔 등장 연출 (처음 인식 / 그림 빈 곳 두 번 탭으로 다시 보기)")]
    [Tooltip("스캔선이 그림을 위에서 아래로 훑는 시간(초)")]
    public float revealScanTime = 1.2f;
    [Tooltip("인식 후 입체 창문이 열리기 시작할 때까지(초). 소리원 등장도 이만큼 늦춤")]
    public float revealOpenDelay = 1.0f;
    [Tooltip("깊이 격자선 간격 (입체 창문 격자 몇 칸마다 한 줄). 작을수록 촘촘")]
    public int revealWireEvery = 4;
    [Tooltip("두 번 탭으로 볼 시간 간격(초)")]
    public float doubleTapTime = 0.35f;

    [Header("그림 속 공간 끌어내기 = 팝업 층 (그림을 길게 누르기)")]
    [Tooltip("이 시간(초) 동안 누르고 있으면 끌어내기 / 돌아가기")]
    public float longPressTime = 1f;
    [Tooltip("깊이를 몇 개 층으로 나눌지 (2~8)")]
    public int popLayers = 4;
    [Tooltip("URP Unlit + Alpha Clipping 켠 재질. 있으면 층 윤곽을 매끈하게 오려 냄, 비우면 격자 칸 모양")]
    public Material popLayerMaterial;
    [Tooltip("펼친 크기 (그림의 몇 배)")]
    public float popScale = 2.5f;
    [Tooltip("가장 가까운 층이 방 쪽으로 나오는 거리 (펼친 폭의 몇 배). 보는 거리보다 짧아야 함")]
    public float popDepthRatio = 0.3f;
    [Tooltip("소리원 구·링·라벨이 커지는 배율")]
    public float popVisualScale = 1.5f;
    [Tooltip("펼치거나 접는 데 걸리는 시간(초)")]
    public float popDuration = 1.5f;
    [Tooltip("파이프라인이 미리 만든 층(가려진 곳을 AI로 채운 PNG, 그림 폴더/layers)이 있으면 사용. 끄면 앱에서 깊이로 층을 만듦(예전 방식)")]
    public bool useBakedLayers = true;
    [Tooltip("펼칠 때 층마다 크기를 원근에 맞춤: 정면에서는 원래 그림과 똑같이 맞물리고 옆으로 볼 때만 층이 벌어짐. 끄면 모든 층 popScale배(예전 방식)")]
    public bool popPerspective = true;

    [Header("축 보정 (실기기에서 방향이 틀리면 체크)")]
    public bool flipVertical = false;
    public bool flipDepth = false;
    public bool showDebugCorner = false;

    [Header("에디터 미리보기 (폰 없이 Play로 확인, 휠 = 깊이 조절)")]
    public bool editorPreview = true;
    public float previewDistance = 1.0f;
    [Tooltip("미리보기에서 그림 사이 간격(m)")]
    public float previewGap = 0.15f;

    readonly List<PaintingWorld> worlds = new List<PaintingWorld>();
    public IReadOnlyList<PaintingWorld> Worlds => worlds;       // 지금 만든 그림 세계 (테스트·디버그용, 읽기 전용)
    readonly HashSet<string> failedImages = new HashSet<string>();
    PaintingWorld active;       // 화면 가운데에 가장 가까운 그림 (제목·두 손가락 깊이 조절 대상)

    SoundSource soloTarget;
    SoundSource focusTarget;

    float hintRestoreTime;

    readonly MeasureRecorder recorder = new MeasureRecorder();

    void Start()
    {
        // 데모 촬영 중 화면이 꺼지지 않게
        Screen.sleepTimeout = SleepTimeout.NeverSleep;

        LoadCatalog();

        if (titleText != null)
            titleText.text = "";
        SetHint(AimHint);

        pressRing = new GameObject("LongPressRing").AddComponent<LineRenderer>();
        pressRing.sharedMaterial = lineMaterial;
        pressRing.useWorldSpace = true;
        pressRing.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        pressRing.receiveShadows = false;
        pressRing.startColor = pressRing.endColor = new Color(1f, 1f, 1f, 0.9f);
        pressRing.enabled = false;

        if (arSession == null)
            arSession = FindFirstObjectByType<ARSession>();
        if (showAppUI)
            AppUI.Create(this);

        // C3 앵커: 장면에 ARAnchorManager가 없으면 XR Origin에 붙임
        if (useAnchors && OnDevice)
        {
            anchorManager = FindFirstObjectByType<ARAnchorManager>();
            if (anchorManager == null)
            {
                XROrigin origin = FindFirstObjectByType<XROrigin>();
                if (origin != null)
                    anchorManager = origin.gameObject.AddComponent<ARAnchorManager>();
            }
            if (anchorManager == null)
                Debug.LogWarning("XR Origin을 찾지 못해 앵커(C3)를 쓰지 않음");
        }
    }

    // ---------- 링·이름 숨기기 (G37) ----------

    public void ToggleMarkers()
    {
        showMarkers = !showMarkers;
        foreach (SoundSource s in AllSources())
            s.RefreshMarkers();
        recorder.Event("markers", "", showMarkers ? "on" : "off");
        SetHint(showMarkers ? "이름과 물결을 다시 보여 줘요" : "이름과 물결을 숨겼어요\n<size=75%>소리는 그대로 들려요</size>");
        hintRestoreTime = Time.time + 1.8f;
    }

    void OnApplicationPause(bool paused)
    {
        if (paused)
            recorder.Flush();
    }

    void OnDestroy()
    {
        recorder.Stop();
    }

    // ---------- 처음 상태로 리셋 (B7): 소리 세계 전부 + AR 세션 초기화 ----------

    bool resetting;

    public void ResetAll()
    {
        if (!resetting)
            StartCoroutine(ResetRoutine());
    }

    System.Collections.IEnumerator ResetRoutine()
    {
        resetting = true;
        Vibrate();
        SetHint("처음으로 돌아왔어요\n<size=75%>그림을 다시 비춰 주세요</size>");

        // 소리가 뚝 끊기지 않게 resetFadeTime 동안 줄이며 끝냄
        var sources = new List<AudioSource>();
        foreach (PaintingWorld w in worlds)
            if (w != null)
                sources.AddRange(w.GetComponentsInChildren<AudioSource>());
        var start = sources.ConvertAll(a => a.volume);
        for (float t = 0f; t < resetFadeTime; t += Time.unscaledDeltaTime)
        {
            float k = 1f - t / resetFadeTime;
            for (int i = 0; i < sources.Count; i++)
                if (sources[i] != null)
                    sources[i].volume = start[i] * k;
            yield return null;
        }

        // 지운 소리원을 가리키는 상태를 모두 비움 (솔로·강조·끌기·섞기·꺼낸 그림)
        recorder.Event("reset");
        soloTarget = null;
        focusTarget = null;
        active = null;
        pressActive = false;
        dragging = false;
        pressSource = null;
        dragSource = null;
        mergeCandidate = null;
        pulledWorld = null;
        longPressDone = false;
        if (pressRing != null)
            pressRing.enabled = false;
        hintRestoreTime = 0f;

        foreach (PaintingWorld w in worlds)
            if (w != null)
                Destroy(w.gameObject);
        worlds.Clear();
        failedImages.Clear();
        tracks.Clear();
        anchorPending.Clear();
        anchorRetryAt.Clear();
        firstSeen.Clear();          // 등장 시간을 다시 잴 수 있게
        appearDelay.Clear();
        if (titleText != null)
            titleText.text = "";

        // ARCore가 기억하던 그림 위치·쌓인 오차를 비우는 유일한 방법이지만, 인식이 처음처럼 느려짐 (resetArSession 참고)
        if (resetArSession && arSession != null && !(Application.isEditor && editorPreview))
        {
            arSession.Reset();
            everTracked.Clear();
        }
        resetting = false;
    }

    float smoothDt = 1f / 30f;

    void Update()
    {
        smoothDt = Mathf.Lerp(smoothDt, Time.unscaledDeltaTime, 0.05f);
        if (Application.isEditor && editorPreview)
            SpawnPreview();
        else
            TrackImages();

        HandleMultiFingerTap();
        UpdateSearchHint();
        if (worlds.Count == 0)
            return;

        UpdateAnchors();
        UpdateActive();
        if (InputBlocked)
            CancelPointer();        // 확인 창·도움말·첫 실행 안내가 떠 있는 동안은 그림 조작을 받지 않음
        else
            HandlePointer();
        UpdateFocus();
        foreach (PaintingWorld world in worlds)
            world.Tick();

        if (hintRestoreTime > 0f && Time.time > hintRestoreTime)
        {
            hintRestoreTime = 0f;
            RefreshHint();
        }
    }

    void OnGUI()
    {
        if (!showStats)
            return;
        var style = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(14, Screen.height / 45), richText = true };
        var sb = new System.Text.StringBuilder();
        sb.Append($"<b>STABILIZE {(stabilize ? "ON" : "OFF")}</b>  anchors {(useAnchors && stabilize && anchorManager != null ? "ON" : "OFF")}  rules {(replaceRules ? "ON" : "OFF")}  fps {1f / Mathf.Max(smoothDt, 0.001f):0}   (3-finger tap: stats+rec, 4-finger tap: stabilize)\n");
        sb.Append(recorder.Recording ? $"<color=#ff6060>REC #{recorder.Count}</color> {recorder.FileName}  rows {recorder.Rows}\n" : "not recording\n");
        sb.Append("target: jitter <= 5 mm, jumps(>2cm) = 0/min, appear <= 2 s\n");
        foreach (PaintingWorld w in worlds)
        {
            string appear = appearDelay.TryGetValue(w.imageName, out float a) ? $"{a:0.00}s" : "-";
            sb.Append($"<b>{w.imageName}</b>  appear {appear}  {w.StatsLine()}\n");
        }
        var rect = new Rect(20, 20, Screen.width - 40, Screen.height * 0.4f);
        GUI.color = new Color(0, 0, 0, 0.55f);
        GUI.DrawTexture(new Rect(10, 10, Screen.width - 20, style.lineHeight * (4 + worlds.Count) + 20), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(rect, sb.ToString(), style);
    }

    // 그림 속 위치(u, v)를 그림 평면(x, z) 위 좌표로 바꾸고 깊이만큼 그림 뒤(-y)로 민다.
    // 정면 eye 거리의 시점에서 그림 표면 점을 지나는 직선을 따라 밀기 때문에, 뒤로 갈수록 그만큼 넓어져
    // 정면에서는 원래 그림과 똑같이 보이고 폰을 옆으로 움직일 때만 입체감이 생긴다
    public static Vector3 PaintingPoint(float u, float v, float depth, float w, float h, float vSign, float dSign, float eye)
    {
        float spread = (eye + depth) / eye;
        return new Vector3((u - 0.5f) * w * spread, dSign * depth, (0.5f - v) * h * vSign * spread);
    }

    // 끌어낸(팝업) 그림 공간 속 위치: 크기는 popScale배, 앞뒤 순서는 유지한 채 그림 앞(방 쪽)으로.
    // fraction: 방 쪽으로 나오는 비율(가장 가까운 층 1 ~ 가장 먼 층 0), popDepth: 가장 가까운 층이 나오는 거리(m)
    // scale: 그 층의 펼친 크기 배율 (PopLayerScale)
    public static Vector3 PulledPoint(float u, float v, float fraction, float w, float h, float vSign, float dSign, float scale, float popDepth)
    {
        return new Vector3((u - 0.5f) * w * scale, -dSign * fraction * popDepth, (0.5f - v) * h * vSign * scale);
    }

    // 펼친 층의 크기 배율. perspective면 기준 시점(eye)에서 볼 때 모든 층이 popScale배 그림과 똑같이 맞물리도록
    // 방 쪽으로 나온 만큼 줄인다 (PaintingPoint의 "뒤로 갈수록 넓힘"과 같은 식의 반대 방향).
    // 틈 메우기 11/26: 예전처럼 모든 층을 같은 배율로 키우면 정면에서도 가까운 층이 커 보여 층끼리 어긋나고 틈이 드러남
    public static float PopLayerScale(float fraction, float popScale, float popDepth, float eye, bool perspective)
    {
        if (!perspective || eye <= 0f)
            return popScale;
        return popScale * Mathf.Max(0.3f, (eye - fraction * popDepth) / eye);
    }

    void RefreshHint()
    {
        if (VisibleCount() == 0)
        {
            SetHint(SearchHint());
            return;
        }
        SoundSource target = soloTarget != null ? soloTarget : focusTarget;
        if (target == null)
        {
            SetHint(pulledWorld != null ? PulledHint : DefaultHint);
            return;
        }

        string title = target.Data.label;
        string description = target.Data.description;
        if (target.Guest != null)
        {
            title += " + " + target.Guest.Data.label;
            description = "섞인 소리: " + target.Data.description + " / " + target.Guest.Data.description;
        }
        if (target == soloTarget && target.Guest != null)
        {
            SetHint("<b>" + title + "</b>\n<size=80%>" + description + "</size>\n<size=75%>끌어서 떼면 다시 나뉘어요</size>");
        }
        else
        {
            SetHint("<b>" + title + "</b>\n<size=80%>" + description + "</size>");
        }
    }

    // ---------- 화면 UI(AppUI)가 읽고 부르는 것 ----------

    public bool InputBlocked { get; set; }
    public bool Searching => VisibleCount() == 0;
    public bool SearchTipDue => searchSince >= 0f && Time.time - searchSince > searchTipDelay;
    public PaintingWorld PulledWorld => pulledWorld;
    public PaintingWorld ActiveWorld => active;
    public SoundSource SoloTarget => soloTarget;
    string AimHint => showAppUI ? "그림을 네모 안에 비춰 주세요" : "그림을 화면 가운데에 비춰 주세요";

    // 소리 하나만 듣기 (탭과 같음). null이면 모든 소리
    public void Solo(SoundSource s)
    {
        if (s != null && s.Host != null)
            s = s.Host;
        soloTarget = s;
        focusTarget = null;
        ApplyMix();
        RefreshHint();
    }

    public void ClearSolo() => Solo(null);

    void SetHint(string text)
    {
        if (hintText != null)
            hintText.text = text;
    }

    static void Vibrate()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        Handheld.Vibrate();
#endif
    }

    public static Color ColorOf(string type)
    {
        switch (type)
        {
            case "nature": return new Color(0.35f, 0.65f, 1f);   // 자연: 파랑
            case "people": return new Color(0.4f, 0.9f, 0.5f);   // 사람: 초록
            case "vehicle": return new Color(1f, 0.6f, 0.2f);    // 탈것: 주황
            case "music": return new Color(0.75f, 0.5f, 1f);     // 음악: 보라
            case "animal": return new Color(1f, 0.85f, 0.3f);    // 동물: 노랑
            default: return Color.white;
        }
    }
}
