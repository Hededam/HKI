using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Det man vaelger i lobbyen (scenen Swarm), og som banen (scenen SwarmRuntime)
/// laeser. Statisk, fordi de to scener aldrig er aabne samtidig.
/// </summary>
public static class SwarmSettings
{
    public static readonly string[] Difficulties = { "Let", "Normal", "Sv\u00e6r" };
    public static readonly int[] Lengths = { 5, 10, 0 };          // 0 = uendelig
    public static readonly string[] LengthNames = { "5 b\u00f8lger", "10 b\u00f8lger", "Uendelig" };
    public static readonly string[] Creatures = { "Alle v\u00e6sner", "Uden edderkopper" };
    public static readonly string[] Lights = { "Dag", "Nat" };

    public static int difficulty = 1, length = 0, creatures = 0, light = 1;

    public static bool hasResult, won;
    public static int score, wave, record;

    public static int Waves { get { return Lengths[length]; } }
    public static bool Spiders { get { return creatures == 0; } }
    public static bool Night { get { return light == 1; } }
    public static float Hard(float easy, float normal, float hard)
    {
        return difficulty == 0 ? easy : difficulty == 1 ? normal : hard;
    }

    static string Key { get { return "swarm_rekord_" + difficulty; } }
    public static int Record { get { return PlayerPrefs.GetInt(Key, 0); } }

    /// Gemmer resultatet. Sand hvis det er ny rekord paa den svaerhedsgrad.
    public static bool Save(int points, int waveReached, bool victory)
    {
        hasResult = true;
        won = victory;
        score = points;
        wave = waveReached;
        bool best = points > Record;
        if (best) { PlayerPrefs.SetInt(Key, points); PlayerPrefs.Save(); }
        record = Record;
        return best;
    }
}

/// <summary>Ting som baade lobbyen og banen skal kunne med spilleren.</summary>
public static class SwarmPlayer
{
    // Fjender ligger paa dette lag, saa de aldrig kan skubbe til spilleren
    public const string EnemyLayerName = "ignore-player-col";

    public static int EnemyLayer { get { return Mathf.Max(0, LayerMask.NameToLayer(EnemyLayerName)); } }

    /// Stiller spilleren paa pladsen, med ansigtet samme vej som den. Null = ingen VR-spiller.
    public static CharacterController Place(Transform stand)
    {
        var player = GameObject.FindGameObjectWithTag("Player");
        var cc = player != null ? player.GetComponentInChildren<CharacterController>() : null;
        if (cc == null) return null;

        var body = player.transform;
        cc.enabled = false;
        var cam = Camera.main;
        if (cam != null && cam.transform.IsChildOf(body))
        {
            body.Rotate(0f, stand.eulerAngles.y - cam.transform.eulerAngles.y, 0f, Space.World);
            var delta = stand.position - cam.transform.position;
            body.position += new Vector3(delta.x, 0f, delta.z);
        }
        else body.position = new Vector3(stand.position.x, body.position.y, stand.position.z);
        var p = body.position;
        p.y = stand.position.y + 1.2f;
        body.position = p;
        Physics.SyncTransforms();
        cc.enabled = true;
        return cc;
    }

    /// Skydevaaben rammer kun bestemte lag og kun 25 meter frem. Gaelder ogsaa
    /// vaaben man selv har taget med ind.
    public static void PrepareWeapons()
    {
        foreach (var w in Object.FindObjectsByType<BNG.RaycastWeapon>(FindObjectsSortMode.None))
        {
            w.ValidLayers |= 1 << EnemyLayer;
            w.MaxRange = Mathf.Max(w.MaxRange, 70f);
        }
    }

    /// Det man holder i haenderne, skal med over i den naeste scene. Ting i
    /// hylstrene er allerede boern af riget og foelger selv med.
    public static void KeepHeld(Scene from)
    {
        foreach (var g in Object.FindObjectsByType<BNG.Grabber>(FindObjectsSortMode.None))
        {
            var item = g.HeldGrabbable;
            if (item == null || item.gameObject.scene != from) continue;
            var root = item.transform;
            if (root.parent != null) root.SetParent(null, true);
            item.UpdateOriginalParent(null);
            SceneManager.MoveGameObjectToScene(root.gameObject, g.gameObject.scene);
        }
    }

    /// Samme maade som portalerne skifter scene paa.
    public static bool Travel(Scene from, string to)
    {
        if (SceneManager.sceneCount < 2)
        {
            Debug.LogWarning("[Swarm] Start fra TheBackgroundScene (Tools -> AI -> Swarm -> Proev Swarm nu).");
            return false;
        }
        KeepHeld(from);
        SceneLoaderHede.lastLoadedScene = to;
        SceneManager.UnloadSceneAsync(from);
        SceneManager.LoadScene(to, LoadSceneMode.Additive);
        return true;
    }

    public static void Vibrate(float strength, float seconds)
    {
        var input = BNG.InputBridge.Instance;
        if (input == null) return;
        input.VibrateController(0.2f, strength, seconds, BNG.ControllerHand.Left);
        input.VibrateController(0.2f, strength, seconds, BNG.ControllerHand.Right);
    }

    public static AudioSource Sound(GameObject on, float volume)
    {
        var s = on.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.spatialBlend = 0f;
        s.volume = volume;
        return s;
    }

    /// Et brag: stoej der hurtigt bliver dybere og svagere.
    public static AudioClip Boom(string name, float seconds, float dark)
    {
        const int rate = 44100;
        int n = Mathf.CeilToInt(rate * seconds);
        var data = new float[n];
        var rnd = new System.Random(7);
        float low = 0f;
        for (int i = 0; i < n; i++)
        {
            float k = i / (float)n;
            float white = (float)rnd.NextDouble() * 2f - 1f;
            low += (white - low) * Mathf.Lerp(0.5f, dark, Mathf.Sqrt(k));
            data[i] = Mathf.Clamp(low * 2.2f, -1f, 1f) * (1f - k) * (1f - k);
        }
        var clip = AudioClip.Create(name, n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}

/// <summary>
/// Lyset i Swarm. RenderSettings hoerer til den aktive scene, og det er
/// TheBackgroundScene, saa alt skal saettes tilbage bagefter.
/// </summary>
public class SwarmAmbience
{
    AmbientMode mode;
    Color sky, equator, ground, fogColor;
    float intensity, fogDensity, reflection;
    bool fog;
    FogMode fogMode;
    Material oldSkybox, nightSkybox;
    readonly Dictionary<Light, float> suns = new Dictionary<Light, float>();

    public void Apply(bool night)
    {
        mode = RenderSettings.ambientMode;
        sky = RenderSettings.ambientSkyColor;
        equator = RenderSettings.ambientEquatorColor;
        ground = RenderSettings.ambientGroundColor;
        intensity = RenderSettings.ambientIntensity;
        reflection = RenderSettings.reflectionIntensity;
        fog = RenderSettings.fog;
        fogColor = RenderSettings.fogColor;
        fogMode = RenderSettings.fogMode;
        fogDensity = RenderSettings.fogDensity;

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = night ? new Color(0.17f, 0.21f, 0.34f) : new Color(0.55f, 0.60f, 0.72f);
        RenderSettings.ambientEquatorColor = night ? new Color(0.14f, 0.16f, 0.25f) : new Color(0.45f, 0.45f, 0.50f);
        RenderSettings.ambientGroundColor = night ? new Color(0.09f, 0.09f, 0.13f) : new Color(0.30f, 0.28f, 0.30f);
        if (!night) return;

        RenderSettings.reflectionIntensity = 0.25f;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.03f, 0.04f, 0.08f);
        RenderSettings.fogDensity = 0.012f;
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (l.type != LightType.Directional) continue;
            suns[l] = l.intensity;
            l.intensity *= 0.12f;
        }
        oldSkybox = RenderSettings.skybox;
        if (oldSkybox != null)
        {
            nightSkybox = new Material(oldSkybox);
            if (nightSkybox.HasProperty("_Exposure")) nightSkybox.SetFloat("_Exposure", nightSkybox.GetFloat("_Exposure") * 0.12f);
            RenderSettings.skybox = nightSkybox;
        }
    }

    public void Restore()
    {
        RenderSettings.ambientMode = mode;
        RenderSettings.ambientSkyColor = sky;
        RenderSettings.ambientEquatorColor = equator;
        RenderSettings.ambientGroundColor = ground;
        RenderSettings.ambientIntensity = intensity;
        RenderSettings.reflectionIntensity = reflection;
        RenderSettings.fog = fog;
        RenderSettings.fogColor = fogColor;
        RenderSettings.fogMode = fogMode;
        RenderSettings.fogDensity = fogDensity;
        foreach (var s in suns) if (s.Key != null) s.Key.intensity = s.Value;
        suns.Clear();
        if (nightSkybox != null)
        {
            // Den naeste scene kan allerede have sat sin egen himmel
            if (RenderSettings.skybox == nightSkybox) RenderSettings.skybox = oldSkybox;
            Object.Destroy(nightSkybox);
        }
        DynamicGI.UpdateEnvironment();
    }
}
