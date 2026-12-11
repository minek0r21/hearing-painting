using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 화면 UI (12/04 UI 설계 결정 Q1~Q7, 시안 03_제작/ui_mock/ui_mock.html · 00_문서/UI_설계_시안_1204_움직임.mp4).
// 전 연령이 쓰도록: 글자 크게(본문 21, 가장 작은 글자 15), 누르는 곳 64 이상, 아이콘에는 항상 글자,
// 기본 조작은 누르기·꾹 누르기 두 가지 (끌기·두 손가락은 도움말에만).
//   위: 제목 카드 / 가운데: 그림 찾기 네모 틀(찾으면 그림 테두리에 붙으며 사라짐) / 아래: 안내 카드 + 버튼 줄 [처음으로][이름 끄기][도움말]
//   그림 속(꺼냄): [그림 밖으로 나가기] 큰 버튼, 소리 하나만 들을 때: [모든 소리 듣기]
//   "처음으로"는 확인 창(길게 누르기 대신), 도움말 한 장, 첫 실행 안내 4장(Onboarding), 한 번만 나오는 도움 손가락 2가지
// 단위: 폭 360 기준 화면 단위 (갤럭시 S23 1080px = 3배). PaintingSoundWorld가 시작할 때 코드로 만든다
public class AppUI : MonoBehaviour
{
    public const float RefWidth = 360f, RefHeight = 780f;
    public const string PrefOnboarded = "hp_onboarded", PrefCoachTap = "hp_coach_tap", PrefCoachHold = "hp_coach_hold";

    public PaintingSoundWorld Manager { get; private set; }
    public Canvas Canvas { get; private set; }
    public Onboarding Onboarding { get; private set; }

    // 테스트·확인용 (누르고 상태를 읽는 곳)
    public Button ResetButton { get; private set; }
    public Button NamesButton { get; private set; }
    public Button HelpButton { get; private set; }
    public Button ExitButton { get; private set; }
    public Button AllSoundsButton { get; private set; }
    public Button ConfirmYes { get; private set; }
    public Button ConfirmNo { get; private set; }
    public Button HelpReplay { get; private set; }
    public Button HelpClose { get; private set; }
    public TextMeshProUGUI NamesLabel { get; private set; }
    public RectTransform SafeRoot { get; private set; }
    public RectTransform TitleCard { get; private set; }
    public RectTransform HintCard { get; private set; }
    public RectTransform Bar { get; private set; }
    public RectTransform ExitRect { get; private set; }
    public RectTransform Chip { get; private set; }
    public RectTransform Finder { get; private set; }
    public RectTransform ConfirmCard => confirm.card;
    public RectTransform HelpCard => help.card;

    public bool ConfirmOpen => confirm.open;
    public bool HelpOpen => help.open;
    public bool Busy => confirm.open || help.open || (Onboarding != null && Onboarding.Showing);
    public float FinderAlpha => finderGroup.alpha;
    public float SearchTipAlpha => tipGroup.alpha;
    public float CoachTapAlpha => coachTapGroup.alpha;
    public float CoachHoldAlpha => coachHoldGroup.alpha;
    public float ChipAlpha => chipGroup.alpha;
    public float ExitAlpha => exitGroup.alpha;
    public float BarAlpha => barGroup.alpha;
    public SoundSource CoachTarget => coachSource;

    [Tooltip("켜면 화면 안전 영역(상태 표시줄·카메라 구멍)을 무시 (화면 캡처 테스트용)")]
    public bool ignoreSafeArea;
    public Rect? safeAreaOverride;     // 테스트: 화면 비율로 준 안전 영역 (실제 폰의 상태 표시줄·내비게이션 바 흉내)
    [Tooltip("에디터에서 '좌우로 움직여 보세요' 안내를 강제로 (화면 캡처 테스트용)")]
    public bool forceSearchTip;

    CanvasScaler scaler;
    TextMeshProUGUI title, hint;
    Image titleBg, hintBg;
    CanvasGroup barGroup, exitGroup, chipGroup, finderGroup, tipGroup, coachTapGroup, coachHoldGroup;
    CanvasGroup resetGroup, namesGroup;
    Image namesIcon;
    RectTransform exitGlow, tipPhone, scan, coachPulse, coachFinger, holdFinger, holdRingRoot;
    Image[] finderCorners = new Image[4];
    Image holdFill;
    TextMeshProUGUI chipLabel;

    readonly Anim titleAnim = new Anim(0.4f), barAnim = new Anim(0.3f), exitAnim = new Anim(0.3f), chipAnim = new Anim(0.3f);
    readonly Anim finderAnim = new Anim(0.3f), tipAnim = new Anim(0.4f), coachTapAnim = new Anim(0.3f), coachHoldAnim = new Anim(0.3f);
    readonly Modal confirm = new Modal(), help = new Modal();

    string lastHint = "";
    float hintChangedAt = -10f;
    bool wasSearching = true;
    float snapAt = -10f;            // 그림을 찾아 네모 틀이 그림 테두리로 붙기 시작한 시각
    Rect snapFrom, snapTo;
    float foundAt = -10f;
    SoundSource coachSource;
    float coachTapDoneAt = -10f;
    float holdShown;                // 이번 실행에서 꾹 누르기 안내를 보여 준 시간 (너무 오래 띄우지 않음)
    float helpOpenedAt = -10f;
    Image[] legendDots;
    Image[] gestureRows;

    static readonly Vector2 FinderSize = new Vector2(292f, 260f);
    static readonly Vector2 FinderCenter = new Vector2(0f, 50f);

    // ---------- 만들기 ----------

    public static AppUI Create(PaintingSoundWorld manager)
    {
        UiKit.Font = manager.koreanFont;
        var go = new GameObject("AppUI", typeof(RectTransform));
        var ui = go.AddComponent<AppUI>();
        ui.Manager = manager;
        ui.Build();
        return ui;
    }

    void Build()
    {
        Canvas = gameObject.AddComponent<Canvas>();
        Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        Canvas.sortingOrder = 10;
        scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(RefWidth, RefHeight);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        gameObject.AddComponent<GraphicRaycaster>();

        SafeRoot = UiKit.Rect("Safe", transform);
        UiKit.Stretch(SafeRoot);

        BuildFinder();
        BuildCoach();
        BuildTitle();
        BuildHint();
        BuildChip();
        BuildBar();
        BuildExit();
        BuildConfirm();
        BuildHelp();

        Onboarding = Onboarding.Create(this, transform, FindPaintingTexture(Manager));
        if (Manager.showOnboarding && PlayerPrefs.GetInt(PrefOnboarded, 0) == 0)
            Onboarding.Show(true);
        LateUpdate();
    }

    void BuildTitle()
    {
        titleBg = UiKit.Round("TitleCard", SafeRoot, new Color(16 / 255f, 16 / 255f, 20 / 255f, 0.72f), 20f);
        TitleCard = titleBg.rectTransform;
        UiKit.Place(TitleCard, new Vector2(0.5f, 1f), new Vector2(0f, -44f), new Vector2(240f, 60f));
        title = UiKit.Text("Title", TitleCard, "", 22f, Color.white);
        UiKit.Stretch(title.rectTransform, 22f, 22f, 10f, 10f);
        title.lineSpacing = -8f;
        TakeOver(ref Manager.titleText, title);
    }

    void BuildHint()
    {
        hintBg = UiKit.Round("HintCard", SafeRoot, UiKit.Panel, 22f);
        HintCard = hintBg.rectTransform;
        HintCard.anchorMin = new Vector2(0f, 0f);
        HintCard.anchorMax = new Vector2(1f, 0f);
        HintCard.pivot = new Vector2(0.5f, 0f);
        HintCard.offsetMin = new Vector2(18f, 132f);
        HintCard.offsetMax = new Vector2(-18f, 132f + 60f);
        hint = UiKit.Text("Hint", HintCard, "", 21f, Color.white);
        UiKit.Stretch(hint.rectTransform, 18f, 18f, 16f, 16f);
        hint.lineSpacing = -4f;
        TakeOver(ref Manager.hintText, hint);
    }

    // 장면에 있던 제목·안내 글자를 새 카드 안의 글자로 바꿔 끼움 (PaintingSoundWorld는 그대로 .text만 씀)
    static void TakeOver(ref TMP_Text slot, TextMeshProUGUI mine)
    {
        if (slot != null)
        {
            mine.text = slot.text;
            slot.gameObject.SetActive(false);
        }
        slot = mine;
    }

    void BuildBar()
    {
        Image bg = UiKit.Round("Bar", SafeRoot, UiKit.Panel, 26f);
        Bar = bg.rectTransform;
        Bar.anchorMin = new Vector2(0f, 0f);
        Bar.anchorMax = new Vector2(1f, 0f);
        Bar.pivot = new Vector2(0.5f, 0f);
        Bar.offsetMin = new Vector2(12f, 22f);
        Bar.offsetMax = new Vector2(-12f, 22f + 92f);
        barGroup = Bar.gameObject.AddComponent<CanvasGroup>();

        ResetButton = BarButton(0, "reset", "처음으로", () => OpenConfirm(), out resetGroup, out _, out _);
        NamesButton = BarButton(1, "eyeoff", "이름 끄기", ToggleNames, out namesGroup, out namesIcon, out TextMeshProUGUI names);
        NamesLabel = names;
        HelpButton = BarButton(2, "help", "도움말", () => OpenHelp(), out _, out _, out _);
        for (int i = 1; i < 3; i++)
        {
            Image line = UiKit.Img("Line" + i, Bar, null, new Color(1f, 1f, 1f, 0.12f));
            line.rectTransform.anchorMin = new Vector2(i / 3f, 0.18f);
            line.rectTransform.anchorMax = new Vector2(i / 3f, 0.82f);
            line.rectTransform.sizeDelta = new Vector2(1f, 0f);
        }
    }

    Button BarButton(int index, string icon, string label, System.Action click, out CanvasGroup group, out Image iconImg, out TextMeshProUGUI text)
    {
        Image hit = UiKit.Img("Button_" + label, Bar, null, new Color(0f, 0f, 0f, 0f), true);
        RectTransform rt = hit.rectTransform;
        rt.anchorMin = new Vector2(index / 3f, 0f);
        rt.anchorMax = new Vector2((index + 1) / 3f, 1f);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        group = hit.gameObject.AddComponent<CanvasGroup>();
        iconImg = UiKit.Img("Icon", rt, UiKit.Icon(icon), Color.white);
        UiKit.Place(iconImg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 12f), new Vector2(34f, 34f));
        text = UiKit.Text("Label", rt, label, 16f, Color.white);
        UiKit.Place(text.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -22f), new Vector2(110f, 24f));
        return UiKit.Clickable(hit.gameObject, click);
    }

    void BuildExit()
    {
        RectTransform root = UiKit.Rect("ExitButton", SafeRoot);
        root.anchorMin = new Vector2(0f, 0f);
        root.anchorMax = new Vector2(1f, 0f);
        root.pivot = new Vector2(0.5f, 0f);
        root.offsetMin = new Vector2(18f, 26f);
        root.offsetMax = new Vector2(-18f, 26f + 76f);
        ExitRect = root;
        exitGroup = root.gameObject.AddComponent<CanvasGroup>();

        Image glow = UiKit.Round("Glow", root, new Color(1f, 1f, 1f, 0.45f), 24f);
        exitGlow = glow.rectTransform;
        UiKit.Stretch(exitGlow);
        Image border = UiKit.Round("Border", root, Color.white, 24f, true);
        UiKit.Stretch(border.rectTransform);
        Image fill = UiKit.Round("Fill", border.rectTransform, UiKit.Ink, 22f);
        UiKit.Stretch(fill.rectTransform, 2f, 2f, 2f, 2f);
        IconLabel(fill.rectTransform, "exit", 30f, "그림 밖으로 나가기", 22f, Color.white, out _);
        ExitButton = UiKit.Clickable(border.gameObject, () => Manager.ExitPull());
    }

    // 보이는 알약은 높이 46, 누르는 곳은 위아래로 늘려 64
    void BuildChip()
    {
        Image hit = UiKit.Img("AllSounds", SafeRoot, null, new Color(0f, 0f, 0f, 0f), true);
        Chip = hit.rectTransform;
        UiKit.Place(Chip, new Vector2(0.5f, 0f), new Vector2(0f, 113f), new Vector2(180f, 64f));
        chipGroup = Chip.gameObject.AddComponent<CanvasGroup>();
        Image pill = UiKit.Round("Pill", Chip, Color.white, 23f);
        UiKit.Stretch(pill.rectTransform, 0f, 0f, 9f, 9f);
        float w = IconLabel(pill.rectTransform, "speaker", 22f, "모든 소리 듣기", 18f, UiKit.Ink, out chipLabel);
        Chip.sizeDelta = new Vector2(w + 44f, 64f);
        AllSoundsButton = UiKit.Clickable(Chip.gameObject, () => Manager.ClearSolo());
    }

    // 아이콘 + 글자를 가운데에 나란히. 전체 폭을 돌려줌
    static float IconLabel(RectTransform parent, string icon, float iconSize, string label, float fontSize, Color color, out TextMeshProUGUI text)
    {
        text = UiKit.Text("Label", parent, label, fontSize, color);
        text.textWrappingMode = TextWrappingModes.NoWrap;
        float tw = text.GetPreferredValues(label).x;
        float total = iconSize + 8f + tw;
        UiKit.Place(text.rectTransform, new Vector2(0.5f, 0.5f), new Vector2((iconSize + 8f) * 0.5f, 0f), new Vector2(tw + 4f, fontSize * 1.6f));
        Image img = UiKit.Img("Icon", parent, UiKit.Icon(icon), color);
        UiKit.Place(img.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-total * 0.5f + iconSize * 0.5f, 0f), new Vector2(iconSize, iconSize));
        return total;
    }

    void BuildFinder()
    {
        Finder = UiKit.Rect("Finder", SafeRoot);
        UiKit.Place(Finder, new Vector2(0.5f, 0.5f), FinderCenter, FinderSize);
        finderGroup = Finder.gameObject.AddComponent<CanvasGroup>();
        finderGroup.blocksRaycasts = false;
        for (int i = 0; i < 4; i++)
        {
            Image c = UiKit.Img("Corner" + i, Finder, UiKit.Icon("corner"), Color.white);
            Vector2 a = new Vector2(i % 2, i < 2 ? 1 : 0);     // 왼위·오위·왼아래·오아래
            UiKit.Place(c.rectTransform, a, Vector2.zero, new Vector2(46f, 46f));
            c.rectTransform.pivot = new Vector2(0.5f, 0.5f);       // 뒤집어도 틀 안쪽에 남게 가운데 기준
            c.rectTransform.anchoredPosition = new Vector2(a.x > 0.5f ? -23f : 23f, a.y < 0.5f ? 23f : -23f);
            c.rectTransform.localScale = new Vector3(a.x > 0.5f ? -1f : 1f, a.y < 0.5f ? -1f : 1f, 1f);
            finderCorners[i] = c;
        }
        Image line = UiKit.Img("Scan", Finder, UiKit.ScanLine, new Color(UiKit.Sky.r, UiKit.Sky.g, UiKit.Sky.b, 0.95f));
        scan = line.rectTransform;
        scan.anchorMin = new Vector2(0f, 1f);
        scan.anchorMax = new Vector2(1f, 1f);
        scan.pivot = new Vector2(0.5f, 0.5f);
        scan.offsetMin = new Vector2(10f, -6f);
        scan.offsetMax = new Vector2(-10f, 0f);
        Image glow = UiKit.Img("ScanGlow", scan, UiKit.ScanLine, new Color(UiKit.Sky.r, UiKit.Sky.g, UiKit.Sky.b, 0.35f));
        UiKit.Stretch(glow.rectTransform, 0f, 0f, -10f, -10f);

        // 오래 못 찾으면: 좌우로 흔드는 폰 그림
        RectTransform tip = UiKit.Rect("SearchTip", SafeRoot);
        UiKit.Place(tip, new Vector2(0.5f, 0.5f), FinderCenter + new Vector2(0f, -FinderSize.y * 0.5f - 36f), new Vector2(100f, 72f));
        tipGroup = tip.gameObject.AddComponent<CanvasGroup>();
        tipGroup.blocksRaycasts = false;
        Image phoneBg = UiKit.Img("Phone", tip, UiKit.Icon("phone"), Color.white);
        tipPhone = phoneBg.rectTransform;
        UiKit.Place(tipPhone, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 64f));
        Image left = UiKit.Img("Left", tip, UiKit.Icon("arrow"), Color.white);
        UiKit.Place(left.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-38f, 0f), new Vector2(20f, 20f));
        Image right = UiKit.Img("Right", tip, UiKit.Icon("arrow"), Color.white);
        UiKit.Place(right.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(38f, 0f), new Vector2(20f, 20f));
        right.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
    }

    void BuildCoach()
    {
        // 동그라미 누르기 안내: 소리원 위에서 퍼지는 원 + 톡톡 누르는 손가락
        RectTransform tap = UiKit.Rect("CoachTap", SafeRoot);
        UiKit.Place(tap, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10f, 10f));
        coachTapGroup = tap.gameObject.AddComponent<CanvasGroup>();
        coachTapGroup.blocksRaycasts = false;
        Image pulse = UiKit.Img("Pulse", tap, UiKit.Ring(0.1f), Color.white);
        coachPulse = pulse.rectTransform;
        UiKit.Place(coachPulse, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(56f, 56f));
        Image finger = UiKit.Img("Finger", tap, UiKit.Icon("finger"), Color.white);
        coachFinger = finger.rectTransform;
        coachFinger.anchorMin = coachFinger.anchorMax = new Vector2(0.5f, 0.5f);
        coachFinger.pivot = UiKit.FingerTip;
        coachFinger.sizeDelta = new Vector2(64f, 64f);

        // 그림 꾹 누르기 안내: 그림 가운데에서 1초 동안 차오르는 원 + 말풍선
        RectTransform hold = UiKit.Rect("CoachHold", SafeRoot);
        UiKit.Place(hold, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10f, 10f));
        coachHoldGroup = hold.gameObject.AddComponent<CanvasGroup>();
        coachHoldGroup.blocksRaycasts = false;
        holdRingRoot = UiKit.Rect("Ring", hold);
        UiKit.Place(holdRingRoot, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(88f, 88f));
        Image back = UiKit.Img("Back", holdRingRoot, UiKit.Circle, new Color(0f, 0f, 0f, 0.25f));
        UiKit.Stretch(back.rectTransform);
        Image track = UiKit.Img("Track", holdRingRoot, UiKit.Ring(0.18f), new Color(1f, 1f, 1f, 0.3f));
        UiKit.Stretch(track.rectTransform);
        holdFill = UiKit.Img("Fill", holdRingRoot, UiKit.Ring(0.18f), Color.white);
        UiKit.Stretch(holdFill.rectTransform);
        holdFill.type = Image.Type.Filled;
        holdFill.fillMethod = Image.FillMethod.Radial360;
        holdFill.fillOrigin = (int)Image.Origin360.Top;
        holdFill.fillClockwise = true;
        Image hf = UiKit.Img("Finger", hold, UiKit.Icon("finger"), Color.white);
        holdFinger = hf.rectTransform;
        holdFinger.anchorMin = holdFinger.anchorMax = new Vector2(0.5f, 0.5f);
        holdFinger.pivot = UiKit.FingerTip;
        holdFinger.sizeDelta = new Vector2(64f, 64f);
        Image bubble = UiKit.Round("Bubble", hold, UiKit.Panel, 18f);
        UiKit.Place(bubble.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 76f), new Vector2(220f, 44f));
        bubble.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        TextMeshProUGUI bt = UiKit.Text("Text", bubble.rectTransform, "그림을 꾹 눌러 보세요", 18f, Color.white);
        UiKit.Stretch(bt.rectTransform);
    }

    // ---------- 확인 창·도움말 ----------

    sealed class Modal
    {
        public RectTransform root, card;
        public CanvasGroup group;
        public bool open;
        public float v;         // 0 닫힘 ~ 1 열림
        public bool slide;      // 도움말: 아래에서 올라옴 / 확인 창: 톡 튀어나옴
    }

    void BuildModal(Modal m, string name, float height, bool slide, System.Action onOutside)
    {
        m.root = UiKit.Rect(name, transform);
        UiKit.Stretch(m.root);
        m.group = m.root.gameObject.AddComponent<CanvasGroup>();
        m.slide = slide;
        Image dim = UiKit.Img("Dim", m.root, null, new Color(0f, 0f, 0f, 0.55f), true);
        UiKit.Stretch(dim.rectTransform);
        Button outside = UiKit.Clickable(dim.gameObject, onOutside);
        Object.Destroy(outside.GetComponent<PressFx>());
        Image card = UiKit.Round("Card", m.root, Color.white, 28f, true);
        m.card = card.rectTransform;
        UiKit.Place(m.card, new Vector2(0.5f, 0.5f), new Vector2(0f, slide ? 40f : 20f), new Vector2(RefWidth - 44f, height));
        m.root.gameObject.SetActive(false);
    }

    static TextMeshProUGUI CardText(RectTransform card, string text, float size, Color color, float top, float height)
    {
        TextMeshProUGUI t = UiKit.Text("Text", card, text, size, color);
        RectTransform rt = t.rectTransform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(24f, -top - height);
        rt.offsetMax = new Vector2(-24f, -top);
        return t;
    }

    // 확인 창·도움말 아래의 버튼 두 개
    static void TwoButtons(RectTransform card, string no, string yes, float noSize, System.Action onNo, System.Action onYes, out Button noButton, out Button yesButton)
    {
        noButton = CardButton(card, no, noSize, UiKit.Soft, UiKit.Ink, 0, onNo);
        yesButton = CardButton(card, yes, 20f, UiKit.Ink, Color.white, 1, onYes);
    }

    static Button CardButton(RectTransform card, string label, float size, Color bg, Color fg, int side, System.Action click)
    {
        Image b = UiKit.Round("Button_" + label, card, bg, 20f, true);
        RectTransform rt = b.rectTransform;
        rt.anchorMin = new Vector2(side * 0.5f, 0f);
        rt.anchorMax = new Vector2(side * 0.5f + 0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.offsetMin = new Vector2(side == 0 ? 24f : 6f, 24f);
        rt.offsetMax = new Vector2(side == 0 ? -6f : -24f, 24f + 68f);
        TextMeshProUGUI t = UiKit.Text("Label", rt, label, size, fg);
        UiKit.Stretch(t.rectTransform);
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return UiKit.Clickable(b.gameObject, click);
    }

    void BuildConfirm()
    {
        BuildModal(confirm, "ConfirmReset", 246f, false, () => CloseConfirm());
        CardText(confirm.card, "처음으로 돌아갈까요?", 25f, UiKit.Ink, 30f, 36f);
        CardText(confirm.card, "지금 보던 그림이 사라지고\n다시 그림을 찾아요", 18f, new Color(0.33f, 0.33f, 0.33f), 76f, 52f);
        TwoButtons(confirm.card, "아니요", "네", 20f, () => CloseConfirm(), () => { CloseConfirm(); Manager.ResetAll(); },
                   out Button no, out Button yes);
        ConfirmNo = no;
        ConfirmYes = yes;
    }

    void BuildHelp()
    {
        BuildModal(help, "Help", 438f, true, () => CloseHelp());
        CardText(help.card, "도움말", 25f, UiKit.Ink, 30f, 36f);
        string[] names = { "자연", "사람", "탈것", "동물", "음악" };
        string[] types = { "nature", "people", "vehicle", "animal", "music" };
        legendDots = new Image[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            float x = 24f + (i % 2) * 140f, y = -(84f + (i / 2) * 36f);
            Image dot = UiKit.Img("Dot_" + names[i], help.card, UiKit.Circle, PaintingSoundWorld.ColorOf(types[i]));
            UiKit.Place(dot.rectTransform, new Vector2(0f, 1f), new Vector2(x, y), new Vector2(18f, 18f));
            dot.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            dot.rectTransform.anchoredPosition = new Vector2(x + 9f, y - 9f);
            legendDots[i] = dot;
            TextMeshProUGUI t = UiKit.Text("Legend_" + names[i], help.card, names[i], 18f, UiKit.Ink, TextAlignmentOptions.Left);
            UiKit.Place(t.rectTransform, new Vector2(0f, 1f), new Vector2(x + 26f, y + 4f), new Vector2(100f, 26f));
        }
        string[] gestures =
        {
            "· 누르기: 그 소리만 듣기",
            "· 꾹 누르기: 그림 속으로 들어가기",
            "· 끌어서 겹치기: 소리 섞기",
            "· 두 손가락 벌리기: 깊이 바꾸기",
        };
        gestureRows = new Image[gestures.Length];
        for (int i = 0; i < gestures.Length; i++)
        {
            Image row = UiKit.Round("Gesture" + i, help.card, new Color(1f, 0.945f, 0.72f, 0f), 8f);
            RectTransform rt = row.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(18f, -(206f + i * 30f) - 29f);
            rt.offsetMax = new Vector2(-18f, -(206f + i * 30f));
            gestureRows[i] = row;
            TextMeshProUGUI t = UiKit.Text("Text", rt, gestures[i], 17f, new Color(0.2f, 0.2f, 0.2f), TextAlignmentOptions.Left);
            UiKit.Stretch(t.rectTransform, 8f, 4f, 0f, 0f);
            t.textWrappingMode = TextWrappingModes.NoWrap;
        }
        TwoButtons(help.card, "안내 다시 보기", "닫기", 18f, ReplayGuide, () => CloseHelp(), out Button replay, out Button close);
        HelpReplay = replay;
        HelpClose = close;
    }

    public void OpenConfirm() => SetOpen(confirm, true);
    public void CloseConfirm() => SetOpen(confirm, false);
    public void OpenHelp() { SetOpen(help, true); helpOpenedAt = Time.unscaledTime; }
    public void CloseHelp() => SetOpen(help, false);

    void SetOpen(Modal m, bool open)
    {
        m.open = open;
        if (open)
        {
            m.root.gameObject.SetActive(true);
            m.root.SetAsLastSibling();
            if (Onboarding != null)
                Onboarding.transform.SetAsLastSibling();
        }
    }

    // Android 뒤로 가기: 열린 것부터 닫음 (안내 → 앞 장, 창 → 닫기, 그림 속 → 밖으로)
    void Back(bool onboarding)
    {
        if (onboarding)
        {
            if (Onboarding.Page > 0) Onboarding.Prev();
            else Onboarding.Finish();
        }
        else if (help.open) CloseHelp();
        else if (confirm.open) CloseConfirm();
        else if (Manager.PulledWorld != null) Manager.ExitPull();
        else if (Manager.SoloTarget != null) Manager.ClearSolo();
    }

    void ToggleNames()
    {
        Manager.ToggleMarkers();
        RefreshNames();
    }

    void RefreshNames()
    {
        NamesLabel.text = Manager.showMarkers ? "이름 끄기" : "이름 켜기";
        namesIcon.sprite = UiKit.Icon(Manager.showMarkers ? "eyeoff" : "eye");
    }

    // 도움말 "안내 다시 보기": 첫 실행 안내를 다시 보여 주고, 도움 손가락도 다시 나오게
    void ReplayGuide()
    {
        CloseHelp();
        ResetCoach();
        Onboarding.Show(false);
    }

    public void ResetCoach()
    {
        PlayerPrefs.DeleteKey(PrefCoachTap);
        PlayerPrefs.DeleteKey(PrefCoachHold);
        coachSource = null;
        coachTapDoneAt = -10f;
        holdShown = 0f;
    }

    public void OnboardingFinished()
    {
        PlayerPrefs.SetInt(PrefOnboarded, 1);
        PlayerPrefs.Save();
    }

    // ---------- 매 프레임 ----------

    void LateUpdate()
    {
        if (Manager == null)
            return;
        float now = Time.unscaledTime;
        ApplySafeArea();
        scaler.matchWidthOrHeight = Screen.width <= Screen.height ? 0f : 1f;

        bool onboarding = Onboarding != null && Onboarding.Showing;
        if (Input.GetKeyDown(KeyCode.Escape))
            Back(onboarding);
        Manager.InputBlocked = Busy;
        bool searching = Manager.Searching;
        bool pulled = Manager.PulledWorld != null;
        SoundSource solo = Manager.SoloTarget;

        if (!searching && wasSearching)
            OnFound(now);
        wasSearching = searching;

        // 위: 제목 카드 (위에서 내려옴)
        titleAnim.Tick(!onboarding && !searching && !string.IsNullOrEmpty(title.text));
        if (title.text.Length > 0)
        {
            float maxW = SafeRoot.rect.width - 40f;
            Vector2 pref = title.GetPreferredValues(title.text);
            if (pref.x > maxW - 44f)
                pref = title.GetPreferredValues(title.text, maxW - 44f, 0f);
            TitleCard.sizeDelta = new Vector2(Mathf.Min(pref.x + 44f, maxW), pref.y + 20f);
        }
        TitleCard.anchoredPosition = new Vector2(0f, Mathf.Lerp(-44f + 160f, -44f, titleAnim.Pop));
        TitleCard.gameObject.SetActive(titleAnim.v > 0f);

        // 아래: 버튼 줄 ↔ 그림 밖으로 나가기
        barAnim.Tick(!onboarding && !pulled);
        exitAnim.Tick(!onboarding && pulled);
        Slide(Bar, barGroup, barAnim, 22f, 92f);
        Slide(ExitRect, exitGroup, exitAnim, 26f, 76f);
        float exitPulse = UiKit.Seg(Mathf.Repeat(now, 2f), 0f, 1.2f);
        exitGlow.offsetMin = new Vector2(-12f * exitPulse, -12f * exitPulse);
        exitGlow.offsetMax = new Vector2(12f * exitPulse, 12f * exitPulse);
        exitGlow.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.45f * (1f - exitPulse));
        SetEnabled(ResetButton, resetGroup, !searching);
        SetEnabled(NamesButton, namesGroup, !searching);
        if (NamesLabel.text != (Manager.showMarkers ? "이름 끄기" : "이름 켜기"))
            RefreshNames();

        // 소리 하나만 듣는 중: 모든 소리 듣기 (통 튀어 올라옴)
        chipAnim.Tick(!onboarding && solo != null);
        float controlsTop = Mathf.Lerp(26f + 76f, 22f + 92f, barAnim.Smooth);
        float chipY = controlsTop + 20f - 9f + 3f * Mathf.Sin(now / 3f * Mathf.PI * 2f);
        Chip.anchoredPosition = new Vector2(0f, Mathf.Lerp(chipY - 40f, chipY, chipAnim.Pop));
        chipGroup.alpha = chipAnim.Smooth;
        chipGroup.blocksRaycasts = chipAnim.on;
        Chip.gameObject.SetActive(chipAnim.v > 0f);

        // 안내 카드 (글이 바뀌면 살짝 튀어나옴)
        if (hint.text != lastHint)
        {
            lastHint = hint.text;
            hintChangedAt = now;
        }
        bool hintOn = !onboarding && hint.text.Length > 0;
        float width = SafeRoot.rect.width - 36f;
        float hintH = hint.GetPreferredValues(hint.text, width - 36f, 0f).y + 32f;
        float hintBottom = controlsTop + 18f + chipAnim.Smooth * (46f + 14f);
        HintCard.offsetMin = new Vector2(18f, hintBottom);
        HintCard.offsetMax = new Vector2(-18f, hintBottom + hintH);
        float pop = UiKit.EaseOutBack(UiKit.Seg(now - hintChangedAt, 0f, 0.3f));
        HintCard.localScale = Vector3.one * Mathf.Lerp(0.96f, 1f, pop);
        HintCard.gameObject.SetActive(hintOn);

        // 좌우로 흔드는 폰은 안내 카드 바로 위 (안내가 몇 줄이든 겹치지 않게)
        ((RectTransform)tipGroup.transform).anchoredPosition = new Vector2(0f, hintBottom + hintH + 8f + 36f - SafeRoot.rect.height * 0.5f);
        UpdateFinder(now, searching && !onboarding);
        UpdateCoach(now, onboarding, searching, pulled, solo);
        UpdateModal(confirm);
        UpdateModal(help);
        UpdateHelpHighlights(now);
        AudioListener.pause = onboarding;      // 안내를 보는 동안은 그림 소리를 멈춤
    }

    static void Slide(RectTransform rt, CanvasGroup g, Anim a, float y, float height)
    {
        float k = a.Smooth;
        float bottom = y - 140f * (1f - k);
        rt.offsetMin = new Vector2(rt.offsetMin.x, bottom);
        rt.offsetMax = new Vector2(rt.offsetMax.x, bottom + height);
        g.alpha = k;
        g.blocksRaycasts = a.on;
        rt.gameObject.SetActive(a.v > 0f);
    }

    static void SetEnabled(Button b, CanvasGroup g, bool on)
    {
        b.interactable = on;
        g.alpha = Mathf.MoveTowards(g.alpha, on ? 1f : 0.35f, Time.unscaledDeltaTime * 4f);
    }

    void ApplySafeArea()
    {
        Rect safe = ignoreSafeArea || Screen.width <= 0 ? new Rect(0, 0, Screen.width, Screen.height) : Screen.safeArea;
        Vector2 min = Screen.width > 0 ? new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height) : Vector2.zero;
        Vector2 max = Screen.width > 0 ? new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height) : Vector2.one;
        if (ignoreSafeArea)
        {
            min = Vector2.zero;
            max = Vector2.one;
        }
        if (safeAreaOverride.HasValue)
        {
            min = safeAreaOverride.Value.min;
            max = safeAreaOverride.Value.max;
        }
        SafeRoot.anchorMin = min;
        SafeRoot.anchorMax = max;
        SafeRoot.offsetMin = SafeRoot.offsetMax = Vector2.zero;
    }

    // ---------- 그림 찾기 네모 틀 ----------

    void OnFound(float now)
    {
        foundAt = now;
        if (finderGroup.alpha < 0.3f)
            return;
        PaintingWorld w = FirstVisible();
        if (w == null || !ScreenRectOf(w, out Rect r))
            return;
        snapAt = now;
        snapFrom = new Rect(Finder.anchoredPosition - Finder.sizeDelta * 0.5f, Finder.sizeDelta);
        snapTo = r;
    }

    PaintingWorld FirstVisible()
    {
        PaintingWorld a = Manager.ActiveWorld;
        if (a != null && !a.Vanished && !a.Hidden)
            return a;
        foreach (PaintingWorld w in Manager.Worlds)
            if (w != null && !w.Vanished && !w.Hidden)
                return w;
        return null;
    }

    void UpdateFinder(float now, bool show)
    {
        float snap = UiKit.Seg(now - snapAt, 0f, 0.28f);
        bool snapping = snapAt > 0f && now - snapAt < 0.75f;
        finderAnim.Tick(show);      // 붙는 동안 따로 사라지므로, 끝난 뒤 다시 나타났다 사라지지 않게
        Rect rect = new Rect(FinderCenter - FinderSize * 0.5f, FinderSize);
        Color c = Color.white;
        if (snapping)
        {
            float k = UiKit.EaseOut(snap);
            rect = new Rect(Vector2.Lerp(snapFrom.position, snapTo.position, k), Vector2.Lerp(snapFrom.size, snapTo.size, k));
            c = Color.Lerp(Color.white, UiKit.Sky, k);
            finderGroup.alpha = 1f - UiKit.Seg(now - snapAt, 0.4f, 0.75f);
        }
        else
        {
            if (!show)
                snapAt = -10f;
            finderGroup.alpha = finderAnim.Smooth;
        }
        Finder.anchoredPosition = rect.center;
        Finder.sizeDelta = rect.size;
        float breathe = snapping ? 1f : 1f - 0.035f * UiKit.Breath(now, 1.5f);
        Finder.localScale = new Vector3(breathe, breathe, 1f);
        foreach (Image corner in finderCorners)
            corner.color = c;
        float s = Mathf.Repeat(now, 3f) / 3f;
        scan.anchoredPosition = new Vector2(0f, -6f - (rect.height - 12f) * UiKit.EaseInOut(s));
        scan.GetComponent<Image>().color = new Color(UiKit.Sky.r, UiKit.Sky.g, UiKit.Sky.b, 0.95f * Mathf.Min(UiKit.Seg(s, 0f, 0.1f), 1f - UiKit.Seg(s, 0.9f, 1f)) * (snapping ? 0f : 1f));
        Finder.gameObject.SetActive(finderGroup.alpha > 0.001f);

        tipAnim.Tick(show && (Manager.SearchTipDue || forceSearchTip));
        tipGroup.alpha = tipAnim.Smooth;
        float sway = Mathf.Sin(now / 1.5f * Mathf.PI * 2f);
        tipPhone.anchoredPosition = new Vector2(16f * sway, 0f);
        tipPhone.localEulerAngles = new Vector3(0f, 0f, -14f * sway);
        tipGroup.gameObject.SetActive(tipAnim.v > 0f);
    }

    // 그림 네 모서리를 화면에 투영한 사각형 (SafeRoot 좌표)
    bool ScreenRectOf(PaintingWorld w, out Rect r)
    {
        r = default;
        Camera cam = Camera.main;
        if (cam == null || w.Size.x <= 0f)
            return false;
        Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
        Transform t = w.transform;
        for (int i = 0; i < 4; i++)
        {
            Vector3 p = t.position + t.right * (w.Size.x * ((i & 1) == 0 ? -0.5f : 0.5f)) + t.forward * (w.Size.y * ((i & 2) == 0 ? -0.5f : 0.5f));
            if (!ToLocal(cam, p, out Vector2 local))
                return false;
            min = Vector2.Min(min, local);
            max = Vector2.Max(max, local);
        }
        r = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        return r.width > 10f && r.height > 10f;
    }

    // 월드 위치 → SafeRoot 가운데 기준 좌표
    bool ToLocal(Camera cam, Vector3 world, out Vector2 local)
    {
        local = default;
        Vector3 sp = cam.WorldToScreenPoint(world);
        if (sp.z <= 0.01f)
            return false;
        Camera uiCam = Canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : Canvas.worldCamera;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(SafeRoot, sp, uiCam, out local))
            return false;
        local -= SafeRoot.rect.center;      // anchor (0.5, 0.5) 기준
        return true;
    }

    // ---------- 한 번만 나오는 도움 손가락 ----------

    void UpdateCoach(float now, bool onboarding, bool searching, bool pulled, SoundSource solo)
    {
        Camera cam = Camera.main;
        bool tapDone = PlayerPrefs.GetInt(PrefCoachTap, 0) == 1;
        bool holdDone = PlayerPrefs.GetInt(PrefCoachHold, 0) == 1;
        if (!tapDone && solo != null)
        {
            PlayerPrefs.SetInt(PrefCoachTap, 1);
            PlayerPrefs.Save();
            tapDone = true;
            coachTapDoneAt = now;
        }
        if (!holdDone && pulled)
        {
            PlayerPrefs.SetInt(PrefCoachHold, 1);
            PlayerPrefs.Save();
            holdDone = true;
        }
        bool calm = Manager.showCoachMarks && !onboarding && !Busy && !searching && !pulled && solo == null && cam != null;

        // 1) 동그라미를 눌러 보세요
        Vector2 at = Vector2.zero;
        bool tapOn = calm && !tapDone && PickCoachSource(cam) && ToLocal(cam, coachSource.transform.position, out at);
        coachTapAnim.Tick(tapOn);
        coachTapGroup.alpha = coachTapAnim.Smooth;
        if (tapOn)
            ((RectTransform)coachTapGroup.transform).anchoredPosition = at;
        float c = Mathf.Repeat(now, 1.5f) / 1.5f;
        coachPulse.localScale = Vector3.one * Mathf.Lerp(0.7f, 1.5f, c);
        coachPulse.GetComponent<Image>().color = new Color(1f, 1f, 1f, 1f - c);
        float lift = c < 0.45f ? Mathf.Sin(c / 0.45f * Mathf.PI) * 8f : 0f;
        float press = c > 0.45f && c < 0.75f ? Mathf.Sin((c - 0.45f) / 0.3f * Mathf.PI) : 0f;
        coachFinger.anchoredPosition = new Vector2(0f, -12f + lift);
        coachFinger.localScale = Vector3.one * (1f - 0.1f * press);
        coachTapGroup.gameObject.SetActive(coachTapAnim.v > 0f);

        // 2) 그림을 꾹 눌러 보세요 (소리를 하나 들어 본 뒤, 이번 실행에서 12초까지만)
        PaintingWorld w = Manager.ActiveWorld;
        bool holdOn = calm && tapDone && !holdDone && w != null && w.Shown && holdShown < 12f
                      && now - Mathf.Max(coachTapDoneAt, foundAt) > 2f && ToLocal(cam, w.transform.position, out at);
        coachHoldAnim.Tick(holdOn);
        coachHoldGroup.alpha = coachHoldAnim.Smooth;
        if (holdOn)
        {
            holdShown += Time.unscaledDeltaTime;
            ((RectTransform)coachHoldGroup.transform).anchoredPosition = at;
        }
        float h = Mathf.Repeat(now, 2.2f);
        holdFill.fillAmount = UiKit.Seg(h, 0.3f, 1.3f);
        float burst = UiKit.Seg(h, 1.3f, 1.8f);
        holdRingRoot.localScale = Vector3.one * (1f + 0.4f * burst);
        foreach (Image img in holdRingRoot.GetComponentsInChildren<Image>())
            img.canvasRenderer.SetAlpha(1f - burst);
        holdFinger.anchoredPosition = new Vector2(0f, -10f);
        holdFinger.localScale = Vector3.one * (h > 0.2f && h < 1.4f ? 0.9f : 1f);
        coachHoldGroup.gameObject.SetActive(coachHoldAnim.v > 0f);
    }

    // 화면 가운데에 가장 가까운, 다 나타난 소리원 (한 번 고르면 그대로)
    bool PickCoachSource(Camera cam)
    {
        if (coachSource != null && coachSource.World != null && coachSource.World.Shown && coachSource.Appeared && coachSource.Host == null)
            return true;
        coachSource = null;
        float best = float.MaxValue;
        foreach (PaintingWorld w in Manager.Worlds)
        {
            if (w == null || !w.Shown || w.Vanished)
                continue;
            foreach (SoundSource s in w.Sources)
            {
                if (s == null || !s.Appeared || s.Host != null)
                    continue;
                Vector3 vp = cam.WorldToViewportPoint(s.transform.position);
                if (vp.z <= 0f || vp.x < 0.1f || vp.x > 0.9f || vp.y < 0.25f || vp.y > 0.8f)
                    continue;
                float d = new Vector2(vp.x - 0.5f, vp.y - 0.5f).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    coachSource = s;
                }
            }
        }
        return coachSource != null;
    }

    // ---------- 창 움직임 ----------

    void UpdateModal(Modal m)
    {
        float before = m.v;
        m.v = Mathf.MoveTowards(m.v, m.open ? 1f : 0f, Time.unscaledDeltaTime / (m.open ? 0.28f : 0.18f));
        m.group.alpha = Mathf.Clamp01(m.v * 1.6f);
        m.group.blocksRaycasts = m.open;
        if (m.slide)
            m.card.anchoredPosition = new Vector2(0f, 40f + (m.open ? Mathf.Lerp(-80f, 0f, UiKit.EaseOutBack(m.v)) : Mathf.Lerp(-60f, 0f, m.v)));
        else
            m.card.localScale = Vector3.one * (m.open ? Mathf.Lerp(0.85f, 1f, UiKit.EaseOutBack(m.v)) : Mathf.Lerp(0.92f, 1f, m.v));
        if (m.v <= 0f && before > 0f && !m.open)
            m.root.gameObject.SetActive(false);
    }

    // 도움말을 열면 색 점이 하나씩 통 튀고, 조작 줄이 차례로 노랗게 (읽는 순서 안내)
    void UpdateHelpHighlights(float now)
    {
        if (!help.open)
            return;
        float t = now - helpOpenedAt;
        for (int i = 0; i < legendDots.Length; i++)
        {
            float k = UiKit.Seg(t, 0.35f + i * 0.25f, 0.7f + i * 0.25f);
            legendDots[i].rectTransform.localScale = Vector3.one * (1f + 0.6f * Mathf.Sin(k * Mathf.PI));
        }
        for (int i = 0; i < gestureRows.Length; i++)
        {
            float a = 1.6f + i * 0.7f;
            float k = Mathf.Min(UiKit.Seg(t, a, a + 0.2f), 1f - UiKit.Seg(t, a + 0.6f, a + 0.9f));
            gestureRows[i].color = new Color(1f, 0.945f, 0.72f, k);
        }
    }

    // 첫 실행 안내에 쓸 그림 (비 오는 날 우선)
    static Texture FindPaintingTexture(PaintingSoundWorld m)
    {
        IEnumerable<PaintingWorld> list = m.catalog != null && m.catalog.paintings.Count > 0 ? m.catalog.paintings : (IEnumerable<PaintingWorld>)m.paintingPrefabs;
        Texture fallback = null;
        if (list == null)
            return null;
        foreach (PaintingWorld p in list)
        {
            if (p == null || p.paintingMaterial == null)
                continue;
            Material mat = p.paintingMaterial;
            Texture t = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : mat.mainTexture;
            if (t == null)
                continue;
            if (p.imageName == "rainy_day")
                return t;
            if (fallback == null)
                fallback = t;
        }
        return fallback;
    }

    // 화면 캡처 테스트: 오버레이 대신 카메라에 그리게 (카메라가 RenderTexture에 그릴 때 UI도 함께 찍힘)
    public void RenderTo(Camera cam)
    {
        Canvas.renderMode = RenderMode.ScreenSpaceCamera;
        Canvas.worldCamera = cam;
        Canvas.planeDistance = Mathf.Max(cam.nearClipPlane + 0.01f, 0.05f);
        ignoreSafeArea = true;
    }

    void OnDestroy()
    {
        AudioListener.pause = false;
    }
}

// 켜짐·꺼짐을 시간에 따라 0~1로 (시안의 CSS 전환처럼)
public sealed class Anim
{
    public float v;
    public bool on;
    readonly float speed;

    public Anim(float duration) { speed = 1f / Mathf.Max(duration, 0.01f); }

    public void Tick(bool target)
    {
        on = target;
        v = Mathf.MoveTowards(v, target ? 1f : 0f, speed * Time.unscaledDeltaTime);
    }

    public float Smooth => UiKit.EaseOut(v);
    public float Pop => on ? UiKit.EaseOutBack(v) : UiKit.EaseOut(v);
}
