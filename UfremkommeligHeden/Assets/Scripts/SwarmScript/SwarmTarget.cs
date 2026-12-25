using System;
using UnityEngine;

/// <summary>
/// Goer at BNG's vaaben kan ramme noget i Swarm. Vaabnene leder efter en
/// Damageable paa det de rammer, og denne sender skaden videre i stedet for selv
/// at holde styr paa liv. BNG's egen udgave ville ogsaa give XP og slette objektet.
///
/// Skal sidde paa SAMME objekt som collideren.
/// </summary>
public class SwarmTarget : BNG.Damageable
{
    /// skade, sted, om det var et slag med et naervaaben
    public Action<float, Vector3, bool> hit;

    // Skjuler Start i Damageable, som ellers leder efter Gamestuff
    void Start() { }

    public override void DealDamage(float damageAmount)
    {
        Send(damageAmount, transform.position, false);
    }

    public override void DealDamage(float damageAmount, Vector3? hitPosition = null, Vector3? hitNormal = null,
                                    bool reactToHit = true, GameObject sender = null, GameObject receiver = null)
    {
        bool melee = false;
        if (sender != null)
        {
            // Pistolen kan baade skyde og slaa. Et slag har DamageColliderens skade.
            var blow = sender.GetComponent<BNG.DamageCollider>();
            var gun = sender.GetComponent<BNG.RaycastWeapon>();
            melee = blow != null && (gun == null || !Mathf.Approximately(gun.Damage, damageAmount));
        }
        Send(damageAmount, hitPosition ?? transform.position, melee);
    }

    public override void DestroyThis() { }

    void Send(float damage, Vector3 where, bool melee)
    {
        if (hit != null) hit(damage, where, melee);
    }
}
