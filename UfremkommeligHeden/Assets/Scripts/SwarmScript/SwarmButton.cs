using System;
using UnityEngine;

/// <summary>
/// En knap i lobbyen. Den kan trykkes med haanden, skydes paa, eller klikkes med
/// musen uden headset (DesktopInput kender BNG.Button).
/// </summary>
public class SwarmButton : BNG.Button
{
    [Tooltip("Pladen der skydes paa og bliver trykket ind")]
    public Transform plate;
    [Tooltip("Hvor langt pladen trykkes ind (meter)")]
    public float pushDepth = 0.04f;
    [Tooltip("Tom = et bip")]
    public AudioClip clickClip;

    public Action pressed;

    float ready, push;
    Vector3 rest;
    AudioSource sound;
    AudioClip click;

    // Start, Update og OnTriggerEnter afloeser dem i BNG.Button, som flytter knappen med fysik
    void Start()
    {
        if (plate != null)
        {
            rest = plate.localPosition;
            var target = plate.GetComponent<SwarmTarget>();
            if (target != null) target.hit += (damage, where, melee) => Press();
        }
        sound = SwarmPlayer.Sound(gameObject, 0.35f);
        click = clickClip != null ? clickClip : TorusRun.Tone("Klik", 500f, 750f, 0.09f);
        ready = Time.time + 1f;
    }

    void Update()
    {
        push = Mathf.MoveTowards(push, 0f, Time.deltaTime * 5f);
        if (plate != null) plate.localPosition = rest + Vector3.forward * (pushDepth * push);
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.GetComponent<BNG.Grabber>() != null || other.GetComponent<BNG.UITrigger>() != null) Press();
    }

    void OnTriggerExit(Collider other) { }

    public override void OnButtonDown() { Press(); }
    public override void OnButtonUp() { }

    void Press()
    {
        if (Time.time < ready) return;
        ready = Time.time + 0.35f;
        push = 1f;
        sound.PlayOneShot(click);
        if (pressed != null) pressed();
    }
}
