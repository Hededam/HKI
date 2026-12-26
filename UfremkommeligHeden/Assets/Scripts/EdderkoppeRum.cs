using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// EdderkoppeLand: en stue hvor man selv skruer op og ned for edderkopperne.
/// Tanken er at oeve sig i smaa skridt, saa brugeren har altid styringen:
///
///   - et panel med op, ned og STOP foelger med rundt og er altid inden for raekkevidde
///   - der sker aldrig noget, uden at man selv trykker
///   - edderkopperne holder den afstand, der staar paa panelet
///   - nye dukker altid op langt vaek, og der er ingen lyd, foer man slaar den til
///   - TID staar stille herinde
///
/// Bygges af Tools -> AI -> EdderkoppeLand -> Byg stuen.
/// </summary>
public class EdderkoppeRum : MonoBehaviour
{
    [Serializable]
    public class Level
    {
        public string text = "";
        public int count = 1;
        [Tooltip("Hvor store de er med ben (meter)")]
        public float smallest = 0.03f, largest = 0.05f;
        [Tooltip("Saa taet kommer de hoejst paa (meter)")]
        public float keepAway = 2f;
        [Tooltip("Maa de kravle op ad vaegge og moebler?")]
        public bool climb;
        [Tooltip("Spaerret inde under glasset paa bordet")]
        public bool underGlass;
        [Tooltip("En enkelt kaempe oveni. 0 = ingen")]
        public float giant;
    }

    [Header("Niveauer. Nummer 0 er altid et tomt rum")]
    public List<Level> levels = new List<Level>();
    [Tooltip("Sekunder paa et nyt niveau, foer man faar XP for det")]
    public float staySeconds = 20f;
    public int xpPerLevel = 10;

    [Header("Rummet")]
    public Vector3 roomMin = new Vector3(-5.2f, -1.02f, -4.6f);
    public Vector3 roomMax = new Vector3(3.65f, 1.4f, 4.45f);
    public Transform standPoint;
    public Transform glass;
    public float glassRadius = 0.055f;
    public List<EdderkoppeKryb> templates = new List<EdderkoppeKryb>();

    [Header("Panelet")]
    public Transform panel;
    public SwarmButton up, down, stop, soundButton;
    public TMP_Text title, info, soundText;

    [Header("Lyd (fra til man selv slaar den til)")]
    public SwarmSounds sounds;
    public SwarmSound step = new SwarmSound();

    readonly List<EdderkoppeKryb> alive = new List<EdderkoppeKryb>();
    readonly Stack<EdderkoppeKryb>[] pool = { new Stack<EdderkoppeKryb>(), new Stack<EdderkoppeKryb>(), new Stack<EdderkoppeKryb>() };
    readonly Dictionary<EdderkoppeKryb, int> kindOf = new Dictionary<EdderkoppeKryb, int>();
    readonly SwarmAmbience ambience = new SwarmAmbience();
    PlayerXp playerXp;
    Transform headset;
    AudioSource chime;
    AudioClip good;
    int level, rewarded;
    float stayed, nextUp;
    bool soundOn, lit, panelMoving;
    string note = "";
    float noteLeft;

    const string Best = "edderkoppe_niveau";

    public int Surfaces { get { return 1 << SwarmPlayer.EnemyLayer; } }
    public bool Climb { get { return level > 0 && levels[level - 1].climb; } }
    public float KeepAway { get { return level > 0 ? levels[level - 1].keepAway : 3f; } }
    public Vector3 Feet
    {
        get
        {
            var p = headset != null ? headset.position : standPoint.position;
            p.y = roomMin.y;
            return p;
        }
    }

    IEnumerator Start()
    {
        up.pressed += () => { if (Time.time >= nextUp) { nextUp = Time.time + 1.5f; Go(level + 1); } };
        down.pressed += () => Go(level - 1);
        stop.pressed += () => Go(0);
        soundButton.pressed += () => { soundOn = !soundOn; Show(); };
        chime = SwarmPlayer.Sound(gameObject, 0.25f);
        good = TorusRun.Tone("Godt klaret", 523f, 784f, 0.6f);
        if (glass != null) glass.gameObject.SetActive(false);
        Show();

        // Vent til den forrige scene er helt vaek
        yield return null;
        yield return null;
        var player = SwarmPlayer.Place(standPoint);
        if (player == null) Debug.LogWarning("[EdderkoppeLand] Ingen VR-spiller. Brug Tools -> AI -> EdderkoppeLand -> Proev nu.");
        headset = Camera.main != null ? Camera.main.transform : null;
        playerXp = FindAnyObjectByType<PlayerXp>();
        ambience.Apply(false);
        lit = true;

        var systems = FindObjectsByType<UnityEngine.EventSystems.EventSystem>(FindObjectsSortMode.None);
        if (systems.Length > 1)
            foreach (var es in systems)
                if (es.gameObject.scene == gameObject.scene) es.gameObject.SetActive(false);
        MovePanel(true, 0f);
    }

    void OnDestroy() { if (lit) ambience.Restore(); }

    // ------------------------------------------------------------------

    void Go(int wanted)
    {
        wanted = Mathf.Clamp(wanted, 0, levels.Count);
        if (wanted == level) return;
        level = wanted;
        stayed = 0f;
        noteLeft = 0f;

        // Alle paa det gamle niveau gaar. Saa er stoerrelserne altid dem, der staar paa panelet
        foreach (var s in alive) s.leaving = true;
        if (glass != null) glass.gameObject.SetActive(level > 0 && levels[level - 1].underGlass);
        if (level > 0)
        {
            var l = levels[level - 1];
            for (int i = 0; i < l.count; i++) Add(UnityEngine.Random.Range(l.smallest, l.largest), l.underGlass);
            if (l.giant > 0f) Add(l.giant, false);
        }
        Show();
    }

    void Add(float size, bool underGlass)
    {
        if (templates.Count == 0) return;
        Vector3 at = Vector3.zero, normal = Vector3.up;
        if (!underGlass && !Spot(size, out at, out normal)) return;

        int kind = Mathf.Min(UnityEngine.Random.Range(0, templates.Count), pool.Length - 1);
        EdderkoppeKryb s;
        if (pool[kind].Count > 0) s = pool[kind].Pop();
        else
        {
            s = Instantiate(templates[kind], transform);
            s.name = "Edderkop";
            kindOf[s] = kind;
        }
        s.Spawn(this, underGlass ? glass.position : at, normal, size);
        if (underGlass) s.Cage(glass.position, Mathf.Max(0.005f, glassRadius - size * 0.5f));
        alive.Add(s);
    }

    /// Et sted langt fra spilleren. Hellere ingen edderkop end en, der dukker op taet paa.
    bool Spot(float size, out Vector3 at, out Vector3 normal)
    {
        float far = Mathf.Max(2.5f, KeepAway + 0.8f);
        for (int i = 0; i < 60; i++)
        {
            var p = new Vector3(UnityEngine.Random.Range(roomMin.x + 0.4f, roomMax.x - 0.4f), roomMax.y,
                                UnityEngine.Random.Range(roomMin.z + 0.4f, roomMax.z - 0.4f));
            var d = p - Feet;
            if (new Vector2(d.x, d.z).magnitude < far) continue;
            RaycastHit hit;
            if (!Physics.Raycast(p, Vector3.down, out hit, roomMax.y - roomMin.y + 0.5f, Surfaces, QueryTriggerInteraction.Ignore)) continue;
            if (hit.normal.y < 0.8f || (!Climb && hit.point.y > roomMin.y + 0.06f)) continue;
            at = hit.point;
            normal = hit.normal;
            return true;
        }
        at = normal = Vector3.up;
        return false;
    }

    /// Den kunne ikke komme vaek fra spilleren. Der kommer en ny et andet sted.
    public void Replace(EdderkoppeKryb s) { StartCoroutine(Later(level, s.Span)); }

    IEnumerator Later(int forLevel, float size)
    {
        yield return new WaitForSeconds(2f);
        if (level == forLevel && level > 0) Add(size, false);
    }

    public Vector3 Inside(Vector3 p, float edge)
    {
        return new Vector3(Mathf.Clamp(p.x, roomMin.x + edge, roomMax.x - edge),
                           Mathf.Min(p.y, roomMax.y),
                           Mathf.Clamp(p.z, roomMin.z + edge, roomMax.z - edge));
    }

    public void Step(Vector3 where, float span)
    {
        if (soundOn && sounds != null) sounds.At(step, where, true, 1f + span * 3f);
    }

    // ------------------------------------------------------------------

    void Update()
    {
        // TID staar stille, saa man kan tage den i sit eget tempo
        if (playerXp != null) playerXp.PlayTimeLeft += Time.deltaTime;

        for (int i = alive.Count - 1; i >= 0; i--)
        {
            var s = alive[i];
            if (s.gameObject.activeSelf) continue;
            alive.RemoveAt(i);
            pool[kindOf[s]].Push(s);
        }

        if (level > 0)
        {
            stayed += Time.deltaTime;
            if (stayed > staySeconds && level > rewarded)
            {
                rewarded = level;
                int xp = xpPerLevel * level;
                if (playerXp != null) playerXp.GainXP(xp);
                if (level > PlayerPrefs.GetInt(Best, 0)) { PlayerPrefs.SetInt(Best, level); PlayerPrefs.Save(); }
                note = "Godt klaret!  +" + xp + " XP";
                noteLeft = 6f;
                chime.PlayOneShot(good);
                Show();
            }
        }
        if (noteLeft > 0f && (noteLeft -= Time.deltaTime) <= 0f) Show();
        MovePanel(false, Time.deltaTime);
    }

    void Show()
    {
        title.text = "Niveau " + level + " af " + levels.Count;
        if (noteLeft > 0f) info.text = note;
        else if (level == 0)
        {
            int best = PlayerPrefs.GetInt(Best, 0);
            info.text = "Ingen edderkopper" + (best > 0 ? "\n<size=75%>Du har klaret niveau " + best + "</size>" : "");
        }
        else
        {
            var l = levels[level - 1];
            info.text = l.text + (l.underGlass ? "" : "\n<size=75%>De holder " + l.keepAway.ToString("0.0").Replace('.', ',') + " m afstand</size>");
        }
        soundText.text = soundOn ? "Lyd: til" : "Lyd: fra";
    }

    /// Panelet staar stille mens man bruger det, og flytter foerst med, naar man gaar.
    void MovePanel(bool now, float dt)
    {
        if (headset == null || panel == null) return;
        var look = headset.forward;
        look.y = 0f;
        look = look.sqrMagnitude < 0.01f ? Vector3.forward : look.normalized;
        var target = headset.position + Quaternion.Euler(0f, -38f, 0f) * look * 0.62f + Vector3.down * 0.42f;
        var d = panel.position - headset.position;
        d.y = 0f;
        float far = d.magnitude;
        if (far > 1.05f || far < 0.25f || Vector3.Angle(d, look) > 100f) panelMoving = true;
        if (now) panel.position = target;
        else if (panelMoving)
        {
            panel.position = Vector3.Lerp(panel.position, target, 1f - Mathf.Exp(-5f * dt));
            if ((panel.position - target).magnitude < 0.05f) panelMoving = false;
        }
        if (now || panelMoving) panel.rotation = Quaternion.LookRotation(panel.position - headset.position);
    }
}
