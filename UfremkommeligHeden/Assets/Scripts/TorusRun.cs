using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
using Random = UnityEngine.Random;

/// <summary>
/// RollMyBall: en kugle triller paa en kaempe torus (en donut paa hoejkant),
/// der langsomt drejer. Kuglen kan trille rundt om roeret, fra indersiden til
/// ydersiden, hvor omkredsen er stoerre og farten derfor hoejere.
///
/// DEN CIRKULAERE TYNGDEKRAFT
/// "Ned" er altid retningen ind mod det naermeste punkt paa cirklen midt inde i
/// roeret. Derfor kan kuglens plads beskrives med to vinkler og en hoejde:
///   phi    hvor langt fremme paa ringen
///   theta  hvor langt rundt om roeret (0 = indersiden, 180 = ydersiden)
///   hoejde hvor hoejt over overfladen (tyngdekraften traekker den mod 0)
/// Saa behoeves hverken Rigidbody eller MeshCollider, og kuglen kan aldrig
/// falde af eller klemmes fast.
///
/// VERDEN DREJER, IKKE SPILLEREN
/// Kuglen og spilleren staar stille. Torussen drejer (phi) og ruller (theta)
/// under dem. Det ser ens ud, men spillerens "op" er altid op, og det er
/// langt mildere for maven i VR.
///
/// Banen bygges af Tools -> AI -> RollMyBall -> Byg torus-banen.
/// </summary>
public class TorusRun : MonoBehaviour
{
    [Serializable]
    public class ObstacleType
    {
        [Tooltip("Skabelon med bunden i nulpunktet. Ligger under 'Skabeloner'")]
        public GameObject template;
        [Tooltip("Hvor bred den er at ramme (radius i meter)")]
        public float radius = 1f;
        [Tooltip("Hvor hoej den er. Lave ting kan man hoppe over")]
        public float height = 2f;
        [Tooltip("Hvor ofte den dukker op i forhold til de andre")]
        public float weight = 1f;
        [Tooltip("Hvor mange sekunder inde i turen den begynder at dukke op")]
        public float from = 0f;
        [Tooltip("Navnet der vises, naar den dukker op foerste gang. Tom = ingen besked")]
        public string world = "";
    }

    [Header("Torus (skal passe med meshet - byg banen igen hvis de aendres)")]
    public float ringRadius = 60f;
    public float tubeRadius = 15f;

    [Header("Fart")]
    [Tooltip("Hvor hurtigt torussen drejer fra start (grader pr. sekund)")]
    public float startSpin = 10f;
    public float maxSpin = 20f;
    [Tooltip("Hvor meget farten stiger pr. sekund")]
    public float spinRamp = 0.06f;
    [Tooltip("Hvor meget man selv kan give gas og bremse (0.35 = 35 procent)")]
    public float throttle = 0.35f;

    [Header("Vaekst")]
    [Tooltip("Hvor meget torussen vokser pr. sekund, med renters rente (0.01 = dobbelt saa stor hvert 70. sekund). Farten foelger med")]
    public float growthPerSecond = 0.01f;
    [Tooltip("Stoerste stoerrelse. 0 = intet loft, den bliver bare ved")]
    public float growthLimit = 0f;
    [Tooltip("Hvor meget tingene vokser med, saa de kan ses i tide ved hoej fart. 0 = slet ikke, 1 = lige saa meget som torussen")]
    public float thingsGrow = 0.35f;

    [Header("Kuglen")]
    public float ballRadius = 0.6f;
    [Tooltip("Hoejeste fart rundt om roeret (grader pr. sekund)")]
    public float maxSteer = 40f;
    public float steerAcceleration = 110f;
    public float steerDamping = 90f;
    public float gravity = 18f;
    public float jumpSpeed = 9f;

    [Header("Bane")]
    public int rows = 36;
    public int obstaclesPerRow = 5;
    [Tooltip("Der kommer flere forhindringer, naar torussen vokser, men hoejst saa mange pr. raekke")]
    public int maxObstaclesPerRow = 10;
    [Tooltip("Hvor ofte der dukker noget op lige foran kuglen (0-1)")]
    public float ambushChance = 0.7f;
    public int lives = 3;
    [Tooltip("Hvor mange meter bag kuglen ting til siden forsvinder. Spilleren staar 7 meter bag kuglen")]
    public float vanishBehind = 14f;
    public List<ObstacleType> obstacleTypes = new List<ObstacleType>();
    public GameObject coinTemplate;

    [Header("Puljen - faas kun med ud gennem portalen")]
    [Tooltip("Chance for at der kommer en moent i en raekke (0.2 = cirka 7 pr. omgang)")]
    public float coinChance = 0.2f;
    [Tooltip("XP for en guldmoent (dobbelt paa ydersiden)")]
    public int xpPerCoin = 5;
    [Tooltip("Sekunders TID for en blaa moent (dobbelt paa ydersiden)")]
    public float timePerCoin = 15f;
    public float coinScale = 1.6f;
    [Tooltip("Alt bliver mere vaerd undervejs: x2 efter saa mange sekunder, saa x3, x4 ...")]
    public float secondsPerMultiplier = 30f;

    [Tooltip("Saa meget vokser puljen, hver gang man lader portalen passere (0.2 = 20 procent)")]
    public float portalBonus = 0.2f;

    [Header("Kraefter")]
    [Tooltip("Chance for en kraft i en raekke uden moent (0.03 = cirka en pr. omgang)")]
    public float powerChance = 0.03f;
    public float magnetSeconds = 12f;
    public float slowSeconds = 5f;
    [Tooltip("Hvor meget farten falder til under slowmotion")]
    public float slowTo = 0.35f;

    [Header("Vejen ud")]
    [Tooltip("Portal der dukker op paa banen en gang pr. omgang. Tril igennem den for at rejse hjem")]
    public GameObject exitTemplate;
    public float exitRadius = 1.5f;
    [Tooltip("Hvor langt til siden for kuglen portalen dukker op (grader rundt om roeret)")]
    public float exitAngle = 28f;
    [Tooltip("Hvor stor portalen er i forhold til skabelonen (5 meter hoej)")]
    public float exitScale = 1.1f;
    [Tooltip("Slaa til for at goere portalen let at finde: guldstolper, lyd og besked. Fra = man skal selv holde oeje")]
    public bool exitHints = false;
    [Tooltip("Hold B (eller backspace) inde saa laenge for at rejse hjem midt i spillet")]
    public float holdToLeave = 1.5f;
    public string homeScene = "TutorialScenen";

    [Header("Henvisninger i scenen")]
    public Transform roll;
    public Transform spin;
    public Transform ball;
    public Transform standPoint;
    public GameObject testCamera;
    public TMP_Text hud;
    public TMP_Text message;

    // Ting der er paa vej lige mod spilleren, synker i jorden foer de naar
    // frem, saa et hus aldrig koerer gennem hovedet paa en. Ting ude til siden
    // faar lov at suse forbi og forsvinder foerst bag ryggen (vanishBehind).
    const float PathEnd = 5.5f;                    // meter bag kuglen, lige foran pladen
    const float PathInner = 4f, PathOuter = 6f;    // meter til siden
    const float HideRow = -25f;                    // grader
    const float ReappearBehind = -60f;   // grader
    const float CrowdAhead = 150f;       // grader: her ligger banen fast
    const float AmbushAhead = 110f;      // grader: her kommer baghold og moenter

    enum Power { Magnet, Shield, Slow }

    /// Den bedste tur, gemt 10 gange i sekundet. Ligger som fil paa maskinen.
    [Serializable]
    class GhostRun
    {
        public int score;
        public List<float> turned = new List<float>();
        public List<float> theta = new List<float>();
        public List<float> height = new List<float>();
    }

    const float GhostStep = 0.1f;

    class Thing
    {
        public Transform t;
        public float phi, theta, radius, height;
        public float grow;
        public bool on, coin, time, ambush;
        public Vector3 basePos;   // pladsen naar torussen er i stoerrelse 1
        public int row;
        public ObstacleType type;
        public Power power;
    }

    class Row
    {
        public float phi;
        public bool hidden, crowded, ambushed;
        public readonly List<Thing> things = new List<Thing>();
    }

    readonly List<Row> track = new List<Row>();
    InputAction move, jump, home;
    Thing exit;
    bool exitPlaced, leaving;
    float homeHeld;
    AudioSource sound;
    AudioClip coinClip, hitClip, jumpClip;
    MonoBehaviour locomotion;
    PlayerXp playerXp;
    Renderer ballRenderer;

    float spinAngle, theta, steer, height, climb, gas, slow = 1f;
    float currentSpin, invulnerable, overTime;
    int livesLeft, best, xpPot;
    float timePot, growth = 1f, travelled, runTime, points, newsTime;
    string news = "", lastWorld = "";
    Transform trackRoot, ghostBall, bubble;
    readonly List<Thing> powers = new List<Thing>();
    GhostRun ghost, recording = new GhostRun();
    float turned, magnetLeft, slowLeft, tempo = 1f;
    bool shield, exitPassed, runEnded, ghostBeaten;
    readonly Dictionary<ObstacleType, Stack<Transform>> pool = new Dictionary<ObstacleType, Stack<Transform>>();
    Transform torusMesh, planets;
    Vector3 planetScale;
    Camera view;
    float viewFar;
    Material torusMaterial;
    bool over;

    // ------------------------------------------------------------------
    // Geometri. Torussens akse er lokal X, og phi = 0 er nederst.

    static Vector3 Normal(float phiDeg, float thetaDeg)
    {
        float p = phiDeg * Mathf.Deg2Rad, t = thetaDeg * Mathf.Deg2Rad;
        var inward = new Vector3(0f, Mathf.Cos(p), -Mathf.Sin(p));
        return inward * Mathf.Cos(t) + Vector3.right * Mathf.Sin(t);
    }

    static Vector3 Forward(float phiDeg)
    {
        float p = phiDeg * Mathf.Deg2Rad;
        return new Vector3(0f, Mathf.Sin(p), Mathf.Cos(p));
    }

    /// Punkt paa torussen, set fra ringens centrum.
    public static Vector3 Point(float ring, float tube, float phiDeg, float thetaDeg)
    {
        float p = phiDeg * Mathf.Deg2Rad;
        var core = new Vector3(0f, -ring * Mathf.Cos(p), ring * Mathf.Sin(p));
        return core + Normal(phiDeg, thetaDeg) * tube;
    }

    /// Afstanden ind til ringens akse. Det er den der goer ydersiden hurtigere.
    float AxisDistance(float thetaDeg)
    {
        return (ringRadius - tubeRadius * Mathf.Cos(thetaDeg * Mathf.Deg2Rad)) * growth;
    }

    // ------------------------------------------------------------------

    void Awake()
    {
        move = new InputAction("Styr", InputActionType.Value, expectedControlType: "Vector2");
        move.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
            .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
        move.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
            .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
        move.AddBinding("<XRController>{LeftHand}/{Primary2DAxis}");
        move.AddBinding("<Gamepad>/leftStick");

        jump = new InputAction("Hop", InputActionType.Button);
        jump.AddBinding("<Keyboard>/space");
        jump.AddBinding("<XRController>{RightHand}/{PrimaryButton}");
        jump.AddBinding("<Gamepad>/buttonSouth");

        home = new InputAction("Hjem", InputActionType.Button);
        home.AddBinding("<Keyboard>/backspace");
        home.AddBinding("<XRController>{RightHand}/{SecondaryButton}");
        home.AddBinding("<Gamepad>/buttonEast");

        sound = gameObject.AddComponent<AudioSource>();
        sound.playOnAwake = false;
        sound.spatialBlend = 0f;
        sound.volume = 0.35f;
        coinClip = Tone("Moent", 880f, 1320f, 0.16f);
        jumpClip = Tone("Hop", 220f, 440f, 0.18f);
        hitClip = Tone("Bump", 140f, 45f, 0.35f);

        ballRenderer = ball.GetComponentInChildren<Renderer>();
        torusMesh = spin.Find("Torus");
        if (torusMesh != null)
        {
            torusMaterial = torusMesh.GetComponent<Renderer>().material;
            torusMesh.GetComponent<MeshFilter>().sharedMesh = FineTorus();
            // Meshet ruller med rundt om roeret, men drejer ikke: moenstret glider
            // hen over det i stedet. Saa er det altid finest lige under kuglen.
            torusMesh.SetParent(roll, false);
        }
        foreach (var go in gameObject.scene.GetRootGameObjects())
            if (go.name.StartsWith("Roterend planeter")) { planets = go.transform; planetScale = planets.localScale; }
        ghost = LoadGhost();
        if (ghost != null) best = ghost.score;
        if (coinTemplate != null) BuildTrack();
        Restart();
    }

    void OnEnable() { move.Enable(); jump.Enable(); home.Enable(); }
    void OnDisable() { move.Disable(); jump.Disable(); home.Disable(); }

    IEnumerator Start()
    {
        // SceneStuff flytter spilleren i sin Start. Vent til den er faerdig.
        yield return null;
        yield return null;

        playerXp = FindAnyObjectByType<PlayerXp>();
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player != null) TakeOverPlayer(player);
        else UseTestCamera();
        view = Camera.main;
        if (view != null) viewFar = view.farClipPlane;

        // To EventSystems paa een gang forstyrrer klipbordets knapper
        var systems = FindObjectsByType<UnityEngine.EventSystems.EventSystem>(FindObjectsSortMode.None);
        if (systems.Length > 1)
            foreach (var es in systems)
                if (es.gameObject.scene == gameObject.scene) es.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        // Spilleren skal kunne gaa igen, naar man rejser videre.
        if (locomotion is BNG.SmoothLocomotion s) s.AllowInput = true;
        if (view != null) view.farClipPlane = viewFar;
        move.Dispose();
        jump.Dispose();
        home.Dispose();
    }

    void TakeOverPlayer(GameObject player)
    {
        // AllowInput og ikke enabled: BNG's emulator flytter selv spilleren,
        // hvis SmoothLocomotion er slaaet helt fra.
        var smooth = player.GetComponentInChildren<BNG.SmoothLocomotion>();
        if (smooth != null && smooth.AllowInput) { smooth.AllowInput = false; locomotion = smooth; }

        var cc = player.GetComponentInChildren<CharacterController>();
        if (cc != null) cc.enabled = false;

        var body = player.transform;
        var cam = Camera.main;
        if (cam != null && cam.transform.IsChildOf(body))
        {
            body.Rotate(0f, standPoint.eulerAngles.y - cam.transform.eulerAngles.y, 0f, Space.World);
            var delta = standPoint.position - cam.transform.position;
            body.position += new Vector3(delta.x, 0f, delta.z);
        }
        else
        {
            body.position = new Vector3(standPoint.position.x, body.position.y, standPoint.position.z);
        }
        var p = body.position;
        p.y = standPoint.position.y + 1.2f;
        body.position = p;

        if (cc != null) cc.enabled = true;
    }

    /// Kun naar scenen koeres alene i editoren, uden TheBackgroundScene.
    void UseTestCamera()
    {
        if (testCamera == null) return;
        testCamera.SetActive(true);
        if (!XRSettings.isDeviceActive) return;

        var cam = testCamera.GetComponentInChildren<Camera>();
        var inputs = new List<XRInputSubsystem>();
        SubsystemManager.GetSubsystems(inputs);
        foreach (var i in inputs) i.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);

        cam.transform.localPosition = Vector3.zero;
        var driver = cam.gameObject.AddComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>();
        var pos = new InputAction("Hoved", InputActionType.Value, "<XRHMD>/centerEyePosition");
        var rot = new InputAction("Hovedretning", InputActionType.Value, "<XRHMD>/centerEyeRotation");
        pos.Enable();
        rot.Enable();
        driver.ignoreTrackingState = true;
        driver.positionInput = new InputActionProperty(pos);
        driver.rotationInput = new InputActionProperty(rot);
    }

    // ------------------------------------------------------------------
    // Banen

    void BuildTrack()
    {
        var root = new GameObject("Bane (laves naar spillet starter)").transform;
        root.SetParent(spin, false);
        trackRoot = root;

        if (exitTemplate != null)
        {
            var portal = Instantiate(exitTemplate, root);
            portal.SetActive(false);
            exit = new Thing { t = portal.transform, phi = 180f + 180f / rows, radius = exitRadius * exitScale, height = 5f * exitScale };
            if (exitHints) AddPosts(portal.transform);
        }

        // Guld giver XP, blaa giver TID
        var blue = new Material(coinTemplate.GetComponentInChildren<Renderer>(true).sharedMaterial);
        blue.SetColor("_BaseColor", new Color(0.15f, 0.55f, 1f));
        blue.SetColor("_EmissionColor", new Color(0.10f, 0.40f, 0.90f));

        BuildPowers();

        for (int r = 0; r < rows; r++)
        {
            var row = new Row { phi = r * 360f / rows };
            track.Add(row);

            // Den sidste i raekken er bagholdet, der dukker op foran kuglen.
            if (obstacleTypes.Count > 0)
                for (int i = 0; i <= maxObstaclesPerRow; i++)
                {
                    var th = new Thing { ambush = i == maxObstaclesPerRow, row = r };
                    Swap(th);
                    if (th.t != null) row.things.Add(th);
                }

            for (int i = 0; i < 2; i++)   // en guld og en blaa
            {
                var go = Instantiate(coinTemplate, root);
                go.SetActive(true);
                row.things.Add(new Thing { t = go.transform, radius = 0.9f * coinScale, height = 1.8f * coinScale, coin = true, time = i == 1, row = r });
                if (i == 1) go.GetComponentInChildren<Renderer>().sharedMaterial = blue;
            }
        }
    }

    /// Torus med tynde felter foran og under kuglen og store felter langt vaek.
    /// Ellers ville kuglen svaeve over kantede flader, naar torussen er enorm.
    Mesh FineTorus()
    {
        const int A = 160, B = 240;
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>();
        var tri = new List<int>();
        for (int i = 0; i <= A; i++)
        {
            float x = 2f * i / A - 1f;
            float phi = 180f * (0.05f * x + 0.95f * x * x * x);
            for (int j = 0; j <= B; j++)
            {
                float around = 360f * j / B;
                v.Add(Point(ringRadius, tubeRadius, phi, around));
                n.Add(Normal(phi, around));
                uv.Add(new Vector2(24f * phi / 360f, (float)j / B));
            }
        }
        int w = B + 1;
        for (int i = 0; i < A; i++)
            for (int j = 0; j < B; j++)
            {
                int a = i * w + j, ph = a + w, th = a + 1;
                tri.Add(a); tri.Add(ph); tri.Add(th);
                tri.Add(th); tri.Add(ph); tri.Add(ph + 1);
            }
        var mesh = new Mesh { name = "Torus (fin)" };
        mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    /// To hoeje guldstolper, saa portalen kan ses over traeerne.
    void AddPosts(Transform portal)
    {
        var gold = coinTemplate.GetComponentInChildren<Renderer>(true).sharedMaterial;
        for (int i = -1; i <= 1; i += 2)
        {
            var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            post.name = "Stolpe";
            Destroy(post.GetComponent<Collider>());
            post.GetComponent<Renderer>().sharedMaterial = gold;
            post.transform.SetParent(portal, false);
            post.transform.localPosition = new Vector3(i * (exitRadius + 0.7f), 5f, 0f);
            post.transform.localScale = new Vector3(0.35f, 5f, 0.35f);   // 10 meter hoej
        }
    }

    /// Vaelger blandt det der er laast op. Det nyeste kommer lidt oftere, saa
    /// man laegger maerke til at omgivelserne skifter.
    ObstacleType PickType()
    {
        float sum = 0f;
        foreach (var o in obstacleTypes) sum += Weight(o);
        float pick = Random.value * sum;
        ObstacleType last = null;
        foreach (var o in obstacleTypes)
        {
            float w = Weight(o);
            if (w <= 0f) continue;
            last = o;
            pick -= w;
            if (pick <= 0f) return o;
        }
        return last;
    }

    float Weight(ObstacleType o)
    {
        if (o.template == null || o.from > runTime) return 0f;
        return o.from > 0f && runTime - o.from < 40f ? o.weight * 3f : o.weight;
    }

    /// Giver pladsen en ny model. Brugte modeller genbruges, saa der ikke
    /// kommer hak i billedet af at oprette nye hele tiden.
    void Swap(Thing th)
    {
        var type = PickType();
        if (type == null || type == th.type) return;
        if (th.t != null)
        {
            th.t.gameObject.SetActive(false);
            Pool(th.type).Push(th.t);
        }
        var free = Pool(type);
        th.t = free.Count > 0 ? free.Pop() : Instantiate(type.template, trackRoot).transform;
        th.t.gameObject.SetActive(false);
        th.type = type;
        th.radius = type.radius;
        th.height = type.height;
        if (th.ambush && type.world.Length > 0 && type.world != lastWorld && runTime - type.from < 40f)
        {
            lastWorld = type.world;
            News(type.world);
        }
    }

    Stack<Transform> Pool(ObstacleType type)
    {
        if (!pool.TryGetValue(type, out var stack)) pool[type] = stack = new Stack<Transform>();
        return stack;
    }

    void FillRow(Row row)
    {
        row.ambushed = row.crowded = false;
        int obstacle = 0;
        int wanted = Mathf.Clamp(Mathf.RoundToInt(obstaclesPerRow * growth), 1, Mathf.Max(1, maxObstaclesPerRow));
        float start = Random.value * 360f;
        foreach (var th in row.things)
        {
            // Moenter og baghold bliver foerst lagt ud, naar raekken naermer sig
            if (th.coin || th.ambush || obstacle >= wanted)
            {
                th.on = false;
            }
            else
            {
                // Hver faar sin egen bid af omkredsen, saa der altid er huller
                float slice = 360f / wanted;
                Swap(th);
                Place(th, row.phi, start + slice * (obstacle + Random.Range(0.2f, 0.8f)), Random.value * 360f);
                th.on = true;
                obstacle++;
            }
            th.grow = 0f;
        }
    }

    void Place(Thing th, float phi, float thetaDeg, float yaw)
    {
        th.phi = phi;
        th.theta = Mathf.Repeat(thetaDeg, 360f);
        var n = Normal(phi, thetaDeg);
        th.basePos = Point(ringRadius, tubeRadius, phi, thetaDeg);
        th.t.localPosition = th.basePos * growth;
        th.t.localRotation = Quaternion.LookRotation(Forward(phi), n) * Quaternion.Euler(0f, yaw, 0f);
    }

    void Restart()
    {
        livesLeft = lives;
        points = 0f;
        runTime = 0f;
        newsTime = 0f;
        lastWorld = "";
        xpPot = 0;
        timePot = 0f;
        growth = 1f;
        ApplyGrowth();
        currentSpin = startSpin;
        steer = height = climb = 0f;
        slow = 1f;
        invulnerable = 0f;
        over = false;
        message.text = "";
        exitPlaced = false;
        if (exit != null) exit.on = false;

        turned = 0f;
        recording = new GhostRun();
        runEnded = ghostBeaten = shield = false;
        magnetLeft = slowLeft = 0f;
        tempo = 1f;
        foreach (var pw in powers) pw.on = false;

        foreach (var row in track)
        {
            FillRow(row);
            // Fri bane de foerste sekunder
            float ahead = Mathf.DeltaAngle(0f, row.phi - spinAngle);
            if (ahead > -10f && ahead < 35f)
                foreach (var th in row.things)
                    if (!th.coin) th.on = false;
        }
    }

    // ------------------------------------------------------------------

    void Update()
    {
        // Et hak i framerate maa ikke kunne springe over en forhindring
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        var input = Vector2.ClampMagnitude(move.ReadValue<Vector2>(), 1f);
        if (input.magnitude < 0.12f) input = Vector2.zero;
        bool jumpNow = jump.WasPressedThisFrame();

        if (over)
        {
            overTime += dt;
            slow = Mathf.MoveTowards(slow, 0f, dt);
            input = Vector2.zero;
            if (overTime > 0.8f && home.WasPressedThisFrame()) GoHome(false);
            if (jumpNow && overTime > 0.8f) { Restart(); jumpNow = false; }
        }
        else
        {
            slow = Mathf.MoveTowards(slow, 1f, dt * 0.5f);
            magnetLeft = Mathf.Max(0f, magnetLeft - dt);
            slowLeft = Mathf.Max(0f, slowLeft - dt);
            tempo = Mathf.MoveTowards(tempo, slowLeft > 0f ? slowTo : 1f, dt * 1.5f);

            // I slowmotion gaar banens eget ur ogsaa langsommere, men styringen goer ikke
            float clock = dt * tempo;
            currentSpin = Mathf.Min(maxSpin, currentSpin + spinRamp * clock);
            runTime += clock;
            growth *= 1f + growthPerSecond * clock;
            growth = Mathf.Min(growth, growthLimit > 0f ? growthLimit : 500f);   // 500 er kun et vaern mod regnefejl
            ApplyGrowth();
        }

        homeHeld = home.IsPressed() ? homeHeld + dt : 0f;
        if (homeHeld > holdToLeave) { homeHeld = 0f; GoHome(false); }

        MoveBall(input, jumpNow && !over, dt);
        MoveTrack(dt);
        MoveExit(dt);
        MovePowers(dt);
        MoveGhost();
        UpdateHud();
    }

    /// Traeer, huse og moenter vokser lidt med. Ellers er de kun prikker i det
    /// fjerne, indtil det er for sent at undvige. Hoppet foelger med.
    float ThingScale() { return Mathf.Pow(growth, thingsGrow); }

    /// Torussen vokser, men kuglen beholder sin stoerrelse.
    /// Den drejer lige saa mange grader som foer, saa overfladen faar mere fart paa.
    void ApplyGrowth()
    {
        roll.localPosition = new Vector3(0f, -tubeRadius * growth, 0f);
        spin.localPosition = new Vector3(0f, ringRadius * growth, 0f);
        if (torusMesh != null)
        {
            torusMesh.localPosition = spin.localPosition;
            torusMesh.localScale = Vector3.one * growth;
        }
        // Planeterne rykker udad i samme takt, saa torussen aldrig sluger dem
        if (planets != null) planets.localScale = planetScale * growth;
        if (view != null) view.farClipPlane = Mathf.Clamp(2500f * growth, viewFar, 60000f);
    }

    void MoveBall(Vector2 input, bool jumpNow, float dt)
    {
        gas = Mathf.MoveTowards(gas, input.y, dt * 2f);
        float omega = currentSpin * (1f + throttle * gas) * slow * tempo;
        float forwardSpeed = omega * Mathf.Deg2Rad * AxisDistance(theta);

        if (torusMaterial != null)
        {
            // Flere felter i moenstret, ellers ville store felter faa farten til at se lav ud
            int tiles = Mathf.Max(1, Mathf.RoundToInt(growth));
            torusMaterial.SetTextureScale("_BaseMap", new Vector2(tiles, 1f));
            torusMaterial.SetTextureOffset("_BaseMap", new Vector2(Mathf.Repeat(tiles * 24f * (spinAngle / 360f), 1f), 0f));
        }

        // Styring rundt om roeret. Faerre grader naar roeret er stort, ellers
        // ville et lille tryk sende kuglen hundreder af meter til siden.
        float turn = 1f / Mathf.Sqrt(growth);
        if (Mathf.Abs(input.x) > 0.01f)
            steer = Mathf.MoveTowards(steer, input.x * maxSteer * turn, steerAcceleration * turn * dt);
        else
            steer = Mathf.MoveTowards(steer, 0f, steerDamping * turn * dt);
        theta = Mathf.Repeat(theta + steer * dt, 360f);
        spinAngle = Mathf.Repeat(spinAngle + omega * dt, 360f);
        travelled = forwardSpeed * dt;
        turned += omega * dt;
        if (!over) points += travelled / 10f * Multiplier();

        // Tyngdekraft: altid ind mod roerets midte
        if (jumpNow && height <= 0f) { climb = jumpSpeed * Mathf.Sqrt(ThingScale()); sound.PlayOneShot(jumpClip); }
        climb -= gravity * dt;
        height += climb * dt;
        if (height <= 0f) { height = 0f; climb = 0f; }

        spin.localRotation = Quaternion.AngleAxis(spinAngle, Vector3.right);
        roll.localRotation = Quaternion.AngleAxis(theta, Vector3.forward);

        ball.localPosition = new Vector3(0f, ballRadius + height, 0f);
        float sideSpeed = steer * Mathf.Deg2Rad * tubeRadius * growth;
        ball.Rotate(transform.right, forwardSpeed * dt / ballRadius * Mathf.Rad2Deg, Space.World);
        ball.Rotate(transform.forward, -sideSpeed * dt / ballRadius * Mathf.Rad2Deg, Space.World);

        invulnerable = Mathf.Max(0f, invulnerable - dt);
        if (ballRenderer != null)
            ballRenderer.enabled = invulnerable <= 0f || Mathf.Repeat(invulnerable * 8f, 1f) > 0.4f;
    }

    void MoveTrack(float dt)
    {
        float axis = AxisDistance(theta);
        float big = ThingScale();
        foreach (var row in track)
        {
            float rowAhead = Mathf.DeltaAngle(0f, row.phi - spinAngle);

            // Bag ryggen paa spilleren faar raekken nyt indhold
            bool hide = rowAhead < HideRow && rowAhead > ReappearBehind;
            if (row.hidden && !hide) FillRow(row);
            row.hidden = hide;

            if (!row.crowded && rowAhead > 25f && rowAhead < CrowdAhead)
            {
                row.crowded = true;
                if (!over) Crowd(row);
            }
            if (!row.ambushed && rowAhead > 25f && rowAhead < AmbushAhead)
            {
                row.ambushed = true;
                if (!over)
                {
                    if (Random.value < ambushChance) Ambush(row);
                    if (Random.value < coinChance * (magnetLeft > 0f ? 2.5f : 1f)) DropCoin(row);
                    else if (runTime > 8f && Random.value < powerChance) DropPower(row);
                }
            }

            foreach (var th in row.things)
            {
                float ahead = Mathf.DeltaAngle(0f, th.phi - spinAngle);
                float metres = ahead * Mathf.Deg2Rad * axis;

                th.grow = Mathf.MoveTowards(th.grow, th.on ? 1f : 0f, dt * (th.on ? 2.5f : 8f));
                float size = Mathf.SmoothStep(0f, 1f, th.grow);
                if (hide) size = 0f;
                else if (ahead < 0f && ahead > ReappearBehind) size *= Remaining(th, metres);

                bool visible = size > 0.01f;
                if (th.t.gameObject.activeSelf != visible) th.t.gameObject.SetActive(visible);
                if (!visible) continue;
                if (magnetLeft > 0f && th.coin && th.on && metres > 0f) Attract(th, metres, dt);
                th.t.localPosition = th.basePos * growth;
                th.t.localScale = Vector3.one * ((th.coin ? size * coinScale : size) * big);
                if (th.coin) th.t.Rotate(0f, 150f * dt, 0f, Space.Self);

                if (!over && th.on && Mathf.Abs(metres) < 8f * big + travelled) CheckHit(th, metres);
            }
        }
    }

    /// Portalen hjem. Den staar altid lidt til siden, saa man selv vaelger den.
    void MoveExit(float dt)
    {
        if (exit == null) return;
        float ahead = Mathf.DeltaAngle(0f, exit.phi - spinAngle);
        float metres = ahead * Mathf.Deg2Rad * AxisDistance(theta);

        if (!exitPlaced && !over && ahead > 40f && ahead < 130f)
        {
            exitPlaced = true;
            exitPassed = false;
            float turn = exitAngle / Mathf.Sqrt(growth);
            float at = theta + (Random.value < 0.5f ? -turn : turn);
            Place(exit, exit.phi, at, 0f);
            exit.grow = 0f;
            exit.on = true;
            if (exitHints) sound.PlayOneShot(jumpClip);

            // Fri vej ind til den
            foreach (var row in track)
                foreach (var th in row.things)
                    if (!th.coin && Mathf.Abs(Mathf.DeltaAngle(th.phi, exit.phi)) < 12f
                        && Mathf.Abs(Mathf.DeltaAngle(th.theta, at)) < 18f / growth) th.on = false;
        }
        if (exitPlaced && !exitPassed && !over && !leaving && ahead < 0f && metres < -3f)
        {
            // Man lod den gaa. Det er modigt, og det skal betale sig.
            exitPassed = true;
            if (xpPot > 0 || timePot > 0f)
            {
                if (xpPot > 0) xpPot = Mathf.Max(xpPot + 1, Mathf.RoundToInt(xpPot * (1f + portalBonus)));
                timePot *= 1f + portalBonus;
                News("Portalen gik forbi: puljen +" + Mathf.RoundToInt(portalBonus * 100f) + "%");
                sound.PlayOneShot(coinClip);
            }
        }
        if (exitPlaced && ahead < HideRow) { exitPlaced = false; exit.on = false; exit.grow = 0f; }

        exit.grow = Mathf.MoveTowards(exit.grow, exit.on ? 1f : 0f, dt * 1.5f);
        float size = Mathf.SmoothStep(0f, 1f, exit.grow);
        if (ahead < 0f) size *= Remaining(exit, metres);
        bool visible = size > 0.01f;
        if (exit.t.gameObject.activeSelf != visible) exit.t.gameObject.SetActive(visible);
        exit.t.localPosition = exit.basePos * growth;
        if (visible) exit.t.localScale = Vector3.one * (size * exitScale * ThingScale());

        if (over || !exit.on || Mathf.Abs(Closest(metres)) > 0.8f || height > exit.height * ThingScale()) return;
        float side = Mathf.DeltaAngle(theta, exit.theta) * Mathf.Deg2Rad * tubeRadius * growth;
        if (Mathf.Abs(side) < exit.radius * ThingScale()) GoHome(true);
    }

    /// Samme maade som portalerne i TutorialScenen skifter scene paa.
    /// Kun portalen udbetaler puljen. B-knappen er en noedudgang uden gevinst.
    void GoHome(bool payOut)
    {
        if (leaving) return;
        if (SceneManager.sceneCount < 2)
        {
            // Scenen koeres alene i editoren - der er ikke noget hjem
            Debug.Log("[RollMyBall] Udgangen virker kun, naar man kommer fra TheBackgroundScene.");
            return;
        }
        leaving = true;
        EndRun();
        if (payOut)
        {
            if (playerXp == null) playerXp = FindAnyObjectByType<PlayerXp>();
            if (playerXp != null)
            {
                playerXp.GainXP(xpPot);
                playerXp.PlayTimeLeft += timePot;
            }
        }
        sound.PlayOneShot(coinClip);
        SceneLoaderHede.lastLoadedScene = homeScene;
        SceneManager.UnloadSceneAsync(gameObject.scene);
        SceneManager.LoadScene(homeScene, LoadSceneMode.Additive);
    }

    /// Hvor meget der er tilbage af en ting bag kuglen: 1 = hele, 0 = vaek.
    float Remaining(Thing th, float metres)
    {
        float side = Mathf.Abs(Mathf.DeltaAngle(theta, th.theta)) * Mathf.Deg2Rad * tubeRadius * growth;
        // Traeer er tynde at ramme, men kronen er bred
        float half = Mathf.Max(th.radius, th.height * 0.4f) * ThingScale();
        side -= Mathf.Max(0f, half - 2f);   // brede ting skal laengere ud for at gaa fri
        float clear = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(PathInner, PathOuter, side));
        float inPath = Mathf.Clamp01((metres + PathEnd) / (half * 1.2f));   // forkanten naar aldrig pladen
        float beside = Mathf.InverseLerp(-vanishBehind - 5f, -vanishBehind, metres);
        return Mathf.Lerp(inPath, beside, clear);
    }

    /// Paa en stor torus er der langt mellem tingene. Hent dem der staar mere end
    /// 60 meter ude til siden ind foran kuglen, saa der altid er noget at undvige.
    void Crowd(Row row)
    {
        float half = 60f / (tubeRadius * growth) * Mathf.Rad2Deg;
        if (half >= 180f) return;
        if (exitPlaced && Mathf.Abs(Mathf.DeltaAngle(row.phi, exit.phi)) < 12f) return;
        foreach (var th in row.things)
        {
            if (th.coin || th.ambush || !th.on) continue;
            if (Mathf.Abs(Mathf.DeltaAngle(theta, th.theta)) <= half) continue;
            Swap(th);
            Place(th, row.phi, theta + Random.Range(-half, half), Random.value * 360f);
            th.grow = 0f;
        }
    }

    /// En sjaelden moent, altid saa langt til siden at man skal vaelge at gaa efter den.
    void DropCoin(Row row)
    {
        bool time = Random.value < 0.5f;
        float away = Random.Range(12f, 40f) / Mathf.Sqrt(growth);
        if (Random.value < 0.5f) away = -away;
        foreach (var th in row.things)
        {
            if (!th.coin || th.time != time) continue;
            Place(th, row.phi + 180f / rows, theta + away, 0f);
            th.grow = 0f;
            th.on = true;
        }
    }

    // ------------------------------------------------------------------
    // Kraefter

    Material Paint(Material source, Color color, float glow)
    {
        var m = new Material(source);
        m.SetColor("_BaseColor", color);
        m.SetColor("_EmissionColor", new Color(color.r * glow, color.g * glow, color.b * glow));
        return m;
    }

    static Transform Part(PrimitiveType shape, Transform parent, Material mat, Vector3 pos, Vector3 scale, Vector3 turn)
    {
        var go = GameObject.CreatePrimitive(shape);
        Destroy(go.GetComponent<Collider>());
        var rend = go.GetComponent<Renderer>();
        rend.sharedMaterial = mat;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.transform.localRotation = Quaternion.Euler(turn);
        return go.transform;
    }

    void BuildPowers()
    {
        var solid = coinTemplate.GetComponentInChildren<Renderer>(true).sharedMaterial;
        var glass = Resources.Load<Material>("RollMyBall/Spoegelse");
        if (glass == null) glass = solid;
        var red = Paint(solid, new Color(0.95f, 0.12f, 0.12f), 0.5f);
        var white = Paint(solid, new Color(0.95f, 0.95f, 0.95f), 0.4f);
        var purple = Paint(solid, new Color(0.60f, 0.25f, 1f), 0.6f);
        var green = Paint(solid, new Color(0.20f, 1f, 0.40f), 0.6f);
        var greenGlass = Paint(glass, new Color(0.30f, 1f, 0.45f, 0.35f), 0.25f);

        // Hestesko-magnet
        var magnet = AddPower(Power.Magnet);
        Part(PrimitiveType.Cube, magnet, red, new Vector3(0f, 0.7f, 0f), new Vector3(1.8f, 0.5f, 0.5f), Vector3.zero);
        for (int i = -1; i <= 1; i += 2)
        {
            Part(PrimitiveType.Cube, magnet, red, new Vector3(i * 0.65f, 1.4f, 0f), new Vector3(0.5f, 1f, 0.5f), Vector3.zero);
            Part(PrimitiveType.Cube, magnet, white, new Vector3(i * 0.65f, 2.1f, 0f), new Vector3(0.5f, 0.4f, 0.5f), Vector3.zero);
        }

        // Skjold: en boble med en kerne
        var bubbleThing = AddPower(Power.Shield);
        Part(PrimitiveType.Sphere, bubbleThing, greenGlass, new Vector3(0f, 1.4f, 0f), Vector3.one * 2.2f, Vector3.zero);
        Part(PrimitiveType.Cube, bubbleThing, green, new Vector3(0f, 1.4f, 0f), Vector3.one * 0.7f, new Vector3(45f, 0f, 45f));

        // Slowmotion: et ur
        var clock = AddPower(Power.Slow);
        Part(PrimitiveType.Cylinder, clock, purple, new Vector3(0f, 1.4f, 0f), new Vector3(2.2f, 0.10f, 2.2f), new Vector3(90f, 0f, 0f));
        Part(PrimitiveType.Cylinder, clock, white, new Vector3(0f, 1.4f, 0f), new Vector3(1.8f, 0.14f, 1.8f), new Vector3(90f, 0f, 0f));
        Part(PrimitiveType.Cube, clock, purple, new Vector3(0f, 1.7f, 0f), new Vector3(0.14f, 0.7f, 0.4f), Vector3.zero);
        Part(PrimitiveType.Cube, clock, purple, new Vector3(0.22f, 1.4f, 0f), new Vector3(0.5f, 0.14f, 0.4f), Vector3.zero);

        // Boblen om kuglen, naar man har skjoldet
        bubble = Part(PrimitiveType.Sphere, transform, greenGlass, Vector3.zero, Vector3.one * ballRadius * 3f, Vector3.zero);
        bubble.name = "Skjold om kuglen";
        bubble.gameObject.SetActive(false);

        // Spoegelset
        ghostBall = Part(PrimitiveType.Sphere, trackRoot, glass, Vector3.zero, Vector3.one * ballRadius * 2f, Vector3.zero);
        ghostBall.name = "Spoegelse";
        ghostBall.gameObject.SetActive(false);
    }

    Transform AddPower(Power power)
    {
        var t = new GameObject("Kraft " + power).transform;
        t.SetParent(trackRoot, false);
        t.gameObject.SetActive(false);
        powers.Add(new Thing { t = t, power = power, radius = 1.3f, height = 2.8f });
        return t;
    }

    void DropPower(Row row)
    {
        // Kun en ad gangen paa banen
        foreach (var pw in powers) if (pw.on) return;
        if (powers.Count == 0) return;
        var pick = powers[Random.Range(0, powers.Count)];
        float away = Random.Range(10f, 30f) / Mathf.Sqrt(growth);
        if (Random.value < 0.5f) away = -away;
        Place(pick, row.phi + 180f / rows, theta + away, 0f);
        pick.grow = 0f;
        pick.on = true;
    }

    void MovePowers(float dt)
    {
        float axis = AxisDistance(theta);
        float big = ThingScale();
        foreach (var th in powers)
        {
            float ahead = Mathf.DeltaAngle(0f, th.phi - spinAngle);
            float metres = ahead * Mathf.Deg2Rad * axis;
            if (th.on && ahead < HideRow) { th.on = false; th.grow = 0f; }

            th.grow = Mathf.MoveTowards(th.grow, th.on ? 1f : 0f, dt * (th.on ? 2.5f : 8f));
            float size = Mathf.SmoothStep(0f, 1f, th.grow);
            if (ahead < 0f) size *= Remaining(th, metres);
            bool visible = size > 0.01f;
            if (th.t.gameObject.activeSelf != visible) th.t.gameObject.SetActive(visible);
            if (!visible) continue;
            th.t.localPosition = th.basePos * growth;
            th.t.localScale = Vector3.one * (size * big);
            th.t.Rotate(0f, 60f * dt, 0f, Space.Self);

            if (over || !th.on || Mathf.Abs(metres) > 8f * big + travelled) continue;
            float near = Closest(metres);
            float side = Mathf.DeltaAngle(theta, th.theta) * Mathf.Deg2Rad * tubeRadius * growth;
            float reach = th.radius * big + ballRadius;
            if (near * near + side * side > reach * reach || height > th.height * big) continue;
            th.on = false;
            Give(th.power);
        }

        bubble.gameObject.SetActive(shield && !over);
        bubble.position = ball.position;
    }

    void Give(Power power)
    {
        sound.PlayOneShot(jumpClip);
        if (power == Power.Magnet) { magnetLeft = magnetSeconds; News("Magnet!"); }
        else if (power == Power.Shield) { shield = true; News("Skjold!"); }
        else { slowLeft = slowSeconds; News("Slowmotion!"); }
    }

    /// Traekker moenten hen i kuglens bane, saa den er fremme naar kuglen er det.
    void Attract(Thing th, float metres, float dt)
    {
        float speed = travelled / Mathf.Max(dt, 0.0001f);
        float arrival = metres / Mathf.Max(speed, 1f);
        if (arrival > 1.5f) return;
        th.theta = Mathf.Repeat(th.theta + Mathf.DeltaAngle(th.theta, theta) * Mathf.Clamp01(3f * dt / Mathf.Max(arrival, dt)), 360f);
        th.basePos = Point(ringRadius, tubeRadius, th.phi, th.theta);
    }

    void News(string text)
    {
        news = text;
        newsTime = 4f;
    }

    // ------------------------------------------------------------------
    // Spoegelset

    static string GhostPath()
    {
        return System.IO.Path.Combine(Application.persistentDataPath, "rollmyball_rekord.json");
    }

    static GhostRun LoadGhost()
    {
        try
        {
            if (!System.IO.File.Exists(GhostPath())) return null;
            var g = JsonUtility.FromJson<GhostRun>(System.IO.File.ReadAllText(GhostPath()));
            bool ok = g != null && g.turned.Count > 1 && g.theta.Count == g.turned.Count && g.height.Count == g.turned.Count;
            return ok ? g : null;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[RollMyBall] Kunne ikke laese rekorden: " + e.Message);
            return null;
        }
    }

    /// Slutter turen og gemmer den, hvis den er den bedste. Sand ved ny rekord.
    bool EndRun()
    {
        if (runEnded) return false;
        runEnded = true;
        if (Score() <= best || recording.turned.Count < 2) return false;
        best = Score();
        recording.score = best;
        ghost = recording;
        try { System.IO.File.WriteAllText(GhostPath(), JsonUtility.ToJson(ghost)); }
        catch (Exception e) { Debug.LogWarning("[RollMyBall] Kunne ikke gemme rekorden: " + e.Message); }
        return true;
    }

    void MoveGhost()
    {
        if (!over && !runEnded)
            while (recording.turned.Count * GhostStep <= runTime)
            {
                recording.turned.Add(turned);
                recording.theta.Add(theta);
                recording.height.Add(height);
            }

        bool show = false;
        if (ghost != null && !over && !runEnded)
        {
            float at = runTime / GhostStep;
            int i = Mathf.FloorToInt(at);
            if (i + 1 < ghost.turned.Count)
            {
                float k = at - i;
                float ahead = Mathf.Lerp(ghost.turned[i], ghost.turned[i + 1], k) - turned;
                float its = Mathf.LerpAngle(ghost.theta[i], ghost.theta[i + 1], k);
                float up = Mathf.Lerp(ghost.height[i], ghost.height[i + 1], k);
                float metres = ahead * Mathf.Deg2Rad * AxisDistance(its);
                float side = Mathf.Abs(Mathf.DeltaAngle(theta, its)) * Mathf.Deg2Rad * tubeRadius * growth;

                // Ikke naar den er en halv omgang vaek, og aldrig gennem spillerens hoved
                bool inFace = metres < -4f && metres > -10f && side < 3f;
                show = Mathf.Abs(ahead) < 120f && !inFace;
                if (show)
                {
                    float phi = spinAngle + ahead;
                    ghostBall.localPosition = Point(ringRadius, tubeRadius, phi, its) * growth + Normal(phi, its) * (ballRadius + up);
                }
            }
            else if (!ghostBeaten)
            {
                ghostBeaten = true;
                News("Du har overlevet din rekordtur!");
            }
        }
        if (ghostBall != null && ghostBall.gameObject.activeSelf != show) ghostBall.gameObject.SetActive(show);
    }

    /// Lad noget skyde op foran kuglen, der hvor den er paa vej hen.
    void Ambush(Row row)
    {
        if (exitPlaced && Mathf.Abs(Mathf.DeltaAngle(row.phi, exit.phi)) < 12f) return;
        float target = theta + Random.Range(-12f, 12f) / growth;
        foreach (var th in row.things)
            if (!th.coin && !th.ambush && th.on && Mathf.Abs(Mathf.DeltaAngle(th.theta, target)) < 22f / growth) return;
        foreach (var th in row.things)
        {
            if (!th.ambush) continue;
            Swap(th);
            Place(th, row.phi, target, Random.value * 360f);
            th.grow = 0f;
            th.on = true;
        }
    }

    /// Ved hoej fart kan en ting naa forbi kuglen paa et enkelt billede. Brug det
    /// naermeste punkt paa vejen siden sidst, saa intet springes over.
    float Closest(float metres)
    {
        return metres >= 0f ? metres : Mathf.Min(0f, metres + travelled);
    }

    void CheckHit(Thing th, float metres)
    {
        metres = Closest(metres);
        float side = Mathf.DeltaAngle(theta, th.theta) * Mathf.Deg2Rad * tubeRadius * growth;
        float reach = th.radius * ThingScale() + ballRadius * 0.8f;
        if (metres * metres + side * side > reach * reach) return;
        if (height > th.height * ThingScale() * 0.8f) return;

        if (th.coin)
        {
            // Ydersiden er hurtigere og farligere, saa den giver dobbelt
            int value = (Mathf.Cos(theta * Mathf.Deg2Rad) < 0f ? 2 : 1) * Multiplier();
            points += value * 50;
            if (th.time) timePot += value * timePerCoin;
            else xpPot += value * xpPerCoin;
            th.on = false;
            sound.PlayOneShot(coinClip);
            return;
        }

        if (invulnerable > 0f) return;
        th.on = false;
        sound.PlayOneShot(hitClip);
        if (shield)
        {
            shield = false;
            invulnerable = 1f;
            News("Skjoldet tog det");
            return;
        }
        livesLeft--;
        invulnerable = 2f;
        slow = 0.35f;
        currentSpin = Mathf.Max(startSpin, currentSpin * 0.8f);
        if (livesLeft <= 0) GameOver();
    }

    int Score() { return Mathf.FloorToInt(points); }

    /// Jo laengere man toer blive, jo mere er det hele vaerd.
    int Multiplier() { return 1 + Mathf.FloorToInt(runTime / Mathf.Max(1f, secondsPerMultiplier)); }

    void GameOver()
    {
        over = true;
        overTime = 0f;
        invulnerable = 0f;
        bool record = EndRun();
        string lost = xpPot > 0 || timePot > 0f
            ? "Du tabte " + xpPot + " XP og " + Mathf.RoundToInt(timePot) + " sek. TID\n" : "";
        xpPot = 0;
        timePot = 0f;
        message.text = "SLUT\n<size=60%>" + lost + Score() + " point" +
                       (record ? "\nNY REKORD!" : " - rekord " + best) +
                       "\nA / mellemrum: proev igen\nB / backspace: hjem</size>";
    }

    void UpdateHud()
    {
        float kmh = currentSpin * (1f + throttle * gas) * slow * tempo * Mathf.Deg2Rad * AxisDistance(theta) * 3.6f;
        hud.text = "Point " + Score() + "    x" + Multiplier() + "    Liv " + Mathf.Max(0, livesLeft) + "    " + Mathf.RoundToInt(kmh) + " km/t";
        if (!over) hud.text += "\n<size=80%>I puljen: " + xpPot + " XP og " + Mathf.RoundToInt(timePot) + " sek. TID</size>";
        if (!over && (magnetLeft > 0f || slowLeft > 0f || shield))
            hud.text += "\n<size=80%>" + (shield ? "Skjold   " : "")
                + (magnetLeft > 0f ? "Magnet " + Mathf.CeilToInt(magnetLeft) + "   " : "")
                + (slowLeft > 0f ? "Slowmotion " + Mathf.CeilToInt(slowLeft) : "") + "</size>";
        newsTime -= Time.deltaTime;
        if (newsTime > 0f && !over) hud.text += "\n" + news;
        if (homeHeld > 0.2f) hud.text += "\nHold for at rejse hjem...";
        else if (exitHints && exit != null && exit.on && !over && Mathf.DeltaAngle(0f, exit.phi - spinAngle) > 0f)
            hud.text += Mathf.DeltaAngle(theta, exit.theta) < 0f ? "\nPortal hjem til venstre" : "\nPortal hjem til h\u00f8jre";
    }

    public static AudioClip Tone(string name, float from, float to, float seconds)
    {
        const int rate = 44100;
        int n = Mathf.CeilToInt(rate * seconds);
        var data = new float[n];
        float phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float k = i / (float)n;
            phase += 2f * Mathf.PI * Mathf.Lerp(from, to, k) / rate;
            data[i] = Mathf.Sin(phase) * (1f - k) * Mathf.Min(1f, i / 200f);
        }
        var clip = AudioClip.Create(name, n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
