using UnityEngine;

// 소리원에서 퍼져 나가는 음파 링 하나. 커지면서 옅어지다가 스스로 사라진다.
// 소리 유형마다 모양이 다르다 (R5): 둥근 원 / 물결처럼 일렁이는 원 / 꽃잎처럼 박동하는 원
[RequireComponent(typeof(LineRenderer))]
public class SoundRing : MonoBehaviour
{
    const int Segments = 64;

    // 소리 유형별 링 모양과 리듬 (R5 유형별 표현)
    public struct Style
    {
        public float interval;     // 링을 내보내는 간격 배율 (1 = 기본)
        public float life;         // 링이 퍼지는 시간(초)
        public float size;         // 퍼지는 크기 배율
        public int lobes;          // 둘레의 물결 수 (0 = 둥근 원)
        public float wobble;       // 물결 깊이 (반지름 비율)
        public float spin;         // 물결이 도는 속도 (초당 라디안)
        public bool doubled;       // 짧은 간격으로 두 겹 (탈것의 규칙적인 소리)

        public static Style For(string type, bool enabled)
        {
            var s = new Style { interval = 1f, life = 1.4f, size = 1f };
            if (!enabled)
                return s;
            switch (type)
            {
                case "nature":      // 바람·물·비·불: 느리고 넓게 일렁이는 물결
                    s.interval = 1.3f; s.life = 1.9f; s.size = 1.15f; s.lobes = 5; s.wobble = 0.07f; s.spin = 0.6f;
                    break;
                case "music":       // 음악: 꽃잎처럼 박동, 소리 크기에 더 민감
                    s.interval = 0.85f; s.life = 1.3f; s.lobes = 8; s.wobble = 0.11f; s.spin = 1.4f;
                    break;
                case "vehicle":     // 탈것·기계: 두 겹씩 규칙적으로
                    s.interval = 1.15f; s.life = 1.2f; s.doubled = true;
                    break;
                case "animal":      // 동물: 짧고 빠르게
                    s.interval = 0.7f; s.life = 0.9f; s.size = 0.75f; s.lobes = 3; s.wobble = 0.04f; s.spin = 2.5f;
                    break;
                // people: 둥근 원 그대로 (기본)
            }
            return s;
        }
    }

    LineRenderer line;
    readonly Vector3[] points = new Vector3[Segments];
    Color color;
    float startRadius;
    float endRadius;
    float width;
    float life;
    float age;
    int lobes;
    float wobble;
    float spin;
    float phase;

    public void Init(Material material, Color color, float startRadius, float endRadius, float width, float life,
                     int lobes = 0, float wobble = 0f, float spin = 0f)
    {
        line = GetComponent<LineRenderer>();
        line.sharedMaterial = material;
        line.useWorldSpace = true;
        line.loop = true;
        line.positionCount = Segments;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;

        this.color = color;
        this.startRadius = startRadius;
        this.endRadius = endRadius;
        this.width = width;
        this.life = life;
        this.lobes = lobes;
        this.wobble = wobble;
        this.spin = spin;
        phase = Random.Range(0f, Mathf.PI * 2f);
        Apply(0f);
    }

    void Update()
    {
        age += Time.deltaTime;
        float t = age / life;
        if (t >= 1f)
        {
            Destroy(gameObject);
            return;
        }
        Apply(t);
    }

    void Apply(float t)
    {
        // 처음엔 빠르게 퍼지고 끝으로 갈수록 느려짐
        float eased = 1f - (1f - t) * (1f - t);
        float radius = Mathf.Lerp(startRadius, endRadius, eased);
        float turn = phase + spin * age;
        float depth = wobble * (1f - 0.5f * t);     // 퍼질수록 물결이 잦아듦

        // 카메라를 정면으로 보는 원: 카메라의 오른쪽·위쪽 축으로 원을 그린다
        Camera cam = Camera.main;
        Vector3 right = cam != null ? cam.transform.right : Vector3.right;
        Vector3 up = cam != null ? cam.transform.up : Vector3.up;
        Vector3 center = transform.position;
        for (int i = 0; i < Segments; i++)
        {
            float a = i * Mathf.PI * 2f / Segments;
            float r = lobes > 0 ? radius * (1f + depth * Mathf.Sin(lobes * a + turn)) : radius;
            points[i] = center + (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * r;
        }
        line.SetPositions(points);

        line.widthMultiplier = width * (1f - 0.5f * t);
        Color c = color;
        c.a = color.a * (1f - t);
        line.startColor = c;
        line.endColor = c;
    }
}
