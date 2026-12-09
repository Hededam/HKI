// GalleriGenstand - sikkerhedsline for en udstillet model.
//
// I et galleri med elever bliver ting tabt. Falder en model gennem
// gulvet eller triller den vaek, kan den ikke saettes tilbage igen, og
// soklen staar tom resten af timen. Dette script henter den hjem:
// enten ind i sin egen SnapZone, hvis den er fri, ellers til det sted
// den stod.
//
// Scriptet gor intet, saa laenge modellen holdes eller staar i en zone.
using UnityEngine;
using BNG;

public class GalleriGenstand : MonoBehaviour
{
    [Tooltip("Soklens SnapZone. Modellen vender hjem hertil.")]
    public SnapZone HomeZone;

    [Tooltip("Falder modellen under denne hojde, hentes den hjem.")]
    public float HentHjemUnderY = -20f;

    [Tooltip("Ligger modellen stille paa gulvet saa mange sekunder, hentes den hjem. 0 = fra.")]
    public float HentHjemEfterSekunder = 0f;

    Grabbable grabbable;
    Rigidbody rb;
    Vector3 hjemPosition;
    Quaternion hjemRotation;
    float stilleTid;

    void Start()
    {
        grabbable = GetComponent<Grabbable>();
        rb = GetComponent<Rigidbody>();
        hjemPosition = transform.position;
        hjemRotation = transform.rotation;
    }

    void Update()
    {
        if (ErIRo()) { stilleTid = 0f; return; }

        if (transform.position.y < HentHjemUnderY) { HentHjem(); return; }

        if (HentHjemEfterSekunder > 0f)
        {
            bool staarStille = rb == null || rb.linearVelocity.sqrMagnitude < 0.01f;
            stilleTid = staarStille ? stilleTid + Time.deltaTime : 0f;
            if (stilleTid > HentHjemEfterSekunder) HentHjem();
        }
    }

    // Modellen passer sig selv, naar den holdes eller staar i en zone.
    bool ErIRo()
    {
        if (grabbable != null && grabbable.BeingHeld) return true;
        if (HomeZone != null && HomeZone.HeldItem == grabbable) return true;
        return false;
    }

    public void HentHjem()
    {
        stilleTid = 0f;

        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        // Er soklen fri, saettes modellen tilbage paa plads.
        if (HomeZone != null && HomeZone.HeldItem == null && grabbable != null)
        {
            HomeZone.GrabGrabbable(grabbable);
            return;
        }

        // Ellers laegges den bare tilbage, hvor den stod.
        transform.position = hjemPosition;
        transform.rotation = hjemRotation;
    }
}
