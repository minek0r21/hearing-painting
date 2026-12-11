using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using TMPro;
using Unity.XR.CoreUtils;

// PaintingSoundWorld — 소리 믹스 (G39 분할 4/4)
// 가운데 그림 고르기(집중 모드), 다가가기 강조, 솔로 > 다가가기 > 집중 모드 순서로 소리원 음량·강조를 정함
public partial class PaintingSoundWorld
{
    void UpdateActive()
    {
        Camera cam = Camera.main;
        if (cam == null)
            return;
        PaintingWorld best = null;
        float bestAngle = float.MaxValue;
        float activeAngle = float.MaxValue;
        foreach (PaintingWorld world in worlds)
        {
            if (!world.Shown || world.Vanished)
                continue;
            float angle = Vector3.Angle(cam.transform.forward, world.transform.position - cam.transform.position);
            if (world == active)
                activeAngle = angle;
            if (angle < bestAngle)
            {
                best = world;
                bestAngle = angle;
            }
        }

        if (pulledWorld != null)
        {
            best = pulledWorld;             // 끌어낸 그림이 있으면 그 그림이 항상 대상 (바로 전환)
            pendingActive = null;
            pendingSet = false;
        }
        else
        {
            if (bestAngle > focusMaxAngle)
                best = null;                // 가운데 근처에 그림이 없음 → 모두 원래 크기
            if (best == active)
            {
                pendingActive = null;
                pendingSet = false;
                return;
            }
            // 집중 모드 전환 규칙: 새 그림이 확실히(focusSwitchAngle 이상) 더 가운데이고, 그 상태가 focusSwitchHold초 이어질 때만
            bool clearly = best == null || active == null || activeAngle > focusMaxAngle || bestAngle < activeAngle - focusSwitchAngle;
            if (!clearly)
            {
                pendingActive = null;
                pendingSet = false;
                return;
            }
            if (best != pendingActive || !pendingSet)
            {
                pendingActive = best;
                pendingSet = true;
                pendingTime = Time.time;
            }
            if (Time.time - pendingTime < focusSwitchHold)
                return;
        }
        pendingActive = null;
        pendingSet = false;
        if (best == active)
            return;
        active = best;
        if (titleText != null && active != null && active.Scene != null)
            titleText.text = active.Scene.title + "\n<size=70%>" + active.Scene.artist + " · " + active.Scene.year + "</size>";
        ApplyMix();         // 집중 모드: 가운데 그림이 바뀌면 음량 다시 계산
    }

    PaintingWorld pendingActive;    // 전환 대기 중인 그림 (null = 가운데에 그림 없음 상태로 전환 대기)
    bool pendingSet;
    float pendingTime;

    IEnumerable<SoundSource> AllSources()
    {
        foreach (PaintingWorld world in worlds)
            foreach (SoundSource s in world.Sources)
                yield return s;
    }

    // ---------- 다가가기: 화면 가운데에 두고 가까이 가면 강조 ----------

    void UpdateFocus()
    {
        if (!enableFocus || soloTarget != null || dragging)
        {
            if (focusTarget != null)
                SetFocus(null);
            return;
        }
        Camera cam = Camera.main;
        if (cam == null)
            return;

        SoundSource best = null;
        float bestAngle = float.MaxValue;
        foreach (SoundSource s in AllSources())
        {
            if (s.Host != null || !s.World.Shown || s.World.Vanished)
                continue;   // 섞인 소리는 짝(Host) 기준으로, 숨긴·사라진 그림은 제외
            Vector3 toSource = s.transform.position - cam.transform.position;
            float angle = Vector3.Angle(cam.transform.forward, toSource);
            // 이미 강조 중인 소리원은 조금 더 넉넉하게 봐서 깜빡이지 않게 한다
            bool current = s == focusTarget;
            float maxAngle = current ? focusAngle * 1.5f : focusAngle;
            float maxDistance = (current ? focusDistance * 1.2f : focusDistance) * s.World.Size.x;
            if (angle < maxAngle && toSource.magnitude < maxDistance && angle < bestAngle)
            {
                best = s;
                bestAngle = angle;
            }
        }
        if (best != focusTarget)
            SetFocus(best);
    }

    void SetFocus(SoundSource target)
    {
        focusTarget = target;
        ApplyMix();
        RefreshHint();
        if (target != null)
            Vibrate();
    }

    static SoundSource RootOf(SoundSource s)
    {
        return s != null && s.Host != null ? s.Host : s;
    }

    // 솔로 > 다가가기 > 보통 순서로 소리원마다 음량과 강조를 정한다. 섞인 짝은 함께 움직인다
    void ApplyMix()
    {
        foreach (SoundSource s in AllSources())
        {
            bool inTarget;
            if (s.World.Hidden)
            {
                s.SetMix(0f, false);    // 다른 그림을 끌어낸 동안은 소리를 끈다
                continue;
            }
            if (soloTarget != null)
            {
                inTarget = RootOf(s) == soloTarget;
                s.SetMix(inTarget ? 1f : 0f, inTarget);
            }
            else if (focusTarget != null)
            {
                inTarget = RootOf(s) == focusTarget;
                s.SetMix(inTarget ? 1f : 0.3f, inTarget);
            }
            else
            {
                // 끌고 있는 소리원과 섞을 후보는 강조해서 보여 준다
                // 집중 모드: 그림이 두 장 이상이면 가운데가 아닌 그림의 소리를 줄임 (끌기 중에는 멈춤)
                bool others = focusMode && !dragging && active != null && VisibleCount() >= 2 && s.World != active;
                s.SetMix(others ? focusOthersVolume : 1f, dragging && (s == dragSource || s == mergeCandidate));
            }
        }
    }

    int VisibleCount()
    {
        int n = 0;
        foreach (PaintingWorld w in worlds)
            if (!w.Vanished)
                n++;
        return n;
    }
}
