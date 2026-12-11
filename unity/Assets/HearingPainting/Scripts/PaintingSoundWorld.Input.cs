using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using TMPro;
using Unity.XR.CoreUtils;

// PaintingSoundWorld — 입력 (G39 분할 3/4)
// 탭 = 솔로, 끌기 = 옮기기·섞기·그림 사이 이동, 두 손가락 = 깊이, 길게 누르기 = 그림 꺼내기, 세·네 손가락 탭 = 측정
public partial class PaintingSoundWorld
{
    bool pressActive;
    bool dragging;
    Vector2 pressStart;
    SoundSource pressSource;
    SoundSource dragSource;
    SoundSource mergeCandidate;

    int gestureMaxTouches;              // 세·네 손가락 탭 판정

    float pressTime;
    bool longPressDone;
    PaintingWorld pulledWorld;          // 지금 끌어낸 그림 (없으면 null)
    LineRenderer pressRing;             // 길게 누르는 동안 차오르는 원

    // ---------- 측정 (결정사항 G4): 세 손가락 탭 = 표시 켜기·끄기, 네 손가락 탭 = 안정화 켜기·끄기 ----------

    void HandleMultiFingerTap()
    {
        if (Input.touchCount > 0)
        {
            gestureMaxTouches = Mathf.Max(gestureMaxTouches, Input.touchCount);
            return;
        }
        if (gestureMaxTouches == 3)
        {
            showStats = !showStats;
            if (showStats && recordMeasure)
                recorder.Start("stabilize " + (stabilize ? "on" : "off") + ", anchors " + (useAnchors ? "on" : "off") + ", rules " + (replaceRules ? "on" : "off"));
            else if (!showStats)
                recorder.Stop();
        }
        else if (gestureMaxTouches == 4)
        {
            stabilize = !stabilize;
            foreach (PaintingWorld w in worlds)
                w.ResetStats();
            recorder.Event("stabilize", "", stabilize ? "on" : "off");
            SetHint(stabilize ? "추적 안정화 켬" : "추적 안정화 끔 (비교용)");
            hintRestoreTime = Time.time + 1.5f;
        }
        gestureMaxTouches = 0;
    }

    // ---------- 그림 속 공간 끌어내기 ----------

    void TogglePullAt(Vector2 screenPos)
    {
        if (pulledWorld != null)
            ExitPull();
        else
            Pull(PaintingUnder(screenPos) ?? active);     // 손가락 아래의 그림, 없으면 화면 가운데 그림
    }

    // 그림 밖으로 나가기 (꾹 누르기 또는 아래 [그림 밖으로 나가기] 버튼)
    public void ExitPull()
    {
        if (pulledWorld != null)
        {
            // 돌아가기: 어디를 길게 눌러도 끌어낸 그림이 접힘
            recorder.Event("pull", pulledWorld.imageName, "off");
            pulledWorld.TogglePull();
            pulledWorld = null;
            foreach (PaintingWorld w in worlds)
                if (w.Hidden)
                    w.SetHidden(false);
            ApplyMix();
            RefreshHint();
            Vibrate();
        }
    }

    // 그림 속으로 들어가기 (그림 속 공간 끌어내기)
    public void Pull(PaintingWorld target)
    {
        if (pulledWorld != null || target == null || target.PullBusy || target.Vanished)
            return;

        pulledWorld = target;
        recorder.Event("pull", target.imageName, "on");
        target.TogglePull();
        // 펼친 그림이 옆 그림을 덮으므로 다른 그림은 숨기고 소리를 끈다
        foreach (PaintingWorld w in worlds)
            if (w != target)
                w.SetHidden(true);
        soloTarget = null;
        focusTarget = null;
        active = target;
        ApplyMix();
        RefreshHint();
        Vibrate();
    }

    // 화면 위치 아래에 있는 그림 (그림 면 안쪽일 때만, 숨긴 그림 제외)
    PaintingWorld PaintingUnder(Vector2 screenPos)
    {
        Camera cam = Camera.main;
        if (cam == null)
            return null;
        Ray ray = cam.ScreenPointToRay(screenPos);
        PaintingWorld found = null;
        float best = float.MaxValue;
        foreach (PaintingWorld w in worlds)
        {
            if (!w.Shown || w.Vanished)
                continue;
            if (w.RayToUV(ray, w.transform.position, out Vector2 uv, out float d)
                && uv.x >= 0f && uv.x <= 1f && uv.y >= 0f && uv.y <= 1f && d < best)
            {
                found = w;
                best = d;
            }
        }
        return found;
    }

    // 길게 누르는 동안 손가락 위치에 차오르는 원 (0.25초 뒤부터 보임)
    void UpdatePressRing(Vector2 screenPos, float held)
    {
        Camera cam = Camera.main;
        float progress = (held - 0.25f) / Mathf.Max(longPressTime - 0.25f, 0.01f);
        if (cam == null || progress <= 0f || longPressDone)
        {
            pressRing.enabled = false;
            return;
        }
        progress = Mathf.Clamp01(progress);
        const float distance = 0.3f;
        const float radius = 0.025f;
        Vector3 center = cam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, distance));
        int count = Mathf.Max(2, Mathf.CeilToInt(48 * progress) + 1);
        pressRing.positionCount = count;
        for (int i = 0; i < count; i++)
        {
            float a = Mathf.PI * 0.5f - (i / 48f) * Mathf.PI * 2f;     // 12시 방향부터 시계 방향
            pressRing.SetPosition(i, center + (cam.transform.right * Mathf.Cos(a) + cam.transform.up * Mathf.Sin(a)) * radius);
        }
        pressRing.widthMultiplier = 0.003f;
        pressRing.enabled = true;
    }

    // ---------- 조작: 탭·끌기·핀치 ----------

    void CancelPointer()
    {
        if (dragging)
            EndDrag(false);
        pressActive = false;
        if (pressRing != null)
            pressRing.enabled = false;
    }

    void HandlePointer()
    {
        // 두 손가락: 탭·끌기를 취소하고 깊이 조절 (세·네 손가락은 측정용 탭이라 핀치하지 않음)
        if (Input.touchCount >= 2 || gestureMaxTouches >= 3)
        {
            if (dragging)
                EndDrag(false);
            pressActive = false;
            pressRing.enabled = false;
            if (Input.touchCount == 2 && gestureMaxTouches <= 2)
                HandlePinch();
            return;
        }
        if (Application.isEditor && Input.mouseScrollDelta.y != 0f)
            ChangeDepthScale(Input.mouseScrollDelta.y * 0.1f);

        if (!ReadPointer(out Vector2 position, out int pointerId, out bool down, out bool up))
            return;

        if (down)
        {
            // 화면 UI를 누른 경우는 무시
            pressActive = !(EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(pointerId));
            pressStart = position;
            dragging = false;
            pressSource = pressActive ? SourceAt(position) : null;
            pressTime = Time.time;
            longPressDone = false;
            return;
        }
        if (!pressActive)
            return;

        if (up)
        {
            pressActive = false;
            pressRing.enabled = false;
            if (longPressDone)
                return;         // 길게 누르기로 이미 처리함 (탭으로 치지 않음)
            if (dragging)
                EndDrag(true);
            else
                Tap(pressSource);
            return;
        }

        // 움직이지 않고 오래 누르고 있으면: 그림 속 공간 끌어내기 / 돌아가기
        if (!dragging && !longPressDone && (position - pressStart).magnitude <= dragThreshold)
        {
            float held = Time.time - pressTime;
            UpdatePressRing(position, held);
            if (held >= longPressTime)
            {
                longPressDone = true;
                pressRing.enabled = false;
                TogglePullAt(pressStart);
                return;
            }
        }
        else
        {
            pressRing.enabled = false;
        }

        // 누른 채 움직임: 일정 거리 이상이면 소리원 끌기 (끌어낸 상태에서는 끌기·섞기를 쓰지 않음)
        if (enableDrag && !dragging && !longPressDone && pulledWorld == null && pressSource != null
            && (position - pressStart).magnitude > dragThreshold)
            BeginDrag(pressSource);
        if (dragging)
            DragSource(dragSource, position);
    }

    bool ReadPointer(out Vector2 position, out int pointerId, out bool down, out bool up)
    {
        position = Vector2.zero;
        pointerId = -1;
        down = false;
        up = false;
        if (Input.touchCount == 1)
        {
            Touch touch = Input.GetTouch(0);
            position = touch.position;
            pointerId = touch.fingerId;
            down = touch.phase == TouchPhase.Began;
            up = touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled;
            return true;
        }
        // 에디터에서는 마우스를 손가락 하나로 취급
        if (Application.isEditor && (Input.GetMouseButton(0) || Input.GetMouseButtonUp(0)))
        {
            position = Input.mousePosition;
            down = Input.GetMouseButtonDown(0);
            up = Input.GetMouseButtonUp(0);
            return true;
        }
        return false;
    }

    SoundSource SourceAt(Vector2 screenPos)
    {
        Camera cam = Camera.main;
        if (cam == null)
            return null;
        // 수업의 ObjectController처럼 레이를 쏴서 맞은 대상을 찾는다 (소리원 콜라이더는 Trigger라 Collide로 지정)
        Ray ray = cam.ScreenPointToRay(screenPos);
        if (Physics.Raycast(ray, out RaycastHit hit, 20f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
            return hit.collider.GetComponent<SoundSource>();
        return null;
    }

    float lastEmptyTapTime = -10f;

    void Tap(SoundSource tapped)
    {
        // 그림 빈 곳을 두 번 빠르게 탭하면 그 그림의 등장 연출 다시 보기 (데모 재촬영용)
        if (tapped == null && pulledWorld == null)
        {
            if (Time.time - lastEmptyTapTime <= doubleTapTime)
            {
                lastEmptyTapTime = -10f;
                PaintingWorld w = PaintingUnder(pressStart);
                if (w != null)
                {
                    w.ReplayReveal();
                    soloTarget = null;
                    focusTarget = null;
                    ApplyMix();
                    RefreshHint();
                    return;
                }
            }
            else
            {
                lastEmptyTapTime = Time.time;
            }
        }
        // 섞인 소리는 짝 전체를 하나로 본다
        if (tapped != null && tapped.Host != null)
            tapped = tapped.Host;
        // 같은 소리원을 다시 누르거나 빈 곳을 누르면 전체 소리로 돌아감
        soloTarget = (tapped == null || tapped == soloTarget) ? null : tapped;
        focusTarget = null;
        ApplyMix();
        RefreshHint();
    }

    void BeginDrag(SoundSource s)
    {
        // 섞인 짝을 끌면 섞여 들어갔던 소리를 빼낸다
        if (s.Host != null)
        {
            s.Separate();
        }
        else if (s.Guest != null)
        {
            SoundSource guest = s.Guest;
            guest.Separate();
            s = guest;
        }

        dragging = true;
        dragSource = s;
        s.SetTrail(true);       // 끄는 동안 빛 꼬리
        mergeCandidate = null;
        soloTarget = null;
        focusTarget = null;
        hintRestoreTime = 0f;
        ApplyMix();
        SetHint("<b>" + s.Data.label + "</b> 옮기는 중");
    }

    void DragSource(SoundSource s, Vector2 screenPos)
    {
        Camera cam = Camera.main;
        if (cam == null)
            return;
        Ray ray = cam.ScreenPointToRay(screenPos);

        // 손가락이 가리키는 그림을 찾는다. 지금 그림은 소리원 깊이의 평면, 다른 그림은 그림 표면으로 판정
        PaintingWorld target = null;
        Vector2 uv = Vector2.zero;
        float best = float.MaxValue;
        foreach (PaintingWorld world in worlds)
        {
            if (world != s.World && (!world.Shown || world.Vanished))
                continue;       // 숨긴·사라진 그림으로는 옮기지 않음
            Vector3 planePoint = world == s.World ? s.transform.position : world.transform.position;
            if (world.RayToUV(ray, planePoint, out Vector2 hitUV, out float distance)
                && hitUV.x >= 0f && hitUV.x <= 1f && hitUV.y >= 0f && hitUV.y <= 1f && distance < best)
            {
                target = world;
                uv = hitUV;
                best = distance;
            }
        }
        if (target == null)
        {
            // 어느 그림도 가리키지 않으면 지금 그림의 가장자리에 붙여 둔다
            target = s.World;
            if (!target.RayToUV(ray, s.transform.position, out uv, out _))
                return;
        }

        if (target != s.World)
        {
            // 옆 그림으로 넘어감: 그 그림의 소리원이 되어 그 그림의 AI 깊이를 따른다
            target.Adopt(s);
            Vibrate();
            if (mergeCandidate == null)
                SetHint("<b>" + s.Data.label + "</b> → " + target.Title);
        }
        s.Data.u = Mathf.Clamp01(uv.x);
        s.Data.v = Mathf.Clamp01(uv.y);
        target.MarkDirty();     // 새 위치의 AI 깊이로 앞뒤도 함께 바뀐다

        UpdateMergeCandidate(s);
    }

    // 끌고 있는 소리원과 닿아 있는(OnTriggerEnter) 소리원 중 가장 가까운 것을 섞을 후보로
    void UpdateMergeCandidate(SoundSource s)
    {
        SoundSource candidate = null;
        if (enableMerge)
        {
            float best = float.MaxValue;
            foreach (SoundSource other in s.Touching)
            {
                if (other == null || !other.IsFree)
                    continue;
                float d = (other.transform.position - s.transform.position).sqrMagnitude;
                if (d < best)
                {
                    candidate = other;
                    best = d;
                }
            }
        }
        if (candidate == mergeCandidate)
            return;

        mergeCandidate = candidate;
        ApplyMix();
        if (candidate != null)
        {
            SetHint("놓으면 <b>" + s.Data.label + "</b>와(과) <b>" + candidate.Data.label + "</b>이(가) 섞여요");
            Vibrate();
        }
        else
        {
            SetHint("<b>" + s.Data.label + "</b> → " + s.World.Title);
        }
    }

    void EndDrag(bool allowMerge)
    {
        SoundSource s = dragSource;
        SoundSource host = mergeCandidate;
        if (s != null)
            s.SetTrail(false);
        dragging = false;
        dragSource = null;
        mergeCandidate = null;

        if (allowMerge && s != null && host != null && s.IsFree && host.IsFree)
        {
            host.World.Adopt(s);
            s.MergeInto(host);
            host.World.MarkDirty();
            // 섞인 소리만 들려준다. 빈 곳을 탭하면 전체로 돌아감
            soloTarget = host;
            Vibrate();
        }
        ApplyMix();
        RefreshHint();
    }

    void HandlePinch()
    {
        // 수업 TouchController와 같은 방식: 이전 두 손가락 거리와 지금 거리를 비교
        Touch t0 = Input.GetTouch(0);
        Touch t1 = Input.GetTouch(1);
        float prev = ((t0.position - t0.deltaPosition) - (t1.position - t1.deltaPosition)).magnitude;
        float now = (t0.position - t1.position).magnitude;
        ChangeDepthScale((now - prev) / Screen.height * 3f);
    }

    void ChangeDepthScale(float delta)
    {
        if (active == null || Mathf.Approximately(delta, 0f))
            return;
        float scale = active.ChangeDepthScale(delta);
        SetHint(active.Title + " 깊이 " + scale.ToString("0.0") + "배");
        hintRestoreTime = Time.time + 1.2f;
    }
}
