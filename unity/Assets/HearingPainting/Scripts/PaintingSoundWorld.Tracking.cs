using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using TMPro;
using Unity.XR.CoreUtils;

// PaintingSoundWorld — 추적 관리 (G39 분할 1/4)
// 그림 인식 → 준비 시간(C1)·크기(C2) → 생성, 사라짐·교체 규칙(C6 규칙 1·2), 앵커(C3).
// 프레임마다 추적 기록(MeasureRecorder)도 여기서 남긴다. 따라가기(C4·C5)는 PaintingWorld.Follow
public partial class PaintingSoundWorld
{
    // 이미지마다 추적 기록: 준비 시간(C1)의 위치·크기, 추적이 새로 시작된 시각(규칙 2), 안 보이는 시간(규칙 1)
    class ImageTrack
    {
        public bool tracking;
        public float trackStart = -1f;
        public float lostTimer;
        public Vector3 lastPos;         // 마지막으로 또렷하게 추적된 위치·폭 (규칙 2를 생성 전에 판단할 때)
        public float lastWidth;
        public readonly List<Pose> poses = new List<Pose>();
        public readonly List<Vector2> sizes = new List<Vector2>();
    }

    readonly Dictionary<string, ImageTrack> tracks = new Dictionary<string, ImageTrack>();
    readonly Dictionary<string, float> firstSeen = new Dictionary<string, float>();
    readonly Dictionary<string, float> appearDelay = new Dictionary<string, float>();

    ARAnchorManager anchorManager;
    readonly HashSet<PaintingWorld> anchorPending = new HashSet<PaintingWorld>();
    readonly Dictionary<PaintingWorld, float> anchorRetryAt = new Dictionary<PaintingWorld, float>();   // 실패 후 다시 시도할 시각
    bool OnDevice => !(Application.isEditor && editorPreview);

    // ---------- 앵커 (C3) ----------

    async void RequestAnchor(PaintingWorld world)
    {
        if (!useAnchors || !stabilize || anchorManager == null || world == null || anchorPending.Contains(world))
            return;
        if (anchorRetryAt.TryGetValue(world, out float retry) && Time.time < retry)
            return;
        anchorPending.Add(world);
        var result = await anchorManager.TryAddAnchorAsync(new Pose(world.transform.position, world.transform.rotation));
        anchorPending.Remove(world);
        bool ok = result.status.IsSuccess() && result.value != null;
        if (world == null || !stabilize)
        {
            if (ok)
                RemoveAnchor(result.value);
            return;
        }
        if (ok)
            world.SetAnchor(result.value);
        else
            anchorRetryAt[world] = Time.time + 2f;      // 공간 추적이 아직 불안정하면 실패함 → 2초 뒤 다시
        recorder.Event("anchor", world.imageName, ok ? "ok" : "fail");
    }

    public void RemoveAnchor(ARAnchor anchor)
    {
        if (anchor == null)
            return;
        if (anchorManager == null || !anchorManager.TryRemoveAnchor(anchor))
            Destroy(anchor.gameObject);
    }

    void UpdateAnchors()
    {
        if (anchorManager == null)
            return;
        foreach (PaintingWorld w in worlds)
        {
            if (!useAnchors || !stabilize)
            {
                if (w.Anchor != null)
                    w.SetAnchor(null);
            }
            else if ((w.Anchor == null && !w.Vanished) || w.NeedsReanchor)
            {
                RequestAnchor(w);
            }
        }
    }

    // ---------- 그림 인식 → 프리팹 생성 (다중 마커 + 다중 프리팹) ----------

    void TrackImages()
    {
        if (imageManager == null)
            return;
        foreach (ARTrackedImage image in imageManager.trackables)
        {
            string imageName = image.referenceImage.name;
            if (!tracks.TryGetValue(imageName, out ImageTrack track))
                tracks[imageName] = track = new ImageTrack();
            if (!firstSeen.ContainsKey(imageName) && image.trackingState != TrackingState.None)
                firstSeen[imageName] = Time.time;            // 측정: 인식 → 등장 시간의 시작

            // 그림이 또렷하게 추적되는 동안만 위치를 갱신한다.
            // 가까이 가서 추적이 끊기면 마지막 위치에 그대로 남는다 (규칙 1에 걸리지 않는 한)
            bool tracking = image.trackingState == TrackingState.Tracking && image.size.x > 0.02f;
            if (tracking != track.tracking)
            {
                if (tracking)
                    track.trackStart = Time.time;           // 규칙 2: 최근에 새로 추적된 그림이 이김
                recorder.Event(tracking ? "track_start" : "track_end", imageName, image.trackingState.ToString());
                track.tracking = tracking;
            }
            PaintingWorld world = worlds.Find(w => w.imageName == imageName);
            recorder.Frame(imageName, image.trackingState.ToString(), image.transform.position, image.size.x, world, world == active, stabilize);

            if (!tracking)
            {
                track.poses.Clear();                          // 준비 시간은 연속으로 안정돼야 함
                track.sizes.Clear();
                if (world != null)
                    CheckLost(world, track);
                continue;
            }
            track.lostTimer = 0f;
            track.lastPos = image.transform.position;
            track.lastWidth = image.size.x;
            everTracked.Add(imageName);

            if (world == null)
            {
                if (!stabilize)
                    SpawnTracked(imageName, image.transform.position, image.transform.rotation, image.size);
                else if (WarmUp(image, track, out Pose pose, out Vector2 size))
                    SpawnTracked(imageName, pose.position, pose.rotation, size);
                else if (replaceRules && track.poses.Count >= earlyReplaceFrames)
                    ReplaceEarly(imageName, track);
            }
            else if (world.Vanished)
            {
                // 사라졌던 그림: 다시 안정적으로 인식되고, 같은 자리에 더 최근 그림이 없을 때만 새 위치에 나타남
                Pose pose = new Pose(image.transform.position, image.transform.rotation);
                Vector2 size = image.size;
                bool ready = !stabilize || WarmUp(image, track, out pose, out size);
                if (ready && !LosesOverlap(world, pose.position, track))
                {
                    world.Reappear(pose.position, pose.rotation, size);
                    recorder.Event("reappear", imageName);
                    ApplyMix();
                }
            }
            else
            {
                world.Follow(image);
            }
        }
        if (replaceRules)
            ApplyOverlapRule();
    }

    // C1 준비 시간 + C2 크기: 위치가 warmupFrames 동안 그림 폭의 warmupTolerance 안에서 안정되면,
    // 그 평균 위치와 크기 중앙값을 돌려줌 (첫 프레임의 튀는 추정값을 쓰지 않음)
    bool WarmUp(ARTrackedImage image, ImageTrack track, out Pose pose, out Vector2 size)
    {
        pose = default;
        size = default;
        List<Pose> poses = track.poses;
        List<Vector2> sizes = track.sizes;
        poses.Add(new Pose(image.transform.position, image.transform.rotation));
        sizes.Add(image.size);
        if (poses.Count > warmupFrames)
        {
            poses.RemoveAt(0);
            sizes.RemoveAt(0);
        }
        if (poses.Count < warmupFrames)
            return false;

        Vector3 mean = Vector3.zero;
        foreach (Pose p in poses)
            mean += p.position;
        mean /= poses.Count;
        float tolerance = warmupTolerance * image.size.x;
        foreach (Pose p in poses)
        {
            if (Vector3.Distance(p.position, mean) > tolerance)
                return false;                                 // 아직 흔들림 → 계속 기다림
        }
        var xs = new List<float>(); var ys = new List<float>();
        foreach (Vector2 s in sizes) { xs.Add(s.x); ys.Add(s.y); }
        xs.Sort(); ys.Sort();
        size = new Vector2(xs[xs.Count / 2], ys[ys.Count / 2]);
        pose = new Pose(mean, poses[poses.Count - 1].rotation);
        poses.Clear();
        sizes.Clear();
        return true;
    }

    // ---------- 사라짐·교체 규칙 (C6) ----------

    // 규칙 1 "보여야 하는데 안 보이면 사라진 것": 그림 네 모서리가 모두 화면 안 + 너무 가깝지 않음 + 정면 쪽에서 보는데도
    // 추적이 안 되는 상태가 lostHold초 이어지면 사라짐. 화면 밖이거나 다가가 본 경우에는 마지막 위치에 그대로 둠
    void CheckLost(PaintingWorld world, ImageTrack track)
    {
        if (!replaceRules || world.Vanished || world.PullBusy || world.Hidden || !ShouldBeVisible(world))
        {
            track.lostTimer = 0f;
            return;
        }
        track.lostTimer += Time.deltaTime;
        if (track.lostTimer >= lostHold)
        {
            track.lostTimer = 0f;
            VanishWorld(world, "lost");
        }
    }

    bool ShouldBeVisible(PaintingWorld world)
    {
        Camera cam = Camera.main;
        if (cam == null)
            return false;
        Vector2 s = world.Size;
        for (int i = 0; i < 4; i++)
        {
            Vector3 corner = world.transform.TransformPoint(new Vector3((i % 2 == 0 ? -0.5f : 0.5f) * s.x, 0f, (i < 2 ? -0.5f : 0.5f) * s.y));
            Vector3 vp = cam.WorldToViewportPoint(corner);
            if (vp.z <= 0f || vp.x < 0f || vp.x > 1f || vp.y < 0f || vp.y > 1f)
                return false;
        }
        Vector3 toCam = cam.transform.position - world.transform.position;
        if (toCam.magnitude < lostMinDistance * s.x)
            return false;
        float angle = Vector3.Angle(world.transform.up, toCam);
        return Mathf.Min(angle, 180f - angle) <= lostMaxAngle;
    }

    // 지금 추적 중이면 추적이 새로 시작된 시각, 아니면 -1 (추적 중인 그림이 항상 이김)
    float Freshness(PaintingWorld w)
    {
        return tracks.TryGetValue(w.imageName, out ImageTrack t) && t.tracking ? t.trackStart : -1f;
    }

    bool Overlaps(PaintingWorld a, Vector3 aPosition, PaintingWorld b)
    {
        float w = Mathf.Max(a.Size.x, b.Size.x);
        return Vector3.Distance(aPosition, b.transform.position) < overlapRatio * w;
    }

    // 규칙 2 "같은 자리면 최근에 나타난 그림이 이김": 보이는 두 그림이 겹치면 오래된 쪽이 사라짐
    void ApplyOverlapRule()
    {
        for (int i = 0; i < worlds.Count; i++)
        {
            PaintingWorld a = worlds[i];
            if (a.Vanished || a.PullBusy)
                continue;
            for (int j = i + 1; j < worlds.Count; j++)
            {
                PaintingWorld b = worlds[j];
                if (b.Vanished || b.PullBusy || !Overlaps(a, a.transform.position, b))
                    continue;
                PaintingWorld loser = Freshness(a) >= Freshness(b) ? b : a;
                VanishWorld(loser, "replaced");
                if (loser == a)
                    break;
            }
        }
    }

    // 사라졌던 그림이 이 위치에 다시 나타나면 규칙 2에서 지는지 (같은 자리에 더 최근 그림이 보이고 있음)
    bool LosesOverlap(PaintingWorld world, Vector3 position, ImageTrack track)
    {
        if (!replaceRules)
            return false;
        foreach (PaintingWorld other in worlds)
        {
            if (other == world || other.Vanished)
                continue;
            if (Overlaps(world, position, other) && (other.PullBusy || Freshness(other) > track.trackStart))
                return true;
        }
        // 아직 생기기 전(준비 시간 중)이지만 같은 자리에서 더 최근에 추적되기 시작한 그림
        foreach (KeyValuePair<string, ImageTrack> kv in tracks)
        {
            ImageTrack t = kv.Value;
            if (kv.Key == world.imageName || !t.tracking || t.trackStart <= track.trackStart)
                continue;
            if (Vector3.Distance(position, t.lastPos) < overlapRatio * Mathf.Max(world.Size.x, t.lastWidth))
                return true;
        }
        return false;
    }

    // 규칙 2를 새 그림이 생기기 전에 적용 (12/04 실기기: 모니터 그림을 바꾸면 이전 그림이 약 3초 뒤에 사라짐).
    // 새 그림이 같은 자리에서 earlyReplaceFrames 프레임 연속 추적되면 준비 시간(C1)을 기다리지 않고 이전 그림을 바로 내림.
    // 첫 프레임 값은 튈 수 있어서(C1의 이유) 몇 프레임은 기다림
    void ReplaceEarly(string imageName, ImageTrack track)
    {
        foreach (PaintingWorld other in worlds)
        {
            if (other.imageName == imageName || other.Vanished || other.PullBusy)
                continue;
            float w = Mathf.Max(other.Size.x, track.lastWidth);
            if (Vector3.Distance(track.lastPos, other.transform.position) < overlapRatio * w && Freshness(other) < track.trackStart)
                VanishWorld(other, "replaced_early");
        }
    }

    void VanishWorld(PaintingWorld world, string reason)
    {
        world.Vanish();
        recorder.Event("vanish", world.imageName, reason);
        if (soloTarget != null && soloTarget.World == world) soloTarget = null;
        if (focusTarget != null && focusTarget.World == world) focusTarget = null;
        if (dragging && dragSource != null && dragSource.World == world) EndDrag(false);
        if (active == world)
        {
            active = null;
            if (titleText != null)
                titleText.text = "";
        }
        ApplyMix();
        RefreshHint();
    }

    // ---------- 그림을 찾는 동안 안내 (12/04) ----------
    // 그림의 실제 크기를 알려 주지 않으므로(모니터마다 다름) ARCore는 그림을 알아본 뒤에도 방의 모양을 익혀
    // 크기·거리를 추정할 때까지 위치를 주지 않는다(paused = Limited). 앱을 처음 켠 직후가 가장 오래 걸리고,
    // 폰을 옆으로 조금씩 움직여 주면 빨라진다 → 그 상태를 알려 줌

    float searchHintAt;
    // 이 세션에서 한 번이라도 위치를 받은 그림. 이런 그림의 Limited는 "화면 밖, 마지막 위치"라서 찾는 중이 아님
    // (소리 세계만 지우는 리셋 뒤에도 남김. AR 세션을 초기화할 때만 비움)
    readonly HashSet<string> everTracked = new HashSet<string>();

    float searchSince = -1f;    // 보이는 그림이 없어진 시각

    void UpdateSearchHint()
    {
        if (VisibleCount() > 0)
        {
            searchSince = -1f;
            return;
        }
        if (searchSince < 0f)
            searchSince = Time.time;
        if (resetting || Time.time < searchHintAt)
            return;
        if (hintRestoreTime > 0f)
        {
            // 그림이 없을 때는 Update가 일찍 끝나 잠깐 띄운 안내(리셋 버튼 짧게 누르기 등)를 되돌리지 못하므로 여기서 처리
            if (Time.time <= hintRestoreTime)
                return;
            hintRestoreTime = 0f;
        }
        searchHintAt = Time.time + 0.5f;
        SetHint(SearchHint());
    }

    string SearchHint()
    {
        if (OnDevice && ARSession.state != ARSessionState.SessionTracking)
            return "주변을 천천히 둘러봐 주세요\n<size=75%>방의 모양을 익히는 중이에요</size>";
        if (OnDevice && imageManager != null)
        {
            foreach (ARTrackedImage image in imageManager.trackables)
            {
                string name = image.referenceImage.name;
                if (image.trackingState == TrackingState.None || worlds.Exists(w => w.imageName == name)
                    || (image.trackingState == TrackingState.Limited && everTracked.Contains(name)))
                    continue;
                // 알아봤지만 아직 위치를 못 받았거나(Limited), 받았는데 준비 시간(C1) 중
                return "그림을 찾았어요\n<size=75%>폰을 좌우로 움직이면 빨리 잡혀요</size>";
            }
        }
        // 실기기: 크기를 추정하는 동안(paused)은 ARCore가 그림을 알려 주지 않아 위 안내가 안 나옴 → 오래 걸리면 방법을 덧붙임
        if (OnDevice && searchSince >= 0f && Time.time - searchSince > searchTipDelay)
            return AimHint + "\n<size=75%>폰을 좌우로 천천히 움직여 보세요</size>";
        return AimHint;
    }

    void SpawnTracked(string imageName, Vector3 position, Quaternion rotation, Vector2 size)
    {
        int before = worlds.Count;
        Spawn(imageName, position, rotation, size);
        if (worlds.Count > before && firstSeen.TryGetValue(imageName, out float t0))
        {
            appearDelay[imageName] = Time.time - t0;
            recorder.Event("spawn", imageName, appearDelay[imageName].ToString("0.000", System.Globalization.CultureInfo.InvariantCulture));
        }
    }
}
