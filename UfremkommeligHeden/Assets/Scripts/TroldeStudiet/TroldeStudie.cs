using System.Collections;
using System.Collections.Generic;
using BNG;
using TMPro;
using UnityEngine;
using UnityEngine.Video;

/// <summary>
/// Styrer TroldeStudiet. Stilles en ting paa anmelderbordet, taelles der ned, ON AIR
/// taendes, filmen koerer paa storskaermen, og trolden siger noget. Tages den vaek,
/// slukkes der igen. Scenen bygges af Assets/Editor/Setup/TroldeStudieBuilder.cs.
/// </summary>
public class TroldeStudie : MonoBehaviour
{
    public Transform standPoint;
    [Tooltip("Her lander man, naar man kommer tilbage gennem troldespejlet")]
    public Transform spejlPlads;
    public SnapZone anmelderbord;

    [Header("ON AIR")]
    public List<Renderer> lamper = new List<Renderer>();
    public Material lampeTaendt, lampeSlukket;
    public TMP_Text onAirTekst;

    [Header("Storskaerm")]
    public Renderer skaerm;
    public TMP_Text skaermTekst, titelTekst;
    [Tooltip("Bruges naar tingen ikke har sin egen film. Tom = testbillede")]
    public VideoClip standardFilm;
    [Range(0f, 1f)] public float lydstyrke = 0.6f;

    [Header("Trolden")]
    public TMP_Text taleboble;
    [TextArea] public string velkomst;
    [TextArea] public List<string> replikker = new List<string>();

    [Header("Pynt")]
    public Renderer spejl;
    public Color spejlFarve = new Color(0.35f, 0.15f, 0.9f);
    public List<Transform> planeter = new List<Transform>();

    [Tooltip("Tiden paa armbaandet staar stille i studiet")]
    public bool stopTiden = true;

    readonly SwarmAmbience ambience = new SwarmAmbience();
    bool lit;
    PlayerXp playerXp;
    Grabbable shown;
    Coroutine show;
    VideoPlayer video;
    AudioSource speaker, effects;
    RenderTexture picture;
    Texture2D testCard;
    Material screenMat, mirrorMat;
    AudioClip beep, start, stop;
    int lastLine = -1;

    void Awake()
    {
        effects = SwarmPlayer.Sound(gameObject, 0.3f);
        beep = TorusRun.Tone("Nedtaelling", 660f, 660f, 0.12f);
        start = TorusRun.Tone("Vi er paa", 523f, 1046f, 0.45f);
        stop = TorusRun.Tone("Tak for i dag", 600f, 300f, 0.35f);
        if (spejl != null) mirrorMat = spejl.material;
        if (skaerm != null)
        {
            screenMat = skaerm.material;
            picture = new RenderTexture(1280, 720, 0);
            picture.Create();
            testCard = TestCard();

            speaker = skaerm.gameObject.AddComponent<AudioSource>();
            speaker.playOnAwake = false;
            speaker.spatialBlend = 1f;
            speaker.minDistance = 3f;
            speaker.maxDistance = 25f;
            speaker.volume = lydstyrke;

            video = skaerm.gameObject.AddComponent<VideoPlayer>();
            video.playOnAwake = false;
            video.isLooping = false;
            video.renderMode = VideoRenderMode.RenderTexture;
            video.targetTexture = picture;
            video.aspectRatio = VideoAspectRatio.FitInside;
            video.audioOutputMode = VideoAudioOutputMode.AudioSource;
            video.loopPointReached += FilmDone;
        }
        Off();
    }

    IEnumerator Start()
    {
        // Vent til den forrige scene er helt vaek
        yield return null;
        yield return null;
        bool mirror = TroldeSpejl.HentFra() != null && spejlPlads != null;
        if (SwarmPlayer.Place(mirror ? spejlPlads : standPoint) == null)
            Debug.LogWarning("[TroldeStudiet] Ingen VR-spiller. Brug Tools -> AI -> TroldeStudiet -> Proev nu.");
        playerXp = FindAnyObjectByType<PlayerXp>();
        ambience.Apply(true);
        lit = true;
    }

    void OnDestroy()
    {
        if (lit) ambience.Restore();
        if (video != null) { video.loopPointReached -= FilmDone; video.targetTexture = null; }
        if (picture != null) { picture.Release(); Destroy(picture); }
        if (testCard != null) Destroy(testCard);
        if (screenMat != null) Destroy(screenMat);
        if (mirrorMat != null) Destroy(mirrorMat);
    }

    void Update()
    {
        if (stopTiden && playerXp != null) playerXp.PlayTimeLeft += Time.deltaTime;

        if (mirrorMat != null)
        {
            float k = 0.55f + 0.3f * Mathf.Sin(Time.time * 0.9f) + 0.15f * Mathf.Sin(Time.time * 2.3f);
            mirrorMat.SetColor("_EmissionColor", spejlFarve * k);
        }
        foreach (var p in planeter)
            if (p != null) p.Rotate(0f, 9f * Time.deltaTime, 0f, Space.World);

        var held = anmelderbord != null ? anmelderbord.HeldItem : null;
        if (held == shown) return;
        shown = held;
        if (show != null) { StopCoroutine(show); show = null; }
        if (held == null)
        {
            effects.PlayOneShot(stop);
            Off();
        }
        else show = StartCoroutine(Show(held));
    }

    IEnumerator Show(Grabbable item)
    {
        Off();
        for (int i = 3; i > 0; i--)
        {
            if (skaermTekst != null) skaermTekst.text = i.ToString();
            effects.PlayOneShot(beep);
            yield return new WaitForSeconds(0.7f);
        }
        effects.PlayOneShot(start);
        Lamps(true);

        var thing = item.GetComponent<TroldeTing>();
        if (titelTekst != null) titelTekst.text = TroldePlads.Navn(item);
        Say(thing != null && !string.IsNullOrEmpty(thing.anmeldelse) ? thing.anmeldelse : Line());
        if (skaermTekst != null) skaermTekst.text = "";

        var clip = thing != null && thing.film != null ? thing.film : standardFilm;
        if (video == null) yield break;
        if (clip == null) { Picture(testCard); yield break; }

        // Sort foerst, ellers ses det sidste billede fra forrige film
        var old = RenderTexture.active;
        RenderTexture.active = picture;
        GL.Clear(true, true, Color.black);
        RenderTexture.active = old;
        video.clip = clip;
        video.controlledAudioTrackCount = 1;
        video.EnableAudioTrack(0, true);
        video.SetTargetAudioSource(0, speaker);
        video.Prepare();
        float wait = 0f;
        while (!video.isPrepared && wait < 6f) { wait += Time.deltaTime; yield return null; }
        if (!video.isPrepared)
        {
            Debug.LogWarning("[TroldeStudiet] Filmen '" + clip.name + "' kunne ikke afspilles her.");
            Picture(testCard);
            yield break;
        }
        Picture(picture);
        video.Play();
    }

    void FilmDone(VideoPlayer v)
    {
        Picture(null);
        if (skaermTekst != null) skaermTekst.text = "Tak fordi I s\u00e5 med!";
        Lamps(false);
    }

    void Off()
    {
        if (video != null) video.Stop();
        Picture(null);
        Lamps(false);
        if (skaermTekst != null) skaermTekst.text = "TROLDESTUDIET";
        if (titelTekst != null) titelTekst.text = "";
        Say(velkomst);
    }

    void Picture(Texture t)
    {
        if (screenMat == null) return;
        screenMat.SetTexture("_BaseMap", t);
        screenMat.SetColor("_BaseColor", t != null ? Color.white : new Color(0.03f, 0.02f, 0.07f));
    }

    void Lamps(bool on)
    {
        foreach (var l in lamper) if (l != null) l.sharedMaterial = on ? lampeTaendt : lampeSlukket;
        if (onAirTekst != null) onAirTekst.color = on ? Color.white : new Color(0.45f, 0.3f, 0.3f);
    }

    void Say(string text) { if (taleboble != null) taleboble.text = text; }

    string Line()
    {
        if (replikker.Count == 0) return "";
        int i = Random.Range(0, replikker.Count);
        if (i == lastLine) i = (i + 1) % replikker.Count;
        lastLine = i;
        return replikker[i];
    }

    static Texture2D TestCard()
    {
        var bars = new[] { Color.white, Color.yellow, Color.cyan, Color.green, Color.magenta, Color.red, Color.blue, Color.black };
        var t = new Texture2D(bars.Length, 1, TextureFormat.RGBA32, false);
        t.filterMode = FilterMode.Point;
        t.wrapMode = TextureWrapMode.Clamp;
        t.SetPixels(bars);
        t.Apply();
        return t;
    }
}
