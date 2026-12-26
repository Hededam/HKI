using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Swarm: selve banen i SwarmRuntime. Fjender kommer i boelger fra kanten af
/// arenaen. Valgene er taget i lobbyen (scenen Swarm) og ligger i SwarmSettings.
///
///   drab              point, XP og lidt TID med det samme
///   mellem boelger    pause, nye granater og en groen kugle der giver liv
///   sidste boelge     altid en boss, og ellers hver femte
///   doed              Himlen, ligesom naar Liv rammer nul alle andre steder
///   vundet            tilbage til lobbyen med resultatet
///
/// Banen bygges af Tools -> AI -> Swarm -> Byg lobby og bane.
/// </summary>
public class SwarmGame : MonoBehaviour
{
    [Header("Bane")]
    public float arenaRadius = 25f;
    public Transform standPoint;
    [Tooltip("Soejler som fjenderne skal gaa uden om. X-skalaen er diameteren")]
    public List<Transform> pillars = new List<Transform>();
    public List<Transform> gates = new List<Transform>();
    public List<Light> torches = new List<Light>();
    public List<SwarmRack> grenadeRacks = new List<SwarmRack>();

    [Header("Fjender")]
    public List<SwarmKind> kinds = new List<SwarmKind>();
    [Tooltip("Hoejst saa mange paa banen ad gangen. Skru ned hvis det hakker")]
    public int maxAlive = 14;
    [Tooltip("Hvor stor den foerste boelge er, og hvor meget hver ny laegger til")]
    public float firstWave = 5f, waveGrowth = 3f;
    public float pauseSeconds = 12f;
    public int bossEvery = 5;

    [Header("Skud fra fjender")]
    public GameObject shotTemplate;
    public float shotSpeed = 7f;

    [Header("Liv")]
    public GameObject healthTemplate;
    public int healthGift = 40;

    [Header("Naar det er slut")]
    [Tooltip("Slaa fra, hvis man skal tilbage til lobbyen i stedet for Himlen, naar man doer")]
    public bool deathLeadsToHimlen = true;
    public string lobbyScene = "Swarm";

    class Shot { public Transform t; public Vector3 way; public float left, damage; }

    readonly List<SwarmEnemy> enemies = new List<SwarmEnemy>();
    readonly Dictionary<SwarmKind, Stack<SwarmEnemy>> pool = new Dictionary<SwarmKind, Stack<SwarmEnemy>>();
    readonly List<Shot> shots = new List<Shot>();
    readonly Stack<Shot> spareShots = new Stack<Shot>();
    readonly SwarmAmbience ambience = new SwarmAmbience();

    CharacterController player;
    Transform headset;
    PlayerXp playerXp;
    AudioSource sound;
    AudioClip hitClip, killClip, hurtClip, waveClip, winClip, loseClip, shotClip, barkClip, giftClip;
    TMP_Text text;
    BNG.Grabber[] hands = new BNG.Grabber[0];
    readonly Dictionary<BNG.Grabber, Vector3> lastBlade = new Dictionary<BNG.Grabber, Vector3>();

    int score, wave, combo, kills, health = 100;
    float comboLeft, newsLeft, nextCheck, barkReady, safe;
    string news = "", status = "";
    bool lit;

    public bool Over { get; private set; }
    public List<SwarmEnemy> Enemies { get { return enemies; } }
    public SwarmSounds Sounds { get; private set; }

    /// Der hvor spilleren staar (hovedet, projiceret ned paa gulvet)
    public Vector3 Feet
    {
        get
        {
            var p = headset != null ? headset.position : standPoint.position;
            p.y = transform.position.y;
            return p;
        }
    }

    IEnumerator Start()
    {
        // SceneStuff flytter spilleren i sin Start. Vent til den er faerdig.
        yield return null;
        yield return null;

        player = SwarmPlayer.Place(standPoint);
        if (player == null)
        {
            Debug.LogWarning("[Swarm] Ingen VR-spiller. Brug Tools -> AI -> Swarm -> Proev Swarm nu.");
            yield break;
        }
        headset = Camera.main != null ? Camera.main.transform : player.transform;
        playerXp = FindAnyObjectByType<PlayerXp>();
        if (playerXp != null) playerXp.health = 100;

        ambience.Apply(SwarmSettings.Night);
        lit = true;
        foreach (var t in torches) if (t != null) t.enabled = SwarmSettings.Night;

        sound = SwarmPlayer.Sound(gameObject, 0.4f);
        Sounds = GetComponent<SwarmSounds>();
        if (Sounds != null) Sounds.Background(SwarmSettings.Night);
        hitClip = TorusRun.Tone("Ramt", 900f, 700f, 0.05f);
        killClip = TorusRun.Tone("Drab", 500f, 120f, 0.22f);
        hurtClip = TorusRun.Tone("Av", 160f, 50f, 0.35f);
        waveClip = TorusRun.Tone("Boelge", 110f, 330f, 0.9f);
        winClip = TorusRun.Tone("Vundet", 440f, 1320f, 1.2f);
        loseClip = TorusRun.Tone("Tabt", 300f, 40f, 1.6f);
        shotClip = TorusRun.Tone("Spyt", 700f, 250f, 0.18f);
        barkClip = SwarmPlayer.Boom("Hvaes", 0.3f, 0.35f);
        giftClip = TorusRun.Tone("Liv", 660f, 1320f, 0.35f);

        text = MakeText();
        var systems = FindObjectsByType<UnityEngine.EventSystems.EventSystem>(FindObjectsSortMode.None);
        if (systems.Length > 1)
            foreach (var es in systems)
                if (es.gameObject.scene == gameObject.scene) es.gameObject.SetActive(false);

        yield return Play();
    }

    void OnDestroy()
    {
        if (lit) ambience.Restore();
    }

    // ------------------------------------------------------------------
    // Boelger

    IEnumerator Play()
    {
        News("Find dine v\u00e5ben - de kommer nu", 5f);
        yield return new WaitForSeconds(6f);

        while (!Over)
        {
            wave++;
            var queue = Plan();
            if (queue.Count == 0)
            {
                Debug.LogError("[Swarm] Der er ingen fjender at vaelge imellem. Byg banen igen.");
                yield break;
            }
            bool boss = queue.Exists(k => k.boss);
            News("B\u00f8lge " + wave + (boss ? "\nBOSS!" : ""), 3.5f);
            Cue(Sounds != null ? Sounds.wave : null, waveClip);

            float next = 1.5f;
            while (!Over && (queue.Count > 0 || CountAlive() > 0))
            {
                next -= Time.deltaTime;
                if (queue.Count > 0 && next <= 0f && CountAlive() < maxAlive)
                {
                    Send(queue[0]);
                    queue.RemoveAt(0);
                    next = Mathf.Max(0.35f, 1.5f - wave * 0.08f) * Random.Range(0.6f, 1.3f);
                }
                status = "B\u00f8lge " + wave + (SwarmSettings.Waves > 0 ? "/" + SwarmSettings.Waves : "")
                         + "   Tilbage " + (queue.Count + CountAlive());
                yield return null;
            }
            if (Over) yield break;

            int bonus = 50 * wave;
            score += bonus;
            if (SwarmSettings.Waves > 0 && wave >= SwarmSettings.Waves) { yield return Win(); yield break; }

            News("B\u00f8lge " + wave + " klaret!  +" + bonus, 4f);
            Cue(Sounds != null ? Sounds.gift : null, giftClip);
            foreach (var r in grenadeRacks) if (r != null) r.stock = Mathf.Min(r.stock + 1, 3);
            var gift = DropHealth();
            for (float t = pauseSeconds; t > 0f && !Over; t -= Time.deltaTime)
            {
                status = "N\u00e6ste b\u00f8lge om " + Mathf.CeilToInt(t);
                if (gift != null)
                {
                    gift.transform.Rotate(0f, 90f * Time.deltaTime, 0f);
                    var d = gift.transform.position - Feet;
                    d.y = 0f;
                    if (d.magnitude < 1.1f) { Destroy(gift); gift = null; Heal(healthGift); }
                }
                yield return null;
            }
            if (gift != null) Destroy(gift);
        }
    }

    /// Vaelger fjenderne til den naeste boelge ud fra hvad de koster.
    List<SwarmKind> Plan()
    {
        var list = new List<SwarmKind>();
        var bosses = new List<SwarmKind>();
        var usable = new List<SwarmKind>();
        foreach (var k in kinds)
        {
            if (k.template == null || (k.spider && !SwarmSettings.Spiders)) continue;
            if (k.boss) bosses.Add(k);
            else if (k.fromWave <= wave) usable.Add(k);
        }
        float budget = (firstWave + waveGrowth * (wave - 1)) * SwarmSettings.Hard(0.7f, 1f, 1.35f);
        bool last = SwarmSettings.Waves > 0 && wave == SwarmSettings.Waves;
        if (bosses.Count > 0 && (last || (bossEvery > 0 && wave % bossEvery == 0)))
        {
            list.Add(bosses[(wave / Mathf.Max(1, bossEvery) + Random.Range(0, bosses.Count)) % bosses.Count]);
            budget *= 0.6f;
        }
        while (usable.Count > 0 && budget > 0f && list.Count < 80)
        {
            var k = usable[Random.Range(0, usable.Count)];
            // De dyre er sjaeldnere, saa en boelge ikke kun bestaar af dem
            if (Random.value > 1f / k.cost) continue;
            list.Add(k);
            budget -= k.cost;
        }
        return list;
    }

    void Send(SwarmKind kind)
    {
        Stack<SwarmEnemy> free;
        if (!pool.TryGetValue(kind, out free)) pool[kind] = free = new Stack<SwarmEnemy>();
        SwarmEnemy e;
        if (free.Count > 0) e = free.Pop();
        else
        {
            var go = Instantiate(kind.template, transform);
            go.name = kind.name;
            go.SetActive(true);   // saa Awake koerer foer Spawn
            e = go.GetComponent<SwarmEnemy>();
        }

        // Helst en port man ikke staar lige op ad
        Transform gate = null;
        for (int i = 0; i < 6; i++)
        {
            gate = gates[Random.Range(0, gates.Count)];
            if ((gate.position - Feet).magnitude > 12f) break;
        }
        var side = gate.right * Random.Range(-1.2f, 1.2f);
        float tough = SwarmSettings.Hard(0.75f, 1f, 1.35f);
        if (wave > 5) tough *= 1f + 0.06f * (wave - 5);
        e.Spawn(this, kind, gate.position + side, tough, SwarmSettings.Hard(0.8f, 1f, 1.2f));
        enemies.Add(e);
    }

    int CountAlive()
    {
        int n = 0;
        foreach (var e in enemies) if (e.Alive) n++;
        return n;
    }

    // ------------------------------------------------------------------
    // Hvad fjenderne fortaeller

    public void Tick() { sound.PlayOneShot(hitClip, 0.6f); }

    public void Bark(Vector3 where)
    {
        if (Time.time < barkReady) return;
        barkReady = Time.time + 0.25f;
        sound.PlayOneShot(barkClip, 0.5f);
    }

    /// Den rigtige lyd, eller et bip hvis der ikke er sat lyde paa
    void Cue(SwarmSound real, AudioClip beep)
    {
        if (Sounds == null || !Sounds.Here(real)) sound.PlayOneShot(beep);
    }

    public void Killed(SwarmEnemy e, bool heard)
    {
        kills++;
        combo++;
        comboLeft = 3f;
        int times = Mathf.Min(1 + combo / 5, 5);
        score += e.kind.points * times;
        if (playerXp != null)
        {
            playerXp.GainXP(e.kind.xp);
            playerXp.PlayTimeLeft += e.kind.seconds;
        }
        sound.PlayOneShot(killClip, heard ? 0.35f : 1f);
        if (e.kind.boss) News(e.kind.name + " er besejret!", 3f);
        else if (combo % 5 == 0) News(combo + " i tr\u00e6k!  x" + times, 1.5f);
    }

    public void Hurt(float damage)
    {
        if (Over || Time.time < safe) return;
        safe = Time.time + 0.25f;   // en hel flok maa ikke kunne bide i samme oejeblik
        int d = Mathf.Max(1, Mathf.RoundToInt(damage * SwarmSettings.Hard(0.6f, 1f, 1.4f)));
        health = playerXp != null ? playerXp.health : health;
        combo = 0;
        Cue(Sounds != null ? Sounds.playerHurt : null, hurtClip);
        SwarmPlayer.Vibrate(0.8f, 0.2f);
        if (playerXp != null) playerXp.ShowDamageEffect();   // det roede blink
        if (health - d <= 0)
        {
            // Holdes paa 1, indtil spillet selv har sagt farvel. Ved 0 ville PlayerXp tage over.
            SetHealth(1);
            StartCoroutine(Lose());
            return;
        }
        SetHealth(health - d);
    }

    void Heal(int amount)
    {
        SetHealth(Mathf.Min(100, (playerXp != null ? playerXp.health : health) + amount));
        Cue(Sounds != null ? Sounds.gift : null, giftClip);
        News("+" + amount + " liv", 1.5f);
    }

    void SetHealth(int value)
    {
        health = value;
        if (playerXp != null) playerXp.health = value;
    }

    GameObject DropHealth()
    {
        if (healthTemplate == null) return null;
        var go = Instantiate(healthTemplate, transform);
        float a = Random.value * Mathf.PI * 2f;
        go.transform.localPosition = new Vector3(Mathf.Cos(a) * 5f, 1f, Mathf.Sin(a) * 5f);
        go.SetActive(true);
        return go;
    }

    // ------------------------------------------------------------------
    // Skud fra fjender. De er langsomme, og man kan skyde dem ned.

    public void Fire(Vector3 from, float damage, bool heard)
    {
        if (shotTemplate == null || Over) return;
        Shot s;
        if (spareShots.Count > 0) s = spareShots.Pop();
        else
        {
            s = new Shot { t = Instantiate(shotTemplate, transform).transform };
            s.t.GetComponent<SwarmTarget>().hit += (d, where, melee) => { if (s.left > 0f) { s.left = 0f; score += 2; Tick(); } };
        }
        s.t.position = from;
        s.way = (headset.position + Vector3.down * 0.25f - from).normalized;
        s.left = 6f;
        s.damage = damage;
        s.t.gameObject.SetActive(true);
        shots.Add(s);
        if (!heard) sound.PlayOneShot(shotClip, 0.6f);
    }

    void MoveShots(float dt)
    {
        for (int i = shots.Count - 1; i >= 0; i--)
        {
            var s = shots[i];
            s.left -= dt;
            var p = s.t.position + s.way * (shotSpeed * dt);
            s.t.position = p;

            foreach (var pillar in pillars)
            {
                if (pillar == null) continue;
                var d = p - pillar.position;
                if (p.y < transform.position.y + 5f && new Vector2(d.x, d.z).magnitude < pillar.lossyScale.x * 0.5f) s.left = 0f;
            }
            if (p.y < transform.position.y) s.left = 0f;

            // Kroppen er en linje fra hovedet og en meter ned
            var h = headset.position;
            var near = new Vector3(h.x, Mathf.Clamp(p.y, h.y - 1.1f, h.y + 0.1f), h.z);
            if (s.left > 0f && (p - near).magnitude < 0.38f) { s.left = 0f; Hurt(s.damage); }

            if (s.left > 0f) continue;
            s.t.gameObject.SetActive(false);
            shots.RemoveAt(i);
            spareShots.Push(s);
        }
    }

    // ------------------------------------------------------------------

    void Update()
    {
        if (text == null) return;
        float dt = Mathf.Min(Time.deltaTime, 0.05f);

        for (int i = enemies.Count - 1; i >= 0; i--)
        {
            if (!enemies[i].Gone) continue;
            pool[enemies[i].kind].Push(enemies[i]);
            enemies.RemoveAt(i);
        }
        if (Time.time > nextCheck)
        {
            nextCheck = Time.time + 1f;
            SwarmPlayer.PrepareWeapons();
            hands = FindObjectsByType<BNG.Grabber>(FindObjectsSortMode.None);
        }
        if (comboLeft > 0f && (comboLeft -= dt) <= 0f) combo = 0;

        MoveShots(dt);
        Blades(dt);
        ShowText(dt);
    }

    /// Svaerd og oekser. Fysikkens egne kollisioner er ikke til at stole paa, naar
    /// vaabnet sidder fast i haanden, saa her maales det direkte.
    void Blades(float dt)
    {
        foreach (var hand in hands)
        {
            if (hand == null) continue;
            var item = hand.HeldGrabbable;
            if (item == null || dt <= 0f) { lastBlade.Remove(hand); continue; }

            var sword = item.GetComponent<BNG.LaserSword>();
            var blow = item.GetComponent<BNG.DamageCollider>();
            if (sword == null && (blow == null || item.GetComponent<BNG.RaycastWeapon>() != null)) continue;
            if (sword != null && (sword.RaycastTransform == null || sword.BladeTransform == null
                                  || sword.BladeTransform.localScale.y < 0.3f)) { lastBlade.Remove(hand); continue; }

            Vector3 a, tip;
            Collider[] parts = null;
            if (sword != null)
            {
                a = sword.RaycastTransform.position;
                tip = a + sword.RaycastTransform.up * sword.LaserLength;
            }
            else
            {
                parts = item.GetComponentsInChildren<Collider>();
                if (parts.Length == 0) continue;
                var b = parts[0].bounds;
                foreach (var c in parts) b.Encapsulate(c.bounds);
                a = item.transform.position;
                tip = b.center;
            }

            Vector3 before;
            bool known = lastBlade.TryGetValue(hand, out before);
            lastBlade[hand] = tip;
            if (!known || (tip - before).magnitude / dt < 1.2f) continue;

            float damage = sword != null ? 45f : blow.Damage;
            foreach (var e in enemies)
            {
                if (!e.Alive) continue;
                var c = e.Center;
                float d;
                Vector3 at;
                if (sword != null)
                {
                    at = Nearest(a, tip, c);
                    d = (at - c).magnitude;
                }
                else
                {
                    d = float.MaxValue;
                    at = tip;
                    foreach (var part in parts)
                    {
                        var q = part.bounds.ClosestPoint(c);
                        if ((q - c).magnitude < d) { d = (q - c).magnitude; at = q; }
                    }
                }
                if (d < e.HitRadius + 0.1f) e.Slash(damage, at);
            }
            if (sword == null) continue;
            foreach (var s in shots)   // laserswaerdet kan slaa skud vaek
                if ((Nearest(a, tip, s.t.position) - s.t.position).magnitude < 0.3f) { s.left = 0f; score += 2; Tick(); }
        }
    }

    static Vector3 Nearest(Vector3 a, Vector3 b, Vector3 p)
    {
        var ab = b - a;
        return a + ab * Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
    }

    // ------------------------------------------------------------------
    // Slut

    IEnumerator Win()
    {
        Over = true;
        ClearShots();
        bool best = SwarmSettings.Save(score, wave, true);
        SetHealth(100);
        Cue(Sounds != null ? Sounds.win : null, winClip);
        if (Sounds != null) Sounds.Here(Sounds.cheer);
        status = "";
        News("DU KLAREDE DET!\n" + score + " point" + (best ? "   NY REKORD!" : "")
             + "\n<size=60%>Tilbage til lobbyen om lidt</size>", 60f);
        yield return new WaitForSeconds(8f);
        SwarmPlayer.Travel(gameObject.scene, lobbyScene);
    }

    IEnumerator Lose()
    {
        Over = true;
        ClearShots();
        bool best = SwarmSettings.Save(score, wave, false);
        Cue(Sounds != null ? Sounds.lose : null, loseClip);
        status = "";
        News("DU BLEV OVERMANDET\nB\u00f8lge " + wave + "   " + score + " point" + (best ? "   NY REKORD!" : ""), 60f);
        yield return new WaitForSeconds(5f);

        SetHealth(100);
        string heaven = playerXp != null && !string.IsNullOrEmpty(playerXp.Himlen) ? playerXp.Himlen : "Himlen";
        if (deathLeadsToHimlen && Application.CanStreamedLevelBeLoaded(heaven))
        {
            // Fra Himlen starter spillet forfra i TutorialScenen. Hylstrene bruger navnet her
            SceneLoaderHede.lastLoadedScene = "TutorialScenen";
            SceneManager.LoadScene(heaven);
        }
        else SwarmPlayer.Travel(gameObject.scene, lobbyScene);
    }

    void ClearShots()
    {
        foreach (var s in shots) s.left = 0f;
    }

    // ------------------------------------------------------------------

    void News(string s, float seconds) { news = s; newsLeft = seconds; }

    TMP_Text MakeText()
    {
        var go = new GameObject("Point og beskeder");
        go.transform.SetParent(transform, false);
        var t = go.AddComponent<TextMeshPro>();
        t.rectTransform.sizeDelta = new Vector2(4f, 1f);
        t.fontSize = 1f;
        t.alignment = TextAlignmentOptions.Bottom;
        t.color = Color.white;
        t.outlineWidth = 0.2f;
        t.outlineColor = Color.black;
        return t;
    }

    void ShowText(float dt)
    {
        newsLeft -= dt;
        int hp = playerXp != null ? playerXp.health : health;
        string s = "";
        if (newsLeft > 0f) s = "<size=170%>" + news + "</size>\n";
        s += status + "\n<color=" + (hp > 50 ? "#7CFF8A" : hp > 25 ? "#FFD24A" : "#FF5A4A") + ">Liv " + hp + "</color>   Point " + score
             + (combo >= 5 ? "   x" + Mathf.Min(1 + combo / 5, 5) : "");
        text.text = s;

        // Svaever roligt med foran spilleren, hoejt nok til ikke at staa i vejen for sigtet
        var look = headset.forward;
        look.y = 0f;
        if (look.sqrMagnitude < 0.01f) look = player.transform.forward;
        var target = headset.position + look.normalized * 3.2f + Vector3.up * 1.35f;
        var t = text.transform;
        t.position = (t.position - target).sqrMagnitude > 25f ? target : Vector3.Lerp(t.position, target, 1f - Mathf.Exp(-6f * dt));
        t.rotation = Quaternion.LookRotation(t.position - headset.position);
    }
}
