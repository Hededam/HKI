using BNG;
using TMPro;
using UnityEngine;

/// <summary>En plads paa en hylde. Skiltet skifter, naar der staar noget paa den.</summary>
public class TroldePlads : MonoBehaviour
{
    public SnapZone zone;
    public TMP_Text skilt;
    public Renderer plade;
    public Material tom, optaget;
    [TextArea] public string opgave;

    Grabbable shown;
    bool first = true;
    float next;

    void Update()
    {
        if (Time.time < next || zone == null) return;
        next = Time.time + 0.2f;
        var held = zone.HeldItem;
        if (!first && held == shown) return;
        first = false;
        shown = held;
        if (skilt != null) skilt.text = held == null ? opgave : Navn(held);
        if (plade != null) plade.sharedMaterial = held == null ? tom : optaget;
    }

    public static string Navn(Grabbable g)
    {
        var t = g.GetComponent<TroldeTing>();
        if (t == null || string.IsNullOrEmpty(t.titel)) return g.name;
        return string.IsNullOrEmpty(t.lavetAf) ? t.titel : t.titel + "\n<size=75%>af " + t.lavetAf + "</size>";
    }
}
