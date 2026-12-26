using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Granat. Kastes den, springer den naar den rammer en fjende, eller to sekunder
/// efter. Trykker man paa aftraekkeren mens man holder den, taender man lunten.
/// </summary>
public class SwarmGrenade : BNG.GrabbableEvents
{
    public float damage = 160f;
    public float radius = 6f;
    public float fuse = 2f;
    [Tooltip("Gennemsigtigt materiale til ildkuglen")]
    public Material flash;
    [Tooltip("Ekstra effekt, for eksempel roeg. Kan vaere tom")]
    public GameObject effect;
    [Tooltip("Tom = et beregnet brag")]
    public AudioClip boomClip;

    float left = -1f, nextBeep;
    bool thrown, exploded;
    AudioSource sound;
    AudioClip beep, boom;
    Rigidbody body;

    void Start()
    {
        body = GetComponent<Rigidbody>();
        sound = SwarmPlayer.Sound(gameObject, 0.7f);
        sound.spatialBlend = 0.6f;
        beep = TorusRun.Tone("Bip", 1200f, 1200f, 0.06f);
        boom = boomClip != null ? boomClip : SwarmPlayer.Boom("Brag", 1.1f, 0.02f);
    }

    public override void OnTriggerDown()
    {
        base.OnTriggerDown();
        Ignite(fuse + 0.8f);
    }

    public override void OnRelease()
    {
        base.OnRelease();
        if (isActiveAndEnabled) StartCoroutine(WasItThrown());
    }

    IEnumerator WasItThrown()
    {
        // Farten bliver foerst sat lige efter man slipper
        yield return new WaitForFixedUpdate();
        yield return new WaitForFixedUpdate();
        if (grab.BeingHeld || GetComponentInParent<BNG.SnapZone>() != null) yield break;
        if (body != null && !body.isKinematic && body.linearVelocity.magnitude > 2f)
        {
            thrown = true;
            Ignite(fuse);
        }
    }

    void Ignite(float seconds)
    {
        if (left < 0f || seconds < left) left = seconds;
    }

    void Update()
    {
        if (exploded || left < 0f) return;
        left -= Time.deltaTime;
        nextBeep -= Time.deltaTime;
        if (nextBeep <= 0f) { nextBeep = Mathf.Clamp(left * 0.25f, 0.08f, 0.5f); sound.PlayOneShot(beep, 0.5f); }
        if (left <= 0f) Explode();
    }

    void OnCollisionEnter(Collision c)
    {
        if (thrown && c.gameObject.GetComponent<SwarmEnemy>() != null) Explode();
    }

    void Explode()
    {
        if (exploded) return;
        exploded = true;
        if (grab.BeingHeld) grab.DropItem(false, true);
        StartCoroutine(Blast());
    }

    IEnumerator Blast()
    {
        var at = transform.position;
        foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = false;
        foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
        if (body != null) body.isKinematic = true;
        sound.pitch = Random.Range(0.85f, 1.1f);
        sound.PlayOneShot(boom);
        SwarmPlayer.Vibrate(0.6f, 0.2f);

        var seen = new HashSet<SwarmTarget>();
        foreach (var c in Physics.OverlapSphere(at, radius, ~0, QueryTriggerInteraction.Ignore))
        {
            var t = c.GetComponent<SwarmTarget>();
            if (t == null || !seen.Add(t)) continue;
            float near = 1f - Vector3.Distance(at, c.ClosestPoint(at)) / radius;
            t.DealDamage(damage * Mathf.Clamp01(0.35f + near));
        }

        if (effect != null)
        {
            var fx = Instantiate(effect, at, Quaternion.identity, transform);
            fx.SetActive(true);
        }
        var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(ball.GetComponent<Collider>());
        ball.transform.SetParent(transform, true);
        ball.transform.position = at;
        var rend = ball.GetComponent<Renderer>();
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var mat = flash != null ? new Material(flash) : rend.material;
        rend.sharedMaterial = mat;
        var lamp = ball.AddComponent<Light>();
        lamp.color = new Color(1f, 0.6f, 0.25f);
        lamp.range = radius * 2.5f;

        for (float t = 0f; t < 0.45f; t += Time.deltaTime)
        {
            float k = t / 0.45f;
            ball.transform.localScale = Vector3.one * (radius * 1.3f * Mathf.Sqrt(k) + 0.1f);
            mat.SetColor("_BaseColor", new Color(1f, 0.55f - 0.3f * k, 0.15f, 0.75f * (1f - k)));
            mat.SetColor("_EmissionColor", new Color(3f, 1.4f, 0.4f) * (1f - k));
            lamp.intensity = 8f * (1f - k);
            yield return null;
        }
        Destroy(ball);
        Destroy(mat);
        yield return new WaitForSeconds(2.2f);
        Destroy(gameObject);
    }
}
