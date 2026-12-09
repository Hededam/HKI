using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Lader en NavMeshAgent vandre tilfaeldigt rundt paa NavMesh'en.
///
/// Et tilfaeldigt punkt findes som Unity selv anbefaler: mange forsoeg med
/// en lille soegeradius, i stedet for ét forsoeg med en stor. En stor radius
/// koster billeder i sekundet, og med mange agenter maerkes det.
/// Kilde: NavMesh.SamplePosition, Unity 6000.3 scripting reference.
///
/// Ankomst maales som i pakkens egen Patrol-opskrift:
/// !pathPending && remainingDistance under en lille graense.
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public class EdderkoppeWander : MonoBehaviour
{
    [Header("Vandring")]
    [Tooltip("Hvor langt vaek fra sin egen position den leder efter et nyt maal")]
    public float Range = 10f;

    [Tooltip("Afstand til maalet foer den regnes som fremme")]
    public float ArriveDistance = 0.5f;

    [Header("Pause ved maalet")]
    public float MinPause = 0.5f;
    public float MaxPause = 3f;

    [Header("Variation")]
    [Tooltip("Tilfaeldig afvigelse i fart, saa de ikke bevaeger sig i takt. 0 slaar det fra")]
    [Range(0f, 0.5f)] public float SpeedVariation = 0.2f;

    // Unity anbefaler cirka det dobbelte af agentens hoejde som soegeafstand
    const float SampleRadius = 2f;
    const int SampleTries = 30;

    NavMeshAgent agent;
    bool waiting;
    float resumeAt;

    void Start()
    {
        agent = GetComponent<NavMeshAgent>();

        if (SpeedVariation > 0f)
        {
            agent.speed *= 1f + Random.Range(-SpeedVariation, SpeedVariation);
        }

        // spred dem ud, saa alle ikke beregner sti i samme billede
        waiting = true;
        resumeAt = Time.time + Random.Range(0f, 1.5f);
    }

    void Update()
    {
        if (agent == null || !agent.isOnNavMesh) return;
        if (agent.pathPending) return;
        if (agent.remainingDistance > ArriveDistance) return;

        if (!waiting)
        {
            waiting = true;
            resumeAt = Time.time + Random.Range(MinPause, MaxPause);
            return;
        }

        if (Time.time < resumeAt) return;

        Vector3 target;
        if (TryFindPoint(transform.position, Range, out target))
        {
            agent.destination = target;
            waiting = false;
        }
        else
        {
            // intet punkt fundet - prøv igen om lidt i stedet for hvert billede
            resumeAt = Time.time + 1f;
        }
    }

    bool TryFindPoint(Vector3 center, float range, out Vector3 result)
    {
        for (int i = 0; i < SampleTries; i++)
        {
            Vector3 candidate = center + Random.insideUnitSphere * range;
            NavMeshHit hit;
            if (NavMesh.SamplePosition(candidate, out hit, SampleRadius, NavMesh.AllAreas))
            {
                result = hit.position;
                return true;
            }
        }
        result = Vector3.zero;
        return false;
    }
}
