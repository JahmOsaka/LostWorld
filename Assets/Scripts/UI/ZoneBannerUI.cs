using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ZoneBannerUI : MonoBehaviour
{
    public static ZoneBannerUI Instance { get; private set; }

    private struct BannerRequest
    {
        public string title;
        public string subtitle;
        public Color accentColor;
        public float holdDuration;
    }

    [Header("References")]
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private RectTransform bannerRect;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text subtitleText;
    [SerializeField] private RectTransform topDivider;
    [SerializeField] private RectTransform bottomDivider;
    [SerializeField] private Image[] accentImages;

    [Header("Default Colors")]
    [SerializeField] private Color defaultZoneColor = new Color(1f, 0.85f, 0.42f, 1f);
    [SerializeField] private Color defaultMilestoneColor = new Color(0.42f, 0.88f, 1f, 1f);

    [Header("Animation")]
    [SerializeField] private float fadeInDuration = 0.35f;
    [SerializeField] private float defaultHoldDuration = 2.4f;
    [SerializeField] private float fadeOutDuration = 0.45f;
    [SerializeField] private float slideOffsetY = 18f;

    private readonly Queue<BannerRequest> queue = new Queue<BannerRequest>();
    private Vector2 basePos;
    private Coroutine playbackCoroutine;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        if (bannerRect == null) bannerRect = transform as RectTransform;
        if (bannerRect != null) basePos = bannerRect.anchoredPosition;

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
        }
    }

    public void ShowZone(string zoneTitle, string subtitle = "", float holdDuration = -1f)
    {
        EnqueueBanner(zoneTitle, subtitle, defaultZoneColor, holdDuration);
    }

    public void ShowMilestone(string milestoneTitle, string subtitle = "", Color? customColor = null, float holdDuration = -1f)
    {
        EnqueueBanner(milestoneTitle, subtitle, customColor ?? defaultMilestoneColor, holdDuration);
    }

    private void EnqueueBanner(string title, string subtitle, Color accent, float holdDuration)
    {
        if (string.IsNullOrWhiteSpace(title)) return;

        queue.Enqueue(new BannerRequest
        {
            title = title,
            subtitle = subtitle,
            accentColor = accent,
            holdDuration = holdDuration > 0f ? holdDuration : defaultHoldDuration
        });

        if (playbackCoroutine == null)
        {
            playbackCoroutine = StartCoroutine(ProcessQueueRoutine());
        }
    }

    private IEnumerator ProcessQueueRoutine()
    {
        while (queue.Count > 0)
        {
            while (DialogueUI.Instance != null && DialogueUI.Instance.IsDialogueActive)
            {
                yield return null;
            }

            BannerRequest req = queue.Dequeue();
            ApplyVisuals(req);

            float t = 0f;
            while (t < fadeInDuration)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / Mathf.Max(0.01f, fadeInDuration));
                float easeOut = 1f - Mathf.Pow(1f - p, 3f);

                SetBannerState(easeOut, Mathf.Lerp(slideOffsetY, 0f, easeOut), easeOut);
                yield return null;
            }
            SetBannerState(1f, 0f, 1f);

            float hold = 0f;
            while (hold < req.holdDuration)
            {
                if (DialogueUI.Instance != null && DialogueUI.Instance.IsDialogueActive) break;
                hold += Time.unscaledDeltaTime;
                yield return null;
            }

            t = 0f;
            while (t < fadeOutDuration)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / Mathf.Max(0.01f, fadeOutDuration));
                float alpha = 1f - p;

                SetBannerState(alpha, Mathf.Lerp(0f, -slideOffsetY * 0.5f, p), Mathf.Lerp(1f, 0.85f, p));
                yield return null;
            }
            SetBannerState(0f, 0f, 0f);
        }

        playbackCoroutine = null;
    }

    private void ApplyVisuals(BannerRequest req)
    {
        if (titleText != null) titleText.text = req.title;

        if (subtitleText != null)
        {
            bool hasSubtitle = !string.IsNullOrWhiteSpace(req.subtitle);
            subtitleText.gameObject.SetActive(hasSubtitle);
            subtitleText.text = req.subtitle;
            subtitleText.color = req.accentColor;
        }

        if (accentImages != null)
        {
            foreach (Image img in accentImages)
            {
                if (img != null) img.color = req.accentColor;
            }
        }
    }

    private void SetBannerState(float alpha, float yOffset, float dividerScaleX)
    {
        if (canvasGroup != null) canvasGroup.alpha = alpha;
        if (bannerRect != null) bannerRect.anchoredPosition = basePos + new Vector2(0f, yOffset);

        Vector3 divScale = new Vector3(dividerScaleX, 1f, 1f);
        if (topDivider != null) topDivider.localScale = divScale;
        if (bottomDivider != null) bottomDivider.localScale = divScale;
    }
}