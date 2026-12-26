using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>En lyd med variationer, saa den ikke lyder ens hver gang.</summary>
[Serializable]
public class SwarmSound
{
    public AudioClip[] clips = new AudioClip[0];
    [Tooltip("Navn paa en beregnet lyd i SwarmSynth. Bruges kun, naar der ingen filer er")]
    public string synth = "";
    [Range(0f, 1f)] public float volume = 1f;
    [Tooltip("1 = som filen. Under 1 er dybere og stoerre")]
    public float pitch = 1f;

    public bool Empty { get { return clips == null || clips.Length == 0; } }
}

/// <summary>Alt hvad en slags fjende kan sige. Ligger paa SwarmKind.</summary>
[Serializable]
public class SwarmVoice
{
    public SwarmSound step = new SwarmSound(), call = new SwarmSound(), attack = new SwarmSound(),
                      hurt = new SwarmSound(), death = new SwarmSound(), shoot = new SwarmSound();
    [Tooltip("Sekunder mellem skridt. Hoppende modeller foelger selv deres hop")]
    public float stepEvery = 0.3f;
}

/// <summary>
/// Lyden paa banen. Fjender hoeres fra der hvor de er, saa man kan hoere dem
/// komme bagfra. Lydene saettes paa af Tools -> AI -> Swarm -> Saet lyde paa.
/// </summary>
public class SwarmSounds : MonoBehaviour
{
    [Header("Spillet")]
    public SwarmSound wave = new SwarmSound();
    public SwarmSound win = new SwarmSound(), cheer = new SwarmSound(), lose = new SwarmSound(),
                      playerHurt = new SwarmSound(), gift = new SwarmSound();
    [Header("Baggrund")]
    public AudioClip day;
    public AudioClip night;
    [Range(0f, 1f)] public float ambience = 0.9f;

    [Header("Plads")]
    [Tooltip("Saa mange lyde ad gangen. Skridt maa hoejst bruge en tredjedel")]
    public int voices = 27;
    [Tooltip("Inden for denne afstand er en lyd paa fuld styrke")]
    public float near = 4f;

    class Player { public AudioSource source; public bool minor; public float started; }

    readonly List<Player> players = new List<Player>();
    static readonly Dictionary<string, AudioClip> made = new Dictionary<string, AudioClip>();
    AudioSource flat, background;

    void Awake()
    {
        for (int i = 0; i < voices; i++)
        {
            var go = new GameObject("Lyd " + i);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 1f;
            s.dopplerLevel = 0f;
            s.rolloffMode = AudioRolloffMode.Logarithmic;
            s.maxDistance = 60f;
            players.Add(new Player { source = s });
        }
        flat = SwarmPlayer.Sound(gameObject, 1f);
        background = SwarmPlayer.Sound(gameObject, 1f);
    }

    static AudioClip Pick(SwarmSound s)
    {
        if (s == null) return null;
        if (!s.Empty) return s.clips[UnityEngine.Random.Range(0, s.clips.Length)];
        if (string.IsNullOrEmpty(s.synth)) return null;
        AudioClip clip;
        if (made.TryGetValue(s.synth, out clip) && clip != null) return clip;
        var data = SwarmSynth.Make(s.synth);
        if (data == null) return null;
        clip = AudioClip.Create(s.synth, data.Length, 1, SwarmSynth.Rate, false);
        clip.SetData(data, 0);
        made[s.synth] = clip;
        return clip;
    }

    /// Afspiller lyden et sted paa banen. Smaa lyde (skridt) viger for de vigtige.
    public bool At(SwarmSound s, Vector3 where, bool minor, float size)
    {
        var clip = Pick(s);
        if (clip == null) return false;

        Player free = null, oldest = null;
        int busyMinor = 0;
        foreach (var p in players)
        {
            if (!p.source.isPlaying) { if (free == null) free = p; continue; }
            if (p.minor) busyMinor++;
            if (oldest == null || (p.minor && !oldest.minor) || (p.minor == oldest.minor && p.started < oldest.started)) oldest = p;
        }
        if (minor && (free == null || busyMinor >= voices / 3)) return true;
        var use = free ?? oldest;
        if (use == null) return true;
        use.minor = minor;
        use.started = Time.time;
        var a = use.source;
        a.Stop();
        a.transform.position = where;
        a.clip = clip;
        a.volume = s.volume * UnityEngine.Random.Range(0.85f, 1f);
        a.pitch = s.pitch * UnityEngine.Random.Range(0.92f, 1.08f);
        a.minDistance = near * Mathf.Max(1f, size);
        a.Play();
        return true;
    }

    /// Lyde der hoerer til spillet og ikke til et sted
    public bool Here(SwarmSound s)
    {
        var clip = Pick(s);
        if (clip == null) return false;
        flat.PlayOneShot(clip, s.volume);
        return true;
    }

    public void Background(bool isNight)
    {
        var clip = isNight ? night : day;
        if (clip == null) return;
        background.clip = clip;
        background.loop = true;
        background.volume = ambience;
        background.Play();
    }
}
