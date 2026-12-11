using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// 12/04 실기기에서 본 두 증상을 폰 없이 재현·확인 (Play 모드 테스트)
//   ① 꺼낸 층의 가장자리가 겹겹이 보임 ② 두 그림의 입체 창문이 서로 붙음
// 원인: 원근 맞춤 기준 거리가 그림 폭 1.5배로 고정 → 그보다 멀리서 보면 정면에서도 층·창문이 그림과 어긋남.
// 고친 뒤: 기준 거리는 그림이 나타날 때·꺼낼 때의 실제 거리(adaptiveEye), 그 사이에는 고정(흔들림 방지),
// 다른 거리·각도에서 테두리 밖으로 나오는 창문은 스텐실 구멍(windowAperture)이 가림.
// 각 확인마다 기준 거리를 고정(예전 방식)했을 때 증상이 실제로 나오는지도 같이 봐서, 테스트가 증상을 잡아내는지 검증한다.
public class ViewAlignmentTest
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
        Assert.IsNotNull(manager);
        float t = 0f;
        while (manager.Worlds.Count == 0 && t < 10f)
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }
        Assert.Greater(manager.Worlds.Count, 0);
        // 등장 연출이 끝나 창문이 다 열릴 때까지
        yield return new WaitForSeconds(manager.revealOpenDelay + manager.openDuration + 0.5f);
    }

    // ---------- 식만 확인 ----------

    [Test]
    public void PopLayersMatchPlateFromViewer()
    {
        const float popScale = 2.5f, popDepth = 0.75f;      // 그림 폭 1 기준, 기본값과 같은 비율
        foreach (float view in new[] { 1.5f, 3f, 6f })
        {
            foreach (float f in new[] { 0f, 0.33f, 0.67f, 1f })
            {
                float s = PaintingSoundWorld.PopLayerScale(f, popScale, popDepth, view, true);
                float apparent = s * view / (view - f * popDepth);   // 배경판(거리 view)과 비교한 겉보기 크기
                Assert.AreEqual(popScale, apparent, 1e-3f, $"보는 거리 {view}, 층 {f}");
            }
        }
        // 예전: 기준 1.5로 고정한 채 3배 거리에서 보면 가장 가까운 층이 배경판보다 33% 작게 보임 (12/04 증상)
        float old = PaintingSoundWorld.PopLayerScale(1f, popScale, popDepth, 1.5f, true) * 3f / (3f - popDepth);
        Assert.Less(old / popScale, 0.9f);
    }

    [Test]
    public void WindowBackProjectsOntoFrame()
    {
        const float w = 1f, h = 0.75f, depth = 0.35f;
        foreach (float eye in new[] { 1.2f, 3f })
        {
            Vector3 back = PaintingSoundWorld.PaintingPoint(1f, 0f, depth, w, h, 1f, -1f, eye);
            Vector3 surface = PaintingSoundWorld.PaintingPoint(1f, 0f, 0f, w, h, 1f, -1f, eye);
            // 그림 정면 eye 거리(+y)에서 본 방향이 같아야 함
            Assert.AreEqual(surface.x / eye, back.x / (eye - back.y), 1e-4f);
            Assert.AreEqual(surface.z / eye, back.z / (eye - back.y), 1e-4f);
        }
    }

    // ---------- 앱 장면에서 확인 ----------

    // 그림이 (다시) 나타날 때 잰 거리에서 보면 창문 뒤쪽이 그림 테두리 안에 들어와야 함
    [UnityTest]
    public IEnumerator WindowFitsFrameFromWhereItAppeared()
    {
        yield return LoadScene();
        PaintingWorld w = manager.Worlds[0];
        foreach (float view in new[] { 3f, 1.2f })
        {
            yield return ViewFrom(w, view);
            yield return Reappear(w);       // 이 위치에서 다시 나타남 → 기준 거리를 여기서 잼
            float over = WindowOverflow(w);
            Debug.Log($"[HP 테스트] {w.imageName} 창문, 폭의 {view}배 거리에서 나타남: 그림 밖으로 {over:P1}");
            Assert.Less(over, 0.01f, $"폭의 {view}배 거리에서 창문이 그림 테두리 밖으로 나옴");
        }

        // 대조: 기준 거리를 고정하면(예전) 멀리서 볼 때 창문이 그림보다 커져 옆 그림 쪽으로 나와야 함
        manager.adaptiveEye = false;
        yield return ViewFrom(w, 3f);
        yield return Reappear(w);
        float oldOver = WindowOverflow(w);
        Debug.Log($"[HP 테스트] 기준 거리 고정(예전), 폭의 3배 거리: 그림 밖으로 {oldOver:P1}");
        Assert.Greater(oldOver, 0.02f, "대조 실패: 예전 방식에서도 증상이 안 보이면 이 테스트가 증상을 못 잡음");
        manager.adaptiveEye = true;
    }

    // 12/04 실기기 "창문 형식의 거리 표현이 안정적이지 않음": 폰이 움직여도 창문 모양은 그대로여야 함
    [UnityTest]
    public IEnumerator WindowShapeStaysStillWhileMoving()
    {
        yield return LoadScene();
        PaintingWorld w = manager.Worlds[0];
        Mesh mesh = w.GetComponentInChildren<DepthWindow>().GetComponent<MeshFilter>().sharedMesh;
        Vector3[] before = mesh.vertices;
        foreach (float view in new[] { 3f, 1.2f, 5f })
        {
            yield return ViewFrom(w, view);
            Vector3[] now = mesh.vertices;
            float moved = before.Zip(now, (a, b) => (a - b).magnitude).Max();
            Assert.Less(moved, 1e-5f, $"폰을 폭의 {view}배 거리로 옮겼더니 창문 모양이 {moved * 1000f:0.00}mm 바뀜");
        }
    }

    // 창문 구멍: 테두리 사각형이 스텐실을 남기고, 창문은 같은 값에서만 그려짐. 그림마다 값이 달라야 옆 그림 구멍으로 안 보임
    [UnityTest]
    public IEnumerator WindowIsClippedToItsFrame()
    {
        yield return LoadScene();
        Assert.IsTrue(manager.windowAperture);
        var refs = new HashSet<int>();
        foreach (PaintingWorld w in manager.Worlds)
        {
            DepthWindow dw = w.GetComponentInChildren<DepthWindow>();
            Assert.IsNotNull(dw.ApertureMask, w.imageName + ": 창문 구멍이 없음 (셰이더를 못 찾았을 수 있음)");
            Assert.IsNotNull(dw.WindowMaterial, w.imageName + ": 창문 재질이 스텐실 재질이 아님");
            Assert.AreSame(dw.WindowMaterial, dw.GetComponent<MeshRenderer>().sharedMaterial);
            Assert.AreEqual((int)UnityEngine.Rendering.CompareFunction.Equal, dw.WindowMaterial.GetInt("_StencilComp"), w.imageName);
            Assert.AreEqual(dw.StencilRef, dw.WindowMaterial.GetInt("_StencilRef"));
            Assert.AreEqual(dw.StencilRef, dw.ApertureMask.GetComponent<MeshRenderer>().sharedMaterial.GetInt("_StencilRef"));
            Assert.IsTrue(refs.Add(dw.StencilRef), w.imageName + ": 다른 그림과 스텐실 값이 같음");
            Assert.IsNotNull(dw.WindowMaterial.GetTexture("_BaseMap"), w.imageName + ": 창문 텍스처가 비었음");

            // 구멍 꼭짓점 = 그림 테두리 꼭짓점
            Vector2 s = w.Size;
            Vector3[] mask = dw.ApertureMask.GetComponent<MeshFilter>().sharedMesh.vertices.Select(dw.ApertureMask.TransformPoint).ToArray();
            foreach (Vector3 c in new[] { -1, 1 }.SelectMany(i => new[] { -1, 1 }.Select(j => w.transform.TransformPoint(new Vector3(i * 0.5f * s.x, 0f, j * 0.5f * s.y)))))
                Assert.Less(mask.Min(m => (m - c).magnitude), 1e-4f, w.imageName + ": 창문 구멍이 그림 테두리와 다름");
        }
    }

    [UnityTest]
    public IEnumerator PulledLayersLineUpFromViewer()
    {
        yield return LoadScene();
        PaintingWorld w = manager.Worlds.FirstOrDefault(x => x.GetComponentInChildren<DepthWindow>() is DepthWindow d && d.LayerCount > 1);
        Assert.IsNotNull(w, "층이 있는 그림이 없음");
        foreach (float view in new[] { 3f, 1.2f })
        {
            yield return ViewFrom(w, view);
            yield return PullOut(w);
            float worst = LayerMismatch(w, view, out bool inFront);
            Debug.Log($"[HP 테스트] {w.imageName} 꺼낸 층, 폭의 {view}배 거리: 배경판과 최대 {worst:P1} 어긋남");
            Assert.IsTrue(inFront, $"폭의 {view}배 거리에서 꺼낸 층이 폰 뒤로 넘어감");
            Assert.Less(worst, 0.01f, $"폭의 {view}배 거리에서 꺼낸 층이 배경판과 어긋남 (가장자리가 겹겹이 보임)");
            DepthWindow dw = w.GetComponentInChildren<DepthWindow>();
            Assert.AreEqual((int)UnityEngine.Rendering.CompareFunction.Always, dw.WindowMaterial.GetInt("_StencilComp"), "꺼낸 동안은 창문을 자르지 않아야 함");
            yield return PullOut(w);    // 다시 누르면 돌아감
            Assert.AreEqual((int)UnityEngine.Rendering.CompareFunction.Equal, dw.WindowMaterial.GetInt("_StencilComp"), "돌아오면 다시 창문 구멍으로 잘라야 함");
        }

        manager.adaptiveEye = false;
        yield return ViewFrom(w, 3f);
        yield return PullOut(w);
        float oldWorst = LayerMismatch(w, 3f, out _);
        Debug.Log($"[HP 테스트] 기준 거리 고정(예전), 폭의 3배 거리: 배경판과 최대 {oldWorst:P1} 어긋남");
        Assert.Greater(oldWorst, 0.05f, "대조 실패: 예전 방식에서도 증상이 안 보이면 이 테스트가 증상을 못 잡음");
        yield return PullOut(w);
        manager.adaptiveEye = true;
    }

    // ---------- 도우미 ----------

    // 그림 정면, 폭의 widths배 거리에 카메라를 두고 기준 거리가 따라올 때까지 기다림
    IEnumerator ViewFrom(PaintingWorld w, float widths)
    {
        Camera cam = Camera.main;
        foreach (Behaviour b in cam.GetComponents<Behaviour>())
            if (b.GetType().Name.Contains("PoseDriver"))
                b.enabled = false;      // 에디터에서 카메라 위치를 덮어쓰지 않게
        cam.transform.position = w.transform.position + w.transform.up * (widths * w.Size.x);
        cam.transform.rotation = Quaternion.LookRotation(-w.transform.up, Vector3.up);
        yield return new WaitForSeconds(0.5f);
    }

    IEnumerator Reappear(PaintingWorld w)
    {
        Vector3 at = w.transform.position;
        Quaternion rot = w.transform.rotation;
        w.Vanish();
        yield return new WaitForSeconds(manager.vanishFade + 0.2f);
        w.Reappear(at, rot, w.Size);
        yield return new WaitForSeconds(manager.vanishFade + 0.2f);
    }

    IEnumerator PullOut(PaintingWorld w)
    {
        w.TogglePull();
        yield return new WaitForSeconds(manager.popDuration + 0.5f);
    }

    static Rect ViewRect(IEnumerable<Vector3> worldPoints)
    {
        Camera cam = Camera.main;
        Vector3[] vp = worldPoints.Select(p => cam.WorldToViewportPoint(p)).ToArray();
        float x0 = vp.Min(p => p.x), x1 = vp.Max(p => p.x), y0 = vp.Min(p => p.y), y1 = vp.Max(p => p.y);
        return Rect.MinMaxRect(x0, y0, x1, y1);
    }

    // 입체 창문 꼭짓점이 그림 테두리 밖으로 나온 최대 거리 (테두리 폭·높이 대비)
    static float WindowOverflow(PaintingWorld w)
    {
        Camera cam = Camera.main;
        Vector2 s = w.Size;
        Rect frame = ViewRect(new[] { -1, 1 }.SelectMany(i => new[] { -1, 1 }.Select(j =>
            w.transform.TransformPoint(new Vector3(i * 0.5f * s.x, 0f, j * 0.5f * s.y)))));
        DepthWindow dw = w.GetComponentInChildren<DepthWindow>();
        Mesh mesh = dw.GetComponent<MeshFilter>().sharedMesh;
        float worst = 0f;
        foreach (Vector3 v in mesh.vertices)
        {
            Vector3 p = cam.WorldToViewportPoint(dw.transform.TransformPoint(v));
            worst = Mathf.Max(worst, (frame.xMin - p.x) / frame.width, (p.x - frame.xMax) / frame.width,
                                     (frame.yMin - p.y) / frame.height, (p.y - frame.yMax) / frame.height);
        }
        return worst;
    }

    // 꺼낸 층마다 화면에 보이는 사각형이 배경판(가장 먼 층)과 얼마나 다른지 (배경판 폭 대비 최대 차이)
    static float LayerMismatch(PaintingWorld w, float widths, out bool inFront)
    {
        DepthWindow dw = w.GetComponentInChildren<DepthWindow>();
        Camera cam = Camera.main;
        var rects = new List<Rect>();
        inFront = true;
        for (int l = 0; l < dw.LayerCount; l++)
        {
            Transform layer = dw.PopLayer(l);
            Vector3[] corners = layer.GetComponent<MeshFilter>().sharedMesh.vertices.Select(layer.TransformPoint).ToArray();
            foreach (Vector3 c in corners)
            {
                float towardViewer = Vector3.Dot(c - w.transform.position, w.transform.up);
                if (towardViewer >= widths * w.Size.x * 0.95f || cam.WorldToViewportPoint(c).z <= cam.nearClipPlane)
                    inFront = false;
            }
            rects.Add(ViewRect(corners));
        }
        int plate = Enumerable.Range(0, dw.LayerCount).OrderBy(dw.PulledFraction).First();
        Rect r0 = rects[plate];
        float worst = 0f;
        foreach (Rect r in rects)
            worst = Mathf.Max(worst, Mathf.Abs(r.xMin - r0.xMin) / r0.width, Mathf.Abs(r.xMax - r0.xMax) / r0.width,
                                     Mathf.Abs(r.yMin - r0.yMin) / r0.height, Mathf.Abs(r.yMax - r0.yMax) / r0.height);
        return worst;
    }
}
