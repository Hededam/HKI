using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Kobler en NavMeshAgents bevaegelse til InfinityPBR-edderkoppens Animator,
/// saa den gaar i stedet for at glide hen over jorden.
///
/// Spider-controlleren har et Blend Tree paa parameteren "locomotion" med
/// taerskler 0, 0.25, 0.5, 0.75 og 1 - altsaa normaliseret fart, hvor 0 er
/// stilstand og 1 er fuld fart. "turning" er ogsaa en float og bruges til
/// at dreje kroppen efter retningen.
///
/// Begge parametre tjekkes foer de saettes, saa scriptet ikke kaster fejl
/// paa en Animator med en anden controller.
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public class EdderkoppeAnimation : MonoBehaviour
{
    [Tooltip("Lades den staa tom, findes den foerste Animator i objektet eller dets boern")]
    public Animator Animator;

    public string LocomotionParameter = "locomotion";
    public string TurningParameter = "turning";

    [Tooltip("Udjaevning, saa farten ikke hopper mellem billeder")]
    public float Damping = 0.15f;

    NavMeshAgent agent;
    int locoId, turnId;
    bool hasLoco, hasTurn;

    void Start()
    {
        agent = GetComponent<NavMeshAgent>();

        if (Animator == null) Animator = GetComponentInChildren<Animator>();
        if (Animator == null) { enabled = false; return; }

        locoId = Animator.StringToHash(LocomotionParameter);
        turnId = Animator.StringToHash(TurningParameter);

        foreach (var p in Animator.parameters)
        {
            if (p.nameHash == locoId) hasLoco = true;
            if (p.nameHash == turnId) hasTurn = true;
        }

        if (!hasLoco && !hasTurn) enabled = false;
    }

    void Update()
    {
        if (Animator == null || agent == null) return;

        float speed = agent.velocity.magnitude;
        float max = Mathf.Max(0.01f, agent.speed);

        if (hasLoco)
            Animator.SetFloat(locoId, Mathf.Clamp01(speed / max), Damping, Time.deltaTime);

        if (hasTurn)
        {
            float turn = 0f;
            if (speed > 0.05f)
            {
                Vector3 local = transform.InverseTransformDirection(agent.velocity.normalized);
                turn = Mathf.Clamp(local.x, -1f, 1f);
            }
            Animator.SetFloat(turnId, turn, Damping, Time.deltaTime);
        }
    }
}
