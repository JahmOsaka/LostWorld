using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class SaveMenuUI : MonoBehaviour
{
    [Header("Main Panel")]
    public GameObject saveLoadPanel;

    [Header("Slots")]
    public SaveSlotUI[] saveSlots = new SaveSlotUI[4];

    [Header("Navigation")]
    public Button backButton;

    private GameObject currentPlayer;
    private int selectedSlotIndex = 0;
    private int selectedActionIndex = 0;
    private int openedFrame = -1;

    private void Start()
    {
        for (int i = 0; i < saveSlots.Length; i++)
        {
            if (saveSlots[i] != null)
            {
                saveSlots[i].slotIndex = i;
                saveSlots[i].Initialize(this);
            }
        }

        backButton?.onClick.AddListener(CloseMenu);
        if (saveLoadPanel != null) saveLoadPanel.SetActive(false);
    }

    private void OnEnable()
    {
        FairyRingMenuUI.OnSaveMenuRequested += OpenMenu;
    }

    private void OnDisable()
    {
        FairyRingMenuUI.OnSaveMenuRequested -= OpenMenu;
    }

    private void Update()
    {
        if (saveLoadPanel == null || !saveLoadPanel.activeInHierarchy) return;
        if (Time.frameCount == openedFrame) return;

        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (kb.escapeKey.wasPressedThisFrame)
        {
            CloseMenu();
            return;
        }

        if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame)
        {
            MoveSlot(-1);
        }
        else if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame)
        {
            MoveSlot(1);
        }
        else if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame)
        {
            MoveAction(-1);
        }
        else if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame)
        {
            MoveAction(1);
        }
        else if (kb.fKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
        {
            ConfirmCurrentAction();
        }
    }

    private void OpenMenu(GameObject player)
    {
        currentPlayer = player;
        openedFrame = Time.frameCount;

        FairyRingMenuUI mainMenu = FindAnyObjectByType<FairyRingMenuUI>();
        if (mainMenu != null && mainMenu.mainFairyRingPanel != null)
        {
            mainMenu.mainFairyRingPanel.SetActive(false);
        }

        if (saveLoadPanel != null) saveLoadPanel.SetActive(true);

        RefreshAllSlots();
        FocusSlotAction(0, 0);
    }

    private void CloseMenu()
    {
        if (saveLoadPanel != null) saveLoadPanel.SetActive(false);
        ClearRowHighlights();

        FindAnyObjectByType<FairyRingMenuUI>()?.ReopenMainMenu();
    }

    private void RefreshAllSlots()
    {
        for (int i = 0; i < saveSlots.Length; i++)
        {
            if (saveSlots[i] == null) continue;
            SaveGameData data = SaveManager.Instance.GetSaveData(i);
            saveSlots[i].UpdateSlotDisplay(data);
        }
    }

    private void MoveSlot(int direction)
    {
        if (saveSlots == null || saveSlots.Length == 0) return;

        int nextSlot = (selectedSlotIndex + direction + saveSlots.Length) % saveSlots.Length;
        int nextAction = saveSlots[nextSlot] != null && saveSlots[nextSlot].IsActionAvailable(selectedActionIndex)
            ? selectedActionIndex
            : 0;

        FocusSlotAction(nextSlot, nextAction);
    }

    private void MoveAction(int direction)
    {
        SaveSlotUI slot = GetCurrentSlot();
        if (slot == null) return;

        for (int i = 1; i <= 3; i++)
        {
            int candidate = (selectedActionIndex + direction * i + 3) % 3;
            if (slot.IsActionAvailable(candidate))
            {
                FocusSlotAction(selectedSlotIndex, candidate);
                return;
            }
        }
    }

    private void FocusSlotAction(int slotIndex, int actionIndex)
    {
        if (saveSlots == null || saveSlots.Length == 0) return;

        selectedSlotIndex = Mathf.Clamp(slotIndex, 0, saveSlots.Length - 1);
        SaveSlotUI slot = saveSlots[selectedSlotIndex];
        if (slot == null) return;

        selectedActionIndex = slot.IsActionAvailable(actionIndex) ? actionIndex : 0;

        for (int i = 0; i < saveSlots.Length; i++)
        {
            if (saveSlots[i] != null)
                saveSlots[i].SetRowFocused(i == selectedSlotIndex);
        }

        Button targetBtn = slot.GetActionButton(selectedActionIndex);
        if (targetBtn != null && EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(targetBtn.gameObject);
        }
    }

    private void ConfirmCurrentAction()
    {
        SaveSlotUI slot = GetCurrentSlot();
        if (slot == null || !slot.IsActionAvailable(selectedActionIndex)) return;

        slot.GetActionButton(selectedActionIndex)?.onClick.Invoke();
    }

    private SaveSlotUI GetCurrentSlot()
    {
        if (saveSlots == null || selectedSlotIndex < 0 || selectedSlotIndex >= saveSlots.Length)
            return null;
        return saveSlots[selectedSlotIndex];
    }

    private void ClearRowHighlights()
    {
        if (saveSlots == null) return;
        for (int i = 0; i < saveSlots.Length; i++)
        {
            if (saveSlots[i] != null) saveSlots[i].SetRowFocused(false);
        }
    }

    public void OnSaveClicked(int slotIndex)
    {
        SaveManager.Instance.SaveGame(slotIndex, currentPlayer);
        RefreshAllSlots();
        FocusSlotAction(slotIndex, 0);
    }

    public void OnLoadClicked(int slotIndex)
    {
        SaveManager.Instance.LoadGame(slotIndex, currentPlayer);

        if (saveLoadPanel != null) saveLoadPanel.SetActive(false);
        ClearRowHighlights();
        FindAnyObjectByType<FairyRingMenuUI>()?.CloseAllMenus();
    }

    public void OnDeleteClicked(int slotIndex)
    {
        SaveManager.Instance.DeleteSave(slotIndex);
        RefreshAllSlots();
        FocusSlotAction(slotIndex, 0);
    }
}