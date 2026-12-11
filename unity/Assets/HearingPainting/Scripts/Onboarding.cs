using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 첫 실행 안내 4장 (12/04 UI 설계 Q1). 처음 한 번, 도움말의 "안내 다시 보기"로 다시.
//  ① 비추면 들려요 ② 동그라미를 누르면 그 소리만 ③ 꾹 누르면 그림 속으로 ④ 이어폰 권장 → 시작하기
// 장마다 6초짜리 그림 애니메이션이 반복된다. 시간표는 시안(03_제작/ui_mock/ui_mock.html)의 CSS 키프레임과 같음 (Key의 % 단위).
// [다음] 버튼 또는 좌우로 밀어 넘김, 언제든 [건너뛰기]
public class Onboarding : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public const int PageCount = 4;
    const float Loop = 6f;

    public bool Showing { get; private set; }
    public int Page { get; private set; }
    public Button NextButton { get; private set; }
    public Button SkipButton { get; private set; }
    public TextMeshProUGUI NextLabel { get; private set; }
    public float Alpha => group.alpha;

    AppUI ui;
    Texture painting;
    CanvasGroup group;
    RectTransform safe;
    readonly RectTransform[] pages = new RectTransform[PageCount];
    readonly TextMeshProUGUI[] heads = new TextMeshProUGUI[PageCount];
    readonly TextMeshProUGUI[] bodies = new TextMeshProUGUI[PageCount];
    readonly float[] headY = new float[PageCount];
    readonly float[] bodyY = new float[PageCount];
    readonly float[] headH = new float[PageCount];
    readonly float[] bodyH = new float[PageCount];
    readonly RectTransform[] ills = new RectTransform[PageCount];
    RectTransform dotRow, nextRect;
    float laidOutHeight = -1f;

    // 아래에서부터 쌓음: [다음] 26~102, 점 127~137, 글자는 점 위 22부터, 그림은 남는 곳 가운데 (폰마다 쓸 수 있는 높이가 다름)
    const float SkipBottom = 80f, DotsY = 132f, TextBottom = DotsY + 5f + 22f, IllSize = 300f;
    readonly Action<float>[] animate = new Action<float>[PageCount];
    Image[] dots;
    RectTransform skipRect, startGlow;
    float pagePos;          // 넘기는 중의 페이지 위치 (부드럽게 따라감)
    float pageStart;
    float showV;
    float dragX;

    static readonly string[] Heads =
    {
        "그림을 화면에 비추면\n그림 속 소리가 들려요",
        "동그라미를 누르면\n그 소리만 들려요",
        "그림을 꾹 누르면\n그림 속으로 들어가요",
        "이어폰을 끼면\n소리가 어디서 나는지\n더 잘 들려요",
    };
    static readonly string[] Bodies =
    {
        "빗소리, 발소리, 마차 소리가\n그림 속 그 자리에서 나요",
        "동그라미 색은 소리의 종류예요\n한 번 더 누르면 모든 소리로",
        "그림이 층층이 앞으로 나와요\n소리 쪽으로 걸어가 보세요",
        "없어도 괜찮아요",
    };

    static readonly Color Green = PaintingSoundWorld.ColorOf("people");
    static readonly Color Blue = PaintingSoundWorld.ColorOf("nature");
    static readonly Color Orange = PaintingSoundWorld.ColorOf("vehicle");

    public static Onboarding Create(AppUI ui, Transform canvasRoot, Texture painting)
    {
        RectTransform root = UiKit.Rect("Onboarding", canvasRoot);
        UiKit.Stretch(root);
        Image bg = root.gameObject.AddComponent<Image>();
        bg.color = new Color(20 / 255f, 20 / 255f, 26 / 255f, 1f);
        bg.raycastTarget = true;
        var ob = root.gameObject.AddComponent<Onboarding>();
        ob.ui = ui;
        ob.painting = painting;
        ob.group = root.gameObject.AddComponent<CanvasGroup>();
        ob.Build();
        root.gameObject.SetActive(false);
        return ob;
    }

    public void Show(bool firstRun)
    {
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        Showing = true;
        Page = 0;
        pagePos = 0f;
        pageStart = Time.unscaledTime;
        showV = firstRun ? 1f : 0f;     // 처음 켤 때는 바로, 다시 보기는 서서히
        Apply();
    }

    public void Next()
    {
        if (Page < PageCount - 1)
            GoTo(Page + 1);
        else
            Finish();
    }

    public void Prev()
    {
        if (Page > 0)
            GoTo(Page - 1);
    }

    public void Finish()
    {
        if (!Showing)
            return;
        Showing = false;
        ui.OnboardingFinished();
    }

    void GoTo(int page)
    {
        Page = Mathf.Clamp(page, 0, PageCount - 1);
        pageStart = Time.unscaledTime;
    }

    public void OnBeginDrag(PointerEventData e) => dragX = 0f;
    public void OnDrag(PointerEventData e) => dragX += e.delta.x;

    public void OnEndDrag(PointerEventData e)
    {
        float w = Mathf.Max(Screen.width, 1) / AppUI.RefWidth;
        if (dragX < -50f * w)
            Next();
        else if (dragX > 50f * w)
            Prev();
    }

    // ---------- 만들기 ----------

    void Build()
    {
        safe = UiKit.Rect("Safe", transform);
        UiKit.Stretch(safe);

        for (int i = 0; i < PageCount; i++)
        {
            RectTransform page = UiKit.Rect("Page" + (i + 1), safe);
            UiKit.Stretch(page);
            pages[i] = page;
            RectTransform ill = UiKit.Rect("Illustration", page);
            UiKit.Place(ill, new Vector2(0.5f, 1f), new Vector2(0f, -113f), new Vector2(IllSize, IllSize));
            ills[i] = ill;
            switch (i)
            {
                case 0: animate[i] = BuildPoint(ill); break;
                case 1: animate[i] = BuildTap(ill); break;
                case 2: animate[i] = BuildHold(ill); break;
                default: animate[i] = BuildEarphones(ill); break;
            }

            TextMeshProUGUI h = UiKit.Text("Head", page, Heads[i], 30f, Color.white);
            h.lineSpacing = -6f;
            headH[i] = h.GetPreferredValues(Heads[i], 300f, 0f).y;
            heads[i] = h;
            TextMeshProUGUI b = UiKit.Text("Body", page, Bodies[i], 19f, new Color(0.79f, 0.79f, 0.82f));
            bodyH[i] = b.GetPreferredValues(Bodies[i], 300f, 0f).y;
            bodies[i] = b;
        }
        Layout(AppUI.RefHeight);

        // 건너뛰기 (오른쪽 위, 누르는 곳 110 × 64)
        Image skip = UiKit.Img("Skip", safe, null, new Color(0f, 0f, 0f, 0f), true);
        skipRect = skip.rectTransform;
        UiKit.Place(skipRect, new Vector2(1f, 1f), new Vector2(-8f, -16f), new Vector2(110f, 64f));
        TextMeshProUGUI st = UiKit.Text("Label", skipRect, "건너뛰기", 18f, new Color(0.74f, 0.74f, 0.78f), TextAlignmentOptions.Right);
        UiKit.Stretch(st.rectTransform, 0f, 18f, 0f, 0f);
        SkipButton = UiKit.Clickable(skip.gameObject, Finish);

        // 쪽 표시 점
        dotRow = UiKit.Rect("Dots", safe);
        UiKit.Place(dotRow, new Vector2(0.5f, 0f), new Vector2(0f, DotsY), new Vector2(120f, 10f));
        dots = new Image[PageCount];
        for (int i = 0; i < PageCount; i++)
        {
            dots[i] = UiKit.Round("Dot" + i, dotRow, new Color(0.29f, 0.29f, 0.33f), 5f);
            UiKit.Place(dots[i].rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10f, 10f));
        }

        // 다음 / 시작하기
        Image glow = UiKit.Round("StartGlow", safe, new Color(1f, 1f, 1f, 0f), 24f);
        startGlow = glow.rectTransform;
        BottomBox(startGlow);
        Image next = UiKit.Round("Next", safe, Color.white, 24f, true);
        BottomBox(next.rectTransform);
        nextRect = next.rectTransform;
        NextLabel = UiKit.Text("Label", next.rectTransform, "다음", 22f, UiKit.Ink);
        UiKit.Stretch(NextLabel.rectTransform);
        NextButton = UiKit.Clickable(next.gameObject, Next);
    }

    void Layout(float height)
    {
        if (Mathf.Abs(height - laidOutHeight) < 0.5f)
            return;
        laidOutHeight = height;
        for (int i = 0; i < PageCount; i++)
        {
            float bodyTop = height - TextBottom - bodyH[i];
            float headTop = bodyTop - 14f - headH[i];
            TopBox(heads[i].rectTransform, headTop, headH[i]);
            TopBox(bodies[i].rectTransform, bodyTop, bodyH[i]);
            headY[i] = -headTop;
            bodyY[i] = -bodyTop;
            // 그림: 건너뛰기 아래 ~ 제목 위 사이 가운데, 모자라면 줄임
            float top = SkipBottom + 8f, avail = headTop - 20f - top;
            float k = Mathf.Clamp(avail / IllSize, 0.5f, 1f);
            ills[i].localScale = new Vector3(k, k, 1f);
            ills[i].anchoredPosition = new Vector2(0f, -(top + Mathf.Max(0f, (avail - IllSize * k) * 0.5f)));
        }
    }

    // 테스트: 지금 장의 그림·제목·본문과 점·버튼·건너뛰기 (서로 겹치면 안 됨)
    public List<(string, RectTransform)> Parts()
    {
        return new List<(string, RectTransform)>
        {
            ("그림", ills[Page]), ("제목", heads[Page].rectTransform), ("본문", bodies[Page].rectTransform),
            ("점", dotRow), ("다음", nextRect), ("건너뛰기", skipRect),
        };
    }

    static void TopBox(RectTransform rt, float top, float height)
    {
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(30f, -top - height);
        rt.offsetMax = new Vector2(-30f, -top);
    }

    static void BottomBox(RectTransform rt)
    {
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(18f, 26f);
        rt.offsetMax = new Vector2(-18f, 26f + 76f);
    }

    // ---------- 매 프레임 ----------

    void Update()
    {
        if (Showing)
            Apply();
        else
        {
            showV = Mathf.MoveTowards(showV, 0f, Time.unscaledDeltaTime / 0.3f);
            group.alpha = showV;
            group.blocksRaycasts = false;
            if (showV <= 0f)
                gameObject.SetActive(false);
        }
    }

    void Apply()
    {
        float now = Time.unscaledTime;
        showV = Mathf.MoveTowards(showV, 1f, Time.unscaledDeltaTime / 0.3f);
        group.alpha = showV;
        group.blocksRaycasts = true;
        if (ui != null && ui.SafeRoot != null)
        {
            safe.anchorMin = ui.SafeRoot.anchorMin;
            safe.anchorMax = ui.SafeRoot.anchorMax;
        }
        Layout(safe.rect.height);

        pagePos = UiKit.Follow(pagePos, Page, 12f);
        if (Mathf.Abs(pagePos - Page) < 0.001f)
            pagePos = Page;
        float t = Mathf.Repeat(now - pageStart, Loop);
        float enter = now - pageStart;
        for (int i = 0; i < PageCount; i++)
        {
            float offset = i - pagePos;
            bool visible = Mathf.Abs(offset) < 1f;
            pages[i].gameObject.SetActive(visible);
            if (!visible)
                continue;
            pages[i].anchoredPosition = new Vector2(offset * AppUI.RefWidth, 0f);
            if (i == Page)
            {
                animate[i](t);
                // 글자: 아래에서 올라오며 나타남 (본문은 조금 늦게)
                Rise(heads[i], headY[i], UiKit.Seg(enter, 0.05f, 0.5f));
                Rise(bodies[i], bodyY[i], UiKit.Seg(enter, 0.25f, 0.7f));
            }
        }

        for (int i = 0; i < PageCount; i++)
        {
            float on = Mathf.Clamp01(1f - Mathf.Abs(i - pagePos));
            dots[i].rectTransform.sizeDelta = new Vector2(Mathf.Lerp(10f, 28f, on), 10f);
            dots[i].color = Color.Lerp(new Color(0.29f, 0.29f, 0.33f), Color.white, on);
        }
        float x = -(PageCount - 1) * 10f - 9f;
        for (int i = 0; i < PageCount; i++)
        {
            float w = dots[i].rectTransform.sizeDelta.x;
            dots[i].rectTransform.anchoredPosition = new Vector2(x + w * 0.5f + 9f, 0f);
            x += w + 10f;
        }

        bool last = Page == PageCount - 1;
        NextLabel.text = last ? "시작하기" : "다음";
        skipRect.gameObject.SetActive(!last);
        // 시작하기: 숨 쉬듯 빛남
        float g = last ? UiKit.Seg(Mathf.Repeat(now, 2f), 0f, 1.4f) : 1f;
        startGlow.offsetMin = new Vector2(18f - 14f * g, 26f - 14f * g);
        startGlow.offsetMax = new Vector2(-18f + 14f * g, 26f + 76f + 14f * g);
        startGlow.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.55f * (1f - g));
    }

    static void Rise(TextMeshProUGUI t, float y, float k)
    {
        k = UiKit.EaseOut(k);
        RectTransform rt = t.rectTransform;
        float h = rt.rect.height;
        rt.offsetMax = new Vector2(rt.offsetMax.x, y - 14f * (1f - k));
        rt.offsetMin = new Vector2(rt.offsetMin.x, rt.offsetMax.y - h);
        t.alpha = k;
    }

    // ---------- 키프레임 ----------

    // Key(p, %, 값, %, 값, …): 시안 CSS 키프레임처럼 p(0~100%)에서 값 (구간마다 부드럽게)
    static float Key(float p, params float[] kv)
    {
        if (p <= kv[0])
            return kv[1];
        for (int i = 2; i < kv.Length; i += 2)
        {
            if (p <= kv[i])
            {
                float k = Mathf.SmoothStep(0f, 1f, (p - kv[i - 2]) / Mathf.Max(kv[i] - kv[i - 2], 1e-4f));
                return Mathf.Lerp(kv[i - 1], kv[i + 1], k);
            }
        }
        return kv[kv.Length - 1];
    }

    static float Pct(float t) => t / Loop * 100f;

    // 퍼지는 고리 두 개 (1.5초마다, 반 박자 어긋나게)
    static void Rings(Image a, Image b, float t, float from = 1f, float to = 3.2f)
    {
        for (int i = 0; i < 2; i++)
        {
            float k = Mathf.Repeat(t + i * 0.75f, 1.5f) / 1.5f;
            Image r = i == 0 ? a : b;
            r.rectTransform.localScale = Vector3.one * Mathf.Lerp(from, to, UiKit.EaseOut(k));
            Color c = r.color;
            c.a = 0.9f * (1f - k);
            r.color = c;
        }
    }

    static void Arc(Image w, float t, float delay)
    {
        float k = Mathf.Repeat(t - delay, 1.5f) / 1.5f;
        Color c = w.color;
        c.a = k < 0.3f ? Mathf.Lerp(0.15f, 1f, k / 0.3f) : k < 0.6f ? Mathf.Lerp(1f, 0.15f, (k - 0.3f) / 0.3f) : 0.15f;
        w.color = c;
    }

    RectTransform Group(string name, Transform parent, float x, float y, float w, float h)
    {
        RectTransform rt = UiKit.Rect(name, parent);
        UiKit.Svg(rt, x, y, w, h);
        return rt;
    }

    // 소리원: 가운데 점 + 퍼지는 고리 두 개 (cx, cy 중심, 지름 d)
    RectTransform Source(Transform parent, float cx, float cy, float d, Color color, out Image ringA, out Image ringB)
    {
        RectTransform g = Group("Source", parent, cx - d * 0.5f, cy - d * 0.5f, d, d);
        ringA = UiKit.Img("RingA", g, UiKit.Ring(0.16f), color);
        UiKit.Stretch(ringA.rectTransform);
        ringB = UiKit.Img("RingB", g, UiKit.Ring(0.16f), color);
        UiKit.Stretch(ringB.rectTransform);
        Image core = UiKit.Img("Core", g, UiKit.Circle, color);
        UiKit.Stretch(core.rectTransform);
        return g;
    }

    RawImage Picture(Transform parent, float x, float y, float w, float h)
    {
        RectTransform rt = UiKit.Rect("Painting", parent);
        UiKit.Svg(rt, x, y, w, h);
        RawImage img = rt.gameObject.AddComponent<RawImage>();
        img.texture = painting;
        img.raycastTarget = false;
        if (painting == null)
            img.color = new Color(0.56f, 0.64f, 0.72f);
        UiKit.Cover(img, w, h);
        return img;
    }

    Image Finger(Transform parent, float size)
    {
        Image f = UiKit.Img("Finger", parent, UiKit.Icon("finger"), Color.white);
        RectTransform rt = f.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = UiKit.FingerTip;
        rt.sizeDelta = new Vector2(size, size);
        return f;
    }

    static void At(RectTransform rt, float x, float y) => rt.anchoredPosition = UiKit.SvgPoint(x, y);

    // 4선 사각 테두리
    static Image[] Frame(Transform parent, float x, float y, float w, float h, float t, Color c)
    {
        var lines = new Image[4];
        float[,] r = { { x, y, w, t }, { x, y + h - t, w, t }, { x, y, t, h }, { x + w - t, y, t, h } };
        for (int i = 0; i < 4; i++)
        {
            lines[i] = UiKit.Img("Edge" + i, parent, null, c);
            UiKit.Svg(lines[i].rectTransform, r[i, 0], r[i, 1], r[i, 2], r[i, 3]);
        }
        return lines;
    }

    // ① 폰이 그림 앞으로 들어오고, 화면에 그림이 잡히면 하늘색 테두리가 번쩍, 동그라미가 톡 튀어나와 퍼지고 음표가 피어오름
    Action<float> BuildPoint(RectTransform ill)
    {
        Image frame = UiKit.Round("Frame", ill, new Color(0.227f, 0.247f, 0.282f), 8f);
        UiKit.Svg(frame.rectTransform, 18, 40, 196, 152);
        Picture(ill, 24, 46, 184, 140);
        RectTransform green = Source(ill, 76, 150, 18, Green, out Image ga, out Image gb);
        RectTransform blue = Source(ill, 128, 86, 18, Blue, out Image ba, out Image bb);
        Image noteA = UiKit.Img("NoteA", ill, UiKit.Icon("note"), Green);
        UiKit.Svg(noteA.rectTransform, 62, 108, 20, 25);
        Image noteB = UiKit.Img("NoteB", ill, UiKit.Icon("note"), Blue);
        UiKit.Svg(noteB.rectTransform, 116, 46, 18, 23);

        RectTransform phone = Group("Phone", ill, 170, 118, 100, 166);
        CanvasGroup phoneGroup = phone.gameObject.AddComponent<CanvasGroup>();
        Image body = UiKit.Round("Body", phone, Color.white, 18f);
        UiKit.Stretch(body.rectTransform);
        Image inner = UiKit.Round("Inner", body.rectTransform, new Color(0.15f, 0.15f, 0.18f), 14f);
        UiKit.Stretch(inner.rectTransform, 5f, 5f, 5f, 5f);
        Image screen = UiKit.Round("Screen", phone, new Color(0.063f, 0.063f, 0.082f), 8f);
        UiKit.Svg(screen.rectTransform, 10, 12, 80, 142);
        RectTransform shot = Group("Shot", phone, 10, 52, 80, 61);
        CanvasGroup shotGroup = shot.gameObject.AddComponent<CanvasGroup>();
        Picture(shot, 0, 0, 80, 61);
        Image d1 = UiKit.Img("Dot1", shot, UiKit.Circle, Green);
        UiKit.Svg(d1.rectTransform, 16, 41, 8, 8);
        Image d2 = UiKit.Img("Dot2", shot, UiKit.Circle, Blue);
        UiKit.Svg(d2.rectTransform, 38, 13, 8, 8);
        Image[] edge = Frame(phone, 10, 52, 80, 61, 3f, UiKit.Sky);
        RectTransform waves = Group("Waves", phone, 108, 54, 30, 60);
        CanvasGroup wavesGroup = waves.gameObject.AddComponent<CanvasGroup>();
        Image w1 = UiKit.Img("Wave1", waves, UiKit.Icon("wave"), Color.white);
        UiKit.Svg(w1.rectTransform, 0, 15, 12, 30);
        Image w2 = UiKit.Img("Wave2", waves, UiKit.Icon("wave"), Color.white);
        UiKit.Svg(w2.rectTransform, 8, 0, 20, 60);
        Vector2 phoneHome = phone.anchoredPosition;
        Vector2 noteAHome = noteA.rectTransform.anchoredPosition, noteBHome = noteB.rectTransform.anchoredPosition;

        return t =>
        {
            float p = Pct(t);
            float come = UiKit.EaseOut(UiKit.Seg(p, 0f, 28f));
            phone.anchoredPosition = phoneHome + new Vector2(90f, -50f) * (1f - come);
            phone.localEulerAngles = new Vector3(0f, 0f, -14f * (1f - come));
            phoneGroup.alpha = Key(p, 0, 0, 8, 1, 93, 1, 100, 0);
            shotGroup.alpha = Key(p, 26, 0, 32, 1, 93, 1, 100, 0);
            float flash = Key(p, 26, 0, 30, 1, 40, 0.5f, 100, 0.5f);
            float thick = Key(p, 26, 3, 30, 6, 40, 3, 100, 3);
            foreach (Image e in edge)
            {
                e.color = new Color(UiKit.Sky.r, UiKit.Sky.g, UiKit.Sky.b, flash);
                Vector2 s = e.rectTransform.sizeDelta;
                e.rectTransform.sizeDelta = s.x > s.y ? new Vector2(s.x, thick) : new Vector2(thick, s.y);
            }
            green.localScale = Vector3.one * Key(p, 30, 0, 36, 1.35f, 40, 1, 92, 1, 100, 0);
            blue.localScale = Vector3.one * Key(p - 4f, 30, 0, 36, 1.35f, 40, 1, 92, 1, 100, 0);
            Rings(ga, gb, t);
            Rings(ba, bb, t);
            Note(noteA, noteAHome, t, 0f);
            Note(noteB, noteBHome, t, 1.5f);
            wavesGroup.alpha = Key(p, 34, 0, 40, 1, 92, 1, 100, 0);
            Arc(w1, t, 0f);
            Arc(w2, t, 0.25f);
        };
    }

    // 음표: 소리원에서 위로 피어오르며 사라짐 (3초마다)
    static void Note(Image n, Vector2 home, float t, float delay)
    {
        float p = Mathf.Repeat(t - delay, 3f) / 3f * 100f;
        float k = UiKit.EaseOut(UiKit.Seg(p, 15f, 75f));
        n.rectTransform.anchoredPosition = home + new Vector2(-14f, 48f) * k;
        n.color = new Color(n.color.r, n.color.g, n.color.b, Key(p, 15, 0, 35, 1, 75, 0, 100, 0));
    }

    // ② 손가락이 들어와 초록 동그라미를 톡, 눌린 소리는 커지며 이름과 물결, 다른 소리는 작고 흐리게
    Action<float> BuildTap(RectTransform ill)
    {
        RectTransform blue = Source(ill, 78, 78, 26, Blue, out Image ba, out Image bb);
        TextMeshProUGUI bl = UiKit.Text("Label", blue, "빗소리", 18f, Blue);
        UiKit.Place(bl.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 34f), new Vector2(100f, 26f));
        RectTransform orange = Source(ill, 246, 232, 26, Orange, out Image oa, out Image obb);
        TextMeshProUGUI ol = UiKit.Text("Label", orange, "마차", 18f, Orange);
        UiKit.Place(ol.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, -32f), new Vector2(100f, 26f));
        CanvasGroup blueGroup = blue.gameObject.AddComponent<CanvasGroup>();
        CanvasGroup orangeGroup = orange.gameObject.AddComponent<CanvasGroup>();
        RectTransform green = Source(ill, 150, 132, 30, Green, out Image ga, out Image gb);

        RectTransform on = Group("Solo", ill, 0, 0, 300, 300);
        CanvasGroup onGroup = on.gameObject.AddComponent<CanvasGroup>();
        TextMeshProUGUI gl = UiKit.Text("Label", on, "가까운 발소리", 22f, Green);
        UiKit.Svg(gl.rectTransform, 50, 176, 200, 30);
        var waves = new Image[4];
        for (int i = 0; i < 4; i++)
        {
            bool right = i < 2, big = i % 2 == 1;
            waves[i] = UiKit.Img("Wave" + i, on, UiKit.Icon("wave"), Green);
            float w = big ? 22f : 14f, h = big ? 56f : 32f;
            float x = right ? (big ? 198f : 184f) : (big ? 102f - w : 116f - w);
            UiKit.Svg(waves[i].rectTransform, x, 132f - h * 0.5f, w, h);
            if (!right)
                waves[i].rectTransform.localScale = new Vector3(-1f, 1f, 1f);
        }
        Image tap = UiKit.Img("Tap", ill, UiKit.Circle, Color.white);
        UiKit.Svg(tap.rectTransform, 128, 110, 44, 44);
        Image finger = Finger(ill, 80f);

        return t =>
        {
            float p = Pct(t);
            float dim = Key(p, 40, 0, 48, 1, 88, 1, 97, 0);
            blueGroup.alpha = orangeGroup.alpha = Mathf.Lerp(1f, 0.18f, dim);
            blue.localScale = orange.localScale = Vector3.one * Mathf.Lerp(1f, 0.7f, dim);
            green.localScale = Vector3.one * Key(p, 40, 1, 46, 1.5f, 50, 1.3f, 88, 1.3f, 97, 1);
            onGroup.alpha = Key(p, 44, 0, 52, 1, 88, 1, 96, 0);
            on.anchoredPosition = new Vector2(150f, -150f) + new Vector2(0f, -8f * (1f - onGroup.alpha));
            for (int i = 0; i < 4; i++)
                Arc(waves[i], t, i % 2 == 0 ? 0f : 0.25f);
            Rings(ga, gb, t);
            Rings(ba, bb, t);
            Rings(oa, obb, t);
            tap.color = new Color(1f, 1f, 1f, Key(p, 37, 0, 39, 0.9f, 56, 0));
            tap.rectTransform.localScale = Vector3.one * Key(p, 37, 0.5f, 39, 0.6f, 56, 2.6f);
            // 손가락: 오른쪽 아래에서 들어와 누르고 빠짐
            float inK = UiKit.EaseInOut(UiKit.Seg(p, 0f, 34f));
            float outK = UiKit.EaseInOut(UiKit.Seg(p, 43f, 60f));
            Vector2 pos = Vector2.Lerp(new Vector2(260f, 320f), new Vector2(150f, 136f), inK);
            pos = Vector2.Lerp(pos, new Vector2(250f, 290f), outK);
            At(finger.rectTransform, pos.x, pos.y);
            finger.rectTransform.localScale = Vector3.one * Key(p, 34, 1, 38, 0.88f, 43, 1);
            finger.color = new Color(1f, 1f, 1f, Key(p, 0, 0, 12, 1, 43, 1, 60, 0));
        };
    }

    // ③ 손가락을 대고 있는 동안 둘레 원이 차오르고, 다 차면 층이 펼쳐짐 (뒤층은 멀어지고 앞층은 튀어나옴)
    Action<float> BuildHold(RectTransform ill)
    {
        RectTransform stack = Group("Layers", ill, 0, 0, 300, 300);
        Image back = UiKit.Round("Back", stack, new Color(0.184f, 0.227f, 0.282f), 4f);
        UiKit.Svg(back.rectTransform, 50, 70, 200, 150);
        RawImage mid = Picture(stack, 50, 70, 200, 150);
        mid.color = new Color(1f, 1f, 1f, 0.8f);
        Rect cover = mid.uvRect;
        RectTransform front = Group("Front", stack, 143, 84, 107, 136);
        RawImage fp = Picture(front, 0, 0, 107, 136);
        fp.uvRect = new Rect(cover.x + 93f / 200f * cover.width, cover.y, 107f / 200f * cover.width, 136f / 150f * cover.height);
        Frame(front, 0, 0, 107, 136, 2f, new Color(1f, 1f, 1f, 0.5f));

        RectTransform ring = Group("Ring", ill, 110, 108, 80, 80);
        CanvasGroup ringGroup = ring.gameObject.AddComponent<CanvasGroup>();
        Image rb = UiKit.Img("Back", ring, UiKit.Circle, new Color(0f, 0f, 0f, 0.25f));
        UiKit.Stretch(rb.rectTransform);
        Image track = UiKit.Img("Track", ring, UiKit.Ring(0.2f), new Color(1f, 1f, 1f, 0.27f));
        UiKit.Stretch(track.rectTransform);
        Image fill = UiKit.Img("Fill", ring, UiKit.Ring(0.2f), Color.white);
        UiKit.Stretch(fill.rectTransform);
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Radial360;
        fill.fillOrigin = (int)Image.Origin360.Top;
        fill.fillClockwise = true;
        Image finger = Finger(ill, 80f);

        Vector2 backHome = back.rectTransform.anchoredPosition, midHome = mid.rectTransform.anchoredPosition, frontHome = front.anchoredPosition;
        return t =>
        {
            float p = Pct(t);
            float spread = p < 50f ? 0f : p < 66f ? UiKit.EaseOutBack(UiKit.Seg(p, 50f, 66f)) : p < 88f ? 1f : 1f - UiKit.EaseInOut(UiKit.Seg(p, 88f, 98f));
            back.rectTransform.anchoredPosition = backHome + new Vector2(30f, 34f) * spread;
            back.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, 0.8f, spread);
            mid.rectTransform.anchoredPosition = midHome + new Vector2(8f, 10f) * spread;
            mid.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, 0.94f, spread);
            front.anchoredPosition = frontHome + new Vector2(-26f, -30f) * spread;     // 앞층은 보는 사람 쪽으로 (아래로 커짐)
            front.localScale = Vector3.one * Mathf.Lerp(1f, 1.18f, spread);
            stack.anchoredPosition = new Vector2(150f, -150f + Key(p, 66, 0, 72, 4, 78, -3, 84, 0));
            fill.fillAmount = UiKit.Seg(p, 19f, 49f);
            ringGroup.alpha = Key(p, 15, 0, 19, 1, 49, 1, 56, 0);
            ring.localScale = Vector3.one * Key(p, 15, 0.8f, 19, 1, 49, 1, 56, 1.5f);
            float inK = UiKit.EaseInOut(UiKit.Seg(p, 0f, 16f));
            float outK = UiKit.EaseInOut(UiKit.Seg(p, 53f, 66f));
            Vector2 pos = Vector2.Lerp(new Vector2(260f, 320f), new Vector2(150f, 152f), inK);
            pos = Vector2.Lerp(pos, new Vector2(260f, 300f), outK);
            At(finger.rectTransform, pos.x, pos.y);
            finger.rectTransform.localScale = Vector3.one * Key(p, 16, 1, 19, 0.9f, 49, 0.9f, 53, 1);
            finger.color = new Color(1f, 1f, 1f, Key(p, 0, 0, 8, 1, 53, 1, 66, 0));
        };
    }

    // ④ 소리(파란 점)가 머리 둘레를 돌면 그쪽 귀가 울림
    Action<float> BuildEarphones(RectTransform ill)
    {
        RectTransform head = Group("Head", ill, 0, 0, 300, 300);
        Image dotBack = UiKit.Img("DotGlow", ill, UiKit.Glow, Blue);
        Image dot = UiKit.Img("Dot", ill, UiKit.Circle, Blue);
        dotBack.rectTransform.anchorMin = dotBack.rectTransform.anchorMax = dot.rectTransform.anchorMin = dot.rectTransform.anchorMax = new Vector2(0f, 1f);
        dotBack.rectTransform.sizeDelta = new Vector2(40f, 40f);
        dot.rectTransform.sizeDelta = new Vector2(18f, 18f);
        Image phones = UiKit.Img("Headphones", head, UiKit.Icon("headphones"), Color.white);
        UiKit.Svg(phones.rectTransform, 50, 50, 200, 190);
        var left = new Image[2];
        var right = new Image[2];
        for (int i = 0; i < 2; i++)
        {
            float w = i == 0 ? 14f : 22f, h = i == 0 ? 32f : 56f;
            left[i] = UiKit.Img("Left" + i, head, UiKit.Icon("wave"), Blue);
            UiKit.Svg(left[i].rectTransform, (i == 0 ? 38f : 24f) - w, 196f - h * 0.5f, w, h);
            left[i].rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            right[i] = UiKit.Img("Right" + i, head, UiKit.Icon("wave"), Blue);
            UiKit.Svg(right[i].rectTransform, i == 0 ? 262f : 276f, 196f - h * 0.5f, w, h);
        }
        return t =>
        {
            float p = Pct(t);
            head.anchoredPosition = new Vector2(150f, -150f + 8f * UiKit.Breath(t, 3f));
            float a = t / Loop * Mathf.PI * 2f;
            float depth = (Mathf.Cos(a) + 1f) * 0.5f;       // 1 앞 ~ 0 뒤
            Vector2 pos = UiKit.SvgPoint(150f + 128f * Mathf.Sin(a), 200f + 50f * Mathf.Cos(a));
            dot.rectTransform.anchoredPosition = dotBack.rectTransform.anchoredPosition = pos;
            float s = Mathf.Lerp(0.6f, 1.25f, depth);
            dot.rectTransform.localScale = dotBack.rectTransform.localScale = Vector3.one * s;
            float alpha = Mathf.Cos(a) >= 0f ? 1f : 1f - 0.65f * -Mathf.Cos(a);
            dot.color = new Color(Blue.r, Blue.g, Blue.b, alpha);
            dotBack.color = new Color(Blue.r, Blue.g, Blue.b, 0.45f * alpha);
            // 머리 뒤로 갈 때는 이어폰 뒤에 그림
            int behind = Mathf.Cos(a) < 0f ? 0 : ill.childCount - 1;
            dotBack.transform.SetSiblingIndex(behind);
            dot.transform.SetSiblingIndex(behind == 0 ? 1 : ill.childCount - 1);
            float r = Key(p, 8, 0.12f, 22, 1, 30, 1, 42, 0.12f);
            float l = Key(p, 58, 0.12f, 72, 1, 80, 1, 92, 0.12f);
            foreach (Image w in right)
                w.color = new Color(Blue.r, Blue.g, Blue.b, r);
            foreach (Image w in left)
                w.color = new Color(Blue.r, Blue.g, Blue.b, l);
        };
    }
}
