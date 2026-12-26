using System;
using UnityEngine;

/// <summary>
/// En edderkop der kravler. Den foeler sig frem med straaler og kan gaa paa gulv,
/// vaegge og moebler, uden NavMesh. Den maerker kun de usynlige flader paa laget
/// "ignore-player-col", som byggeren har lagt oven paa stuen.
///
/// Den kommer ALDRIG taettere paa end den afstand niveauet giver lov til. Kan den
/// ikke komme vaek, forsvinder den og dukker op et andet sted.
/// </summary>
public class EdderkoppeKryb : MonoBehaviour
{
    [Tooltip("Drejer modellen, saa hovedet er forrest")]
    public Transform pivot;
    public Animator animator;
    public Transform head, tail;
    [Tooltip("Hvor bred modellen er med ben i skala 1 (meter)")]
    public float modelSpan = 4.5f;

    [NonSerialized] public bool leaving;

    EdderkoppeRum room;
    Vector3 point, normal, forward;      // hvor den er, og hvilken vej den gaar
    float span, speed, pace, age, turn, turnLeft, pauseLeft, stepLeft, cornered, shrink;
    bool caged, walking, locomotion;
    Vector3 cage;
    float cageRadius;

    public float Span { get { return span; } }
    public Vector3 Point { get { return point; } }

    public void Spawn(EdderkoppeRum owner, Vector3 at, Vector3 up, float size)
    {
        room = owner;
        span = size;
        float scale = span / modelSpan;
        pivot.localScale = Vector3.one * scale;
        pivot.localRotation = Quaternion.identity;
        // Benene skal passe med farten. De store gaar roligt, ellers bliver de voldsomme
        pace = Mathf.Lerp(1.3f, 0.35f, Mathf.InverseLerp(0.05f, 0.9f, span)) * UnityEngine.Random.Range(0.85f, 1.15f);
        speed = 12f * scale * pace;

        Put(at, up);
        age = cornered = shrink = 0f;
        leaving = caged = false;
        pauseLeft = UnityEngine.Random.Range(0f, 1.5f);
        gameObject.SetActive(true);
        transform.localScale = Vector3.one * 0.02f;
        if (animator != null)
        {
            animator.applyRootMotion = false;   // var slaaet til i pakken: derfor gik de sidelaens
            animator.fireEvents = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.speed = pace;
            locomotion = false;
            foreach (var p in animator.parameters) if (p.name == "locomotion") locomotion = true;
        }
    }

    /// Spaerret inde paa et bord, under et glas.
    public void Cage(Vector3 middle, float radius)
    {
        caged = true;
        cage = middle;
        cageRadius = radius;
        Put(middle, Vector3.up);
    }

    void Put(Vector3 at, Vector3 up)
    {
        point = at;
        normal = up;
        forward = Flat(UnityEngine.Random.onUnitSphere, up);
        transform.position = at;
        transform.rotation = Quaternion.LookRotation(forward, normal);
    }

    static Vector3 Flat(Vector3 v, Vector3 up)
    {
        v = Vector3.ProjectOnPlane(v, up);
        if (v.sqrMagnitude < 0.0001f) v = Vector3.ProjectOnPlane(Mathf.Abs(up.y) < 0.9f ? Vector3.up : Vector3.forward, up);
        return v.normalized;
    }

    void Update()
    {
        if (room == null) return;
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        age += dt;

        // Vokser og krymper roligt. Intet hopper frem
        shrink = Mathf.MoveTowards(shrink, leaving ? 0f : 1f, dt * (leaving ? 4f : 1.2f));
        transform.localScale = Vector3.one * Mathf.Max(0.02f, Mathf.SmoothStep(0f, 1f, shrink));
        if (leaving)
        {
            if (shrink <= 0f) gameObject.SetActive(false);
            return;
        }

        float fast = 1f;
        var away = point - room.Feet;
        float flat = new Vector2(away.x, away.z).magnitude;
        bool close = !caged && flat < room.KeepAway + span * 0.5f;
        if (close)
        {
            pauseLeft = 0f;
            fast = 2f;
            forward = Vector3.RotateTowards(forward, Flat(away, normal), dt * 8f, 0f).normalized;
            cornered = flat < room.KeepAway * 0.75f ? cornered + dt : 0f;
            if (flat < room.KeepAway * 0.4f || cornered > 1f) { leaving = true; room.Replace(this); return; }
        }
        else
        {
            cornered = 0f;
            turnLeft -= dt;
            if (turnLeft <= 0f)
            {
                turnLeft = UnityEngine.Random.Range(0.4f, 1.8f);
                turn = UnityEngine.Random.Range(-70f, 70f);
                if (UnityEngine.Random.value < 0.22f) pauseLeft = UnityEngine.Random.Range(0.6f, 3.5f);
            }
            if (pauseLeft <= 0f) forward = Quaternion.AngleAxis(turn * dt, normal) * forward;
        }

        pauseLeft -= dt;
        walking = pauseLeft <= 0f;
        if (walking)
        {
            float step = speed * fast * dt;
            if (caged) WalkCaged(step); else Walk(step);
            stepLeft -= dt;
            if (stepLeft <= 0f) { stepLeft = 0.25f / Mathf.Max(0.3f, pace * fast); room.Step(point, span); }
        }

        float soft = 1f - Mathf.Exp(-14f * dt);
        transform.position = Vector3.Lerp(transform.position, point, soft);
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(Flat(forward, normal), normal), 1f - Mathf.Exp(-9f * dt));
        if (animator != null)
        {
            animator.speed = pace * (walking ? fast : 1f);
            if (locomotion) animator.SetFloat("locomotion", walking ? 1f : 0f, 0.1f, dt);
        }
    }

    void WalkCaged(float step)
    {
        var next = point + forward * step;
        if ((next - cage).magnitude > cageRadius)
            forward = Vector3.RotateTowards(forward, Flat(cage - point, Vector3.up), 0.25f, 0f).normalized;
        else point = next;
    }

    void Walk(float step)
    {
        float h = Mathf.Max(0.02f, span * 0.3f);
        var from = point + normal * h;
        RaycastHit hit;

        // Noget foran: kravl op ad det, eller drej
        if (Physics.Raycast(from, forward, out hit, span * 0.4f + step, room.Surfaces, QueryTriggerInteraction.Ignore)
            && Vector3.Dot(hit.normal, normal) < 0.8f)
        {
            if (room.Climb && hit.normal.y > -0.3f)
            {
                var up = normal;
                normal = hit.normal;
                point = hit.point;
                forward = Flat(up, normal);
            }
            else forward = Flat(Vector3.Reflect(forward, hit.normal) + hit.normal * 0.3f, normal);
            return;
        }

        var next = from + forward * step;
        if (Physics.Raycast(next, -normal, out hit, h * 2.6f, room.Surfaces, QueryTriggerInteraction.Ignore))
        {
            point = hit.point;
            if (Vector3.Dot(hit.normal, normal) < 0.999f) { normal = hit.normal; forward = Flat(forward, normal); }
        }
        else if (room.Climb && Physics.Raycast(point + forward * (step + h) - normal * h, -forward, out hit, step + h * 3f,
                                               room.Surfaces, QueryTriggerInteraction.Ignore)
                 && hit.normal.y > -0.3f)
        {
            // Ud over en kant
            var down = -normal;
            normal = hit.normal;
            point = hit.point;
            forward = Flat(down, normal);
        }
        else
        {
            // Ingen steder at gaa hen
            forward = Quaternion.AngleAxis(UnityEngine.Random.Range(100f, 200f), normal) * forward;
            if (!Physics.Raycast(from, -normal, h * 3f, room.Surfaces, QueryTriggerInteraction.Ignore)) { leaving = true; room.Replace(this); }
            return;
        }

        // Bliv i stuen, og ikke hoejere oppe end man kan foelge dem
        var home = Vector3.ProjectOnPlane(room.Inside(point, span * 0.5f) - point, normal);
        if (home.sqrMagnitude > 0.00001f)
        {
            forward = Vector3.RotateTowards(forward, home.normalized, 0.2f, 0f).normalized;
        }
    }

    void LateUpdate()
    {
        if (animator == null || room == null || age > 1.2f) return;
        if (age > 0.1f && head != null && tail != null)
        {
            var f = transform.InverseTransformDirection(head.position - tail.position);
            f.y = 0f;
            if (f.sqrMagnitude > 0f)
            {
                float wrong = Vector3.SignedAngle(f, Vector3.forward, Vector3.up);
                if (Mathf.Abs(wrong) > 4f) pivot.localRotation = Quaternion.Euler(0f, wrong, 0f) * pivot.localRotation;
            }
        }
        if (age > 1.1f) animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
    }
}
