using UnityEngine;

public class CurrencyDrop : MonoBehaviour, IDroppable
{
    [Header("Drop Settings")]
    [SerializeField] private DropTrigger triggerMode = DropTrigger.Both;
    [SerializeField] private int minAmount = 5;
    [SerializeField] private int maxAmount = 10;
    [Range(0f, 1f)][SerializeField] private float dropChance = 1f;

    [Header("Drop Behavior")]
    [Tooltip("Optional prefab with DroppedCurrency component (e.g. MoneyDrop.prefab).")]
    [SerializeField] private GameObject currencyPrefab;
    [Tooltip("If currencyPrefab is empty, add currency directly to PlayerStats.")]
    [SerializeField] private bool grantDirectlyIfNoPrefab = true;
    [SerializeField] private Vector2 spawnOffset = new Vector2(0f, 0.3f);
    [SerializeField] private Vector2 popVelocity = new Vector2(2f, 4f);

    public DropTrigger TriggerMode => triggerMode;

    public void ExecuteDrop(Vector3 dropPosition, GameObject collector)
    {
        if (dropChance < 1f && Random.value > dropChance) return;

        int amount = Random.Range(minAmount, maxAmount + 1);
        if (amount <= 0) return;

        if (currencyPrefab != null)
        {
            Vector3 spawnPos = dropPosition + (Vector3)spawnOffset;
            GameObject dropObj = Instantiate(currencyPrefab, spawnPos, Quaternion.identity);

            DroppedCurrency dropped = dropObj.GetComponent<DroppedCurrency>();
            if (dropped != null)
            {
                dropped.storedCurrency = amount;
            }

            Rigidbody2D rb = dropObj.GetComponent<Rigidbody2D>();
            if (rb != null)
            {
                float randX = Random.Range(-popVelocity.x, popVelocity.x);
                rb.linearVelocity = new Vector2(randX, popVelocity.y);
            }
        }
        else if (grantDirectlyIfNoPrefab)
        {
            PlayerStats stats = collector != null
                ? collector.GetComponentInParent<PlayerStats>() ?? collector.GetComponentInChildren<PlayerStats>()
                : FindAnyObjectByType<PlayerStats>();

            stats?.AddCurrency(amount);
        }
    }
}