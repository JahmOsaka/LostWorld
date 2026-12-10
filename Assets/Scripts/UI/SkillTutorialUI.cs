using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class SkillTutorialUI : MonoBehaviour
{
    public static SkillTutorialUI Instance { get; private set; }
    public bool IsShowing { get; private set; }

    [Header("References")]
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private RectTransform cardPanel;
    [SerializeField] private TMP_Text headerTagText;
    [SerializeField] private Image skillIconImage;
    [SerializeField] private GameObject iconFrameRoot;
    [SerializeField] private TMP_Text skillNameText;
    [SerializeField] private TMP_Text keyBadgeText;
    [SerializeField] private GameObject keyBadgeRoot;
    [SerializeField] private TMP_Text keyActionText;
    [SerializeField] private TMP_Text descriptionText;
    [SerializeField] private TMP_Text dismissHintText;

    [Header("Behavior & Animation")]
    [SerializeField] private bool pauseGameWhileOpen = true;
    [SerializeField] private float minDisplayTime = 0.45f;
    [SerializeField] private float animDuration = 0.2f;
    [SerializeField] private float startScale = 0.88f;

    private readonly HashSet<string> shownTutorialIds = new HashSet<string>();
    private Coroutine activeCoroutine;
    private float openedAtUnscaledTime;
    private float previousTimeScale = 1f;
    private bool didPauseTime;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
        }
    }

    private void OnDestroy()
    {
        RestoreTimeScaleIfNeeded();
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (!IsShowing) return;

        float elapsed = Time.unscaledTime - openedAtUnscaledTime;
        bool canDismiss = elapsed >= minDisplayTime;

        if (dismissHintText != null)
        {
            Color c = dismissHintText.color;
            c.a = canDismiss ? Mathf.Lerp(0.45f, 1f, (Mathf.Sin(Time.unscaledTime * 4.5f) + 1f) * 0.5f) : 0f;
            dismissHintText.color = c;
        }

        if (canDismiss && IsDismissInputPressed())
        {
            CloseTutorial();
        }
    }

    public void ShowTutorial(
        string skillId,
        string skillName,
        string keybindLabel,
        string keyActionHint,
        string description,
        Sprite icon = null,
        string headerTag = "NEW ABILITY UNLOCKED",
        bool forceShow = false)
    {
        if (!forceShow && !string.IsNullOrEmpty(skillId) && shownTutorialIds.Contains(skillId))
        {
            return;
        }

        if (!string.IsNullOrEmpty(skillId))
        {
            shownTutorialIds.Add(skillId);
        }

        ApplyContent(headerTag, skillName, keybindLabel, keyActionHint, description, icon);

        if (activeCoroutine != null) StopCoroutine(activeCoroutine);
        activeCoroutine = StartCoroutine(OpenRoutine());
    }

    public void CloseTutorial()
    {
        if (!IsShowing) return;
        if (activeCoroutine != null) StopCoroutine(activeCoroutine);
        activeCoroutine = StartCoroutine(CloseRoutine());
    }

    private void ApplyContent(string headerTag, string skillName, string keybindLabel, string keyActionHint, string description, Sprite icon)
    {
        if (headerTagText != null) headerTagText.text = headerTag;
        if (skillNameText != null) skillNameText.text = skillName;
        if (descriptionText != null) descriptionText.text = description;

        if (iconFrameRoot != null) iconFrameRoot.SetActive(icon != null);
        if (skillIconImage != null && icon != null) skillIconImage.sprite = icon;

        bool hasKey = !string.IsNullOrWhiteSpace(keybindLabel);
        if (keyBadgeRoot != null) keyBadgeRoot.SetActive(hasKey);
        if (keyBadgeText != null) keyBadgeText.text = keybindLabel;
        if (keyActionText != null) keyActionText.text = keyActionHint;
    }

    private IEnumerator OpenRoutine()
    {
        IsShowing = true;
        openedAtUnscaledTime = Time.unscaledTime;

        if (pauseGameWhileOpen && !didPauseTime)
        {
            previousTimeScale = Time.timeScale > 0.01f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            didPauseTime = true;
        }

        if (canvasGroup != null)
        {
            canvasGroup.blocksRaycasts = true;
            canvasGroup.interactable = true;
        }

        float t = 0f;
        while (t < animDuration)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / Mathf.Max(0.01f, animDuration));
            float easeOut = 1f - Mathf.Pow(1f - p, 3f);

            if (canvasGroup != null) canvasGroup.alpha = easeOut;
            if (cardPanel != null) cardPanel.localScale = Vector3.one * Mathf.Lerp(startScale, 1f, easeOut);
            yield return null;
        }

        if (canvasGroup != null) canvasGroup.alpha = 1f;
        if (cardPanel != null) cardPanel.localScale = Vector3.one;
        activeCoroutine = null;
    }

    private IEnumerator CloseRoutine()
    {
        IsShowing = false;

        float t = 0f;
        while (t < animDuration * 0.8f)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / Mathf.Max(0.01f, animDuration * 0.8f));

            if (canvasGroup != null) canvasGroup.alpha = 1f - p;
            if (cardPanel != null) cardPanel.localScale = Vector3.one * Mathf.Lerp(1f, startScale, p);
            yield return null;
        }

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
        }

        RestoreTimeScaleIfNeeded();
        activeCoroutine = null;
    }

    private void RestoreTimeScaleIfNeeded()
    {
        if (didPauseTime)
        {
            Time.timeScale = previousTimeScale > 0.01f ? previousTimeScale : 1f;
            didPauseTime = false;
        }
    }

    private bool IsDismissInputPressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null &&
            (Keyboard.current.fKey.wasPressedThisFrame ||
             Keyboard.current.spaceKey.wasPressedThisFrame ||
             Keyboard.current.enterKey.wasPressedThisFrame ||
             Keyboard.current.escapeKey.wasPressedThisFrame))
        {
            return true;
        }
        return false;
#else
        return Input.GetKeyDown(KeyCode.F)
            || Input.GetKeyDown(KeyCode.Space)
            || Input.GetKeyDown(KeyCode.Return)
            || Input.GetKeyDown(KeyCode.Escape);
#endif
    }
}