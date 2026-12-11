using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SaveSlotUI : MonoBehaviour
{
    public int slotIndex;

    [Header("UI References")]
    public TextMeshProUGUI slotInfoText;
    public Button saveButton;
    public Button loadButton;
    public Button deleteButton;
    [Tooltip("(Optional) Outline or highlight GameObject shown when this slot row is focused.")]
    public GameObject rowHighlight;

    private SaveMenuUI parentMenu;

    public void Initialize(SaveMenuUI menu)
    {
        parentMenu = menu;

        saveButton.onClick.RemoveAllListeners();
        loadButton.onClick.RemoveAllListeners();
        deleteButton.onClick.RemoveAllListeners();

        saveButton.onClick.AddListener(() => parentMenu.OnSaveClicked(slotIndex));
        loadButton.onClick.AddListener(() => parentMenu.OnLoadClicked(slotIndex));
        deleteButton.onClick.AddListener(() => parentMenu.OnDeleteClicked(slotIndex));

        SetRowFocused(false);
    }

    public void UpdateSlotDisplay(SaveGameData data)
    {
        if (data == null)
        {
            slotInfoText.text = $"<b><color=#FFD86B>Slot {slotIndex + 1}</color></b>\n<color=#8FA3C8>Empty</color>";
            loadButton.interactable = false;
            deleteButton.interactable = false;
        }
        else
        {
            TimeSpan time = TimeSpan.FromSeconds(data.playTime);
            string formattedTime = string.Format("{0:D2}:{1:D2}:{2:D2}", (int)time.TotalHours, time.Minutes, time.Seconds);
            string location = string.IsNullOrEmpty(data.locationName) ? "Unknown Area" : data.locationName;

            slotInfoText.text =
                $"<b><color=#FFD86B>Slot {slotIndex + 1}</color></b>  —  {location}\n" +
                $"<color=#8FA3C8>{data.saveTime}  •  Time: {formattedTime}  •  Coins: {data.currentCurrency}</color>";

            loadButton.interactable = true;
            deleteButton.interactable = true;
        }
    }

    public void SetRowFocused(bool focused)
    {
        if (rowHighlight != null) rowHighlight.SetActive(focused);
    }

    public Button GetActionButton(int actionIndex)
    {
        return actionIndex switch
        {
            0 => saveButton,
            1 => loadButton,
            2 => deleteButton,
            _ => saveButton
        };
    }

    public bool IsActionAvailable(int actionIndex)
    {
        Button btn = GetActionButton(actionIndex);
        return btn != null && btn.gameObject.activeInHierarchy && btn.interactable;
    }
}