using System.Collections;
using TMPro;
using UnityEngine;

public enum PlayerEmoteType
{
    None,
    Auto,
    Question,
    Exclamation,
    Ellipsis
}

public class PlayerOverheadEmote : MonoBehaviour
{
    public static PlayerOverheadEmote Instance { get; private set; }

    [Header("References")]
    [Tooltip("Inner panel (Bubble) that scales and floats — keep World Canvas on parent.")]
    [SerializeField] private RectTransform bubbleRoot;
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private TMP_Text symbolText;

    [Header("Timing & Motion")]
    [SerializeField] private float popInDuration = 0.14f;
    [SerializeField] private float holdDuration = 0.75f;
    [SerializeField] private float fadeOutDuration = 0.2f;
    [SerializeField] private float overshootScale = 1.22f;
    [SerializeField] private float floatAmplitude = 6f;
    [SerializeField] private float floatSpeed = 5f;
    [SerializeField] private float riseOffsetY = 12f;

    [Header("Symbol Colors")]
    [SerializeField] private Color questionColor = new Color(0.15f, 0.42f, 0.85f, 1f);
    [SerializeField] private Color exclamationColor = new Color(0.85f, 0.2f, 0.22f, 1f);
    [SerializeField] private Color ellipsisColor = new Color(0.12f, 0.13f, 0.18f, 1f);

    private Vector2 baseBubblePos;
    private Vector3 baseBubbleScale = Vector3.one;
    private Coroutine emoteCoroutine;

    private void Awake()
    {
        Instance = this;

        if (bubbleRoot != null)
        {
            baseBubblePos = bubbleRoot.anchoredPosition;
            baseBubbleScale = bubbleRoot.localScale;
        }

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void LateUpdate()
    {
        if (transform.parent != null)
        {
            float parentSign = Mathf.Sign(transform.parent.lossyScale.x);
            if (parentSign == 0f) parentSign = 1f;

            Vector3 s = transform.localScale;
            s.x = Mathf.Abs(s.x) * parentSign;
            transform.localScale = s;
        }
    }

    public void Show(PlayerEmoteType type, string contextText = null)
    {
        if (type == PlayerEmoteType.None) return;

        PlayerEmoteType resolved = type == PlayerEmoteType.Auto
            ? InferEmoteFromText(contextText)
            : type;

        ApplySymbolVisual(resolved);

        if (emoteCoroutine != null) StopCoroutine(emoteCoroutine);
        emoteCoroutine = StartCoroutine(PlayEmoteRoutine());
    }

    public void HideImmediate()
    {
        if (emoteCoroutine != null)
        {
            StopCoroutine(emoteCoroutine);
            emoteCoroutine = null;
        }

        if (canvasGroup != null) canvasGroup.alpha = 0f;
        if (bubbleRoot != null)
        {
            bubbleRoot.anchoredPosition = baseBubblePos;
            bubbleRoot.localScale = baseBubbleScale;
        }
    }

    private PlayerEmoteType InferEmoteFromText(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return PlayerEmoteType.Ellipsis;

        string trimmed = text.Trim();
        if (trimmed.EndsWith("?")) return PlayerEmoteType.Question;
        if (trimmed.EndsWith("!")) return PlayerEmoteType.Exclamation;

        string lower = trimmed.ToLowerInvariant();
        if (lower.Contains("locked") || lower.Contains("lever") || lower.Contains("power") || lower.Contains("sealed"))
            return PlayerEmoteType.Question;

        return PlayerEmoteType.Ellipsis;
    }

    private void ApplySymbolVisual(PlayerEmoteType type)
    {
        if (symbolText == null) return;

        switch (type)
        {
            case PlayerEmoteType.Question:
                symbolText.text = "?";
                symbolText.color = questionColor;
                break;
            case PlayerEmoteType.Exclamation:
                symbolText.text = "!";
                symbolText.color = exclamationColor;
                break;
            default:
                symbolText.text = "...";
                symbolText.color = ellipsisColor;
                break;
        }
    }

    private IEnumerator PlayEmoteRoutine()
    {
        float t = 0f;
        while (t < popInDuration)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / Mathf.Max(0.01f, popInDuration));
            float easeOut = 1f - Mathf.Pow(1f - p, 3f);

            if (canvasGroup != null) canvasGroup.alpha = easeOut;

            if (bubbleRoot != null)
            {
                float scale = p < 0.7f
                    ? Mathf.Lerp(0.25f, overshootScale, p / 0.7f)
                    : Mathf.Lerp(overshootScale, 1f, (p - 0.7f) / 0.3f);

                bubbleRoot.localScale = baseBubbleScale * scale;
                bubbleRoot.anchoredPosition = baseBubblePos + new Vector2(0f, Mathf.Lerp(-riseOffsetY, 0f, easeOut));
            }
            yield return null;
        }

        if (canvasGroup != null) canvasGroup.alpha = 1f;
        if (bubbleRoot != null) bubbleRoot.localScale = baseBubbleScale;

        float hold = 0f;
        while (hold < holdDuration)
        {
            hold += Time.unscaledDeltaTime;
            if (bubbleRoot != null)
            {
                float bob = Mathf.Sin(hold * floatSpeed) * floatAmplitude;
                bubbleRoot.anchoredPosition = baseBubblePos + new Vector2(0f, bob);
            }
            yield return null;
        }

        float fade = 0f;
        Vector2 startFadePos = bubbleRoot != null ? bubbleRoot.anchoredPosition : baseBubblePos;
        while (fade < fadeOutDuration)
        {
            fade += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(fade / Mathf.Max(0.01f, fadeOutDuration));

            if (canvasGroup != null) canvasGroup.alpha = 1f - p;
            if (bubbleRoot != null)
            {
                bubbleRoot.anchoredPosition = startFadePos + new Vector2(0f, p * (riseOffsetY * 0.6f));
                bubbleRoot.localScale = baseBubbleScale * Mathf.Lerp(1f, 0.85f, p);
            }
            yield return null;
        }

        HideImmediate();
    }
}