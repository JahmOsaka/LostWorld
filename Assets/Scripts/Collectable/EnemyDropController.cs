using UnityEngine;

[RequireComponent(typeof(CoreHealth))]
public class EnemyDropController : MonoBehaviour, IRespawnable
{
    private CoreHealth coreHealth;
    private IDroppable[] droppables;
    private bool hasDropped;
    private bool wasAbsorbed;

    private void Awake()
    {
        coreHealth = GetComponent<CoreHealth>();
        droppables = GetComponentsInChildren<IDroppable>(true);

        if (coreHealth != null)
        {
            coreHealth.OnDeath.AddListener(HandleDeath);
        }

        RespawnManager.RegisterRespawnable(this);
    }

    private void OnDestroy()
    {
        if (coreHealth != null)
        {
            coreHealth.OnDeath.RemoveListener(HandleDeath);
        }

        RespawnManager.UnregisterRespawnable(this);
    }

    public void NotifyAbsorbed(GameObject collector)
    {
        if (hasDropped) return;

        wasAbsorbed = true;
        TriggerDrops(DropTrigger.OnAbsorb, collector);
    }

    private void HandleDeath()
    {
        if (wasAbsorbed || hasDropped) return;

        TriggerDrops(DropTrigger.OnDeath, null);
    }

    private void TriggerDrops(DropTrigger context, GameObject collector)
    {
        hasDropped = true;

        for (int i = 0; i < droppables.Length; i++)
        {
            IDroppable drop = droppables[i];
            if (drop == null) continue;

            if (drop.TriggerMode == context || drop.TriggerMode == DropTrigger.Both)
            {
                drop.ExecuteDrop(transform.position, collector);
            }
        }
    }

    public void OnRespawn()
    {
        hasDropped = false;
        wasAbsorbed = false;
    }
}