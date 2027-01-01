using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Peger man et skydevaaben mod sit eget hoved og trykker af, kommer der ikke et skud.
/// I stedet sker der noget fjollet: banan, konfetti, saebebobler, et flag, eller vaabnet
/// hopper ud af haanden. Starter selv og virker i alle scener paa alle BNG.RaycastWeapon.
/// Juster i Assets/Resources/VaabenGimmick.asset. Egne udfald: saet VaabenGimmickEvent paa et objekt.
/// BNG-pakken er ikke aendret: affyringen laases ved at saette FiringRate meget hoejt.
/// </summary>
[DefaultExecutionOrder(-40)]   // efter InputBridge (-50), foer Grabbable (0) der affyrer
public class VaabenGimmickVagt : MonoBehaviour
{
    BNG.Grabber[] hands = new BNG.Grabber[0];
    float nextSearch;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Begin()
    {
        var go = new GameObject("VaabenGimmick");
        DontDestroyOnLoad(go);
        go.AddComponent<VaabenGimmickVagt>();
    }

    void Update()
    {
        if (Time.unscaledTime >= nextSearch)
        {
            nextSearch = Time.unscaledTime + 1f;
            hands = FindObjectsByType<BNG.Grabber>(FindObjectsSortMode.None);
        }
        foreach (var hand in hands)
        {
            if (hand == null || hand.HeldGrabbable == null) continue;
            var gun = hand.HeldGrabbable.GetComponent<BNG.RaycastWeapon>();
            if (gun != null && gun.GetComponent<VaabenGimmick>() == null) gun.gameObject.AddComponent<VaabenGimmick>();
        }
    }
}

/// <summary>Sidder paa det enkelte vaaben. Saettes paa af VaabenGimmickVagt, foerste gang det tages op.</summary>
[DefaultExecutionOrder(-39)]
public class VaabenGimmick : MonoBehaviour
{
    enum Kind { Banan, Konfetti, Bobler, Flag, Hop }

    const float HeadRadius = 0.15f;
    const float MaxDistance = 0.9f;
    const float Locked = 1e9f;

    static object last;

    BNG.RaycastWeapon gun;
    BNG.Grabbable grab;
    Rigidbody body;
    AudioSource voice;
    bool locked, triggerWasDown, busy;
    Kind current;
    VaabenGimmickEvent own;
    float oldRate, oldSlowRate;

    readonly List<Renderer> hidden = new List<Renderer>();
    readonly List<GameObject> props = new List<GameObject>();

    void Awake()
    {
        gun = GetComponent<BNG.RaycastWeapon>();
        grab = GetComponent<BNG.Grabbable>();
        body = GetComponent<Rigidbody>();
        voice = gameObject.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.spatialBlend = 1f;
        voice.minDistance = 0.5f;
        voice.maxDistance = 15f;
    }

    void OnDisable()
    {
        StopAllCoroutines();
        CleanUp();
        Unlock();
        triggerWasDown = false;
    }

    void Update()
    {
        var hand = grab != null && grab.BeingHeld ? grab.GetPrimaryGrabber() : null;
        if (hand == null)
        {
            triggerWasDown = false;
            if (!busy) Unlock();
            return;
        }

        float trigger = Trigger(hand);
        bool atHead = AimsAtOwnHead();

        // Aftraekkeren skal slippes, foer vaabnet virker igen. Ellers ville et automatvaaben
        // gaa i gang i det sekund, man drejer det vaek.
        if (atHead || busy) Lock();
        else if (trigger < 0.5f) Unlock();

        bool down = triggerWasDown ? trigger > 0.5f : trigger >= 0.75f;
        bool pressed = down && !triggerWasDown;
        triggerWasDown = down;
        if (!pressed || !locked) return;

        if (busy)
        {
            if (own != null)
            {
                if (own.lydVedTryk != null) voice.PlayOneShot(own.lydVedTryk);
                own.vedTryk.Invoke();
            }
            else if (current == Kind.Banan) Say("trut");
        }
        else if (atHead) StartCoroutine(Play(hand));
    }

    static float Trigger(BNG.Grabber hand)
    {
        var input = BNG.InputBridge.Instance;
        if (input == null) return 0f;
        return hand.HandSide == BNG.ControllerHand.Left ? input.LeftTrigger : input.RightTrigger;
    }

    bool AimsAtOwnHead()
    {
        var cam = Camera.main;
        if (cam == null || gun.MuzzlePointTransform == null) return false;
        Vector3 center = cam.transform.position - cam.transform.forward * 0.07f;
        Vector3 to = center - gun.MuzzlePointTransform.position;
        Vector3 aim = gun.MuzzlePointTransform.forward;
        float along = Vector3.Dot(to, aim);
        if (along <= 0f || to.magnitude > MaxDistance) return false;
        return (to - aim * along).magnitude < HeadRadius;
    }

    void Lock()
    {
        if (locked) return;
        locked = true;
        oldRate = gun.FiringRate;
        oldSlowRate = gun.SlowMoRateOfFire;
        gun.FiringRate = Locked;
        gun.SlowMoRateOfFire = Locked;
    }

    void Unlock()
    {
        if (!locked) return;
        locked = false;
        gun.FiringRate = oldRate;
        gun.SlowMoRateOfFire = oldSlowRate;
    }

    // ------------------------------------------------------------------ de fem ting

    IEnumerator Play(BNG.Grabber hand)
    {
        busy = true;
        object pick = Choose();
        last = pick;
        own = pick as VaabenGimmickEvent;
        if (own == null && pick != null) current = (Kind)pick;

        BNG.InputBridge.Instance.VibrateController(0.2f, 0.5f, 0.15f, hand.HandSide);

        if (own != null) yield return Own(hand, own);
        else if (pick == null) { Say("plop"); yield return new WaitForSeconds(0.3f); }   // alt er slaaet fra
        else switch (current)
        {
            case Kind.Banan: yield return Banana(hand); break;
            case Kind.Konfetti: yield return Confetti(); break;
            case Kind.Bobler: yield return Bubbles(); break;
            case Kind.Flag: yield return Flag(); break;
            case Kind.Hop: yield return Hop(); break;
        }
        CleanUp();
    }

    /// En tilfaeldig af dem, der er slaaet til, men ikke den samme to gange i traek
    static object Choose()
    {
        var set = VaabenGimmickIndstillinger.Hent;
        foreach (var e in VaabenGimmickEvent.Alle) if (e.visAltid) return e;
        if (set.visAltid != VaabenGimmickIndstillinger.Valg.Tilfaeldig) return (Kind)((int)set.visAltid - 1);

        var pool = new List<object>();
        if (set.banan) pool.Add(Kind.Banan);
        if (set.konfetti) pool.Add(Kind.Konfetti);
        if (set.bobler) pool.Add(Kind.Bobler);
        if (set.flag) pool.Add(Kind.Flag);
        if (set.hop) pool.Add(Kind.Hop);
        foreach (var e in VaabenGimmickEvent.Alle) pool.Add(e);
        if (pool.Count > 1) pool.RemoveAll(x => x.Equals(last));
        return pool.Count == 0 ? null : pool[Random.Range(0, pool.Count)];
    }

    void CleanUp()
    {
        foreach (var r in hidden) if (r != null) r.enabled = true;
        hidden.Clear();
        foreach (var p in props) if (p != null) Destroy(p);
        props.Clear();
        busy = false;
        var ended = own;
        own = null;
        if (ended != null) ended.vedSlut.Invoke();
    }

    void HideGun(BNG.Grabber hand)
    {
        foreach (var r in GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled) continue;
            if (hand.HandsGraphics != null && r.transform.IsChildOf(hand.HandsGraphics)) continue;   // haanden sidder paa vaabnet
            r.enabled = false;
            hidden.Add(r);
        }
    }

    /// Saetter en ting i forhold til loebet: X = hoejre, Y = op, Z = frem.
    /// Kaldes hver frame, saa man kan justere i Inspector, mens man ser paa den.
    void Place(Transform thing, Vector3 at, Quaternion turn, Vector3 move, Vector3 extraTurn)
    {
        var m = gun.MuzzlePointTransform;
        thing.position = at + m.rotation * move;
        thing.rotation = m.rotation * Quaternion.Euler(extraTurn) * turn;
    }

    static float Grow(float age, float seconds)
    {
        float t = Mathf.Clamp01(age / seconds);
        return Mathf.Max(0.01f, t + 0.33f * Mathf.Sin(t * Mathf.PI));
    }

    IEnumerator Banana(BNG.Grabber hand)
    {
        var set = VaabenGimmickIndstillinger.Hent;
        Say("plop");
        HideGun(hand);

        var banan = new GameObject("Banan", typeof(MeshFilter), typeof(MeshRenderer));
        banan.GetComponent<MeshFilter>().sharedMesh = BananaMesh();
        banan.GetComponent<MeshRenderer>().sharedMaterials = new[]
        {
            Lit(new Color(1f, 0.82f, 0.12f)), Lit(new Color(0.28f, 0.17f, 0.07f))
        };
        props.Add(banan);

        // Holdes som en pistol: den nederste halvdel foelger grebet i haanden, den oeverste peger fremad.
        const float tilt = 31f * Mathf.Deg2Rad;
        var along = new Vector3(0f, Mathf.Sin(tilt), Mathf.Cos(tilt));
        var inward = new Vector3(0f, -Mathf.Cos(tilt), Mathf.Sin(tilt));
        var turn = Quaternion.LookRotation(Vector3.Cross(along, inward), inward);
        var inHand = new Vector3(-0.043f, 0.008f, 0f);   // det sted paa bananen, haanden holder om

        Vector3 palm = transform.InverseTransformPoint(hand.transform.position);
        banan.transform.SetParent(transform, true);
        Vector3 full = banan.transform.localScale;
        for (float age = 0f; age < set.bananSekunder; age += Time.deltaTime)
        {
            float size = set.bananStoerrelse * Grow(age, 0.25f);
            banan.transform.localScale = full * size;
            Place(banan.transform, transform.TransformPoint(palm), turn, set.bananFlytning, set.bananDrejning);
            banan.transform.position -= banan.transform.rotation * inHand * size;
            yield return null;
        }
        Say("plop");
    }

    IEnumerator Own(BNG.Grabber hand, VaabenGimmickEvent e)
    {
        if (e.lyd != null) voice.PlayOneShot(e.lyd);
        if (e.skjulVaabnet) HideGun(hand);
        e.vedStart.Invoke();

        Transform thing = null;
        Vector3 full = Vector3.one;
        Vector3 palm = transform.InverseTransformPoint(hand.transform.position);
        if (e.prefab != null)
        {
            thing = Instantiate(e.prefab).transform;
            thing.gameObject.SetActive(true);
            props.Add(thing.gameObject);
            thing.localScale = thing.localScale * e.stoerrelse;
            if (e.iHaanden)
            {
                // Ellers skubber den til vaabnet og spilleren
                foreach (var c in thing.GetComponentsInChildren<Collider>()) c.enabled = false;
                foreach (var b in thing.GetComponentsInChildren<Rigidbody>()) b.isKinematic = true;
                thing.SetParent(transform, true);
                full = thing.localScale / Mathf.Max(0.001f, e.stoerrelse);
            }
            else Place(thing, gun.MuzzlePointTransform.position, Quaternion.identity, e.flytning, e.drejning);
        }
        for (float age = 0f; e != null && age < e.sekunder; age += Time.deltaTime)
        {
            if (thing != null && e.iHaanden)
            {
                thing.localScale = full * (e.stoerrelse * Grow(age, 0.25f));
                Place(thing, transform.TransformPoint(palm), Quaternion.identity, e.flytning, e.drejning);
            }
            yield return null;
        }
    }

    IEnumerator Confetti()
    {
        Say("fest");
        var cam = Camera.main.transform;
        var ps = NewParticles("Konfetti", ConfettiMaterial(), cam.forward + Vector3.up * 0.8f);
        var main = ps.main;
        main.loop = false;
        main.duration = 0.2f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(2f, 3.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1f, 2.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.026f);
        main.startRotation3D = true;
        var turn = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startRotationX = turn;
        main.startRotationY = turn;
        main.startRotationZ = turn;
        main.gravityModifier = 0.25f;
        var colors = new Gradient { mode = GradientMode.Fixed };
        colors.SetKeys(new[]
        {
            new GradientColorKey(new Color(1f, 0.25f, 0.3f), 0.2f), new GradientColorKey(new Color(1f, 0.85f, 0.2f), 0.4f),
            new GradientColorKey(new Color(0.25f, 0.85f, 0.4f), 0.6f), new GradientColorKey(new Color(0.25f, 0.6f, 1f), 0.8f),
            new GradientColorKey(new Color(0.9f, 0.35f, 1f), 1f)
        }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        main.startColor = new ParticleSystem.MinMaxGradient(colors) { mode = ParticleSystemGradientMode.RandomColor };

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)90) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 32f;
        shape.radius = 0.01f;
        var drag = ps.limitVelocityOverLifetime;
        drag.enabled = true;
        drag.drag = 1.6f;
        var spin = ps.rotationOverLifetime;
        spin.enabled = true;
        spin.separateAxes = true;
        spin.x = new ParticleSystem.MinMaxCurve(-5f, 5f);
        spin.y = new ParticleSystem.MinMaxCurve(-5f, 5f);
        spin.z = new ParticleSystem.MinMaxCurve(-5f, 5f);
        var draw = ps.GetComponent<ParticleSystemRenderer>();
        draw.renderMode = ParticleSystemRenderMode.Mesh;
        draw.mesh = QuadMesh();

        ps.gameObject.SetActive(true);
        ps.Play();
        Destroy(ps.gameObject, 5f);   // faar lov at falde faerdig, selv om vaabnet virker igen
        yield return new WaitForSeconds(1f);
    }

    IEnumerator Bubbles()
    {
        Say("bobler");
        var ps = NewParticles("Saebebobler", BubbleMaterial(), gun.MuzzlePointTransform.forward);
        ps.transform.SetParent(gun.MuzzlePointTransform, true);
        var main = ps.main;
        main.loop = false;
        main.duration = 5f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(2f, 4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.07f);
        main.gravityModifier = -0.01f;
        var emission = ps.emission;
        emission.rateOverTime = 16f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 28f;
        shape.radius = 0.01f;
        var drift = ps.noise;
        drift.enabled = true;
        drift.strength = 0.12f;
        drift.frequency = 0.8f;
        ps.gameObject.SetActive(true);
        ps.Play();
        yield return new WaitForSeconds(2.5f);
        Say("bobler");
        yield return new WaitForSeconds(2.5f);
        if (ps != null)
        {
            ps.transform.SetParent(null, true);
            Destroy(ps.gameObject, 4.5f);
        }
    }

    IEnumerator Flag()
    {
        // Foerst et sloejt klik. Flaget kommer, naar man undrer sig og drejer vaabnet vaek, saa man kan se det.
        var set = VaabenGimmickIndstillinger.Hent;
        Say("klik");
        for (float wait = 0f; wait < 2.5f && (wait < 0.3f || AimsAtOwnHead()); wait += Time.deltaTime) yield return null;
        Say("plop");

        var muzzle = gun.MuzzlePointTransform;
        var root = new GameObject("Flag").transform;
        props.Add(root.gameObject);

        // Stangen lige ud af loebet, dugen haenger ned fra den og laeses fra begge sider
        Part(root, CylinderMesh(), Lit(new Color(0.55f, 0.35f, 0.18f)), new Vector3(0f, 0f, 0.16f), new Vector3(0.004f, 0.16f, 0.004f), Quaternion.Euler(90f, 0f, 0f));
        Part(root, QuadMesh(), Lit(new Color(0.85f, 0.12f, 0.15f)), new Vector3(0f, -0.07f, 0.2f), new Vector3(0.22f, 0.13f, 1f), Quaternion.Euler(0f, 90f, 0f));
        string word = set.flagTekster != null && set.flagTekster.Length > 0 ? set.flagTekster[Random.Range(0, set.flagTekster.Length)] : "";
        Word(root, word, new Vector3(-0.002f, -0.07f, 0.2f), Quaternion.Euler(0f, 90f, 0f));
        Word(root, word, new Vector3(0.002f, -0.07f, 0.2f), Quaternion.Euler(0f, -90f, 0f));
        root.SetParent(transform, true);

        Vector3 full = root.localScale;
        for (float age = 0f; age < set.flagSekunder; age += Time.deltaTime)
        {
            root.localScale = full * (set.flagStoerrelse * Grow(age, 0.2f));
            Place(root, muzzle.position, Quaternion.identity, set.flagFlytning, set.flagDrejning);
            yield return null;
        }
    }

    IEnumerator Hop()
    {
        Say("boing");
        Vector3 away = -gun.MuzzlePointTransform.forward;
        away.y = 0f;
        if (away.sqrMagnitude < 0.01f) away = Camera.main.transform.forward;
        away.y = 0f;
        away.Normalize();

        var holders = new List<BNG.Grabber>(grab.HeldByGrabbers);
        for (int i = holders.Count - 1; i >= 0; i--) if (holders[i] != null) grab.DropItem(holders[i]);
        yield return new WaitForFixedUpdate();
        if (body == null || body.isKinematic) yield break;
        Kick(away * 1.1f + Vector3.up * 2f);

        for (int i = 0; i < 5; i++)
        {
            yield return new WaitForSeconds(0.9f);
            if (grab.BeingHeld || body.isKinematic) yield break;   // fanget, eller sat i hylster
            Say("boing");
            var side = Random.insideUnitCircle.normalized * 0.7f;
            Kick(new Vector3(side.x, 2f, side.y));
        }
        yield return new WaitForSeconds(0.5f);
    }

    void Kick(Vector3 speed)
    {
        body.WakeUp();
        body.AddForce(speed - body.linearVelocity, ForceMode.VelocityChange);
        body.AddTorque(Random.insideUnitSphere * 6f, ForceMode.VelocityChange);
    }

    // ------------------------------------------------------------------ byggeklodser

    ParticleSystem NewParticles(string title, Material look, Vector3 direction)
    {
        var go = new GameObject(title);
        go.SetActive(false);   // ellers starter den med standardtal
        go.transform.position = gun.MuzzlePointTransform.position;
        go.transform.rotation = Quaternion.LookRotation(direction);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 150;
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = look;
        return ps;
    }

    static void Part(Transform parent, Mesh mesh, Material look, Vector3 at, Vector3 size, Quaternion turn)
    {
        var go = new GameObject("Del", typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = at;
        go.transform.localRotation = turn;
        go.transform.localScale = size;
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        go.GetComponent<MeshRenderer>().sharedMaterial = look;
    }

    static void Word(Transform parent, string text, Vector3 at, Quaternion turn)
    {
        var go = new GameObject("Tekst");
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TMPro.TextMeshPro>();
        t.rectTransform.sizeDelta = new Vector2(0.2f, 0.11f);
        t.rectTransform.localPosition = at;
        t.rectTransform.localRotation = turn;
        t.alignment = TMPro.TextAlignmentOptions.Center;
        t.enableAutoSizing = true;
        t.fontSizeMin = 0.05f;
        t.fontSizeMax = 1f;
        t.fontStyle = TMPro.FontStyles.Bold;
        t.color = Color.white;
        t.text = text;
    }

    static readonly Dictionary<Color, Material> lits = new Dictionary<Color, Material>();

    static Material Lit(Color color)
    {
        Material m;
        if (lits.TryGetValue(color, out m) && m != null) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", 0.3f);
        m.SetFloat("_Cull", 0f);
        lits[color] = m;
        return m;
    }

    static Material confetti, bubble;

    static Material ConfettiMaterial()
    {
        if (confetti != null) return confetti;
        confetti = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        confetti.SetFloat("_Cull", 0f);
        return confetti;
    }

    static Material BubbleMaterial()
    {
        if (bubble != null) return bubble;
        const int n = 64;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f, r = Mathf.Sqrt(u * u + v * v);
                float rim = Mathf.Pow(Mathf.Clamp01(r / 0.94f), 5f) * Mathf.Clamp01((0.97f - r) * 16f);
                float shine = Mathf.Clamp01(1f - new Vector2(u + 0.38f, v - 0.42f).magnitude / 0.2f);
                var c = Color.HSVToRGB(Mathf.Repeat(Mathf.Atan2(v, u) / (2f * Mathf.PI) + 0.5f, 1f), 0.35f, 1f);
                c = Color.Lerp(c, Color.white, shine);
                c.a = Mathf.Clamp01(rim * 0.85f + shine * 0.9f + (r < 0.94f ? 0.06f : 0f));
                tex.SetPixel(x, y, c);
            }
        tex.Apply();

        bubble = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        bubble.SetTexture("_BaseMap", tex);
        bubble.SetFloat("_Surface", 1f);
        bubble.SetFloat("_Blend", 0f);
        bubble.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        bubble.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        bubble.SetFloat("_ZWrite", 0f);
        bubble.SetOverrideTag("RenderType", "Transparent");
        bubble.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        bubble.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        return bubble;
    }

    static Mesh quad, cylinder, banana;

    static Mesh QuadMesh()
    {
        if (quad != null) return quad;
        quad = new Mesh { name = "Gimmick-flade" };
        quad.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) };
        quad.uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one };
        quad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        quad.RecalculateNormals();
        quad.RecalculateBounds();
        return quad;
    }

    /// Radius 1 og hoejde 2, saa skaleringen er radius og halv hoejde
    static Mesh CylinderMesh()
    {
        if (cylinder != null) return cylinder;
        cylinder = Tube("Gimmick-stang", 1, 8, t => new Vector3(0f, t * 2f - 1f, 0f), t => Vector3.right, t => 1f, i => false);
        return cylinder;
    }

    static Mesh BananaMesh()
    {
        if (banana != null) return banana;
        const float bend = 0.115f, half = 0.87f;   // radius i buen og halv vinkel: ca. 20 cm lang
        banana = Tube("Gimmick-banan", 14, 10,
            t => { float a = Mathf.Lerp(-half, half, t); return new Vector3(bend * Mathf.Sin(a), bend * (1f - Mathf.Cos(a)), 0f); },
            t => { float a = Mathf.Lerp(-half, half, t); return new Vector3(-Mathf.Sin(a), Mathf.Cos(a), 0f); },
            t => t <= 0f || t >= 1f ? 0.0005f : 0.005f + 0.0145f * Mathf.Pow(Mathf.Sin(t * Mathf.PI), 0.6f),
            i => i == 0 || i == 13);
        return banana;
    }

    /// Et roer langs en linje. "dark" afgoer, hvilke led der faar det andet materiale.
    static Mesh Tube(string title, int steps, int sides, System.Func<float, Vector3> line, System.Func<float, Vector3> normal,
                     System.Func<float, float> radius, System.Func<int, bool> dark)
    {
        var v = new List<Vector3>();
        var a = new List<int>();
        var b = new List<int>();
        for (int s = 0; s <= steps; s++)
        {
            float t = s / (float)steps;
            Vector3 c = line(t), n = normal(t);
            Vector3 ahead = (line(Mathf.Min(1f, t + 0.01f)) - line(Mathf.Max(0f, t - 0.01f))).normalized;
            Vector3 side = Vector3.Cross(ahead, n).normalized;
            for (int i = 0; i < sides; i++)
            {
                float p = i * 2f * Mathf.PI / sides;
                v.Add(c + (n * Mathf.Cos(p) + side * Mathf.Sin(p)) * radius(t));
            }
        }
        for (int s = 0; s < steps; s++)
            for (int i = 0; i < sides; i++)
            {
                int p = s * sides + i, q = s * sides + (i + 1) % sides;
                (dark(s) ? b : a).AddRange(new[] { p, q, p + sides, q, q + sides, p + sides });
            }
        var mesh = new Mesh { name = title };
        mesh.SetVertices(v);
        mesh.subMeshCount = b.Count > 0 ? 2 : 1;
        mesh.SetTriangles(a, 0);
        if (b.Count > 0) mesh.SetTriangles(b, 1);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    // ------------------------------------------------------------------ lyd

    static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();

    void Say(string what)
    {
        AudioClip clip;
        if (!clips.TryGetValue(what, out clip) || clip == null)
        {
            var d = Sound(what);
            clip = AudioClip.Create("gimmick-" + what, d.Length, 1, Rate, false);
            clip.SetData(d, 0);
            clips[what] = clip;
        }
        voice.PlayOneShot(clip, 0.8f);
    }

    const int Rate = 44100;

    static float[] Sound(string what)
    {
        switch (what)
        {
            case "klik":
                return Make(0.04f, (t, k) => 1800f - 900f * k, true, (t, k) => 0.5f * (1f - k) * (1f - k));
            case "plop":
                return Make(0.12f, (t, k) => 250f + 900f * k * k, false, (t, k) => Mathf.Min(1f, t / 0.004f) * (1f - k));
            case "trut":   // trist lille trut: to toner nedad
                return Make(0.75f, (t, k) => (t < 0.28f ? 233f : 175f - 25f * k) * (1f + 0.015f * Mathf.Sin(t * 40f)), true,
                    (t, k) => Mathf.Min(1f, t / 0.02f) * Mathf.Min(1f, (1f - k) * 5f) * (t > 0.25f && t < 0.3f ? 0.1f : 1f));
            case "fest":   // papirhorn
                return Make(0.7f, (t, k) => (330f + 170f * Mathf.Min(1f, k * 3f)) * (1f + 0.04f * Mathf.Sin(t * 170f)), true,
                    (t, k) => Mathf.Min(1f, t / 0.03f) * Mathf.Min(1f, (1f - k) * 6f));
            case "boing":
                return Make(0.6f, (t, k) => 190f + 110f * k + 90f * Mathf.Sin(t * 75f) * (1f - k), false,
                    (t, k) => Mathf.Min(1f, t / 0.005f) * (1f - k) * (1f - k));
            default:   // bobler: otte smaa plop i traek
                return Make(1.6f, (t, k) => { float q = Mathf.Repeat(t, 0.2f) / 0.2f; return 350f + 120f * Mathf.Sin(Mathf.Floor(t / 0.2f) * 2.4f) + 700f * q * q; }, false,
                    (t, k) => { float q = Mathf.Repeat(t, 0.2f) / 0.2f; return 0.6f * Mathf.Min(1f, q * 12f) * Mathf.Max(0f, 1f - q * 2f); });
        }
    }

    static float[] Make(float seconds, System.Func<float, float, float> pitch, bool brass, System.Func<float, float, float> volume)
    {
        int n = (int)(seconds * Rate);
        var d = new float[n];
        double phase = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate, k = i / (float)n;
            phase += pitch(t, k) / Rate;
            float w = (float)(phase - System.Math.Floor(phase)) * 2f * Mathf.PI, s = Mathf.Sin(w);
            if (brass) for (int h = 2; h <= 7; h++) s += Mathf.Sin(w * h) / h;
            d[i] = (float)System.Math.Tanh(s * (brass ? 0.8f : 0.9f)) * 0.6f * volume(t, k);
        }
        return d;
    }
}
