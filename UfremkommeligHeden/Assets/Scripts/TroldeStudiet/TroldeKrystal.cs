using System.Collections.Generic;
using BNG;
using TMPro;
using UnityEngine;

/// <summary>
/// Soklen med troldekrystallen. Loefter man krystallen op, bliver hele scenen til traadnet, og
/// det breder sig fra soklen og ud. Saetter man den tilbage, kommer de rigtige materialer igen.
/// Kan bruges i alle scener. Saettes op af Tools -> AI -> TroldeHulen -> Saet krystallen ind.
/// </summary>
public class TroldeKrystal : MonoBehaviour
{
    public SnapZone zone;
    [Tooltip("Det materiale alting faar, mens krystallen er vaek. Proev et andet!")]
    public Material skjult;
    [Tooltip("Ting med disse materialer bliver, som de er")]
    public List<Material> beholder = new List<Material>();
    [Tooltip("Hvor hurtigt forandringen breder sig, i meter pr. sekund")]
    public float fart = 9f;

    class Ting
    {
        public Renderer r;
        public Material[] egne;
        public bool skiftet;
        public float langt;
    }

    readonly List<Ting> alle = new List<Ting>();
    readonly HashSet<Renderer> kendt = new HashSet<Renderer>();
    AudioSource voice;
    AudioClip up, down;
    bool seen, on;
    float radius;
    int next;

    void Start()
    {
        voice = SwarmPlayer.Sound(gameObject, 0.4f);
        up = TorusRun.Tone("Krystal op", 160f, 950f, 0.9f);
        down = TorusRun.Tone("Krystal ned", 950f, 160f, 0.9f);
    }

    void Update()
    {
        if (zone == null || skjult == null) return;
        bool home = zone.HeldItem != null;
        seen |= home;              // de foerste billeder er krystallen ikke kommet paa plads endnu
        if (!seen) return;
        if (home == on) Switch(!home);

        if (next >= alle.Count) return;
        radius += fart * Time.deltaTime;
        while (next < alle.Count && alle[next].langt <= radius) Set(alle[next++]);
    }

    void Switch(bool hide)
    {
        on = hide;
        if (hide) Look();
        alle.RemoveAll(t => t.r == null);
        foreach (var t in alle)
        {
            // Store flader taeller baade med deres naermeste punkt og deres midte
            var b = t.r.bounds;
            t.langt = 0.5f * (Mathf.Sqrt(b.SqrDistance(transform.position)) + (b.center - transform.position).magnitude);
        }
        alle.Sort((a, b) => a.langt.CompareTo(b.langt));
        next = 0;
        radius = 0f;
        if (voice != null) voice.PlayOneShot(hide ? up : down);
        SwarmPlayer.Vibrate(0.5f, 0.25f);
    }

    void Set(Ting t)
    {
        if (t.r == null || t.skiftet == on) return;
        if (on)
        {
            t.egne = t.r.sharedMaterials;
            var nye = new Material[t.egne.Length];
            for (int i = 0; i < nye.Length; i++) nye[i] = Keeps(t.egne[i]) ? t.egne[i] : skjult;
            t.r.sharedMaterials = nye;
        }
        else t.r.sharedMaterials = t.egne;
        t.skiftet = on;
    }

    // Finder alt i scenen, ogsaa det eleverne har sat ind siden sidst
    void Look()
    {
        foreach (var root in gameObject.scene.GetRootGameObjects())
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                if (kendt.Contains(r) || r.GetComponentInParent<TMP_Text>(true) != null || ByText(r.transform)) continue;
                kendt.Add(r);
                alle.Add(new Ting { r = r });
            }
    }

    // Skilte skal kunne laeses. Det, der staar lige ved siden af en tekst, faar lov at blive
    static bool ByText(Transform t)
    {
        if (t.parent == null) return false;
        foreach (Transform side in t.parent)
            foreach (Transform inside in side)
                if (inside.GetComponent<TMP_Text>() != null) return true;
        return false;
    }

    bool Keeps(Material m)
    {
        if (m == null) return false;
        foreach (var k in beholder)
            if (k != null && (m == k || m.name == k.name + " (Instance)")) return true;
        return false;
    }
}
