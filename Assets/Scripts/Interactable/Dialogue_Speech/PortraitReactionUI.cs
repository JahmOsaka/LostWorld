using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PortraitReactionUI : MonoBehaviour
{
    public static PortraitReactionUI Instance { get; private set; }

    [Header("Portrait References")]
    [SerializeField] private Image portraitImage;
    [Tooltip("Assign Portrait_Root (Pivot 0, 1) so it expands down-right without clipping off-screen.")]
    [SerializeField] private RectTransform portraitRect;
    [SerializeField] private Image portraitFrameImage;
    [SerializeField] private GameObject portraitTalkingGlow;

    [Header("Portrait Expressions (Optional)")]
    [Tooltip("Default portrait sprite. Auto-reads from portraitImage on Awake if left empty.")]
    [SerializeField] private Sprite defaultPortrait;
    [Tooltip("Shown briefly when the player takes damage.")]
    [SerializeField] private Sprite hurtPortrait;
    [Tooltip("Shown while player HP is at or below lowHealthThreshold.")]
    [SerializeField] private Sprite lowHealthPortrait;
    [Range(0f, 0.5f)][SerializeField] private float lowHealthThreshold = 0.25f;
    [SerializeField] private float hurtExpressionDuration = 0.45f;
    [SerializeField] private float hurtShakeMagnitude = 6f;
    [Range(-1f, 0f)][SerializeField] private float portraitMipMapBias = -0.5f;

    [Header("Talking Pop-Out Feedback")]
    [SerializeField] private float talkingPortraitScale = 1.32f;
    [SerializeField] private float talkingOvershootScale = 1.42f;
    [SerializeField] private float portraitScaleSpeed = 14f;
    [Tooltip("Extra inner zoom on PortraitImage while talking so expressions read clearer.")]
    [SerializeField] private float talkingFaceZoom = 1.12f;
    [SerializeField] private Color talkingFrameColor = new Color(1f, 0.85f, 0.42f, 1f);
    [SerializeField] private float frameColorSpeed = 12f;
    [SerializeField] private RectTransform barsColumnRect;
    [Tooltip("Extra offset applied to Bars_Column while Portrait is expanded so it isn't covered.")]
    [SerializeField] private Vector2 talkingBarsOffset = new Vector2(36f, 0f);

    [Header("Reaction Speech Bubble")]
    [SerializeField] private CanvasGroup bubbleCanvasGroup;
    [SerializeField] private RectTransform bubbleRect;
    [SerializeField] private TMP_Text reactionText;
    [SerializeField] private float charsPerSecond = 55f;
    [SerializeField] private float defaultHoldDuration = 2.5f;
    [SerializeField] private float fadeSpeed = 14f;
    [SerializeField] private float slideOffsetX = -14f;
    [Tooltip("Extra offset applied to ReactionBubble while Portrait is expanded so they don't overlap.")]
    [SerializeField] private Vector2 talkingBubbleOffset = new Vector2(0f, -30f);
    [SerializeField] private float bubblePopStartScale = 0.88f;

    private CoreHealth playerHealth;
    private float lastKnownHealth = -1f;
    private float hurtTimer;

    private Vector2 basePortraitPos;
    private Vector3 basePortraitScale = Vector3.one;
    private bool hasCachedPortraitTransform;

    private Vector3 baseFaceScale = Vector3.one;
    private bool hasCachedFaceScale;

    private Color originalFrameColor = Color.white;
    private bool hasCachedFrameColor;

    private Vector2 baseBubblePos;
    private Vector3 baseBubbleScale = Vector3.one;
    private bool hasCachedBubbleTransform;
    private Vector2 baseBarsPos;
    private bool hasCachedBarsPos;

    private Coroutine reactionCoroutine;
    private Sprite reactionOverrideSprite;
    private bool isBubbleVisible;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        if (portraitImage != null && defaultPortrait == null)
        {
            defaultPortrait = portraitImage.sprite;
        }

        ApplyPortraitMipBias(defaultPortrait);
        ApplyPortraitMipBias(hurtPortrait);
        ApplyPortraitMipBias(lowHealthPortrait);

        if (portraitRect == null && portraitImage != null)
        {
            portraitRect = portraitImage.rectTransform;
        }

        if (portraitRect != null)
        {
            basePortraitPos = portraitRect.anchoredPosition;
            basePortraitScale = portraitRect.localScale;
            hasCachedPortraitTransform = true;
        }

        if (portraitImage != null && portraitImage.rectTransform != portraitRect)
        {
            baseFaceScale = portraitImage.rectTransform.localScale;
            hasCachedFaceScale = true;
        }

        if (portraitFrameImage != null)
        {
            originalFrameColor = portraitFrameImage.color;
            hasCachedFrameColor = true;
        }

        if (portraitTalkingGlow != null)
        {
            portraitTalkingGlow.SetActive(false);
        }

        if (bubbleRect != null)
        {
            baseBubblePos = bubbleRect.anchoredPosition;
            baseBubbleScale = bubbleRect.localScale;
            hasCachedBubbleTransform = true;
        }

        if (bubbleCanvasGroup != null)
        {
            bubbleCanvasGroup.alpha = 0f;
            bubbleCanvasGroup.blocksRaycasts = false;
            bubbleCanvasGroup.interactable = false;
        }
        if (barsColumnRect != null)
        {
            baseBarsPos = barsColumnRect.anchoredPosition;
            hasCachedBarsPos = true;
        }
    }

    private void OnEnable()
    {
        CoreHealth.OnHealthChanged += HandleHealthChanged;
    }

    private void OnDisable()
    {
        CoreHealth.OnHealthChanged -= HandleHealthChanged;
        ResetVisualStates();
    }

    private void Start()
    {
        TryFindPlayerHealth();
        if (playerHealth != null)
        {
            lastKnownHealth = playerHealth.currentHealth;
        }
        RefreshPortraitSprite();
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;

        bool blockedByFullDialogue = DialogueUI.Instance != null && DialogueUI.Instance.IsDialogueActive;
        if (blockedByFullDialogue && isBubbleVisible)
        {
            HideReactionImmediate();
        }

        bool isTalkingActive = isBubbleVisible && !blockedByFullDialogue;

        UpdatePortraitPopOut(dt, isTalkingActive);
        UpdateBubbleVisual(dt, isTalkingActive);
        UpdateHurtShake(dt);
    }

    public void ShowReaction(string text, float duration = -1f, Sprite overridePortrait = null, PlayerEmoteType emote = PlayerEmoteType.Auto)
    {
        if (string.IsNullOrEmpty(text)) return;
        if (DialogueUI.Instance != null && DialogueUI.Instance.IsDialogueActive) return;

        if (emote != PlayerEmoteType.None)
        {
            PlayerOverheadEmote.Instance?.Show(emote, text);
        }
        if (reactionCoroutine != null)
        {
            StopCoroutine(reactionCoroutine);
        }

        reactionOverrideSprite = overridePortrait;
        RefreshPortraitSprite();

        if (portraitRect != null && hasCachedPortraitTransform)
        {
            portraitRect.localScale = basePortraitScale * talkingOvershootScale;
        }

        if (bubbleRect != null && hasCachedBubbleTransform)
        {
            bubbleRect.localScale = baseBubbleScale * bubblePopStartScale;
        }

        float holdTime = duration > 0f ? duration : defaultHoldDuration;
        reactionCoroutine = StartCoroutine(ReactionRoutine(text, holdTime));
    }

    public void HideReactionImmediate()
    {
        if (reactionCoroutine != null)
        {
            StopCoroutine(reactionCoroutine);
            reactionCoroutine = null;
        }

        isBubbleVisible = false;
        reactionOverrideSprite = null;
        RefreshPortraitSprite();
        PlayerOverheadEmote.Instance?.HideImmediate();
    }

    private IEnumerator ReactionRoutine(string text, float holdDuration)
    {
        isBubbleVisible = true;

        if (reactionText != null)
        {
            reactionText.text = text;
            reactionText.maxVisibleCharacters = 0;

            if (charsPerSecond <= 0f)
            {
                reactionText.maxVisibleCharacters = text.Length;
            }
            else
            {
                float timer = 0f;
                int visible = 0;
                while (visible < text.Length)
                {
                    timer += Time.deltaTime;
                    int next = Mathf.Min(text.Length, Mathf.FloorToInt(timer * charsPerSecond));
                    if (next > visible)
                    {
                        visible = next;
                        reactionText.maxVisibleCharacters = visible;
                    }
                    yield return null;
                }
            }
        }

        yield return new WaitForSeconds(holdDuration);

        isBubbleVisible = false;
        reactionOverrideSprite = null;
        RefreshPortraitSprite();
        reactionCoroutine = null;
    }

    private void UpdatePortraitPopOut(float dt, bool isTalkingActive)
    {
        if (portraitRect != null && hasCachedPortraitTransform)
        {
            Vector3 targetScale = isTalkingActive
                ? basePortraitScale * talkingPortraitScale
                : basePortraitScale;

            portraitRect.localScale = Vector3.Lerp(portraitRect.localScale, targetScale, dt * portraitScaleSpeed);
            if ((portraitRect.localScale - targetScale).sqrMagnitude < 0.0001f)
            {
                portraitRect.localScale = targetScale;
            }
        }

        if (portraitImage != null && hasCachedFaceScale)
        {
            Vector3 targetFaceScale = isTalkingActive
                ? baseFaceScale * talkingFaceZoom
                : baseFaceScale;

            RectTransform faceRect = portraitImage.rectTransform;
            faceRect.localScale = Vector3.Lerp(faceRect.localScale, targetFaceScale, dt * portraitScaleSpeed);
        }

        if (portraitFrameImage != null && hasCachedFrameColor)
        {
            Color targetColor = isTalkingActive ? talkingFrameColor : originalFrameColor;
            portraitFrameImage.color = Color.Lerp(portraitFrameImage.color, targetColor, dt * frameColorSpeed);
        }

        if (portraitTalkingGlow != null && portraitTalkingGlow.activeSelf != isTalkingActive)
        {
            portraitTalkingGlow.SetActive(isTalkingActive);
        }
        if (barsColumnRect != null && hasCachedBarsPos)
        {
            Vector2 targetBarsPos = isTalkingActive
                ? baseBarsPos + talkingBarsOffset
                : baseBarsPos;

            barsColumnRect.anchoredPosition = Vector2.Lerp(barsColumnRect.anchoredPosition, targetBarsPos, dt * portraitScaleSpeed);
            if ((barsColumnRect.anchoredPosition - targetBarsPos).sqrMagnitude < 0.05f)
            {
                barsColumnRect.anchoredPosition = targetBarsPos;
            }
        }
    }

    private void UpdateBubbleVisual(float dt, bool isTalkingActive)
    {
        if (bubbleCanvasGroup == null) return;

        float targetAlpha = isTalkingActive ? 1f : 0f;
        bubbleCanvasGroup.alpha = Mathf.MoveTowards(bubbleCanvasGroup.alpha, targetAlpha, dt * fadeSpeed);

        if (bubbleRect != null && hasCachedBubbleTransform)
        {
            float t = bubbleCanvasGroup.alpha;
            Vector2 expandedBasePos = baseBubblePos + talkingBubbleOffset;
            bubbleRect.anchoredPosition = Vector2.Lerp(
                expandedBasePos + new Vector2(slideOffsetX, 0f),
                expandedBasePos,
                t
            );

            Vector3 targetBubbleScale = isTalkingActive ? baseBubbleScale : baseBubbleScale * bubblePopStartScale;
            bubbleRect.localScale = Vector3.Lerp(bubbleRect.localScale, targetBubbleScale, dt * portraitScaleSpeed);
        }
    }

    private void UpdateHurtShake(float dt)
    {
        if (hurtTimer <= 0f) return;

        hurtTimer -= dt;
        if (hurtTimer <= 0f)
        {
            hurtTimer = 0f;
            ResetPortraitShake();
            RefreshPortraitSprite();
        }
        else if (portraitRect != null && hasCachedPortraitTransform)
        {
            float progress = hurtTimer / Mathf.Max(0.01f, hurtExpressionDuration);
            Vector2 jitter = Random.insideUnitCircle * (hurtShakeMagnitude * progress);
            portraitRect.anchoredPosition = basePortraitPos + jitter;
        }
    }

    private void HandleHealthChanged()
    {
        if (playerHealth == null) TryFindPlayerHealth();
        if (playerHealth == null) return;

        float currentHp = playerHealth.currentHealth;
        if (lastKnownHealth >= 0f && currentHp < lastKnownHealth)
        {
            hurtTimer = hurtExpressionDuration;
        }
        lastKnownHealth = currentHp;
        RefreshPortraitSprite();
    }

    private void RefreshPortraitSprite()
    {
        if (portraitImage == null) return;

        Sprite target = defaultPortrait;

        if (reactionOverrideSprite != null)
        {
            target = reactionOverrideSprite;
        }
        else if (hurtTimer > 0f && hurtPortrait != null)
        {
            target = hurtPortrait;
        }
        else if (playerHealth != null && lowHealthPortrait != null)
        {
            float ratio = (float)playerHealth.currentHealth / Mathf.Max(1, playerHealth.maxHealth);
            if (ratio <= lowHealthThreshold)
            {
                target = lowHealthPortrait;
            }
        }

        if (target != null)
        {
            portraitImage.sprite = target;
        }
    }

    private void ApplyPortraitMipBias(Sprite sprite)
    {
        if (sprite != null && sprite.texture != null)
        {
            sprite.texture.mipMapBias = portraitMipMapBias;
        }
    }

    private void TryFindPlayerHealth()
    {
        Player player = FindAnyObjectByType<Player>();
        if (player != null)
        {
            playerHealth = player.Health != null ? player.Health : player.GetComponent<CoreHealth>();
        }
    }

    private void ResetPortraitShake()
    {
        if (portraitRect != null && hasCachedPortraitTransform)
        {
            portraitRect.anchoredPosition = basePortraitPos;
        }
    }

    private void ResetVisualStates()
    {
        ResetPortraitShake();
        if (portraitRect != null && hasCachedPortraitTransform)
            portraitRect.localScale = basePortraitScale;
        if (portraitImage != null && hasCachedFaceScale)
            portraitImage.rectTransform.localScale = baseFaceScale;
        if (portraitFrameImage != null && hasCachedFrameColor)
            portraitFrameImage.color = originalFrameColor;
        if (portraitTalkingGlow != null)
            portraitTalkingGlow.SetActive(false);
        if (barsColumnRect != null && hasCachedBarsPos)
            barsColumnRect.anchoredPosition = baseBarsPos;
    }
}