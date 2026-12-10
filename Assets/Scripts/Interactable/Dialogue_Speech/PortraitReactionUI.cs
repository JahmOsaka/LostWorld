using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PortraitReactionUI : MonoBehaviour
{
    public static PortraitReactionUI Instance { get; private set; }

    [Header("Portrait References")]
    [SerializeField] private Image portraitImage;
    [SerializeField] private RectTransform portraitRect;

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

    [Header("Reaction Speech Bubble")]
    [SerializeField] private CanvasGroup bubbleCanvasGroup;
    [SerializeField] private RectTransform bubbleRect;
    [SerializeField] private TMP_Text reactionText;
    [SerializeField] private float charsPerSecond = 55f;
    [SerializeField] private float defaultHoldDuration = 2.5f;
    [SerializeField] private float fadeSpeed = 14f;
    [SerializeField] private float slideOffsetX = -14f;

    private CoreHealth playerHealth;
    private float lastKnownHealth = -1f;
    private float hurtTimer;

    private Vector2 basePortraitPos;
    private bool hasCachedPortraitPos;
    private Vector2 baseBubblePos;
    private bool hasCachedBubblePos;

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

        if (portraitRect == null && portraitImage != null)
        {
            portraitRect = portraitImage.rectTransform;
        }

        if (portraitRect != null)
        {
            basePortraitPos = portraitRect.anchoredPosition;
            hasCachedPortraitPos = true;
        }

        if (bubbleRect != null)
        {
            baseBubblePos = bubbleRect.anchoredPosition;
            hasCachedBubblePos = true;
        }

        if (bubbleCanvasGroup != null)
        {
            bubbleCanvasGroup.alpha = 0f;
            bubbleCanvasGroup.blocksRaycasts = false;
            bubbleCanvasGroup.interactable = false;
        }
    }

    private void OnEnable()
    {
        CoreHealth.OnHealthChanged += HandleHealthChanged;
    }

    private void OnDisable()
    {
        CoreHealth.OnHealthChanged -= HandleHealthChanged;
        ResetPortraitShake();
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

        if (bubbleCanvasGroup != null)
        {
            float targetAlpha = (isBubbleVisible && !blockedByFullDialogue) ? 1f : 0f;
            bubbleCanvasGroup.alpha = Mathf.MoveTowards(bubbleCanvasGroup.alpha, targetAlpha, dt * fadeSpeed);

            if (bubbleRect != null && hasCachedBubblePos)
            {
                float t = bubbleCanvasGroup.alpha;
                bubbleRect.anchoredPosition = Vector2.Lerp(
                    baseBubblePos + new Vector2(slideOffsetX, 0f),
                    baseBubblePos,
                    t
                );
            }
        }

        if (hurtTimer > 0f)
        {
            hurtTimer -= dt;
            if (hurtTimer <= 0f)
            {
                hurtTimer = 0f;
                ResetPortraitShake();
                RefreshPortraitSprite();
            }
            else if (portraitRect != null && hasCachedPortraitPos)
            {
                float progress = hurtTimer / Mathf.Max(0.01f, hurtExpressionDuration);
                Vector2 jitter = Random.insideUnitCircle * (hurtShakeMagnitude * progress);
                portraitRect.anchoredPosition = basePortraitPos + jitter;
            }
        }
    }

    public void ShowReaction(string text, float duration = -1f, Sprite overridePortrait = null)
    {
        if (string.IsNullOrEmpty(text)) return;
        if (DialogueUI.Instance != null && DialogueUI.Instance.IsDialogueActive) return;

        if (reactionCoroutine != null)
        {
            StopCoroutine(reactionCoroutine);
        }

        reactionOverrideSprite = overridePortrait;
        RefreshPortraitSprite();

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
        if (portraitRect != null && hasCachedPortraitPos)
        {
            portraitRect.anchoredPosition = basePortraitPos;
        }
    }
}