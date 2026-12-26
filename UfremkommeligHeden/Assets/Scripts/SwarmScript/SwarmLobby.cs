using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Swarm-lobbyen: tag vaaben fra bordet, proev dem paa skiverne, vaelg hvordan
/// banen skal vaere, og tryk START. Det man holder eller har i hylstrene, kommer
/// med ind i SwarmRuntime.
///
/// Bygges af Tools -> AI -> Swarm -> Byg lobby og bane.
/// </summary>
public class SwarmLobby : MonoBehaviour
{
    public Transform standPoint;
    public SwarmButton difficulty, length, creatures, lightButton, start;
    public TMP_Text difficultyText, lengthText, creaturesText, lightText, resultText;
    [Tooltip("Skydeskiver at oeve sig paa")]
    public List<SwarmTarget> targets = new List<SwarmTarget>();
    public string arenaScene = "SwarmRuntime";
    [Header("Lyd")]
    public AudioClip ambienceClip;
    public AudioClip targetClip;

    readonly SwarmAmbience ambience = new SwarmAmbience();
    readonly Dictionary<SwarmTarget, float> tilt = new Dictionary<SwarmTarget, float>();
    AudioSource sound;
    AudioClip ding;
    float nextCheck;
    bool lit, leaving;

    IEnumerator Start()
    {
        difficulty.pressed += () => { SwarmSettings.difficulty = Next(SwarmSettings.difficulty, SwarmSettings.Difficulties.Length); Show(); };
        length.pressed += () => { SwarmSettings.length = Next(SwarmSettings.length, SwarmSettings.LengthNames.Length); Show(); };
        creatures.pressed += () => { SwarmSettings.creatures = Next(SwarmSettings.creatures, SwarmSettings.Creatures.Length); Show(); };
        lightButton.pressed += () => { SwarmSettings.light = Next(SwarmSettings.light, SwarmSettings.Lights.Length); Show(); };
        start.pressed += Go;
        sound = SwarmPlayer.Sound(gameObject, 0.35f);
        ding = targetClip != null ? targetClip : TorusRun.Tone("Skive", 1400f, 1100f, 0.25f);
        if (ambienceClip != null)
        {
            var birds = SwarmPlayer.Sound(gameObject, 0.9f);
            birds.clip = ambienceClip;
            birds.loop = true;
            birds.Play();
        }
        foreach (var t in targets)
        {
            var mine = t;
            tilt[mine] = 0f;
            mine.hit += (damage, where, melee) => { tilt[mine] = 1f; sound.PlayOneShot(ding); };
        }
        Show();

        yield return null;
        yield return null;
        if (SwarmPlayer.Place(standPoint) == null)
            Debug.LogWarning("[Swarm] Ingen VR-spiller. Brug Tools -> AI -> Swarm -> Proev Swarm nu.");
        ambience.Apply(false);
        lit = true;
    }

    void OnDestroy() { if (lit) ambience.Restore(); }

    static int Next(int i, int count) { return (i + 1) % count; }

    void Show()
    {
        difficultyText.text = Line("Sv\u00e6rhedsgrad", SwarmSettings.Difficulties[SwarmSettings.difficulty]);
        lengthText.text = Line("L\u00e6ngde", SwarmSettings.LengthNames[SwarmSettings.length]);
        creaturesText.text = Line("Fjender", SwarmSettings.Creatures[SwarmSettings.creatures]);
        lightText.text = Line("Lys", SwarmSettings.Lights[SwarmSettings.light]);

        string s = "";
        if (SwarmSettings.hasResult)
            s = (SwarmSettings.won ? "Sejr!" : "N\u00e5ede b\u00f8lge " + SwarmSettings.wave) + "   " + SwarmSettings.score + " point\n";
        resultText.text = s + "<size=75%>Rekord (" + SwarmSettings.Difficulties[SwarmSettings.difficulty] + "): " + SwarmSettings.Record + "</size>";
    }

    static string Line(string name, string value) { return "<size=60%>" + name + "</size>\n" + value; }

    void Go()
    {
        if (leaving) return;
        leaving = SwarmPlayer.Travel(gameObject.scene, arenaScene);
    }

    void Update()
    {
        if (Time.time > nextCheck) { nextCheck = Time.time + 1f; SwarmPlayer.PrepareWeapons(); }
        foreach (var t in targets)
        {
            if (t == null) continue;
            float k = tilt[t] = Mathf.MoveTowards(tilt[t], 0f, Time.deltaTime * 1.5f);
            t.transform.parent.localRotation = Quaternion.Euler(70f * k * k, 0f, 0f);
        }
    }
}
