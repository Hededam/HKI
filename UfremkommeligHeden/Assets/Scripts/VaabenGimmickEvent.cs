using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Dit eget udfald til VaabenGimmick. Saet den paa et tomt objekt i en scene, saa er den med
/// i puljen, saa laenge scenen er aaben. I TheBackgroundScene gaelder den alle steder.
/// Alt er valgfrit: brug kun en lyd, kun en prefab, kun events, eller det hele.
/// </summary>
[AddComponentMenu("HKI/Vaaben-gimmick event")]
public class VaabenGimmickEvent : MonoBehaviour
{
    public static readonly List<VaabenGimmickEvent> Alle = new List<VaabenGimmickEvent>();

    [Tooltip("Vis altid denne, mens du tester")]
    public bool visAltid;
    [Tooltip("Hvor laenge det varer. Vaabnet kan ikke skyde imens")]
    public float sekunder = 5f;

    [Header("Ting")]
    [Tooltip("Dukker op, naar man trykker af, og forsvinder igen bagefter")]
    public GameObject prefab;
    [Tooltip("Til: sidder i haanden i stedet for vaabnet. Fra: kommer ud af loebet og er fri")]
    public bool iHaanden = true;
    public bool skjulVaabnet = true;
    [Tooltip("Grader. X = vip op/ned, Y = drej til siden, Z = rul")]
    public Vector3 drejning;
    [Tooltip("Meter. X = hoejre, Y = op, Z = frem")]
    public Vector3 flytning;
    public float stoerrelse = 1f;

    [Header("Lyd")]
    public AudioClip lyd;
    [Tooltip("Spilles, hvis man trykker af igen, mens det varer")]
    public AudioClip lydVedTryk;

    [Header("Events")]
    public UnityEvent vedStart;
    public UnityEvent vedTryk;
    public UnityEvent vedSlut;

    void OnEnable() { Alle.Add(this); }
    void OnDisable() { Alle.Remove(this); }
}
