using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// 폰 없이 에디터 미리보기로 앱 장면 전체를 돌려 보는 확인 (Play 모드 테스트).
//   Unity Test Runner 창(Window → General → Test Runner → PlayMode)에서 Run All, 또는 명령줄:
//   Unity.exe -batchmode -projectPath <AR_Midterm> -runTests -testPlatform PlayMode -testResults results.xml
// 오류 로그나 예외가 하나라도 나오면 실패한다 (Test Framework 기본 동작).
// 실기기에서만 확인되는 것(추적·앵커·규칙 1·2의 실제 동작)은 여기서 보지 않는다 → pipeline/ar_measure.py
public class AppSmokeTest
{
    const string ScenePath = "Assets/HearingPainting/HearingPainting.unity";

    PaintingSoundWorld manager;

    IEnumerator LoadScene()
    {
#if UNITY_EDITOR
        yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
        yield return null;
        Assert.Ignore("에디터에서만 실행");
#endif
        manager = Object.FindFirstObjectByType<PaintingSoundWorld>();
        Assert.IsNotNull(manager, "장면에 PaintingSoundWorld가 없음");
        Assert.IsTrue(manager.editorPreview, "에디터 미리보기가 꺼져 있음");
        // 카탈로그의 그림이 모두 생길 때까지 (미리보기는 첫 프레임에 한꺼번에 생성)
        float t = 0f;
        while (manager.Worlds.Count == 0 && t < 10f)
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    [UnityTest]
    public IEnumerator EveryPaintingSpawnsWithSounds()
    {
        yield return LoadScene();
        int expected = manager.catalog != null && manager.catalog.paintings.Count > 0
            ? manager.catalog.paintings.Count(p => p != null)
            : manager.paintingPrefabs.Length;
        Assert.AreEqual(expected, manager.Worlds.Count, "카탈로그의 그림이 모두 생기지 않음");
        Debug.Log($"[HP 테스트] 그림 {manager.Worlds.Count}장: " + string.Join(", ", manager.Worlds.Select(w => $"{w.imageName}({w.Sources.Count})")));

        // 등장 연출(스캔 → 창문 열림 → 소리원 등장)이 끝날 때까지
        yield return new WaitForSeconds(manager.revealOpenDelay + manager.openDuration + 2.5f);

        foreach (PaintingWorld w in manager.Worlds)
        {
            Assert.IsNotNull(w.Scene, w.imageName + ": scene.json 못 읽음");
            Assert.Greater(w.Sources.Count, 0, w.imageName + ": 소리원 없음");
            Assert.AreEqual(w.Scene.sources.Length, w.Sources.Count, w.imageName + ": 소리원 수가 scene.json과 다름");
            foreach (SoundSource s in w.Sources)
            {
                Assert.IsTrue(s.HasClip, $"{w.imageName}/{s.Data.id}: 소리 파일({s.Data.file}) 못 읽음");
                Assert.IsFalse(float.IsNaN(s.transform.position.x), $"{w.imageName}/{s.Data.id}: 위치가 NaN");
            }
            Assert.IsNotNull(w.GetComponentInChildren<DepthWindow>(), w.imageName + ": 입체 창문(깊이 지도) 없음");
            Assert.AreEqual(1f, w.Presence, 1e-3, w.imageName + ": 보이지 않음");
        }
    }

    [UnityTest]
    public IEnumerator WeatherFollowsSceneEffect()
    {
        yield return LoadScene();
        yield return null;
        foreach (PaintingWorld w in manager.Worlds)
        {
            WeatherEffect.Kind? want = string.IsNullOrEmpty(w.Scene.effect)
                ? (w.Sources.Any(s => s.Data.id == w.rainSourceId) && w.showRain ? WeatherEffect.Kind.Rain : (WeatherEffect.Kind?)null)
                : WeatherEffect.Parse(w.Scene.effect);
            WeatherEffect fx = w.GetComponentInChildren<WeatherEffect>();
            if (want == null)
                Assert.IsNull(fx, w.imageName + ": 날씨 효과가 없어야 함");
            else
            {
                Assert.IsNotNull(fx, $"{w.imageName}: {want} 효과가 없음");
                Assert.AreEqual(want.Value, fx.kind, w.imageName + ": 효과 종류");
            }
        }
        PaintingWorld hunters = manager.Worlds.FirstOrDefault(w => w.imageName == "hunters");
        if (hunters != null)
            Assert.AreEqual(WeatherEffect.Kind.Snow, hunters.GetComponentInChildren<WeatherEffect>().kind, "사냥꾼 그림은 눈 (G36)");
    }

    [UnityTest]
    public IEnumerator MarkersHideAndShow()
    {
        yield return LoadScene();
        yield return new WaitForSeconds(manager.revealOpenDelay + manager.openDuration + 1f);
        manager.ToggleMarkers();
        Assert.IsFalse(manager.showMarkers);
        yield return new WaitForSeconds(1.5f);
        Assert.AreEqual(0, Object.FindObjectsByType<SoundRing>(FindObjectsSortMode.None).Length, "숨기기 중에는 링이 없어야 함");
        foreach (PaintingWorld w in manager.Worlds)
            foreach (SoundSource s in w.Sources)
                Assert.IsFalse(s.GetComponentInChildren<TMPro.TextMeshPro>().enabled, $"{w.imageName}/{s.Data.id}: 라벨이 보임");
        manager.ToggleMarkers();
        yield return new WaitForSeconds(1.5f);
        Assert.Greater(Object.FindObjectsByType<SoundRing>(FindObjectsSortMode.None).Length, 0, "다시 보이기 후 링이 나와야 함");
    }

    [UnityTest]
    public IEnumerator VanishAndReappear()
    {
        yield return LoadScene();
        yield return new WaitForSeconds(manager.revealOpenDelay + manager.openDuration);
        PaintingWorld w = manager.Worlds[0];
        Vector3 at = w.transform.position;
        w.Vanish();
        yield return new WaitForSeconds(manager.vanishFade + 0.3f);
        Assert.AreEqual(0f, w.Presence, 1e-3, "사라진 뒤 Presence 0");
        Assert.IsFalse(w.Shown);
        Assert.IsTrue(w.GetComponentsInChildren<Renderer>().All(r => !r.enabled), "사라진 그림이 그려짐");
        w.Reappear(at + Vector3.right * 0.01f, w.transform.rotation, w.Size);
        yield return new WaitForSeconds(manager.vanishFade + 0.3f);
        Assert.AreEqual(1f, w.Presence, 1e-3, "다시 나타난 뒤 Presence 1");
        Assert.IsTrue(w.Shown);
    }

    [UnityTest]
    public IEnumerator PullOutAndBack()
    {
        yield return LoadScene();
        yield return new WaitForSeconds(manager.revealOpenDelay + manager.openDuration);
        foreach (PaintingWorld w in manager.Worlds)
        {
            w.TogglePull();
            yield return new WaitForSeconds(manager.popDuration + 0.3f);
            Assert.IsTrue(w.Pulled, w.imageName + ": 꺼내지지 않음");
            w.TogglePull();
            yield return new WaitForSeconds(manager.popDuration + 0.3f);
            Assert.IsFalse(w.PullBusy, w.imageName + ": 돌아오지 않음");
        }
    }

    [UnityTest]
    public IEnumerator ResetRebuildsWorlds()
    {
        yield return LoadScene();
        int n = manager.Worlds.Count;
        yield return new WaitForSeconds(1f);
        manager.ResetAll();
        yield return new WaitForSeconds(manager.resetFadeTime + 0.5f);
        Assert.AreEqual(n, manager.Worlds.Count, "리셋 뒤 미리보기 그림이 다시 생겨야 함");
        Assert.AreEqual(n, Object.FindObjectsByType<PaintingWorld>(FindObjectsSortMode.None).Length, "리셋 전 그림이 남아 있음");
    }
}
