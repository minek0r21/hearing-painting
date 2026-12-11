using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 화면 UI 부품 (12/04 UI 설계). 이미지 파일 없이 코드로 그린다:
//  - 둥근 사각형·원·고리 스프라이트, 아이콘(처음으로·눈·도움말·스피커·나가기·손가락·이어폰 …)은 거리 함수(SDF)로 그려 매끈하게
//  - 좌표 단위는 폭 360 기준 화면 단위(AppUI.RefWidth). 아이콘 모양은 시안(03_제작/ui_mock/ui_mock.html)의 SVG와 같은 좌표(y 아래로)
//  - 움직임은 시안의 CSS 키프레임처럼 시간 구간(Seg)과 감속 곡선으로 계산
public static class UiKit
{
    public static TMP_FontAsset Font;

    public static readonly Color Panel = new Color(16 / 255f, 16 / 255f, 20 / 255f, 0.78f);
    public static readonly Color Ink = new Color(0.067f, 0.067f, 0.067f);
    public static readonly Color Soft = new Color(0.925f, 0.925f, 0.94f);
    public static readonly Color Sky = new Color(150 / 255f, 220 / 255f, 1f);

    // ---------- 만들기 ----------

    public static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    public static Image Img(string name, Transform parent, Sprite sprite, Color color, bool raycast = false)
    {
        RectTransform rt = Rect(name, parent);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = raycast;
        return img;
    }

    // 둥근 사각형: 반지름 32 스프라이트를 9칸으로 늘려 쓰고, 원하는 반지름에 맞춰 배율을 바꾼다
    public static Image Round(string name, Transform parent, Color color, float radius, bool raycast = false)
    {
        Image img = Img(name, parent, RoundSprite, color, raycast);
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 32f / Mathf.Max(radius, 1f);
        return img;
    }

    public static TextMeshProUGUI Text(string name, Transform parent, string text, float size, Color color,
                                       TextAlignmentOptions align = TextAlignmentOptions.Center)
    {
        RectTransform rt = Rect(name, parent);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (Font != null)
            t.font = Font;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.overflowMode = TextOverflowModes.Overflow;
        return t;
    }

    public static Button Clickable(GameObject go, Action onClick)
    {
        Button b = go.GetComponent<Button>();
        if (b == null)
            b = go.AddComponent<Button>();      // ?? 는 Unity의 가짜 null을 못 걸러서 직접 비교
        b.transition = Selectable.Transition.None;
        b.onClick.AddListener(() => onClick());
        if (go.GetComponent<PressFx>() == null)
            go.AddComponent<PressFx>();
        return b;
    }

    // anchor·pivot을 같은 점에 두고 그 점에서 pos만큼 (y 위로)
    public static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    public static void Stretch(RectTransform rt, float left = 0f, float right = 0f, float bottom = 0f, float top = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);
    }

    // 시안 SVG 좌표(왼쪽 위 원점, y 아래로)의 상자 (x, y, w, h)에 놓기. parent는 같은 크기의 상자
    public static void Svg(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(w, h);
        rt.anchoredPosition = new Vector2(x + w * 0.5f, -(y + h * 0.5f));
    }

    public static Vector2 SvgPoint(float x, float y) => new Vector2(x, -y);

    // RawImage가 상자를 꽉 채우도록 (CSS background-size: cover)
    public static void Cover(RawImage img, float boxW, float boxH)
    {
        if (img.texture == null || boxH <= 0f)
            return;
        float ta = (float)img.texture.width / img.texture.height;
        float ra = boxW / boxH;
        img.uvRect = ta > ra ? new UnityEngine.Rect((1f - ra / ta) * 0.5f, 0f, ra / ta, 1f)
                             : new UnityEngine.Rect(0f, (1f - ta / ra) * 0.5f, 1f, ta / ra);
    }

    // ---------- 움직임 ----------

    public static float Seg(float t, float a, float b) => Mathf.Clamp01((t - a) / Mathf.Max(b - a, 1e-4f));
    public static float EaseOut(float x) { x = Mathf.Clamp01(x); return 1f - (1f - x) * (1f - x) * (1f - x); }
    public static float EaseInOut(float x) { x = Mathf.Clamp01(x); return x < 0.5f ? 4f * x * x * x : 1f - Mathf.Pow(-2f * x + 2f, 3f) * 0.5f; }
    public static float EaseOutBack(float x)
    {
        x = Mathf.Clamp01(x);
        const float c1 = 1.70158f, c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
    }
    // 0 → 1 → 0 사인 숨쉬기 (주기 period초)
    public static float Breath(float t, float period) => 0.5f - 0.5f * Mathf.Cos(t / period * Mathf.PI * 2f);
    // 지수 감쇠로 부드럽게 따라가기 (프레임 속도와 무관)
    public static float Follow(float current, float target, float sharpness) =>
        Mathf.Lerp(current, target, 1f - Mathf.Exp(-sharpness * Time.unscaledDeltaTime));
    public static Vector2 Follow(Vector2 current, Vector2 target, float sharpness) =>
        Vector2.Lerp(current, target, 1f - Mathf.Exp(-sharpness * Time.unscaledDeltaTime));

    // ---------- 스프라이트 ----------

    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    static Sprite Cached(string key, Func<Sprite> make)
    {
        if (!cache.TryGetValue(key, out Sprite s) || s == null)
            cache[key] = s = make();
        return s;
    }

    public static Sprite RoundSprite => Cached("round", () =>
    {
        Texture2D tex = Paint(96, 96, 96, 96, p => Box(p, new Vector2(48, 48), new Vector2(48, 48), 32f));
        return Sprite.Create(tex, new UnityEngine.Rect(0, 0, 96, 96), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(32, 32, 32, 32));
    });

    // 둥근 사각형 테두리만 (두께 stroke, 반지름 radius 기준으로 늘려 씀)
    public static Sprite OutlineSprite => Cached("outline", () =>
    {
        Texture2D tex = Paint(96, 96, 96, 96, p => Mathf.Abs(Box(p, new Vector2(48, 48), new Vector2(46.5f, 46.5f), 30.5f)) - 1.5f);
        return Sprite.Create(tex, new UnityEngine.Rect(0, 0, 96, 96), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(32, 32, 32, 32));
    });

    public static Sprite Circle => Cached("circle", () => Make(128, 128, 128, 128, p => Circ(p, new Vector2(64, 64), 63f)));

    // 고리: 바깥 지름 대비 두께 비율
    public static Sprite Ring(float thickness) => Cached("ring" + thickness.ToString("0.000"), () =>
        Make(128, 128, 128, 128, p => Mathf.Abs((p - new Vector2(64, 64)).magnitude - (63f - 63f * thickness * 0.5f)) - 63f * thickness * 0.5f));

    // 가운데가 밝고 바깥으로 사라지는 빛
    public static Sprite Glow => Cached("glow", () =>
    {
        const int n = 64;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = new Vector2(x + 0.5f - n * 0.5f, y + 0.5f - n * 0.5f).magnitude / (n * 0.5f);
                float a = Mathf.Clamp01(1f - d);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * a * 255));
            }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new UnityEngine.Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
    });

    // 가로로 가운데만 밝은 선 (찾기 틀의 훑는 선)
    public static Sprite ScanLine => Cached("scan", () =>
    {
        const int w = 128, h = 8;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
                float a = Mathf.Sin(u * Mathf.PI) * (1f - Mathf.Abs(v - 0.5f) * 2f);
                px[y * w + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255));
            }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new UnityEngine.Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
    });

    // 아이콘 (흰색으로 그림, Image.color로 물들임). 24 단위 상자 = 시안 SVG viewBox 0 0 24 24
    public static Sprite Icon(string key) => Cached("icon_" + key, () =>
    {
        const float w = 1.15f;     // 선 두께 2.3의 절반
        switch (key)
        {
            case "reset":
                return Make(96, 96, 24, 24, p => Min(Arc(p, new Vector2(12, 12), 8f, 232f, 540f, w),
                    Seg(p, new Vector2(4, 4), new Vector2(4, 9), w), Seg(p, new Vector2(4, 9), new Vector2(9, 9), w)));
            case "eye":
                return Make(96, 96, 24, 24, Eye);
            case "eyeoff":
                return Make(96, 96, 24, 24, p => Min(Eye(p), Seg(p, new Vector2(3.5f, 3.5f), new Vector2(20.5f, 20.5f), w)));
            case "help":
                return Make(96, 96, 24, 24, p => Min(Mathf.Abs(Circ(p, new Vector2(12, 12), 10f)) - w,
                    Arc(p, new Vector2(12, 9.2f), 2.6f, -180f, 50f, w),
                    Seg(p, new Vector2(13.67f, 11.19f), new Vector2(12, 12.8f), w), Seg(p, new Vector2(12, 12.8f), new Vector2(12, 14), w),
                    Circ(p, new Vector2(12, 17.5f), 1.35f)));
            case "speaker":
                return Make(96, 96, 24, 24, p => Min(Poly(p, Speaker) - 0f, Mathf.Abs(Poly(p, Speaker)) - w,
                    Arc(p, new Vector2(13.4f, 12), 4f, -48f, 48f, w), Arc(p, new Vector2(13.7f, 12), 8f, -48f, 48f, w)));
            case "exit":
                return Make(96, 96, 24, 24, p => Min(Seg(p, new Vector2(9, 14), new Vector2(4, 9), w), Seg(p, new Vector2(4, 9), new Vector2(9, 4), w),
                    Seg(p, new Vector2(4, 9), new Vector2(14, 9), w), Arc(p, new Vector2(14, 15), 6f, -90f, 90f, w),
                    Seg(p, new Vector2(14, 21), new Vector2(11, 21), w)));
            case "arrow":       // 왼쪽 화살표
                return Make(64, 64, 20, 20, p => Min(Seg(p, new Vector2(3, 10), new Vector2(17, 10), 1.6f),
                    Seg(p, new Vector2(3, 10), new Vector2(9, 4), 1.6f), Seg(p, new Vector2(3, 10), new Vector2(9, 16), 1.6f)));
            case "phone":       // 폰 윤곽 (32 × 54, 두께 4)
                return Make(80, 128, 40, 64, p => Mathf.Abs(Box(p, new Vector2(20, 32), new Vector2(16, 27), 7f)) - 2f);
            case "corner":      // 찾기 틀 모서리 (46 × 46, 두께 5, 둥근 반지름 14) 왼쪽 위
                return Make(96, 96, 46, 46, p => Min(Seg(p, new Vector2(2.5f, 46), new Vector2(2.5f, 16.5f), 2.5f),
                    Arc(p, new Vector2(16.5f, 16.5f), 14f, 180f, 270f, 2.5f), Seg(p, new Vector2(16.5f, 2.5f), new Vector2(46, 2.5f), 2.5f)));
            case "wave":        // 소리 물결 ")" 하나
                return Make(64, 96, 20, 30, p => Arc(p, new Vector2(2, 15), 13f, -52f, 52f, 1.8f));
            case "note":        // 음표
                return Make(64, 80, 24, 30, p => Min(Circ(p, new Vector2(8, 24), 5f), Seg(p, new Vector2(12.4f, 23), new Vector2(12.4f, 4), 1.3f),
                    Seg(p, new Vector2(12.4f, 4.5f), new Vector2(20, 9), 1.5f)));
            case "headphones":  // 시안 ④의 이어폰 (300 상자 중 x 52~248, y 53~234 → 200 × 190 상자로 잘라 그림)
                return Make(256, 244, 200, 190, p =>
                {
                    Vector2 q = p + new Vector2(50, 50);
                    return Min(Arc(q, new Vector2(150, 140), 80f, 180f, 360f, 7f), Seg(q, new Vector2(70, 140), new Vector2(70, 170), 7f),
                        Seg(q, new Vector2(230, 140), new Vector2(230, 170), 7f),
                        Box(q, new Vector2(73, 197), new Vector2(21, 37), 16f), Box(q, new Vector2(227, 197), new Vector2(21, 37), 16f));
                });
            case "finger":      // 누르는 손가락 (시안 64 상자, 손끝 (29, 5))
                return MakeOutlined(160, 160, 64, 64, p => Poly(p, Finger), 2.2f, Ink);
            default:
                return Circle;
        }
    });

    public static Vector2 FingerTip => new Vector2(29f / 64f, 1f - 7f / 64f);    // 손가락 스프라이트의 손끝 (피벗으로 씀)

    static readonly Vector2[] Speaker = { new Vector2(4, 9), new Vector2(4, 15), new Vector2(8, 15), new Vector2(13, 19), new Vector2(13, 5), new Vector2(8, 9) };

    static float Eye(Vector2 p) => Min(Arc(p, new Vector2(12, 15.64f), 10.64f, -160f, -20f, 1.15f),
        Arc(p, new Vector2(12, 8.36f), 10.64f, 20f, 160f, 1.15f), Mathf.Abs(Circ(p, new Vector2(12, 12), 3f)) - 1.15f);

    // 시안 손가락 경로 M22 34 v-22 a7 7 0 0 1 14 0 v22 l5 -4 a7 7 0 0 1 10 10 l-16 20 h-22 l-10 -22 a6 6 0 0 1 10 -5 l9 8 z
    static Vector2[] finger;
    static Vector2[] Finger
    {
        get
        {
            if (finger != null)
                return finger;
            var pts = new List<Vector2> { new Vector2(22, 34) };
            ArcPoints(pts, new Vector2(29, 12), 7f, 180f, 360f);           // 검지 끝
            pts.Add(new Vector2(36, 34));
            ArcPoints(pts, new Vector2(46, 35), 7.07f, 225f, 405f);        // 나머지 손가락 마디
            pts.Add(new Vector2(35, 60));
            pts.Add(new Vector2(13, 60));
            ArcPoints(pts, new Vector2(8.97f, 37.45f), 6f, 174.7f, 312.2f); // 엄지
            pts.Add(new Vector2(22, 41));
            return finger = pts.ToArray();
        }
    }

    static void ArcPoints(List<Vector2> pts, Vector2 c, float r, float a0, float a1)
    {
        const int n = 10;
        for (int i = 0; i <= n; i++)
        {
            float a = Mathf.Lerp(a0, a1, i / (float)n) * Mathf.Deg2Rad;
            pts.Add(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
        }
    }

    // ---------- 거리 함수 (단위 좌표, y 아래로) ----------

    static float Min(params float[] d)
    {
        float m = d[0];
        for (int i = 1; i < d.Length; i++)
            m = Mathf.Min(m, d[i]);
        return m;
    }

    static float Seg(Vector2 p, Vector2 a, Vector2 b, float r)
    {
        Vector2 pa = p - a, ba = b - a;
        float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
        return (pa - ba * h).magnitude - r;
    }

    static float Circ(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;

    // a0 → a1 (도, 화면 기준 시계 방향 = 각도 증가) 사이의 원호 선
    static float Arc(Vector2 p, Vector2 c, float radius, float a0, float a1, float w)
    {
        Vector2 d = p - c;
        float a = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
        if (Mathf.Repeat(a - a0, 360f) <= a1 - a0)
            return Mathf.Abs(d.magnitude - radius) - w;
        Vector2 e0 = c + new Vector2(Mathf.Cos(a0 * Mathf.Deg2Rad), Mathf.Sin(a0 * Mathf.Deg2Rad)) * radius;
        Vector2 e1 = c + new Vector2(Mathf.Cos(a1 * Mathf.Deg2Rad), Mathf.Sin(a1 * Mathf.Deg2Rad)) * radius;
        return Mathf.Min((p - e0).magnitude, (p - e1).magnitude) - w;
    }

    static float Box(Vector2 p, Vector2 c, Vector2 half, float r)
    {
        Vector2 q = new Vector2(Mathf.Abs(p.x - c.x), Mathf.Abs(p.y - c.y)) - half + new Vector2(r, r);
        return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
    }

    // 다각형 (안쪽 음수)
    static float Poly(Vector2 p, Vector2[] v)
    {
        float d = Vector2.Dot(p - v[0], p - v[0]);
        float s = 1f;
        for (int i = 0, j = v.Length - 1; i < v.Length; j = i, i++)
        {
            Vector2 e = v[j] - v[i], w = p - v[i];
            Vector2 b = w - e * Mathf.Clamp01(Vector2.Dot(w, e) / Vector2.Dot(e, e));
            d = Mathf.Min(d, Vector2.Dot(b, b));
            bool c1 = p.y >= v[i].y, c2 = p.y < v[j].y, c3 = e.x * w.y > e.y * w.x;
            if ((c1 && c2 && c3) || (!c1 && !c2 && !c3))
                s = -s;
        }
        return s * Mathf.Sqrt(d);
    }

    // ---------- 그리기 ----------

    static Sprite Make(int pw, int ph, float uw, float uh, Func<Vector2, float> sdf)
    {
        Texture2D tex = Paint(pw, ph, uw, uh, sdf);
        return Sprite.Create(tex, new UnityEngine.Rect(0, 0, pw, ph), new Vector2(0.5f, 0.5f));
    }

    static Sprite MakeOutlined(int pw, int ph, float uw, float uh, Func<Vector2, float> sdf, float outline, Color outlineColor)
    {
        Texture2D tex = Paint(pw, ph, uw, uh, p => sdf(p) - outline * 0.5f, outline, outlineColor);
        return Sprite.Create(tex, new UnityEngine.Rect(0, 0, pw, ph), new Vector2(0.5f, 0.5f));
    }

    // 픽셀마다 거리 함수를 재서 가장자리를 1픽셀 폭으로 부드럽게. outline > 0이면 안쪽 그 두께만큼 outlineColor 테두리
    static Texture2D Paint(int pw, int ph, float uw, float uh, Func<Vector2, float> sdf, float outline = 0f, Color outlineColor = default)
    {
        var tex = new Texture2D(pw, ph, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[pw * ph];
        float scale = pw / uw;      // 단위 → 픽셀
        for (int y = 0; y < ph; y++)
            for (int x = 0; x < pw; x++)
            {
                var p = new Vector2((x + 0.5f) / pw * uw, (ph - y - 0.5f) / ph * uh);
                float d = sdf(p) * scale;
                float a = Mathf.Clamp01(0.5f - d);
                Color c = Color.white;
                if (outline > 0f)
                    c = Color.Lerp(outlineColor, Color.white, Mathf.Clamp01(0.5f - (d + outline * scale)));
                px[y * pw + x] = new Color(c.r, c.g, c.b, a);
            }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }
}

// 누르는 동안 살짝 작아지고 밝아지는 반응 (모든 버튼 공통)
public class PressFx : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    float target = 1f;
    float scale = 1f;

    public void OnPointerDown(PointerEventData e)
    {
        Selectable s = GetComponent<Selectable>();
        if (s == null || s.interactable)
            target = 0.94f;
    }

    public void OnPointerUp(PointerEventData e) => target = 1f;
    public void OnPointerExit(PointerEventData e) => target = 1f;

    void OnDisable()
    {
        target = scale = 1f;
        transform.localScale = Vector3.one;
    }

    void Update()
    {
        if (Mathf.Approximately(scale, target))
            return;
        scale = Mathf.MoveTowards(scale, target, Time.unscaledDeltaTime * 1.2f);
        transform.localScale = new Vector3(scale, scale, 1f);
    }
}
