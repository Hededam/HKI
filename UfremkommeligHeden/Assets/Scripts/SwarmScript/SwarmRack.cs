using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// En plads paa et vaabenbord. Naar man tager tingen, kommer der en ny.
/// Skydevaaben faar uendelig ammunition, saa man ikke staar og roder med
/// magasiner midt i en boelge.
/// </summary>
public class SwarmRack : MonoBehaviour
{
    public GameObject prefab;
    [Tooltip("Skade pr. skud eller slag. 0 = behold vaabnets egen")]
    public float damage = 0f;
    [Tooltip("Sekunder mellem skud. 0 = behold vaabnets egen")]
    public float fireRate = 0f;
    [Tooltip("Ekstra hagl pr. skud (haglgevaeret)")]
    public int pellets = 0;
    public float pelletSpread = 5f;
    [Tooltip("Hvor mange der er tilbage. -1 = uendeligt")]
    public int stock = -1;
    [Tooltip("Hoejst saa mange fra denne plads ad gangen. Den aeldste paa gulvet forsvinder")]
    public int maxOut = 3;

    BNG.Grabbable current;
    readonly List<BNG.Grabbable> made = new List<BNG.Grabbable>();
    float wait;

    void Start() { if (stock != 0) Make(); }

    void Update()
    {
        if (current != null)
        {
            bool taken = current.BeingHeld || (current.transform.position - transform.position).sqrMagnitude > 0.8f * 0.8f;
            if (!taken) return;
            current = null;
            wait = 2.5f;
        }
        if (stock == 0) return;
        wait -= Time.deltaTime;
        if (wait <= 0f) Make();
    }

    void Make()
    {
        if (prefab == null) { stock = 0; return; }
        if (stock > 0) stock--;

        made.RemoveAll(g => g == null);
        while (made.Count >= maxOut)
        {
            int loose = made.FindIndex(IsLoose);
            if (loose < 0) break;
            Destroy(made[loose].gameObject);
            made.RemoveAt(loose);
        }

        var go = Instantiate(prefab, transform.position, transform.rotation);
        go.name = prefab.name;
        go.SetActive(true);
        // Nye ting havner ellers i den aktive scene, som er TheBackgroundScene
        SceneManager.MoveGameObjectToScene(go, gameObject.scene);
        Setup(go);
        current = go.GetComponent<BNG.Grabbable>();
        if (current != null) made.Add(current);
        else stock = 0;
    }

    static bool IsLoose(BNG.Grabbable g)
    {
        return !g.BeingHeld && g.GetComponentInParent<BNG.SnapZone>() == null;
    }

    void Setup(GameObject go)
    {
        var gun = go.GetComponent<BNG.RaycastWeapon>();
        if (gun != null)
        {
            gun.ReloadMethod = BNG.ReloadType.InfiniteAmmo;
            gun.MustChamberRounds = false;
            gun.AutoChamberRounds = true;
            gun.ValidLayers |= 1 << SwarmPlayer.EnemyLayer;
            gun.MaxRange = Mathf.Max(gun.MaxRange, 70f);
            if (damage > 0f) gun.Damage = damage;
            if (fireRate > 0f) gun.FiringRate = fireRate;
            if (pellets > 0) gun.onShootEvent.AddListener(() => Pellets(gun, pellets, pelletSpread));
            return;
        }
        var blow = go.GetComponent<BNG.DamageCollider>();
        if (blow != null && damage > 0f) blow.Damage = damage;
    }

    static void Pellets(BNG.RaycastWeapon gun, int count, float spread)
    {
        var from = gun.MuzzlePointTransform;
        for (int i = 0; i < count; i++)
        {
            var off = Random.insideUnitCircle * spread;
            var dir = from.rotation * Quaternion.Euler(off.x, off.y, 0f) * Vector3.forward;
            RaycastHit h;
            if (Physics.Raycast(from.position, dir, out h, 30f, gun.ValidLayers, QueryTriggerInteraction.Ignore)) gun.OnRaycastHit(h);
        }
    }
}
