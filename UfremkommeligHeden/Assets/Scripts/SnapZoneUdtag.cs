// SnapZoneUdtag - gor det muligt at tage en genstand UD af en SnapZone.
//
// Hvorfor dette er noedvendigt: naar SnapZone griber en genstand, kalder den
// disableGrabbable(), som slaar alle genstandens collidere fra og saetter
// grab.enabled = false. Genstanden er altsaa usynlig for haanden saa laenge
// den staar i zonen. Man kan ikke tage fat i den direkte.
//
// BNG loeser det ved at gore ZONEN gribbar: haanden griber zonen, og en
// GrabAction-proxy kalder SnapZone.GrabEquipped(), som slipper genstanden og
// lagger den i haanden. Saadan er HolsterRight sat op.
//
// BNG's egen GrabAction kraever at OnGrabEvent kobles op i Inspector. Det kan
// et editor-script kun gore gennem UnityEventTools med staerkt typede
// delegates, og det er skroebeligt at generere. Denne komponent gor det samme,
// men bundet fast til SnapZone paa samme objekt - intet at koble op.
using UnityEngine;
using BNG;

[RequireComponent(typeof(SnapZone))]
public class SnapZoneUdtag : GrabbableEvents
{
    SnapZone zone;

    // base.Awake() saetter GrabbableEvents' egne felter (grab og input).
    // Uden override blev de aldrig sat.
    protected override void Awake()
    {
        base.Awake();
        zone = GetComponent<SnapZone>();
    }

    public override void OnGrab(Grabber grabber)
    {
        base.OnGrab(grabber);

        if (zone == null) zone = GetComponent<SnapZone>();
        if (zone == null || grabber == null) return;

        // Zonen skal aldrig selv ligge i haanden - den er kun en genvej.
        if (grab != null) grab.DropItem(grabber, false, false);

        // Har haanden travlt med noget andet, lad den passe sig selv.
        if (grabber.RemoteGrabbingItem || grabber.HoldingItem) return;

        zone.GrabEquipped(grabber);
    }
}
