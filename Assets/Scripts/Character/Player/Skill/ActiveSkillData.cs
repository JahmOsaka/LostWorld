using UnityEngine;

public abstract class ActiveSkillData : SkillData
{
    [Header("Active Combat Stats")]
    public float cooldownTime;
    public int mpCost = 20;
    public float castDuration;

    [Header("Charges / Ammo (0 = Unlimited)")]
    [Tooltip("Maximum uses before needing to refill at a Fairy Ring or by absorbing the enemy again. Set 0 for unlimited.")]
    public int maxCharges = 5;
    [Tooltip("Charges restored when absorbing the same enemy again (set 0 or >= maxCharges to refill full).")]
    public int chargesPerAbsorb = 3;
}