using UnityEngine;

/// <summary>
/// En roegsky der popper op og forsvinder igen. Brug prefab'en Assets/Prefabs/Roegsky.prefab
/// i feltet SpawnOnDeath paa en BNG.Damageable. Skyen finder selv stoerrelsen paa det, der
/// forsvinder. Alt laves i koden, saa den kraever ingen asset-pakker.
/// </summary>
public class Roegsky : MonoBehaviour
{
    [Tooltip("Bredde, hoejde og dybde i meter, hvis det der forsvinder ikke kan findes")]
    public Vector3 stoerrelse = new Vector3(1.2f, 0.8f, 0.1f);
    public Color farve = new Color(0.85f, 0.85f, 0.88f, 0.75f);
    [Range(0f, 1f)] public float lydstyrke = 0.35f;

    static Material smoke;
    static AudioClip puff;

    // Start koerer i samme frame som SpawnOnDeath. Det ramte objekt findes stadig, og pladsen er sat.
    void Start()
    {
        var size = stoerrelse;
        foreach (var d in FindObjectsByType<BNG.Damageable>(FindObjectsSortMode.None))
        {
            if ((d.transform.position - transform.position).sqrMagnitude > 0.0001f) continue;
            var box = d.GetComponent<BoxCollider>();
            if (box == null) continue;
            size = Vector3.Scale(box.size, d.transform.lossyScale);
            break;
        }
        size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
        float big = Mathf.Clamp(Mathf.Max(size.x, Mathf.Max(size.y, size.z)), 0.1f, 6f);

        var go = new GameObject("Roeg");
        go.SetActive(false);   // ellers starter den med standardtal
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 0.3f;
        main.maxParticles = 60;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.35f);
        main.startSize = new ParticleSystem.MinMaxCurve(big * 0.25f, big * 0.5f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = farve;
        main.gravityModifier = -0.02f;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)36) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(size.x * 0.85f, size.y * 0.85f, Mathf.Max(0.05f, size.z));
        shape.randomDirectionAmount = 1f;

        var grow = ps.sizeOverLifetime;
        grow.enabled = true;
        grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.45f, 1f, 1.3f));
        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                     new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.06f), new GradientAlphaKey(0.6f, 0.45f), new GradientAlphaKey(0f, 1f) });
        var color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = new ParticleSystem.MinMaxGradient(fade);
        var spin = ps.rotationOverLifetime;
        spin.enabled = true;
        spin.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);

        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = Smoke();
        go.SetActive(true);
        ps.Play();

        if (puff == null) puff = SwarmPlayer.Boom("Puf", 0.5f, 0.04f);
        var sound = SwarmPlayer.Sound(gameObject, lydstyrke);
        sound.spatialBlend = 1f;
        sound.minDistance = 1.5f;
        sound.PlayOneShot(puff);

        Destroy(gameObject, 3f);
    }

    static Material Smoke()
    {
        if (smoke != null) return smoke;
        const int n = 64;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                float soft = Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v));
                float lumps = 0.55f + 0.45f * Mathf.PerlinNoise(x * 0.11f + 3f, y * 0.11f + 7f);
                float light = 0.82f + 0.18f * Mathf.PerlinNoise(x * 0.16f + 20f, y * 0.16f);
                tex.SetPixel(x, y, new Color(light, light, light, Mathf.SmoothStep(0f, 1f, soft * 1.4f) * lumps));
            }
        tex.Apply();

        smoke = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        smoke.SetTexture("_BaseMap", tex);
        smoke.SetFloat("_Surface", 1f);
        smoke.SetFloat("_Blend", 0f);
        smoke.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        smoke.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        smoke.SetFloat("_ZWrite", 0f);
        smoke.SetOverrideTag("RenderType", "Transparent");
        smoke.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        smoke.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        return smoke;
    }
}
