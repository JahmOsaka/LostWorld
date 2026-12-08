using UnityEngine;

public class ItemDrop : MonoBehaviour, IDroppable
{
    [Header("Item Drop Settings")]
    [SerializeField] private DropTrigger triggerMode = DropTrigger.OnDeath;
    [SerializeField] private GameObject itemPrefab;
    [Range(0f, 1f)][SerializeField] private float dropChance = 1f;
    [Tooltip("If true, this enemy will only ever drop this item once per session.")]
    [SerializeField] private bool dropOnceOnly = false;
    [SerializeField] private Vector2 spawnOffset = new Vector2(0f, 0.4f);

    private bool hasDroppedOnce;

    public DropTrigger TriggerMode => triggerMode;

    public void ExecuteDrop(Vector3 dropPosition, GameObject collector)
    {
        if (itemPrefab == null) return;
        if (dropOnceOnly && hasDroppedOnce) return;
        if (dropChance < 1f && Random.value > dropChance) return;

        hasDroppedOnce = true;
        Instantiate(itemPrefab, dropPosition + (Vector3)spawnOffset, Quaternion.identity);
    }
}