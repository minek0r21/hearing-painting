using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using TMPro;
using Unity.XR.CoreUtils;

// PaintingSoundWorld — 그림 목록·불러오기 (G39 분할 2/4)
// 카탈로그(PaintingCatalog)에서 이미지 이름에 맞는 프리팹을 찾아 생성. 소리 묶음은 PaintingWorld.Setup이 Resources에서 읽음
public partial class PaintingSoundWorld
{
    // 카탈로그가 있으면 그 목록을 쓴다 (비어 있으면 기존 Painting Prefabs 배열 그대로)
    void LoadCatalog()
    {
        if (catalog != null && catalog.paintings.Count > 0)
            paintingPrefabs = catalog.paintings.FindAll(p => p != null).ToArray();

        if (paintingPrefabs == null || paintingPrefabs.Length == 0)
            Debug.LogError("Painting Prefabs가 비어 있음: 그림 프리팹을 넣어야 함");
    }

    void SpawnPreview()
    {
        // 에디터: 카메라 앞에 프리팹 수만큼 가상의 그림을 나란히 놓고 바로 생성
        if (worlds.Count > 0 || failedImages.Count > 0 || paintingPrefabs == null)
            return;
        Camera cam = Camera.main;
        if (cam == null)
            return;

        float total = -previewGap;
        foreach (PaintingWorld prefab in paintingPrefabs)
        {
            if (prefab != null)
                total += prefab.previewSize.x + previewGap;
        }
        float x = -total * 0.5f;
        Quaternion rotation = Quaternion.LookRotation(Vector3.up, -cam.transform.forward);
        foreach (PaintingWorld prefab in paintingPrefabs)
        {
            if (prefab == null)
                continue;
            Vector3 center = cam.transform.position + cam.transform.forward * previewDistance
                           + cam.transform.right * (x + prefab.previewSize.x * 0.5f);
            Spawn(prefab.imageName, center, rotation, prefab.previewSize);
            x += prefab.previewSize.x + previewGap;
        }
    }

    void Spawn(string imageName, Vector3 position, Quaternion rotation, Vector2 size)
    {
        if (failedImages.Contains(imageName))
            return;
        PaintingWorld prefab = PrefabFor(imageName);
        if (prefab == null)
        {
            Debug.LogWarning("'" + imageName + "' 이미지에 맞는 프리팹이 없음 (Painting Prefabs의 Image Name 확인)");
            failedImages.Add(imageName);
            return;
        }

        PaintingWorld world = Instantiate(prefab, position, rotation);
        world.name = "SoundWorld_" + imageName;
        if (!world.Setup(this, size))
        {
            Destroy(world.gameObject);
            failedImages.Add(imageName);
            SetHint("'" + imageName + "'의 AI 결과를 찾지 못했습니다");
            return;
        }
        worlds.Add(world);
        RefreshHint();
    }

    PaintingWorld PrefabFor(string imageName)
    {
        if (paintingPrefabs == null)
            return null;
        foreach (PaintingWorld prefab in paintingPrefabs)
        {
            if (prefab != null && prefab.imageName == imageName)
                return prefab;
        }
        return null;
    }
}
