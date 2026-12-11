using UnityEngine;

// 그림 속 날씨가 테두리를 넘어 방 안(폰 쪽)까지 내리는 효과 (결정 G36: scene.json effect = rain / snow).
//   비: 빠르게 떨어지는 빗줄기. 'rain' 소리원이 클수록 굵어짐
//   눈: 천천히 흔들리며 내리는 둥근 눈송이. 바람 소리원(id에 wind)이 있으면 그 소리를 따라 조금 늘고 줆
public class WeatherEffect : MonoBehaviour
{
    public enum Kind { Rain, Snow }

    public Kind kind = Kind.Rain;
    public float baseRate = 350f;       // 초당 입자 수 (비 350, 눈 70 정도)
    public float frontReach = 0.6f;     // 그림 앞으로 얼마나 나오는지 (그림 너비 배)

    ParticleSystem ps;
    SoundSource linked;                 // 입자 양을 따라가게 할 소리원 (없으면 일정)
    float open;
    float visible = 1f;                 // 그림이 사라지는 중이면 0으로 (PaintingWorld.Presence)

    public static Kind? Parse(string effect)
    {
        switch ((effect ?? "").Trim().ToLowerInvariant())
        {
            case "rain": return Kind.Rain;
            case "snow": return Kind.Snow;
            default: return null;
        }
    }

    public void Init(Kind kind, Material lineMaterial, SoundSource linked, float rate)
    {
        this.kind = kind;
        this.linked = linked;
        baseRate = rate;

        ps = gameObject.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;    // 그림을 따라 움직임
        main.maxParticles = kind == Kind.Rain ? 1500 : 900;
        main.startColor = kind == Kind.Rain ? new Color(0.75f, 0.85f, 1f, 0.45f) : new Color(1f, 1f, 1f, 0.85f);

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;

        ParticleSystemRenderer r = GetComponent<ParticleSystemRenderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        if (kind == Kind.Rain)
        {
            r.sharedMaterial = lineMaterial;
            r.renderMode = ParticleSystemRenderMode.Stretch;   // 떨어지는 방향으로 늘린 빗줄기
            r.lengthScale = 3f;
            r.velocityScale = 0.02f;
        }
        else
        {
            r.sharedMaterial = Fx.DotMaterial(lineMaterial);
            r.renderMode = ParticleSystemRenderMode.Billboard;

            // 눈송이가 좌우로 흔들리며 내림
            ParticleSystem.NoiseModule noise = ps.noise;
            noise.enabled = true;
            noise.frequency = 0.6f;
            noise.scrollSpeed = 0.25f;
            noise.damping = true;
            noise.quality = ParticleSystemNoiseQuality.Low;

            // 생길 때·사라질 때 부드럽게
            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
        }
        ps.Play();
    }

    // 그림 윗변에서 아래로 떨어지게 둔다. 뒤로는 그림 깊이만큼, 앞으로는 방 안까지
    public void SetShape(float w, float h, float vSign, float dSign, float depthAmount, float openAmount)
    {
        open = openAmount;
        float back = Mathf.Max(depthAmount, 0.1f) * w;
        float front = frontReach * w;

        // 이 오브젝트의 +z가 그림 아래쪽, +y가 그림 법선이 되도록 돌린다 (파티클은 +z로 나감)
        transform.localRotation = Quaternion.LookRotation(new Vector3(0f, 0f, -vSign), Vector3.up);
        transform.localPosition = new Vector3(0f, dSign * (back - front) * 0.5f, vSign * h * 0.5f);

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.scale = new Vector3(w, back + front, 0.001f);

        ParticleSystem.MainModule main = ps.main;
        if (kind == Kind.Rain)
        {
            float speed = h * 2.5f;
            main.startSpeed = speed;
            main.startLifetime = h / speed;     // 그림 높이만큼 떨어지고 사라짐
            main.startSize = w * 0.004f;
        }
        else
        {
            float speed = h * 0.22f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.7f, speed * 1.3f);
            main.startLifetime = h / speed;
            main.startSize = new ParticleSystem.MinMaxCurve(w * 0.004f, w * 0.010f);
            ParticleSystem.NoiseModule noise = ps.noise;
            noise.strength = w * 0.06f;
        }
    }

    // 그림이 사라지거나(규칙 1·2) 다시 나타날 때 0~1
    public void SetVisible(float amount)
    {
        visible = amount;
    }

    void Update()
    {
        float level = linked != null ? linked.Level : 0.5f;
        ParticleSystem.EmissionModule emission = ps.emission;
        float follow = kind == Kind.Rain ? 0.5f + level : 0.75f + 0.5f * level;
        emission.rateOverTime = baseRate * open * visible * follow;
    }
}
