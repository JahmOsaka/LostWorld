using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class ZoneTrigger2D : MonoBehaviour
{
    [Header("Zone Info")]
    [SerializeField] private string zoneTitle = "SUNKEN CLOCKTOWER";
    [SerializeField] private string zoneSubtitle = "Lower Cavern";
    [SerializeField] private float holdDuration = 2.4f;

    [Header("Trigger Settings")]
    [SerializeField] private string playerTag = "Player";
    [SerializeField] private bool triggerOnce = true;
    [SerializeField] private float retriggerCooldown = 15f;

    private bool hasTriggered;
    private float lastTriggerTime = -999f;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag(playerTag)) return;
        if (triggerOnce && hasTriggered) return;
        if (!triggerOnce && Time.time - lastTriggerTime < retriggerCooldown) return;

        hasTriggered = true;
        lastTriggerTime = Time.time;

        ZoneBannerUI.Instance?.ShowZone(zoneTitle, zoneSubtitle, holdDuration);
    }
}