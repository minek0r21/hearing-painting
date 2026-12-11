using System.Collections.Generic;
using UnityEngine;

// 코드로 만드는 효과용 텍스처·재질 (에셋을 따로 만들지 않아도 되게).
// 입자용 재질은 장면의 선 재질(M_SoundLine, URP Particles/Unlit 가산)을 복사해 둥근 점 텍스처만 바꾼다
public static class Fx
{
    static Texture2D softDot;
    static readonly Dictionary<Material, Material> dotMaterials = new Dictionary<Material, Material>();

    // 가운데가 밝고 가장자리로 부드럽게 사라지는 흰 점 (눈송이, 소리 입자)
    public static Texture2D SoftDot
    {
        get
        {
            if (softDot != null)
                return softDot;
            const int size = 64;
            softDot = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "FxSoftDot" };
            var px = new Color32[size * size];
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x + 0.5f - r) * (x + 0.5f - r) + (y + 0.5f - r) * (y + 0.5f - r)) / r;
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a);              // 부드러운 가장자리
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            softDot.SetPixels32(px);
            softDot.Apply(false, true);
            return softDot;
        }
    }

    // baseMaterial(가산 입자 재질)을 복사해 둥근 점 텍스처를 넣은 재질. 같은 원본이면 하나를 함께 쓴다
    public static Material DotMaterial(Material baseMaterial)
    {
        if (baseMaterial == null)
            return null;
        if (dotMaterials.TryGetValue(baseMaterial, out Material m) && m != null)
            return m;
        m = new Material(baseMaterial) { name = baseMaterial.name + "_Dot" };
        if (m.HasProperty("_BaseMap"))
            m.SetTexture("_BaseMap", SoftDot);
        m.mainTexture = SoftDot;
        dotMaterials[baseMaterial] = m;
        return m;
    }
}
