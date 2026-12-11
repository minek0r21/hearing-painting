using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

// 화면 UI (12/04 UI 설계 Q1~Q7) 확인. 버튼은 실제 화면 위치로 레이캐스트해서 눌러 본다 (다른 것에 가려져 있으면 실패)
//  - 첫 실행 안내: 처음 한 번만, 다음 ×3 → 시작하기, 건너뛰기, 도움말의 "안내 다시 보기"
//  - 아래 버튼 줄: 이름 끄기·켜기, 도움말 열기·닫기, 처음으로 → 확인 창(아니요 = 그대로, 네 = 리셋)
//  - 그림 속: 버튼 줄 대신 [그림 밖으로 나가기], 소리 하나만 들을 때 [모든 소리 듣기]
//  - 도움 손가락: 동그라미 → (소리를 하나 들은 뒤) 그림 꾹 누르기, 각각 한 번만
//  - 전 연령 기준: 가장 작은 글자 15 이상, 누르는 곳 64 이상, 카드·버튼끼리 겹치지 않음, 화면 밖으로 나가지 않음
//  - (그래픽이 있을 때만) 장면별 화면을 1080×2340으로 찍어 Builds/ui_snapshots에 저장 (Temp는 Unity가 끌 때 지움)
public class UiFlowTest
{
    const string ScenePath = "Assets/HearingPainting/HearingPainting.unity";

    PaintingSoundWorld manager;
    AppUI ui;

    static void ClearPrefs()
    {
        PlayerPrefs.DeleteKey(AppUI.PrefOnboarded);
        PlayerPrefs.DeleteKey(AppUI.PrefCoachTap);
        PlayerPrefs.DeleteKey(AppUI.PrefCoachHold);
    }

    [TearDown]
    public void TearDown()
    {
        ClearPrefs();
        AudioListener.pause = false;
    }

    IEnumerator Load(bool onboarded)
    {
        // 이전 테스트의 장면은 새 장면을 불러오는 동안에도 몇 프레임 돌아서 도움 손가락 기록을 다시 쓸 수 있음 → 먼저 지움
        foreach (AppUI old in Object.FindObjectsByType<AppUI>(FindObjectsSortMode.None))
            Object.Destroy(old.gameObject);
        yield return null;
        ClearPrefs();
        if (onboarded)
            PlayerPrefs.SetInt(AppUI.PrefOnboarded, 1);
#if UNITY_EDITOR
        yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
        yield return null;
        Assert.Ignore("에디터에서만 실행");
#endif
        yield return null;
        manager = Object.FindFirstObjectByType<PaintingSoundWorld>();
        ui = Object.FindFirstObjectByType<AppUI>();
        Assert.IsNotNull(manager);
        Assert.IsNotNull(ui, "AppUI가 만들어지지 않음");
        float t = 0f;
        while (manager.Worlds.Count == 0 && t < 10f)
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }
        yield return new WaitForSecondsRealtime(0.5f);
    }

    // 버튼 가운데를 화면에서 레이캐스트 → 맨 위에 맞은 것이 그 버튼(또는 그 안)이어야 누름
    void Click(Button b)
    {
        Assert.IsTrue(b.gameObject.activeInHierarchy, b.name + ": 보이지 않음");
        Assert.IsTrue(b.interactable, b.name + ": 누를 수 없음");
        var rt = (RectTransform)b.transform;
        Camera uiCam = ui.Canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : ui.Canvas.worldCamera;
        Vector2 screen = RectTransformUtility.WorldToScreenPoint(uiCam, rt.TransformPoint(rt.rect.center));
        var data = new PointerEventData(EventSystem.current) { position = screen, button = PointerEventData.InputButton.Left };
        var hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(data, hits);
        Assert.Greater(hits.Count, 0, b.name + ": 화면에서 맞는 것이 없음");
        GameObject top = hits[0].gameObject;
        Assert.IsTrue(top == b.gameObject || top.transform.IsChildOf(b.transform), $"{b.name}: '{top.name}'에 가려짐");
        data.pointerPress = b.gameObject;
        ExecuteEvents.ExecuteHierarchy(top, data, ExecuteEvents.pointerClickHandler);
    }

    static IEnumerator Wait(float s) { yield return new WaitForSecondsRealtime(s); }

    IEnumerator WaitUntil(System.Func<bool> ok, float timeout, string what)
    {
        float t = 0f;
        while (!ok() && t < timeout)
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }
        Assert.IsTrue(ok(), what + " (" + timeout + "초 안에)");
    }

    [UnityTest]
    public IEnumerator OnboardingShowsOnceThenStarts()
    {
        yield return Load(false);
        Onboarding ob = ui.Onboarding;
        Assert.IsTrue(ob.Showing, "처음 실행에 안내가 나와야 함");
        Assert.IsTrue(manager.InputBlocked, "안내 중에는 그림 조작을 막아야 함");
        Assert.IsTrue(AudioListener.pause, "안내 중에는 그림 소리를 멈춤");
        for (int i = 1; i < Onboarding.PageCount; i++)
        {
            Click(ob.NextButton);
            yield return Wait(0.4f);
            Assert.AreEqual(i, ob.Page);
        }
        Assert.AreEqual("시작하기", ob.NextLabel.text);
        Assert.IsFalse(ob.SkipButton.gameObject.activeInHierarchy, "마지막 장에는 건너뛰기가 없음");
        Click(ob.NextButton);
        yield return Wait(0.5f);
        Assert.IsFalse(ob.Showing);
        Assert.IsFalse(ob.gameObject.activeSelf, "안내가 사라져야 함");
        Assert.IsFalse(manager.InputBlocked);
        Assert.IsFalse(AudioListener.pause);
        Assert.AreEqual(1, PlayerPrefs.GetInt(AppUI.PrefOnboarded, 0));

        // 다시 켜면 안 나옴
        PlayerPrefs.SetInt(AppUI.PrefOnboarded, 1);
#if UNITY_EDITOR
        yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#endif
        yield return null;
        ui = Object.FindFirstObjectByType<AppUI>();
        Assert.IsFalse(ui.Onboarding.Showing, "두 번째 실행부터는 안내가 나오지 않음");
    }

    [UnityTest]
    public IEnumerator SkipAndReplayFromHelp()
    {
        yield return Load(false);
        Click(ui.Onboarding.SkipButton);
        yield return Wait(0.5f);
        Assert.IsFalse(ui.Onboarding.Showing, "건너뛰기");
        Assert.AreEqual(1, PlayerPrefs.GetInt(AppUI.PrefOnboarded, 0));

        Click(ui.HelpButton);
        yield return Wait(0.5f);
        Assert.IsTrue(ui.HelpOpen);
        Assert.IsTrue(manager.InputBlocked);
        PlayerPrefs.SetInt(AppUI.PrefCoachTap, 1);
        Click(ui.HelpReplay);
        yield return Wait(0.5f);
        Assert.IsFalse(ui.HelpOpen);
        Assert.IsTrue(ui.Onboarding.Showing, "안내 다시 보기");
        Assert.AreEqual(0, ui.Onboarding.Page);
        Assert.AreEqual(0, PlayerPrefs.GetInt(AppUI.PrefCoachTap, 0), "다시 보기 뒤에는 도움 손가락도 다시");
    }

    // 12/04 실기기: 상태 표시줄만큼 화면이 짧아지자 본문이 점에 겹침 → 폰마다 쓸 수 있는 높이로 확인
    [UnityTest]
    public IEnumerator OnboardingFitsRealPhoneScreens()
    {
        yield return Load(false);
        Camera cam = Camera.main;
        var rt = new RenderTexture(1080, 2340, 24);
        cam.targetTexture = rt;
        ui.RenderTo(cam);
        yield return null;
        float canvasH = ((RectTransform)ui.transform).rect.height;
        if (Mathf.Abs(canvasH - AppUI.RefHeight) > 2f)
        {
            cam.targetTexture = null;
            rt.Release();
            Assert.Ignore($"세로 화면을 만들 수 없음 (캔버스 높이 {canvasH:0}) - 그래픽이 있을 때 실행");
        }
        var screens = new (string, Rect)[]
        {
            ("전체 화면", new Rect(0f, 0f, 1f, 1f)),
            ("S23 제스처", Rect.MinMaxRect(0f, 0f, 1f, 1f - 110f / 2340f)),
            ("S23 버튼 내비게이션", Rect.MinMaxRect(0f, 144f / 2340f, 1f, 1f - 110f / 2340f)),
            ("짧은 화면", Rect.MinMaxRect(0f, 0.08f, 1f, 0.92f)),
        };
        Onboarding ob = ui.Onboarding;
        try
        {
            foreach (var (name, area) in screens)
            {
                ui.safeAreaOverride = area;
                ob.Show(true);
                for (int page = 0; page < Onboarding.PageCount; page++)
                {
                    if (page > 0)
                        ob.Next();
                    yield return Wait(1.0f);
                    Canvas.ForceUpdateCanvases();
                    Rect safe = ScreenRect(ui.SafeRoot);
                    var parts = ob.Parts().Where(p => p.Item2.gameObject.activeInHierarchy).ToList();
                    for (int i = 0; i < parts.Count; i++)
                    {
                        Rect a = ScreenRect(parts[i].Item2);
                        float eps = safe.width * 0.002f;
                        Assert.IsTrue(a.yMin >= safe.yMin - eps && a.yMax <= safe.yMax + eps,
                            $"[{name} {page + 1}장] {parts[i].Item1}이(가) 화면 밖으로 나감 {a} / {safe}");
                        for (int j = i + 1; j < parts.Count; j++)
                            Assert.IsFalse(a.Overlaps(ScreenRect(parts[j].Item2)),
                                $"[{name} {page + 1}장] {parts[i].Item1}와 {parts[j].Item1}이(가) 겹침");
                    }
                }
                ob.Finish();
                yield return Wait(0.5f);
            }
        }
        finally
        {
            ui.safeAreaOverride = null;
            cam.targetTexture = null;
            rt.Release();
        }
    }

    [UnityTest]
    public IEnumerator BarButtonsNamesHelpAndConfirmReset()
    {
        yield return Load(true);
        yield return Wait(manager.revealOpenDelay + 0.5f);
        Assert.Greater(ui.BarAlpha, 0.95f, "버튼 줄이 보여야 함");

        Click(ui.NamesButton);
        yield return null;
        Assert.IsFalse(manager.showMarkers, "이름 끄기");
        Assert.AreEqual("이름 켜기", ui.NamesLabel.text);
        Click(ui.NamesButton);
        yield return null;
        Assert.IsTrue(manager.showMarkers);
        Assert.AreEqual("이름 끄기", ui.NamesLabel.text);

        Click(ui.HelpButton);
        yield return Wait(0.5f);
        Assert.IsTrue(ui.HelpOpen);
        Click(ui.HelpClose);
        yield return Wait(0.5f);
        Assert.IsFalse(ui.HelpOpen);
        Assert.IsFalse(manager.InputBlocked);

        // 처음으로 → 아니요: 그대로
        PaintingWorld before = manager.Worlds[0];
        Click(ui.ResetButton);
        yield return Wait(0.5f);
        Assert.IsTrue(ui.ConfirmOpen, "처음으로는 확인 창");
        Assert.IsTrue(manager.InputBlocked);
        Click(ui.ConfirmNo);
        yield return Wait(manager.resetFadeTime + 0.5f);
        Assert.IsFalse(ui.ConfirmOpen);
        Assert.IsTrue(before != null && manager.Worlds.Contains(before), "아니요를 누르면 리셋하지 않음");

        // 처음으로 → 네: 리셋 (미리보기에서는 바로 다시 생김)
        Click(ui.ResetButton);
        yield return Wait(0.5f);
        Click(ui.ConfirmYes);
        yield return Wait(manager.resetFadeTime + 0.6f);
        Assert.IsFalse(ui.ConfirmOpen);
        Assert.IsTrue(before == null, "네를 누르면 리셋");
        Assert.Greater(manager.Worlds.Count, 0);
    }

    [UnityTest]
    public IEnumerator PulledShowsExitAndSoloShowsAllSounds()
    {
        yield return Load(true);
        yield return Wait(manager.revealOpenDelay + manager.openDuration);
        PaintingWorld w = manager.ActiveWorld ?? manager.Worlds[0];
        manager.Pull(w);
        yield return Wait(manager.popDuration + 0.4f);
        Assert.AreEqual(w, manager.PulledWorld);
        Assert.Greater(ui.ExitAlpha, 0.95f, "그림 속에서는 나가기 버튼");
        Assert.Less(ui.BarAlpha, 0.05f, "그림 속에서는 버튼 줄 대신");
        Assert.AreEqual(0f, ui.ChipAlpha, 0.01f);

        manager.Solo(w.Sources[0]);
        yield return Wait(0.5f);
        Assert.Greater(ui.ChipAlpha, 0.95f, "소리 하나만 들을 때 '모든 소리 듣기'");
        CheckLayout("그림 속 + 소리 하나");
        Click(ui.AllSoundsButton);
        yield return Wait(0.5f);
        Assert.IsNull(manager.SoloTarget, "모든 소리 듣기");
        Assert.Less(ui.ChipAlpha, 0.05f);

        Click(ui.ExitButton);
        yield return Wait(manager.popDuration + 0.4f);
        Assert.IsNull(manager.PulledWorld, "그림 밖으로 나가기");
        Assert.IsFalse(w.PullBusy);
        Assert.Greater(ui.BarAlpha, 0.95f, "나오면 버튼 줄이 돌아옴");
    }

    [UnityTest]
    public IEnumerator CoachMarksShowOnceEach()
    {
        yield return Load(true);
        yield return Wait(6f);
        if (ui.CoachTapAlpha < 0.95f)
            LogCoach();
        yield return WaitUntil(() => ui.CoachTapAlpha > 0.95f, 10f, "처음 그림이 나타나면 동그라미 도움 손가락");
        SoundSource target = ui.CoachTarget;
        Assert.IsNotNull(target);
        Assert.IsTrue(target.Appeared);
        Assert.AreEqual(0f, ui.CoachHoldAlpha, 0.01f, "꾹 누르기 안내는 아직");

        manager.Solo(target);
        yield return Wait(0.5f);
        Assert.AreEqual(1, PlayerPrefs.GetInt(AppUI.PrefCoachTap, 0), "한 번 누르면 다시 안 나옴");
        Assert.Less(ui.CoachTapAlpha, 0.05f);
        Assert.Less(ui.CoachHoldAlpha, 0.05f, "소리를 듣는 동안은 꾹 누르기 안내를 띄우지 않음");

        manager.ClearSolo();
        yield return WaitUntil(() => ui.CoachHoldAlpha > 0.95f, 5f, "소리를 하나 들은 뒤 그림 꾹 누르기 안내");
        manager.Pull(manager.ActiveWorld);
        yield return Wait(0.5f);
        Assert.AreEqual(1, PlayerPrefs.GetInt(AppUI.PrefCoachHold, 0));
        Assert.Less(ui.CoachHoldAlpha, 0.05f);
        manager.ExitPull();
        yield return Wait(manager.popDuration + 0.5f);
        Assert.Less(ui.CoachTapAlpha + ui.CoachHoldAlpha, 0.05f, "둘 다 끝나면 다시 안 나옴");
    }

    [UnityTest]
    public IEnumerator SearchShowsFinderThenSnapsToPainting()
    {
        yield return Load(true);
        yield return Wait(manager.revealOpenDelay);
        foreach (PaintingWorld w in manager.Worlds)
            w.Vanish();
        ui.forceSearchTip = true;
        yield return Wait(0.8f);
        Assert.IsTrue(manager.Searching);
        Assert.Greater(ui.FinderAlpha, 0.95f, "찾는 중에는 네모 틀");
        Assert.Greater(ui.SearchTipAlpha, 0.95f, "오래 못 찾으면 좌우로 흔드는 폰");
        Assert.IsFalse(ui.ResetButton.interactable, "찾는 중에는 처음으로를 쓸 수 없음 (흐리게)");
        Assert.IsTrue(ui.HelpButton.interactable, "도움말은 언제나");
        CheckLayout("찾기");

        PaintingWorld first = manager.Worlds[0];
        first.Reappear(first.transform.position, first.transform.rotation, first.Size);
        yield return Wait(0.2f);
        Assert.Greater(ui.FinderAlpha, 0.5f, "찾은 순간: 틀이 그림 테두리로 붙는 중");
        yield return Wait(1f);
        Assert.Less(ui.FinderAlpha, 0.01f, "붙은 뒤 사라짐");
        Assert.Less(ui.SearchTipAlpha, 0.05f);
        Assert.IsTrue(ui.ResetButton.interactable);
    }

    void LogCoach()
    {
        Camera cam = Camera.main;
        var sb = new System.Text.StringBuilder($"[HP 진단] screen {Screen.width}x{Screen.height} cam {(cam != null ? cam.pixelWidth + "x" + cam.pixelHeight : "null")} searching {manager.Searching} busy {ui.Busy} solo {manager.SoloTarget} active {(manager.ActiveWorld != null ? manager.ActiveWorld.imageName : "null")} prefTap {PlayerPrefs.GetInt(AppUI.PrefCoachTap, 0)}\n");
        PaintingWorld w = manager.ActiveWorld != null ? manager.ActiveWorld : manager.Worlds[0];
        foreach (SoundSource s in w.Sources)
            sb.Append($"  {s.Data.id} appeared {s.Appeared} vp {cam.WorldToViewportPoint(s.transform.position)}\n");
        Debug.Log(sb.ToString());
    }

    // ---------- 전 연령 기준 ----------

    static readonly Regex SizeTag = new Regex(@"<size=(\d+)%>");

    void CheckLayout(string state)
    {
        Rect canvas = ((RectTransform)ui.transform).rect;
        foreach (TMP_Text t in ui.GetComponentsInChildren<TMP_Text>(false))
        {
            if (string.IsNullOrEmpty(t.text) || t.alpha <= 0f)
                continue;
            float smallest = t.fontSize;
            foreach (Match m in SizeTag.Matches(t.text))
                smallest = Mathf.Min(smallest, t.fontSize * int.Parse(m.Groups[1].Value) / 100f);
            Assert.GreaterOrEqual(smallest, 15f - 1e-3f, $"[{state}] 글자가 작음: '{t.text}' ({smallest:0.0})");
        }
        foreach (Button b in ui.GetComponentsInChildren<Button>(false))
        {
            if (b.name == "Dim")
                continue;       // 창 바깥 어두운 곳 (전체 화면)
            Rect r = ((RectTransform)b.transform).rect;
            Assert.GreaterOrEqual(Mathf.Min(r.height, r.width), 64f - 1e-3f, $"[{state}] 누르는 곳이 작음: {b.name} {r.size}");
        }
        var cards = new List<(string, RectTransform)>();
        void Add(string n, RectTransform rt) { if (rt.gameObject.activeInHierarchy) cards.Add((n, rt)); }
        Add("제목", ui.TitleCard);
        Add("안내", ui.HintCard);
        if (ui.BarAlpha > 0.5f) Add("버튼 줄", ui.Bar);
        if (ui.ExitAlpha > 0.5f) Add("나가기", ui.ExitRect);
        if (ui.ChipAlpha > 0.5f) Add("모든 소리", ui.Chip);
        Rect safe = ScreenRect(ui.SafeRoot);
        for (int i = 0; i < cards.Count; i++)
        {
            Rect a = ScreenRect(cards[i].Item2);
            float eps = safe.width * 0.002f;
            bool inside = a.xMin >= safe.xMin - eps && a.xMax <= safe.xMax + eps && a.yMin >= safe.yMin - eps && a.yMax <= safe.yMax + eps;
            Assert.IsTrue(inside, $"[{state}] {cards[i].Item1}이(가) 화면 밖으로 나감 {a} / {safe}");
            for (int j = i + 1; j < cards.Count; j++)
                Assert.IsFalse(a.Overlaps(ScreenRect(cards[j].Item2)), $"[{state}] {cards[i].Item1}와 {cards[j].Item1}이(가) 겹침");
        }
    }

    static Rect ScreenRect(RectTransform rt)
    {
        var c = new Vector3[4];
        rt.GetWorldCorners(c);
        return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
    }

    // ---------- 화면 캡처 (그래픽이 있을 때만: -nographics 없이 실행) ----------

    [UnityTest, Timeout(240000)]
    public IEnumerator CaptureEveryScreen()
    {
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
        {
            Assert.Ignore("그래픽 장치 없음 (-nographics): 화면 캡처 생략");
            yield break;
        }
        yield return Load(false);
        Camera cam = Camera.main;
        var rt = new RenderTexture(1080, 2340, 24);
        cam.targetTexture = rt;
        ui.RenderTo(cam);
        ui.safeAreaOverride = Rect.MinMaxRect(0f, 0f, 1f, 1f - 110f / 2340f);   // S23 상태 표시줄만큼 위를 비움 (실기기와 같게)
        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Builds/ui_snapshots"));
        Directory.CreateDirectory(dir);

        ui.Onboarding.Show(true);
        yield return Wait(4.0f);
        yield return Snap(rt, dir, "01_onboarding_point");
        ui.Onboarding.Next();
        yield return Wait(3.4f);
        yield return Snap(rt, dir, "02_onboarding_tap");
        ui.Onboarding.Next();
        yield return Wait(4.4f);
        yield return Snap(rt, dir, "03_onboarding_hold");
        ui.Onboarding.Next();
        yield return Wait(1.4f);
        yield return Snap(rt, dir, "04_onboarding_earphones");
        ui.Onboarding.Finish();
        yield return Wait(0.6f);

        foreach (PaintingWorld w in manager.Worlds)
            w.Vanish();
        ui.forceSearchTip = true;
        yield return Wait(1.2f);
        yield return Snap(rt, dir, "05_search");
        CheckLayout("찾기");
        foreach (PaintingWorld w in manager.Worlds)
            w.Reappear(w.transform.position, w.transform.rotation, w.Size);
        yield return Wait(0.18f);
        yield return Snap(rt, dir, "06a_found");
        Debug.Log($"[HP 진단] 찾은 직후 searching {manager.Searching} finder {ui.FinderAlpha:0.00} tip {ui.SearchTipAlpha:0.00}");
        yield return WaitUntil(() => ui.CoachTapAlpha > 0.95f, 10f, "도움 손가락");
        yield return Wait(0.6f);
        yield return Snap(rt, dir, "06b_view_coach");
        Debug.Log($"[HP 진단] 감상 searching {manager.Searching} finder {ui.FinderAlpha:0.00} coach {ui.CoachTapAlpha:0.00}");
        CheckLayout("감상");

        PaintingWorld pw = manager.ActiveWorld ?? manager.Worlds[0];
        manager.Pull(pw);
        yield return Wait(manager.popDuration + 0.4f);
        manager.Solo(pw.Sources[0]);
        yield return Wait(0.7f);
        yield return Snap(rt, dir, "07_pulled_solo");
        CheckLayout("그림 속");
        manager.ExitPull();
        yield return Wait(manager.popDuration + 0.4f);

        ui.OpenConfirm();
        yield return Wait(0.5f);
        yield return Snap(rt, dir, "08a_confirm");
        CheckLayout("확인 창");
        ui.CloseConfirm();
        yield return Wait(0.4f);
        ui.OpenHelp();
        yield return Wait(2.4f);
        yield return Snap(rt, dir, "08b_help");
        CheckLayout("도움말");
        Debug.Log("[HP 테스트] 화면 캡처: " + dir);
        cam.targetTexture = null;
    }

    // 배치 모드에서는 WaitForEndOfFrame이 오지 않아(화면을 그리지 않음) 카메라를 직접 그린다
    static IEnumerator Snap(RenderTexture rt, string dir, string name)
    {
        yield return null;
        Canvas.ForceUpdateCanvases();
        Camera.main.Render();
        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
        Object.Destroy(tex);
    }
}
