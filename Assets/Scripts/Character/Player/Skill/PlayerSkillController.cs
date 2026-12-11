using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerSkillController : MonoBehaviour
{
    private readonly Dictionary<SkillData, int> skillCharges = new Dictionary<SkillData, int>();
    [Header("Key Abilities (Progression)")]
    public bool hasPerish = false;
    public SkillData perishSkillData;

    public bool hasDoubleJump = false;
    public SkillData doubleJumpSkillData;

    public bool hasSuperDash = false;
    public SkillData superDashSkillData;

    [Header("Combat Skills Inventory & Wheel")]
    public List<SkillData> unlockedCombatSkills = new List<SkillData>();
    public SkillData[] equippedWheelSkills = new SkillData[4];
    public int activeWheelIndex = 0;

    private PlayerInputHandler inputHandler;
    private PlayerStats playerStats;
    private float cooldownTimer;
    private Player player;

    private readonly Dictionary<SkillData, float> skillCooldownEndTimes = new Dictionary<SkillData, float>();

    public float CooldownRemaining => GetCooldownRemaining(CurrentCombatSkill);
    public float CooldownNormalized => GetCooldownNormalized(CurrentCombatSkill);
    public bool IsOnCooldown => IsSkillOnCooldown(CurrentCombatSkill);

    public SkillData CurrentCombatSkill => equippedWheelSkills[activeWheelIndex];

    private void Awake()
    {
        inputHandler = GetComponentInParent<PlayerInputHandler>();
        playerStats = GetComponentInParent<PlayerStats>();
        player = GetComponentInParent<Player>();
    }

    private void Start() => UpdateHUD(false);

    private void Update()
    {
        if (cooldownTimer > 0) cooldownTimer -= Time.deltaTime;
        if (inputHandler == null) return;

        if (inputHandler.CycleSkillNextInput)
        {
            inputHandler.UseCycleSkillNextInput();
            CycleSkill(1);
        }
        else if (inputHandler.CycleSkillPrevInput)
        {
            inputHandler.UseCycleSkillPrevInput();
            CycleSkill(-1);
        }

        if (inputHandler.SkillInput)
        {
            inputHandler.UseSkillInput();
            if (CurrentCombatSkill != null && !IsSkillOnCooldown(CurrentCombatSkill))
            {
                if (HasEnoughEnergy() && HasCharges(CurrentCombatSkill))
                {
                    player.SkillState.SetSkill(CurrentCombatSkill);
                    player.StateMachine.ChangeState(player.SkillState);

                    if (CurrentCombatSkill is ActiveSkillData activeSkill)
                    {
                        StartCooldown(activeSkill);
                        playerStats?.ConsumeEnergy(activeSkill.mpCost);
                        ConsumeCharge(activeSkill);
                    }
                }
                else if (CurrentCombatSkill is ActiveSkillData)
                {
                    UIManager.Instance?.PlayNotEnoughEnergyFeedback();
                }
            }
        }

        if (Keyboard.current != null && Keyboard.current.bKey.wasPressedThisFrame)
        {
            hasDoubleJump = !hasDoubleJump;
        }
        if (Keyboard.current != null && Keyboard.current.vKey.wasPressedThisFrame)
        {
            hasPerish = !hasPerish;
        }
    }

    public float GetCooldownRemaining(SkillData skill)
    {
        if (skill == null || !skillCooldownEndTimes.TryGetValue(skill, out float endTime))
            return 0f;

        return Mathf.Max(0f, endTime - Time.time);
    }

    public float GetCooldownNormalized(SkillData skill)
    {
        if (skill is not ActiveSkillData active || active.cooldownTime <= 0f)
            return 0f;

        float remaining = GetCooldownRemaining(skill);
        return remaining > 0f ? Mathf.Clamp01(remaining / active.cooldownTime) : 0f;
    }

    public bool IsSkillOnCooldown(SkillData skill)
    {
        return GetCooldownRemaining(skill) > 0f;
    }

    private void StartCooldown(SkillData skill)
    {
        if (skill is ActiveSkillData active && active.cooldownTime > 0f)
        {
            skillCooldownEndTimes[skill] = Time.time + active.cooldownTime;
        }
    }

    public void ClearAllCooldowns()
    {
        skillCooldownEndTimes.Clear();
    }

    public void CycleSkill(int direction)
    {
        int nextIndex = GetAdjacentSkillIndex(direction);
        if (nextIndex != -1 && nextIndex != activeWheelIndex)
        {
            activeWheelIndex = nextIndex;
            UpdateHUD(true, direction);
        }
    }

    private int GetAdjacentSkillIndex(int direction)
    {
        int count = equippedWheelSkills.Length;
        if (count == 0) return -1;

        int step = direction >= 0 ? 1 : -1;
        for (int i = 1; i < count; i++)
        {
            int candidate = (activeWheelIndex + step * i + count) % count;
            if (equippedWheelSkills[candidate] != null)
            {
                return candidate;
            }
        }
        return -1;
    }

    public void PlayPerishCastVfx()
    {
        if (perishSkillData != null && perishSkillData.vfxPrefab != null)
        {
            Vector3 spawnPos = player != null ? player.transform.position : transform.position;
            Instantiate(perishSkillData.vfxPrefab, spawnPos, Quaternion.identity);
        }
    }

    private bool HasEnoughEnergy()
    {
        if (CurrentCombatSkill is ActiveSkillData activeSkill)
        {
            return playerStats == null || playerStats.currentEnergy >= activeSkill.mpCost;
        }
        return false;
    }

    public void UpdateEquippedSkills(SkillData[] newEquippedSkills)
    {
        newEquippedSkills.CopyTo(equippedWheelSkills, 0);

        if (CurrentCombatSkill == null)
        {
            int fallback = GetAdjacentSkillIndex(1);
            if (fallback != -1) activeWheelIndex = fallback;
        }

        UpdateHUD(false);
    }

    public void UnlockSkill(SkillData newSkill)
    {
        UnlockSkillInternal(newSkill, showTutorialImmediately: true);
    }

    private void UnlockSkillInternal(SkillData newSkill, bool showTutorialImmediately)
    {
        if (newSkill == null) return;

        if (newSkill.category == SkillCategory.KeyAbility)
        {
            bool unlockedNew = false;

            if (newSkill == perishSkillData || newSkill.skillName == "Perish")
            {
                if (!hasPerish) { hasPerish = true; unlockedNew = true; }
            }
            else if (newSkill == doubleJumpSkillData || newSkill.skillName == "Double Jump")
            {
                if (!hasDoubleJump) { hasDoubleJump = true; unlockedNew = true; }
            }
            else if (newSkill == superDashSkillData || newSkill.skillName == "Super Dash")
            {
                if (!hasSuperDash) { hasSuperDash = true; unlockedNew = true; }
            }

            if (unlockedNew)
            {
                PickupNotificationUI.Instance?.ShowSkillObtained(newSkill);
                if (showTutorialImmediately) ShowSkillTutorialCard(newSkill);
            }

            return;
        }

        if (HasUnlockedCombatSkill(newSkill))
        {
            if (newSkill is ActiveSkillData active && active.maxCharges > 0)
            {
                int refillAmount = active.chargesPerAbsorb > 0 ? active.chargesPerAbsorb : active.maxCharges;
                RefillSkillCharges(newSkill, refillAmount);
                int now = GetCurrentCharges(newSkill);
                PickupNotificationUI.Instance?.Show(
                    $"Refilled <color=#59D8FF>{active.skillName}</color> ({now}/{active.maxCharges})",
                    active.skillIcon,
                    new Color(0.35f, 0.85f, 1f)
                );
            }
            return;
        }

        if (newSkill is ActiveSkillData newActive && newActive.maxCharges > 0)
        {
            skillCharges[newActive] = newActive.maxCharges;
        }

        unlockedCombatSkills.Add(newSkill);
        PickupNotificationUI.Instance?.ShowSkillObtained(newSkill);

        if (!IsSkillEquippedInWheel(newSkill))
        {
            for (int i = 0; i < equippedWheelSkills.Length; i++)
            {
                if (equippedWheelSkills[i] == null)
                {
                    equippedWheelSkills[i] = newSkill;
                    if (CurrentCombatSkill == null) activeWheelIndex = i;
                    UpdateHUD(false);
                    break;
                }
            }
        }

        if (showTutorialImmediately) ShowSkillTutorialCard(newSkill);
    }

    public bool HasUnlockedCombatSkill(SkillData targetSkill)
    {
        for (int i = 0; i < unlockedCombatSkills.Count; i++)
        {
            SkillData existing = unlockedCombatSkills[i];
            if (existing == null) continue;

            if (existing == targetSkill ||
                (!string.IsNullOrEmpty(targetSkill.skillName) && existing.skillName == targetSkill.skillName))
            {
                return true;
            }
        }
        return false;
    }

    private bool IsSkillEquippedInWheel(SkillData targetSkill)
    {
        for (int i = 0; i < equippedWheelSkills.Length; i++)
        {
            SkillData equipped = equippedWheelSkills[i];
            if (equipped == null) continue;

            if (equipped == targetSkill ||
                (!string.IsNullOrEmpty(targetSkill.skillName) && equipped.skillName == targetSkill.skillName))
            {
                return true;
            }
        }
        return false;
    }

    public int GetCurrentCharges(SkillData skill)
    {
        if (skill is not ActiveSkillData active || active.maxCharges <= 0) return -1;
        if (!skillCharges.TryGetValue(skill, out int current))
        {
            current = active.maxCharges;
            skillCharges[skill] = current;
        }
        return current;
    }

    public bool HasCharges(SkillData skill)
    {
        if (skill is not ActiveSkillData active || active.maxCharges <= 0) return true;
        return GetCurrentCharges(skill) > 0;
    }

    private void ConsumeCharge(SkillData skill)
    {
        if (skill is not ActiveSkillData active || active.maxCharges <= 0) return;

        int current = GetCurrentCharges(skill);
        skillCharges[skill] = Mathf.Max(0, current - 1);
        UpdateHUD(false);
    }

    public bool RefillSkillCharges(SkillData skill, int amount = -1)
    {
        if (skill is not ActiveSkillData active || active.maxCharges <= 0) return false;

        int current = GetCurrentCharges(skill);
        int add = (amount <= 0) ? active.maxCharges : amount;
        int next = Mathf.Min(active.maxCharges, current + add);

        skillCharges[skill] = next;
        UpdateHUD(false);
        return next > current;
    }

    public void RefillAllSkillCharges()
    {
        for (int i = 0; i < unlockedCombatSkills.Count; i++)
        {
            if (unlockedCombatSkills[i] is ActiveSkillData active && active.maxCharges > 0)
            {
                skillCharges[active] = active.maxCharges;
            }
        }
        UpdateHUD(false);
    }

    public void SelectWheelSlot(int index)
    {
        if (index >= 0 && index < equippedWheelSkills.Length)
        {
            bool changed = activeWheelIndex != index;
            activeWheelIndex = index;
            UpdateHUD(changed);
            ClearAllCooldowns();
        }
    }

    public void UpdateHUD(bool playSwitchFeedback = false, int switchDirection = 0)
    {
        if (UIManager.Instance == null) return;

        int prevIdx = GetAdjacentSkillIndex(-1);
        int nextIdx = GetAdjacentSkillIndex(1);

        SkillData prevSkill = prevIdx != -1 ? equippedWheelSkills[prevIdx] : null;
        SkillData nextSkill = nextIdx != -1 ? equippedWheelSkills[nextIdx] : null;

        UIManager.Instance.UpdateSkillCarousel(prevSkill, CurrentCombatSkill, nextSkill, playSwitchFeedback, switchDirection);
    }

    public void LoadSavedSkills(
        bool savedPerish,
        bool savedDoubleJump,
        bool savedSuperDash,
        List<SkillData> savedUnlockedSkills,
        SkillData[] savedEquippedSkills,
        int savedActiveIndex)
    {
        hasPerish = savedPerish;
        hasDoubleJump = savedDoubleJump;
        hasSuperDash = savedSuperDash;

        unlockedCombatSkills.Clear();
        if (savedUnlockedSkills != null)
        {
            foreach (SkillData skill in savedUnlockedSkills)
            {
                if (skill != null && !unlockedCombatSkills.Contains(skill))
                {
                    unlockedCombatSkills.Add(skill);
                }
            }
        }

        for (int i = 0; i < equippedWheelSkills.Length; i++)
        {
            equippedWheelSkills[i] = (savedEquippedSkills != null && i < savedEquippedSkills.Length)
                ? savedEquippedSkills[i]
                : null;
        }

        activeWheelIndex = Mathf.Clamp(savedActiveIndex, 0, Mathf.Max(0, equippedWheelSkills.Length - 1));
        if (CurrentCombatSkill == null)
        {
            int fallback = GetAdjacentSkillIndex(1);
            if (fallback != -1) activeWheelIndex = fallback;
        }

        UpdateHUD(false);
        ClearAllCooldowns();
    }

    private void ShowSkillTutorialCard(SkillData skill)
    {
        if (skill == null || !skill.showTutorialOnFirstUnlock || SkillTutorialUI.Instance == null)
            return;

        string headerTag = skill.category == SkillCategory.KeyAbility
            ? "NEW ABILITY UNLOCKED"
            : "NEW COMBAT SKILL";

        string keyLabel = skill.tutorialKeybind;
        string keyHint = skill.tutorialKeyActionHint;

        if (string.IsNullOrWhiteSpace(keyLabel))
        {
            if (skill == doubleJumpSkillData || skill.skillName == "Double Jump")
            {
                keyLabel = "SPACE";
                if (string.IsNullOrWhiteSpace(keyHint)) keyHint = "Press again while airborne";
            }
            else if (skill == superDashSkillData || skill.skillName == "Super Dash")
            {
                keyLabel = "SHIFT";
                if (string.IsNullOrWhiteSpace(keyHint)) keyHint = "Hold to surge forward";
            }
            else if (skill is ActiveSkillData)
            {
                keyLabel = "E";
                if (string.IsNullOrWhiteSpace(keyHint)) keyHint = "Press to cast equipped skill";
            }
        }

        string desc = skill.description;
        if (skill is ActiveSkillData active && active.maxCharges > 0)
        {
            desc = string.IsNullOrWhiteSpace(desc)
                ? $"MP Cost: {active.mpCost}  |  Max Charges: {active.maxCharges}"
                : $"{desc}\n<color=#8FA3C8>MP: {active.mpCost}  •  Charges: {active.maxCharges}</color>";
        }

        string id = !string.IsNullOrEmpty(skill.skillName) ? skill.skillName : skill.name;
        SkillTutorialUI.Instance.ShowTutorial(
            skillId: id,
            skillName: skill.skillName.ToUpperInvariant(),
            keybindLabel: keyLabel,
            keyActionHint: keyHint,
            description: desc,
            icon: skill.skillIcon,
            headerTag: headerTag
        );
    }
    public bool IsSkillAlreadyKnown(SkillData skill)
    {
        if (skill == null) return false;

        if (skill.category == SkillCategory.KeyAbility)
        {
            if (skill == perishSkillData || skill.skillName == "Perish") return hasPerish;
            if (skill == doubleJumpSkillData || skill.skillName == "Double Jump") return hasDoubleJump;
            if (skill == superDashSkillData || skill.skillName == "Super Dash") return hasSuperDash;
            return false;
        }

        return HasUnlockedCombatSkill(skill);
    }

    public void ApplySkillAbsorbResult(
        SkillData skill,
        bool showTutorialIfNew = true,
        System.Action onCompleted = null)
    {
        if (skill == null)
        {
            onCompleted?.Invoke();
            return;
        }

        bool alreadyKnown = IsSkillAlreadyKnown(skill);
        UnlockSkillInternal(skill, showTutorialImmediately: false);

        if (alreadyKnown || !showTutorialIfNew)
        {
            onCompleted?.Invoke();
            return;
        }

        StartCoroutine(OpenTutorialAfterBeat3Routine(skill, onCompleted));
    }

    private System.Collections.IEnumerator OpenTutorialAfterBeat3Routine(SkillData skill, System.Action onCompleted)
    {
        yield return new WaitForSecondsRealtime(0.35f);
        ShowSkillTutorialCard(skill);
        onCompleted?.Invoke();
    }
}