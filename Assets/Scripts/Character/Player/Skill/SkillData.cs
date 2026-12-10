using UnityEngine;

public enum SkillCategory
{
    CombatActive,
    CombatPassive,
    KeyAbility,
    Ultimate
}

public abstract class SkillData : ScriptableObject
{
    [Header("Basic Info")]
    public string skillName;
    public SkillCategory category = SkillCategory.CombatActive;

    [TextArea(3, 5)]
    public string description;

    [Header("UI & TechArt")]
    public Sprite skillIcon;
    public GameObject vfxPrefab;

    [Header("Tutorial Card (First Unlock)")]
    public bool showTutorialOnFirstUnlock = true;
    [Tooltip("Leave empty to auto-use default keybind (e.g. E for CombatActive, SPACE for Double Jump).")]
    public string tutorialKeybind;
    [Tooltip("Short action hint next to the key badge, e.g. 'Press mid-air to jump again'.")]
    public string tutorialKeyActionHint;

    public virtual void ExecuteSkill(GameObject user) { }
}