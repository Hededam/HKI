using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Goer elevens parkourbane i JumpingScene spilbar med VR-riget.
///
/// Banen blev lavet til en figur med Rigidbody, og dens scripts venter paa
/// OnCollisionEnter. VR-spilleren er en CharacterController, og den udloeser ikke
/// OnCollisionEnter hos det den rammer. Derfor spoerger dette script selv, hver
/// frame, hvad spilleren staar paa og roerer ved. Elevens bane og scripts er uroerte.
///
///   tag "Kill"                          tilbage til sidste checkpoint
///   Elevator, RisingLavaTrigger         koerer mens man staar paa dem
///   alt andet der bevaeger sig          tager spilleren med
///   Goal                                maal: tid, rekord og XP
///
/// Saettes ind med Tools -> AI -> JumpingScene -> Goer banen spilbar.
/// </summary>
[DefaultExecutionOrder(200)]   // efter platformene har flyttet sig
public class ParkourRun : MonoBehaviour
{
    [Tooltip("Platformen man starter paa")]
    public Transform startPlatform;
    [Tooltip("Platforme der er checkpoints. Raekkefoelgen er ligegyldig, det sidste man roerte gaelder")]
    public List<Transform> checkpoints = new List<Transform>();
    [Tooltip("Maalene i samme raekkefoelge som navne og XP")]
    public List<Goal> goals = new List<Goal>();
    public List<string> goalNames = new List<string>();
    public List<int> goalXp = new List<int>();
    public int recordXp = 25;
    [Tooltip("Sekunders TID for et nyt checkpoint, saa man ikke straffes for at oeve sig")]
    public int checkpointSeconds = 15;
    [Tooltip("Sekunders TID for hvert maal")]
    public List<int> goalSeconds = new List<int> { 60, 120 };

    [Tooltip("Saa mange sekunder i fri luft foer man regnes for faldet ned. Et hop varer under 2")]
    public float fallSeconds = 3f;
    [Tooltip("Under denne hoejde er man altid faldet ned")]
    public float bottom = -20f;
    public float elevatorSpeed = 4f;
    [Tooltip("Hvor hurtigt lavaen stiger (meter pr. sekund)")]
    public float lavaSpeed = 0.35f;
    [Tooltip("Hvor hoejt lavaen stiger over elevatorens start")]
    public float lavaRise = 13f;

    class Lift
    {
        public Transform t;
        public Vector3 bottom, top;
        public float idle = 10f;
        public GameObject lavaPrefab;
        public bool wasOn;
    }

    class Flag { public Transform platform; public Renderer cloth; public bool visited; }

    readonly List<Lift> lifts = new List<Lift>();
    readonly List<Flag> flags = new List<Flag>();
    readonly Collider[] touching = new Collider[48];
    readonly RaycastHit[] below = new RaycastHit[24];

    CharacterController cc;
    Transform body, rig, head;
    BNG.ScreenFader fader;
    PlayerXp playerXp;
    AudioSource sound;
    AudioClip checkClip, dieClip, winClip;
    TMP_Text text;
    Material grey, green;

    Transform ground, checkpoint;
    Vector3 groundPoint, lastWorld;   // samme punkt: set fra platformen og i verden
    GameObject lava;
    float lavaTop;
    float clock, airTime, safeTime, newsTime;
    string news = "";
    int falls;
    bool running, finished, busy;

    IEnumerator Start()
    {
        // SceneStuff flytter spilleren i sin Start. Vent til den er faerdig.
        yield return null;
        yield return null;

        var player = GameObject.FindGameObjectWithTag("Player");
        cc = player != null ? player.GetComponentInChildren<CharacterController>() : null;
        if (cc == null)
        {
            Debug.LogWarning("[Parkour] Ingen VR-spiller. Start fra TheBackgroundScene, og rejs hertil.");
            yield break;
        }
        body = cc.transform;
        rig = body.root;
        head = Camera.main != null ? Camera.main.transform : body;
        fader = head.GetComponent<BNG.ScreenFader>();
        if (fader != null && !fader.isActiveAndEnabled) fader = null;
        playerXp = FindAnyObjectByType<PlayerXp>();

        sound = gameObject.AddComponent<AudioSource>();
        sound.playOnAwake = false;
        sound.spatialBlend = 0f;
        sound.volume = 0.35f;
        checkClip = TorusRun.Tone("Checkpoint", 660f, 990f, 0.2f);
        dieClip = TorusRun.Tone("Av", 160f, 50f, 0.35f);
        winClip = TorusRun.Tone("Maal", 523f, 1046f, 0.7f);

        foreach (var e in FindObjectsByType<Elevator>(FindObjectsSortMode.None))
            AddLift(e.transform, 10f, null);
        foreach (var e in FindObjectsByType<RisingLavaTrigger>(FindObjectsSortMode.None))
            AddLift(e.transform, 3f, e.myPrefab);

        // En platform med fri Rigidbody ville falde ud af sin arm
        foreach (var p in FindObjectsByType<PlayerFlytMed>(FindObjectsSortMode.None)) Hold(p);
        foreach (var p in FindObjectsByType<PlayerOnMovingPlatforms>(FindObjectsSortMode.None)) Hold(p);

        var shader = Shader.Find("Universal Render Pipeline/Lit");
        grey = new Material(shader);
        grey.SetColor("_BaseColor", new Color(0.6f, 0.6f, 0.65f));
        green = new Material(shader);
        green.SetColor("_BaseColor", new Color(0.15f, 0.9f, 0.3f));
        foreach (var c in checkpoints) if (c != null) AddFlag(c);

        text = MakeText();
        checkpoint = startPlatform;
        News("Kan du n\u00e5 toppen?");
    }

    static void Hold(Component p)
    {
        var rb = p.GetComponent<Rigidbody>();
        if (rb != null) rb.isKinematic = true;
    }

    void AddLift(Transform t, float rise, GameObject lavaPrefab)
    {
        lifts.Add(new Lift { t = t, bottom = t.position, top = t.position + Vector3.up * rise, lavaPrefab = lavaPrefab });
    }

    void AddFlag(Transform platform)
    {
        var col = platform.GetComponent<Collider>();
        if (col == null) return;
        var b = col.bounds;
        var corner = new Vector3(b.max.x - 0.15f, b.max.y, b.max.z - 0.15f);
        Part(PrimitiveType.Cylinder, corner + Vector3.up * 0.8f, new Vector3(0.05f, 0.8f, 0.05f), grey);
        var cloth = Part(PrimitiveType.Cube, corner + new Vector3(-0.25f, 1.42f, 0f), new Vector3(0.5f, 0.3f, 0.03f), grey);
        flags.Add(new Flag { platform = platform, cloth = cloth });
    }

    Renderer Part(PrimitiveType shape, Vector3 pos, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(shape);
        go.name = "Checkpoint-flag";
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(transform, true);
        go.transform.position = pos;
        go.transform.localScale = scale;
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        return r;
    }

    TMP_Text MakeText()
    {
        var go = new GameObject("Tid og beskeder");
        go.transform.SetParent(transform, false);
        var t = go.AddComponent<TextMeshPro>();
        t.rectTransform.sizeDelta = new Vector2(4f, 1f);
        t.fontSize = 1f;
        t.alignment = TextAlignmentOptions.Center;
        t.color = Color.white;
        t.outlineWidth = 0.2f;
        t.outlineColor = Color.black;
        return t;
    }

    // ------------------------------------------------------------------

    void LateUpdate()
    {
        if (text == null) return;
        float dt = Time.deltaTime;

        MoveLifts(dt);
        MoveLava(dt);

        if (!busy)
        {
            Carry();
            FindGround();
            safeTime = Mathf.Max(0f, safeTime - dt);
            airTime = ground == null ? airTime + dt : 0f;

            if (ground != null) StandOn(ground);
            if (!busy) Touch();
            if (!busy && (airTime > fallSeconds || body.position.y < bottom)) Die("Av, det var h\u00f8jt");
        }

        if (!running && !finished && !busy && startPlatform != null)
        {
            var d = Feet() - startPlatform.position;
            d.y = 0f;
            if (d.magnitude > 2f) { running = true; clock = 0f; }
        }
        if (running) clock += dt;
        ShowText(dt);
    }

    Vector3 Feet()
    {
        var b = cc.bounds;
        return new Vector3(b.center.x, b.min.y, b.center.z);
    }

    /// Flytter spilleren lige saa meget som det han stod paa, siden sidste frame.
    void Carry()
    {
        if (ground == null) return;
        var delta = ground.TransformPoint(groundPoint) - lastWorld;
        if (delta.sqrMagnitude > 0.0000001f && delta.magnitude < 3f) cc.Move(delta);
    }

    void FindGround()
    {
        var feet = Feet();
        int n = Physics.SphereCastNonAlloc(feet + Vector3.up * 0.5f, 0.18f, Vector3.down, below, 0.47f, ~0, QueryTriggerInteraction.Ignore);
        ground = null;
        float best = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            var h = below[i];
            if (h.collider == null || h.transform.IsChildOf(rig) || h.distance >= best) continue;
            var rb = h.collider.attachedRigidbody;
            if (rb != null && !rb.isKinematic) continue;
            best = h.distance;
            ground = h.collider.transform;
        }
        if (ground == null) return;
        lastWorld = feet;
        groundPoint = ground.InverseTransformPoint(feet);
    }

    void StandOn(Transform t)
    {
        foreach (var l in lifts)
            if (l.t == t) l.idle = 0f;

        if (finished) return;
        foreach (var f in flags)
        {
            if (f.platform != t) continue;
            if (checkpoint != t)
            {
                checkpoint = t;
                sound.PlayOneShot(checkClip);
                if (!f.visited)
                {
                    GiveTime(checkpointSeconds);
                    News("Checkpoint!  +" + checkpointSeconds + " sek. TID");
                }
            }
            f.visited = true;
            f.cloth.sharedMaterial = green;
        }
    }

    void Touch()
    {
        var b = cc.bounds;
        float r = Mathf.Max(0.1f, cc.radius) + 0.06f;
        var low = new Vector3(b.center.x, b.min.y + r - 0.08f, b.center.z);
        var high = new Vector3(b.center.x, Mathf.Max(b.max.y - r, low.y + 0.01f), b.center.z);
        int n = Physics.OverlapCapsuleNonAlloc(low, high, r, touching, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < n; i++)
        {
            var c = touching[i];
            if (c.transform.IsChildOf(rig)) continue;
            if (c.CompareTag("Kill"))
            {
                if (safeTime <= 0f) Die("Av! Lava");
                return;
            }
            var goal = c.GetComponent<Goal>();
            if (goal != null && !finished) { Win(goal); return; }
        }
    }

    // ------------------------------------------------------------------
    // Elevatorer og lava

    void MoveLifts(float dt)
    {
        foreach (var l in lifts)
        {
            if (l.t == null) continue;
            l.idle += dt;
            bool on = l.idle < 0.3f;
            if (on && !l.wasOn && l.lavaPrefab != null && lava == null) StartLava(l);
            l.wasOn = on;
            // Op mens man staar der, og ned igen lidt efter, saa den er klar til naeste forsoeg
            if (on) l.t.position = Vector3.MoveTowards(l.t.position, l.top, elevatorSpeed * dt);
            else if (l.idle > 3f) l.t.position = Vector3.MoveTowards(l.t.position, l.bottom, elevatorSpeed * dt);
        }
    }

    /// Samme sted som i det oprindelige script, men een klods der stiger, i
    /// stedet for 50 nye i sekundet.
    void StartLava(Lift l)
    {
        lava = Instantiate(l.lavaPrefab, l.bottom + new Vector3(7f, -5f, 0f), Quaternion.identity, transform);
        foreach (var s in lava.GetComponentsInChildren<RisingLava>()) s.enabled = false;
        foreach (var rb in lava.GetComponentsInChildren<Rigidbody>()) rb.isKinematic = true;
        lavaTop = lava.transform.position.y + lavaRise;
        News("Lavaen stiger - skynd dig!");
    }

    void MoveLava(float dt)
    {
        if (lava == null) return;
        var p = lava.transform.position;
        p.y = Mathf.MoveTowards(p.y, lavaTop, lavaSpeed * dt);
        lava.transform.position = p;
    }

    // ------------------------------------------------------------------

    void Die(string why)
    {
        if (busy) return;
        sound.PlayOneShot(dieClip);
        if (finished)
        {
            StartCoroutine(MoveTo(startPlatform, true));
            return;
        }
        if (running) falls++;
        News(why);
        StartCoroutine(MoveTo(checkpoint != null ? checkpoint : startPlatform, false));
    }

    IEnumerator MoveTo(Transform platform, bool restart)
    {
        busy = true;
        // Kort sort skaerm, saa springet ikke giver koeresyge
        if (fader != null) { fader.DoFadeIn(); yield return new WaitForSeconds(0.25f); }

        if (lava != null) Destroy(lava);
        foreach (var l in lifts) { l.t.position = l.bottom; l.idle = 10f; l.wasOn = false; }

        var spot = SafeSpot(platform);
        cc.enabled = true;
        var feet = Feet();
        cc.enabled = false;
        body.position += spot + Vector3.up * 0.05f - feet;
        Physics.SyncTransforms();
        cc.enabled = true;

        ground = null;
        airTime = 0f;
        safeTime = 1f;
        if (restart)
        {
            running = finished = false;
            clock = 0f;
            falls = 0;
            checkpoint = startPlatform;
            foreach (var f in flags) { f.visited = false; f.cloth.sharedMaterial = grey; }
            News("Klar til et nyt fors\u00f8g");
        }
        yield return null;
        busy = false;
        if (fader != null) fader.DoFadeOut();
    }

    /// Midten af platformen, eller det sted paa den der er laengst fra lava.
    Vector3 SafeSpot(Transform platform)
    {
        var col = platform.GetComponent<Collider>();
        if (col == null) return platform.position + Vector3.up;
        var b = col.bounds;
        var middle = new Vector3(b.center.x, b.max.y, b.center.z);
        for (float r = 0.9f; r > 0.4f; r -= 0.2f)
            for (int ring = 0; ring <= 3; ring++)
                for (int k = 0; k < (ring == 0 ? 1 : 8); k++)
                {
                    float a = k * Mathf.PI / 4f, d = ring / 4f;
                    var p = middle + new Vector3(Mathf.Cos(a) * b.extents.x * d, 0f, Mathf.Sin(a) * b.extents.z * d);
                    if (!LavaNear(p, r)) return p;
                }
        return middle;
    }

    bool LavaNear(Vector3 p, float r)
    {
        int n = Physics.OverlapCapsuleNonAlloc(p, p + Vector3.up * 1.6f, r, touching, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < n; i++) if (touching[i].CompareTag("Kill")) return true;
        return false;
    }

    void Win(Goal goal)
    {
        finished = true;
        running = false;
        sound.PlayOneShot(winClip);
        int i = Mathf.Max(0, goals.IndexOf(goal));
        string name = i < goalNames.Count ? goalNames[i] : "Maalet";
        int xp = i < goalXp.Count ? goalXp[i] : 0;

        string key = "parkour_rekord_" + i;
        float old = PlayerPrefs.GetFloat(key, 0f);
        bool record = old <= 0f || clock < old;
        if (record)
        {
            PlayerPrefs.SetFloat(key, clock);
            PlayerPrefs.Save();
            xp += recordXp;
        }
        int seconds = i < goalSeconds.Count ? goalSeconds[i] : 0;
        if (playerXp != null) playerXp.GainXP(xp);
        GiveTime(seconds);
        news = name + "!  " + Clock(clock) + "  -  " + falls + " fald\n"
             + (record ? "NY REKORD!  " : "Rekord " + Clock(old) + "  ") + "+" + xp + " XP  +" + seconds + " sek. TID\n"
             + "<size=70%>Portalen tager dig hjem. Hop ud over kanten for at pr\u00f8ve igen</size>";
        newsTime = 60f;
    }

    void GiveTime(int seconds)
    {
        if (playerXp != null) playerXp.PlayTimeLeft += seconds;
    }

    void News(string s) { news = s; newsTime = 3f; }

    static string Clock(float s)
    {
        return Mathf.FloorToInt(s / 60f) + ":" + (s % 60f).ToString("00.0");
    }

    void ShowText(float dt)
    {
        newsTime -= dt;
        int seen = 0;
        foreach (var f in flags) if (f.visited) seen++;
        string s = finished ? "" : Clock(clock) + "   Flag " + seen + "/" + flags.Count + "   Fald " + falls;
        if (newsTime > 0f) s += (s.Length > 0 ? "\n" : "") + "<size=130%>" + news + "</size>";
        text.text = s;

        // Svaever roligt med foran spilleren i stedet for at sidde fast paa hovedet
        var look = head.forward;
        look.y = 0f;
        if (look.sqrMagnitude < 0.01f) look = body.forward;
        var target = head.position + look.normalized * 2.6f + Vector3.up * 0.75f;
        var t = text.transform;
        t.position = (t.position - target).sqrMagnitude > 25f ? target : Vector3.Lerp(t.position, target, 1f - Mathf.Exp(-6f * dt));
        t.rotation = Quaternion.LookRotation(t.position - head.position);
    }
}
