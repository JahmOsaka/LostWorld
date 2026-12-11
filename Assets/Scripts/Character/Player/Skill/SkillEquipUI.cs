using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

public class SkillEquipUI : MonoBehaviour
{
    private enum FocusZone { Wheel, Inventory }

    [Header("Main Panel")]
    public GameObject menuPanel;
    public Button closeButton;
    public bool IsMenuOpen => menuPanel != null && menuPanel.activeSelf;

    [Header("Left Side: 4 Wheel Slots")]
    public Button[] wheelSlotButtons = new Button[4];
    public Image[] wheelSlotIcons = new Image[4];
    public GameObject[] wheelSlotHighlights = new GameObject[4];

    [Header("Center: Inventory Grid Slots")]
    [SerializeField] private int inventoryColumns = 2;
    public Button[] inventoryButtons;
    public Image[] inventoryIcons;

    [Header("Right Side: Description Panel")]
    public Image largePreviewIcon;
    public TextMeshProUGUI descriptionText;

    [Header("Footer Guide (Optional)")]
    public TextMeshProUGUI footerGuideText;

    private List<SkillData> localUnlockedSkills;
    private SkillData[] localEquippedSkills = new SkillData[4];
    private int selectedWheelSlotIndex = 0;
    private int selectedInventoryIndex = 0;
    private FocusZone currentZone = FocusZone.Wheel;
    private int openedFrame = -1;

    private void Start()
    {
        for (int i = 0; i < wheelSlotButtons.Length; i++)
        {
            int index = i;
            if (wheelSlotButtons[i] != null)
                wheelSlotButtons[i].onClick.AddListener(() =>
                {
                    currentZone = FocusZone.Wheel;
                    SelectWheelSlotToEdit(index);
                });
        }

        for (int i = 0; i < inventoryButtons.Length; i++)
        {
            int index = i;
            if (inventoryButtons[i] != null)
                inventoryButtons[i].onClick.AddListener(() => OnInventorySlotClicked(index));
        }

        if (menuPanel != null) menuPanel.SetActive(false);
        if (closeButton != null)
            closeButton.onClick.AddListener(() => SkillEquipService.Instance.CloseMenuFromUI());
        SkillEquipService.Instance.OnMenuOpened += OpenMenu;
        SkillEquipService.Instance.OnMenuClosed += CloseMenu;
    }

    private void OnDestroy()
    {
        if (SkillEquipService.Instance != null)
        {
            SkillEquipService.Instance.OnMenuOpened -= OpenMenu;
            SkillEquipService.Instance.OnMenuClosed -= CloseMenu;
        }
    }

    private void Update()
    {
        if (!IsMenuOpen || Time.frameCount == openedFrame) return;

        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (currentZone == FocusZone.Wheel)
        {
            HandleWheelInput(kb);
        }
        else
        {
            HandleInventoryInput(kb);
        }
    }

    private void HandleWheelInput(Keyboard kb)
    {
        if (kb.escapeKey.wasPressedThisFrame)
        {
            SkillEquipService.Instance.CloseMenuFromUI();
            return;
        }

        if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame)
        {
            int prev = (selectedWheelSlotIndex - 1 + wheelSlotButtons.Length) % wheelSlotButtons.Length;
            SelectWheelSlotToEdit(prev);
        }
        else if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame)
        {
            int next = (selectedWheelSlotIndex + 1) % wheelSlotButtons.Length;
            SelectWheelSlotToEdit(next);
        }
        else if (kb.xKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame)
        {
            UnequipCurrentWheelSlot();
        }
        else if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame ||
                 kb.fKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
        {
            EnterInventoryZone();
        }
    }

    private void HandleInventoryInput(Keyboard kb)
    {
        if (kb.escapeKey.wasPressedThisFrame)
        {
            ReturnToWheelZone();
            return;
        }

        int unlockedCount = localUnlockedSkills != null ? Mathf.Min(localUnlockedSkills.Count, inventoryButtons.Length) : 0;
        if (unlockedCount == 0)
        {
            ReturnToWheelZone();
            return;
        }

        int cols = Mathf.Max(1, inventoryColumns);

        if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame)
        {
            if (selectedInventoryIndex % cols == 0)
            {
                ReturnToWheelZone();
                return;
            }
            FocusInventorySlot(selectedInventoryIndex - 1);
        }
        else if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame)
        {
            if (selectedInventoryIndex + 1 < unlockedCount && (selectedInventoryIndex % cols) < cols - 1)
            {
                FocusInventorySlot(selectedInventoryIndex + 1);
            }
        }
        else if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame)
        {
            int target = selectedInventoryIndex - cols;
            if (target >= 0) FocusInventorySlot(target);
        }
        else if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame)
        {
            int target = selectedInventoryIndex + cols;
            if (target < unlockedCount) FocusInventorySlot(target);
        }
        else if (kb.fKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
        {
            OnInventorySlotClicked(selectedInventoryIndex);
            ReturnToWheelZone();
        }
    }

    private void OpenMenu(List<SkillData> unlocked, SkillData[] equipped)
    {
        openedFrame = Time.frameCount;
        localUnlockedSkills = new List<SkillData>(unlocked);
        equipped.CopyTo(localEquippedSkills, 0);

        if (menuPanel != null) menuPanel.SetActive(true);
        Time.timeScale = 0f;

        currentZone = FocusZone.Wheel;
        RefreshUI();
        SelectWheelSlotToEdit(0);
        UpdateFooterGuide();
    }

    public void CloseMenu()
    {
        if (menuPanel != null) menuPanel.SetActive(false);

        FairyRingMenuUI fairyRing = FindAnyObjectByType<FairyRingMenuUI>();
        bool isFairyRingPanelOpen = fairyRing != null
            && fairyRing.mainFairyRingPanel != null
            && fairyRing.mainFairyRingPanel.activeInHierarchy;

        if (!isFairyRingPanelOpen)
        {
            Time.timeScale = 1f;
        }
    }

    public SkillData[] GetCurrentWheelSkills()
    {
        return localEquippedSkills;
    }

    public void SelectWheelSlotToEdit(int slotIndex)
    {
        selectedWheelSlotIndex = Mathf.Clamp(slotIndex, 0, wheelSlotButtons.Length - 1);

        for (int i = 0; i < wheelSlotHighlights.Length; i++)
        {
            if (wheelSlotHighlights[i] != null)
                wheelSlotHighlights[i].SetActive(i == selectedWheelSlotIndex);
        }

        if (currentZone == FocusZone.Wheel && wheelSlotButtons[selectedWheelSlotIndex] != null && EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(wheelSlotButtons[selectedWheelSlotIndex].gameObject);
        }

        ShowSkillDetails(localEquippedSkills[selectedWheelSlotIndex]);
        UpdateFooterGuide();
    }

    private void EnterInventoryZone()
    {
        int unlockedCount = localUnlockedSkills != null ? Mathf.Min(localUnlockedSkills.Count, inventoryButtons.Length) : 0;
        if (unlockedCount == 0) return;

        currentZone = FocusZone.Inventory;
        selectedInventoryIndex = Mathf.Clamp(selectedInventoryIndex, 0, unlockedCount - 1);
        FocusInventorySlot(selectedInventoryIndex);
        UpdateFooterGuide();
    }

    private void ReturnToWheelZone()
    {
        currentZone = FocusZone.Wheel;
        SelectWheelSlotToEdit(selectedWheelSlotIndex);
    }

    private void FocusInventorySlot(int index)
    {
        if (localUnlockedSkills == null || index < 0 || index >= localUnlockedSkills.Count || index >= inventoryButtons.Length)
            return;

        selectedInventoryIndex = index;
        if (inventoryButtons[index] != null && EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(inventoryButtons[index].gameObject);
        }

        ShowSkillDetails(localUnlockedSkills[index]);
    }

    private void UnequipCurrentWheelSlot()
    {
        if (localEquippedSkills[selectedWheelSlotIndex] == null) return;

        localEquippedSkills[selectedWheelSlotIndex] = null;
        RefreshUI();
        ShowSkillDetails(null);
    }

    private void OnInventorySlotClicked(int inventoryIndex)
    {
        if (localUnlockedSkills == null || inventoryIndex >= localUnlockedSkills.Count) return;

        SkillData chosenSkill = localUnlockedSkills[inventoryIndex];

        for (int i = 0; i < localEquippedSkills.Length; i++)
        {
            if (localEquippedSkills[i] == chosenSkill)
                localEquippedSkills[i] = null;
        }

        localEquippedSkills[selectedWheelSlotIndex] = chosenSkill;

        RefreshUI();
        ShowSkillDetails(chosenSkill);
    }

    private void RefreshUI()
    {
        for (int i = 0; i < wheelSlotIcons.Length; i++)
        {
            if (wheelSlotIcons[i] != null)
            {
                SkillData skill = localEquippedSkills[i];
                if (skill != null && skill.skillIcon != null)
                {
                    wheelSlotIcons[i].sprite = skill.skillIcon;
                    wheelSlotIcons[i].enabled = true;
                }
                else
                {
                    wheelSlotIcons[i].enabled = false;
                }
            }
        }

        for (int i = 0; i < inventoryIcons.Length; i++)
        {
            if (inventoryIcons[i] != null)
            {
                if (i < localUnlockedSkills.Count)
                {
                    SkillData skill = localUnlockedSkills[i];
                    inventoryIcons[i].sprite = skill.skillIcon;
                    inventoryIcons[i].enabled = true;
                    if (inventoryButtons[i] != null) inventoryButtons[i].interactable = true;
                }
                else
                {
                    inventoryIcons[i].enabled = false;
                    if (inventoryButtons[i] != null) inventoryButtons[i].interactable = false;
                }
            }
        }
    }

    private void ShowSkillDetails(SkillData skill)
    {
        if (skill != null)
        {
            if (largePreviewIcon != null)
            {
                largePreviewIcon.sprite = skill.skillIcon;
                largePreviewIcon.enabled = true;
            }
            if (descriptionText != null)
            {
                if (skill is ActiveSkillData activeSkill)
                {
                    string chargeInfo = activeSkill.maxCharges > 0 ? $"  •  Charges: {activeSkill.maxCharges}" : "";
                    descriptionText.text =
                        $"<b><color=#FFD86B>{skill.skillName}</color></b>\n\n" +
                        $"{skill.description}\n\n" +
                        $"<color=#8FA3C8>MP: {activeSkill.mpCost}  •  CD: {activeSkill.cooldownTime}s{chargeInfo}</color>";
                }
                else
                {
                    descriptionText.text = $"<b><color=#FFD86B>{skill.skillName}</color></b>\n\n{skill.description}";
                }
            }
        }
        else
        {
            if (largePreviewIcon != null) largePreviewIcon.enabled = false;
            if (descriptionText != null)
                descriptionText.text = "<b><color=#8FA3C8>Empty Slot</color></b>\n\nPress <b>[F]</b> or <b>[D]</b> to pick an unlocked skill.";
        }
    }

    private void UpdateFooterGuide()
    {
        if (footerGuideText == null) return;

        footerGuideText.text = currentZone == FocusZone.Wheel
            ? "<color=#FFD86B>[W/S]</color> Slot   <color=#FFD86B>[F / D]</color> Choose Skill   <color=#FFD86B>[X]</color> Unequip   <color=#FFD86B>[Esc]</color> Back"
            : "<color=#FFD86B>[W/A/S/D]</color> Browse   <color=#FFD86B>[F / Enter]</color> Equip   <color=#FFD86B>[Esc / A]</color> Slots";
    }
}