using System;
using UnityEngine;

/// <summary>En slags fjende. Listen ligger paa SwarmGame og laves af byggeren.</summary>
[Serializable]
public class SwarmKind
{
    public string name = "";
    [Tooltip("Skabelon under 'Skabeloner', med SwarmEnemy, collider og SwarmTarget")]
    public GameObject template;
    public bool spider, boss, flying;
    public float health = 30f;
    public float speed = 3f;
    public float damage = 8f;
    [Tooltip("Hvor taet paa den skal vaere for at bide (meter)")]
    public float reach = 1.4f;
    [Tooltip("Hvor meget plads den fylder (radius i meter)")]
    public float size = 0.6f;
    [Tooltip("Sekunder mellem skud. 0 = skyder ikke")]
    public float shootEvery = 0f;
    public int points = 10, xp = 5;
    [Tooltip("Sekunders TID man faar for den")]
    public float seconds = 2f;
    [Tooltip("Hvor meget den fylder i en boelge. Tunge fjender koster mere")]
    public float cost = 1f;
    public int fromWave = 1;
    [Header("Animation. Tom = modellen hopper af sted")]
    public string runState = "", attackState = "", dieState = "";
    public float attackSeconds = 0.9f;
    [Header("Lyd")]
    public SwarmVoice voice = new SwarmVoice();
}

/// <summary>
/// En fjende i Swarm. Ingen NavMesh: banen er flad, og den styrer selv uden om
/// soejlerne og de andre fjender. Saa skal der heller ikke bages noget.
/// </summary>
public class SwarmEnemy : MonoBehaviour
{
    [Tooltip("Drejer modellen. Ligger mellem roden og selve modellen")]
    public Transform pivot;
    public Animator animator;
    [Tooltip("Bruges til at finde ud af, hvad der er forrest paa modellen")]
    public Transform head, tail;

    enum State { Off, Run, Attack, Dying }

    [NonSerialized] public SwarmKind kind;
    SwarmGame game;
    State state = State.Off;
    Collider body;
    Renderer[] skins;
    MaterialPropertyBlock red;
    Vector3 pivotRest;
    float health, age, timer, shoot, strafe, wobble, flash, meleeReady, speed, height, stepLeft, callLeft, cryReady;
    int hops;
    bool bitten, flashing;
    int current;

    public bool Alive { get { return state == State.Run || state == State.Attack; } }
    public bool Gone { get { return state == State.Off; } }
    public Vector3 Center { get { return body != null ? body.bounds.center : transform.position; } }
    public float HitRadius { get { return body != null ? Mathf.Max(body.bounds.extents.x, body.bounds.extents.y) : 0.5f; } }

    void Awake()
    {
        body = GetComponent<Collider>();
        skins = GetComponentsInChildren<Renderer>(true);
        red = new MaterialPropertyBlock();
        red.SetColor("_BaseColor", new Color(1f, 0.25f, 0.2f));
        pivotRest = pivot.localPosition;
        GetComponent<SwarmTarget>().hit += Hit;
    }

    public void Spawn(SwarmGame owner, SwarmKind what, Vector3 at, float healthScale, float speedScale)
    {
        game = owner;
        kind = what;
        health = kind.health * healthScale;
        speed = kind.speed * speedScale * UnityEngine.Random.Range(0.9f, 1.1f);
        age = timer = flash = 0f;
        meleeReady = 0f;
        shoot = kind.shootEvery * UnityEngine.Random.Range(0.6f, 1.2f);
        strafe = UnityEngine.Random.value < 0.5f ? -1f : 1f;
        wobble = UnityEngine.Random.value * 10f;
        height = kind.flying ? UnityEngine.Random.Range(2.1f, 3.6f) : 0f;
        at.y = height;
        transform.position = at;
        transform.rotation = Look(game.Feet - at);
        transform.localScale = Vector3.one * 0.05f;
        pivot.localPosition = pivotRest;
        pivot.localRotation = Quaternion.identity;
        gameObject.SetActive(true);
        body.enabled = true;
        state = State.Run;
        if (animator != null)
        {
            animator.applyRootMotion = false;   // ellers skrider den af sted paa egen haand
            animator.fireEvents = false;        // pakkens fodtrin kalder et script, vi ikke bruger
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.Rebind();
            foreach (var p in animator.parameters)
                if (p.name == "locomotion" && p.type == AnimatorControllerParameterType.Float) animator.SetFloat("locomotion", 1f);
        }
        Play(kind.runState, 0f);
        stepLeft = 0.5f;
        cryReady = 0f;
        callLeft = kind.boss ? 0.4f : UnityEngine.Random.Range(1f, 6f);
    }

    bool Say(SwarmSound s, bool minor)
    {
        return game.Sounds != null && game.Sounds.At(s, Center, minor, kind.boss ? 2.5f : 1f);
    }

    static Quaternion Look(Vector3 dir)
    {
        dir.y = 0f;
        return dir.sqrMagnitude < 0.001f ? Quaternion.identity : Quaternion.LookRotation(dir);
    }

    void Play(string name, float blend)
    {
        if (animator == null || string.IsNullOrEmpty(name)) return;
        current = Animator.StringToHash(name);
        if (animator.HasState(0, current)) animator.CrossFadeInFixedTime(current, blend, 0, 0f);
        else current = 0;
    }

    // ------------------------------------------------------------------

    void Update()
    {
        if (game == null || state == State.Off) return;
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        age += dt;
        timer += dt;

        Flash(dt);
        if (state == State.Dying) { Dying(); return; }

        // Vokser frem, saa den ikke bare staar der pludselig
        transform.localScale = Vector3.one * Mathf.SmoothStep(0.05f, 1f, age / 0.5f);

        var to = game.Feet - transform.position;
        to.y = 0f;
        float away = to.magnitude;
        var dir = away > 0.01f ? to / away : transform.forward;

        if (game.Over) { Move(-dir * 0.3f, dir, dt); return; }
        if (kind.shootEvery > 0f && age > 1f) Shoot(dt, away);
        callLeft -= dt;
        if (callLeft <= 0f)
        {
            callLeft = UnityEngine.Random.Range(4f, 10f);
            Say(kind.voice.call, !kind.boss);
        }

        if (state == State.Attack)
        {
            float k = timer / Mathf.Max(0.1f, kind.attackSeconds);
            if (!bitten && k > 0.45f)
            {
                bitten = true;
                if (away < kind.reach + 0.5f) game.Hurt(kind.damage);
            }
            if (animator == null) pivot.localPosition = pivotRest + Vector3.forward * (Mathf.Sin(Mathf.Clamp01(k) * Mathf.PI) * kind.size * 0.7f);
            if (k >= 1f)
            {
                state = State.Run;
                timer = 0f;
                pivot.localPosition = pivotRest;
                Play(kind.runState, 0.15f);
            }
            transform.rotation = Quaternion.Slerp(transform.rotation, Look(dir), dt * 6f);
            return;
        }

        if (kind.flying)
        {
            float wanted = 8f;
            var go = away > wanted + 1.5f ? dir : away < wanted - 1.5f ? -dir : Vector3.zero;
            go += Vector3.Cross(Vector3.up, dir) * (strafe * 0.6f);
            Move(go, dir, dt);
        }
        else if (away <= kind.reach && timer > 0.35f)
        {
            state = State.Attack;
            timer = 0f;
            bitten = false;
            Play(kind.attackState, 0.1f);
            if (!Say(kind.voice.attack, false)) game.Bark(transform.position);
        }
        else Move(away > kind.reach * 0.8f ? dir : Vector3.zero, dir, dt);

        // Nogle loebeanimationer er ikke sat til at gentage sig selv
        if (animator != null && current != 0 && !animator.IsInTransition(0))
        {
            var s = animator.GetCurrentAnimatorStateInfo(0);
            if (!s.loop && s.normalizedTime >= 0.98f) animator.Play(current, 0, 0f);
        }
    }

    void Move(Vector3 dir, Vector3 toPlayer, float dt)
    {
        var p = transform.position;
        foreach (var pillar in game.pillars)
        {
            if (pillar == null) continue;
            float gap = pillar.lossyScale.x * 0.5f + kind.size + 0.25f;
            var rel = pillar.position - p;
            rel.y = 0f;
            float ahead = Vector3.Dot(rel, dir);
            if (ahead > 0f && ahead < 6f)
            {
                var side = rel - dir * ahead;
                float off = side.magnitude;
                if (off < gap)
                {
                    var turn = off > 0.05f ? -side / off : Vector3.Cross(Vector3.up, dir) * strafe;
                    dir += turn * (1.6f * (1f - off / gap) + 0.3f);
                }
            }
        }
        if (dir.sqrMagnitude > 1f) dir.Normalize();

        var push = Vector3.zero;
        foreach (var other in game.Enemies)
        {
            if (other == this || !other.Alive || other.kind.flying != kind.flying) continue;
            var d = p - other.transform.position;
            d.y = 0f;
            float room = kind.size + other.kind.size, dist = d.magnitude;
            if (dist < room && dist > 0.001f) push += d / dist * (1f - dist / room);
        }
        p += (dir * speed + Vector3.ClampMagnitude(push, 1f) * 3f) * dt;

        foreach (var pillar in game.pillars)
        {
            if (pillar == null) continue;
            var d = p - pillar.position;
            d.y = 0f;
            float gap = pillar.lossyScale.x * 0.5f + kind.size;
            if (d.magnitude < gap && d.sqrMagnitude > 0.0001f)
            {
                var edge = pillar.position + d.normalized * gap;
                p.x = edge.x;
                p.z = edge.z;
            }
        }
        var middle = game.transform.position;
        var flat = new Vector3(p.x - middle.x, 0f, p.z - middle.z);
        if (flat.magnitude > game.arenaRadius - 1f)
        {
            flat = flat.normalized * (game.arenaRadius - 1f);
            p.x = middle.x + flat.x;
            p.z = middle.z + flat.z;
            strafe = -strafe;
        }
        p.y = middle.y + (kind.flying ? height + Mathf.Sin((age + wobble) * 2f) * 0.35f : 0f);
        transform.position = p;

        var face = kind.flying || dir.sqrMagnitude < 0.01f ? toPlayer : dir;
        transform.rotation = Quaternion.Slerp(transform.rotation, Look(face), 1f - Mathf.Exp(-7f * dt));

        if (animator != null && dir.sqrMagnitude > 0.05f)
        {
            stepLeft -= dt;
            if (stepLeft <= 0f)
            {
                stepLeft = kind.voice.stepEvery * UnityEngine.Random.Range(0.8f, 1.2f);
                if ((p - game.Feet).sqrMagnitude < 20f * 20f) Say(kind.voice.step, true);
            }
        }
        if (animator == null)
        {
            // Elevernes modeller har ingen animationer, saa de hopper eller svaever
            float t = (age + wobble) * (kind.flying ? 5f : Mathf.Max(5f, 3f * speed / Mathf.Max(0.6f, kind.size)));
            if (kind.flying) pivot.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.5f) * 6f, 0f, Mathf.Sin(t) * 12f);
            else
            {
                int landed = (int)(t / Mathf.PI);
                if (landed != hops) { hops = landed; Say(kind.voice.step, true); }
                pivot.localPosition = pivotRest + Vector3.up * (Mathf.Abs(Mathf.Sin(t)) * kind.size * 0.28f);
                pivot.localRotation = Quaternion.Euler(Mathf.Sin(t * 2f) * 6f, 0f, Mathf.Sin(t) * 5f);
            }
        }
    }

    void LateUpdate()
    {
        if (animator == null || state == State.Off || age > 0.8f) return;
        // Pakkernes modeller vender ikke ens. Maal retningen paa knoglerne lige efter
        // den er dukket op, og drej modellen paa plads.
        if (head != null && tail != null)
        {
            var f = head.position - tail.position;
            f.y = 0f;
            if (f.sqrMagnitude > 0.0001f)
            {
                float wrong = Vector3.SignedAngle(f, transform.forward, Vector3.up);
                if (Mathf.Abs(wrong) > 4f) pivot.Rotate(0f, wrong, 0f, Space.World);
            }
        }
        if (age > 0.7f) animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
    }

    void Shoot(float dt, float away)
    {
        shoot -= dt;
        if (shoot > 0f || away > 24f) return;
        shoot = kind.shootEvery * UnityEngine.Random.Range(0.8f, 1.3f);
        bool heard = Say(kind.voice.shoot, false);
        game.Fire(Center + transform.forward * (HitRadius + 0.2f), kind.boss ? kind.damage * 0.6f : kind.damage, heard);
    }

    // ------------------------------------------------------------------

    /// Slag fra svaerd og oekser, som SwarmGame selv maaler
    public void Slash(float damage, Vector3 where) { Hit(damage, where, true); }

    void Hit(float damage, Vector3 where, bool melee)
    {
        if (!Alive) return;
        if (melee)
        {
            // Et slag rammer i mange billeder i traek, men taeller kun en gang
            if (Time.time < meleeReady) return;
            meleeReady = Time.time + 0.35f;
        }
        health -= damage;
        flash = 0.12f;
        if (health > 0f)
        {
            if (!kind.boss) transform.position += (transform.position - game.Feet).normalized * 0.12f;
            game.Tick();
            if (Time.time > cryReady) { cryReady = Time.time + 0.25f; Say(kind.voice.hurt, false); }
            return;
        }
        state = State.Dying;
        timer = 0f;
        bool cried = Say(kind.voice.death, false);
        body.enabled = false;
        Play(kind.dieState, 0.1f);
        game.Killed(this, cried);
    }

    void Dying()
    {
        const float Lie = 1.6f, Shrink = 0.5f;
        if (animator == null || current == 0)
        {
            float k = Mathf.Clamp01(timer / 0.4f);
            pivot.localRotation = Quaternion.Euler(0f, 0f, 90f * k * strafe);
        }
        if (kind.flying)
        {
            var p = transform.position;
            p.y = Mathf.Max(game.transform.position.y + 0.3f, p.y - timer * 9f * Mathf.Min(Time.deltaTime, 0.05f));
            transform.position = p;
        }
        if (timer > Lie) transform.localScale = Vector3.one * Mathf.Clamp(1f - (timer - Lie) / Shrink, 0.02f, 1f);
        if (timer > Lie + Shrink) Remove();
    }

    public void Remove()
    {
        // Skudhuller saetter sig fast paa fjenden, og den skal bruges igen
        foreach (var h in GetComponentsInChildren<BNG.BulletHole>(true)) Destroy(h.gameObject);
        flash = 0f;
        Flash(0f);
        state = State.Off;
        gameObject.SetActive(false);
    }

    void Flash(float dt)
    {
        flash -= dt;
        bool on = flash > 0f;
        if (on == flashing) return;
        flashing = on;
        foreach (var r in skins) if (r != null) r.SetPropertyBlock(on ? red : null);
    }
}
