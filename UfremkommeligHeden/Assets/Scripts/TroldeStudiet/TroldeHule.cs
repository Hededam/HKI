using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// Styrer TroldeHulen bag troldespejlet: moerket, ildfluerne, dryppene, vandmaendene og
/// syngesvampene. Scenen bygges af Assets/Editor/Setup/TroldeHuleBuilder.cs.
/// </summary>
public class TroldeHule : MonoBehaviour
{
    [Serializable]
    public class Syngesvamp
    {
        public Transform sted;
        public Renderer hat;
        public float frekvens = 440f;
        public float hoejde = 1f;
        [NonSerialized] public AudioClip clip;
        [NonSerialized] public Material mat;
        [NonSerialized] public Color glow;
        [NonSerialized] public float light;
        [NonSerialized] public bool near;
    }

    public Transform standPoint;
    public List<Syngesvamp> syngesvampe = new List<Syngesvamp>();
    public List<Transform> svaevere = new List<Transform>();
    public Renderer spejl;
    public Color spejlFarve = new Color(0.35f, 0.15f, 0.9f);

    [Header("Stemning")]
    public Color lysOppe = new Color(0.13f, 0.17f, 0.30f);
    public Color lysMidt = new Color(0.12f, 0.11f, 0.22f);
    public Color lysNede = new Color(0.06f, 0.09f, 0.13f);
    public Color taage = new Color(0.03f, 0.05f, 0.10f);
    [Range(0f, 0.1f)] public float taagensTaethed = 0.03f;
    public int ildfluer = 70;
    [Tooltip("Tiden paa armbaandet staar stille i hulen")]
    public bool stopTiden = true;

    readonly SwarmAmbience ambience = new SwarmAmbience();
    bool lit;
    PlayerXp playerXp;
    AudioSource voice, drops;
    AudioClip drop;
    Material mirrorMat;
    Transform head;
    BNG.Grabber[] hands = new BNG.Grabber[0];
    Vector3[] home;
    float nextDrop, nextLook;
    static Texture2D dot;

    IEnumerator Start()
    {
        voice = SwarmPlayer.Sound(gameObject, 0.35f);
        var g = new GameObject("Dryp");
        g.transform.SetParent(transform, false);
        drops = SwarmPlayer.Sound(g, 0.25f);
        drops.spatialBlend = 1f;
        drops.minDistance = 2f;
        drop = TorusRun.Tone("Dryp", 1500f, 800f, 0.06f);
        if (spejl != null) mirrorMat = spejl.material;
        foreach (var s in syngesvampe)
        {
            s.clip = TorusRun.Tone("Syngesvamp", s.frekvens, s.frekvens, 0.9f);
            if (s.hat == null) continue;
            s.mat = s.hat.material;
            s.glow = s.mat.HasProperty("_EmissionColor") ? s.mat.GetColor("_EmissionColor") : Color.white;
        }
        home = new Vector3[svaevere.Count];
        for (int i = 0; i < home.Length; i++) if (svaevere[i] != null) home[i] = svaevere[i].position;
        Fireflies();

        // Vent til den forrige scene er helt vaek
        yield return null;
        yield return null;
        TroldeSpejl.HentFra();
        if (SwarmPlayer.Place(standPoint) == null)
            Debug.LogWarning("[TroldeHulen] Ingen VR-spiller. Brug Tools -> AI -> TroldeHulen -> Proev nu.");
        playerXp = FindAnyObjectByType<PlayerXp>();
        ambience.Apply(true);
        lit = true;
        RenderSettings.ambientSkyColor = lysOppe;
        RenderSettings.ambientEquatorColor = lysMidt;
        RenderSettings.ambientGroundColor = lysNede;
        RenderSettings.fogColor = taage;
        RenderSettings.fogDensity = taagensTaethed;
        nextDrop = Time.time + 2f;
    }

    void OnDestroy()
    {
        if (lit) ambience.Restore();
        if (mirrorMat != null) Destroy(mirrorMat);
        foreach (var s in syngesvampe) if (s.mat != null) Destroy(s.mat);
    }

    void Update()
    {
        if (stopTiden && playerXp != null) playerXp.PlayTimeLeft += Time.deltaTime;
        if (mirrorMat != null)
            mirrorMat.SetColor("_EmissionColor", spejlFarve * (0.55f + 0.3f * Mathf.Sin(Time.time * 0.9f) + 0.15f * Mathf.Sin(Time.time * 2.3f)));

        for (int i = 0; i < svaevere.Count && home != null && i < home.Length; i++)
        {
            if (svaevere[i] == null) continue;
            float t = Time.time * 0.25f + i * 2.1f;
            svaevere[i].position = home[i] + new Vector3(Mathf.Sin(t) * 0.9f, Mathf.Sin(t * 1.7f) * 0.35f, Mathf.Cos(t * 0.8f) * 0.7f);
            svaevere[i].Rotate(0f, 5f * Time.deltaTime, 0f, Space.World);
        }

        if (Time.time > nextLook)
        {
            nextLook = Time.time + 2f;
            head = Camera.main != null ? Camera.main.transform : null;
            hands = FindObjectsByType<BNG.Grabber>(FindObjectsSortMode.None);
        }
        foreach (var s in syngesvampe) Sing(s);

        if (lit && Time.time > nextDrop)
        {
            nextDrop = Time.time + Random.Range(1.5f, 5f);
            drops.transform.localPosition = new Vector3(Random.Range(-8f, 8f), 0.5f, Random.Range(-7f, 7f));
            drops.pitch = Random.Range(0.8f, 1.3f);
            drops.PlayOneShot(drop);
        }
    }

    // En svamp synger, naar en haand roerer den, eller man gaar helt hen til den
    void Sing(Syngesvamp s)
    {
        if (s.sted == null) return;
        bool near = head != null && Flat(head.position, s.sted.position) < 0.55f;
        var cap = s.sted.position + Vector3.up * (s.hoejde * 0.85f);
        for (int i = 0; i < hands.Length && !near; i++)
            near = hands[i] != null && (hands[i].transform.position - cap).magnitude < 0.3f + s.hoejde * 0.25f;
        if (near && !s.near)
        {
            voice.PlayOneShot(s.clip);
            s.light = 1f;
        }
        s.near = near;
        if (s.mat == null || (s.light <= 0f && !near)) return;
        s.light = Mathf.MoveTowards(s.light, 0f, Time.deltaTime * 0.9f);
        s.mat.SetColor("_EmissionColor", s.glow * (1f + 4f * s.light));
    }

    static float Flat(Vector3 a, Vector3 b)
    {
        float x = a.x - b.x, z = a.z - b.z;
        return Mathf.Sqrt(x * x + z * z);
    }

    void Fireflies()
    {
        if (ildfluer <= 0) return;
        var go = new GameObject("Ildfluer");
        go.SetActive(false);   // ellers starter den med standardtal
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, 1.9f, 0f);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.prewarm = true;
        main.duration = 8f;
        main.maxParticles = ildfluer;
        main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 9f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.35f), new Color(0.45f, 1f, 0.75f));
        var emission = ps.emission;
        emission.rateOverTime = ildfluer / 7f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(17f, 3.2f, 14f);
        var drift = ps.noise;
        drift.enabled = true;
        drift.strength = 0.35f;
        drift.frequency = 0.3f;
        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                     new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0.3f, 0.5f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
        var color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = new ParticleSystem.MinMaxGradient(fade);

        var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        m.SetTexture("_BaseMap", Dot());
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 2f);
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        m.SetFloat("_ZWrite", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = m;
        go.SetActive(true);
        ps.Play();
    }

    static Texture2D Dot()
    {
        if (dot != null) return dot;
        const int n = 32;
        dot = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                float k = Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v));
                dot.SetPixel(x, y, new Color(1f, 1f, 1f, k * k));
            }
        dot.Apply();
        return dot;
    }
}
