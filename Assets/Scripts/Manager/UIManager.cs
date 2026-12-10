using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class UIManager : MonoBehaviour
{
    public static UIManager Instance { get; private set; }

    [Header("Player References")]
    public CoreHealth playerHealth;
    public PlayerStats playerStats;

    [Header("UI Elements: Health Bar")]
    public Image healthBarFill;
    [Tooltip("(Optional) Secondary fill image placed BEHIND healthBarFill for delayed damage catch-up.")]
    public Image healthBarDelayedFill;
    [Tooltip("(Optional) Parent RectTransform of the HP bar to widen smoothly when Max HP increases.")]
    public RectTransform healthBarContainer;
    [Tooltip("(Optional) Text element displaying current/max HP (e.g. 5 / 6).")]
    public TextMeshProUGUI healthText;
    [Tooltip("Starting Max HP used to calculate width scaling. Keep 0 to auto-detect from CoreHealth on Start.")]
    [SerializeField] private float baseMaxHealth = 0f;
    [Tooltip("Maximum width multiplier so the HP bar never stretches off-screen.")]
    [SerializeField] private float maxHealthBarWidthMultiplier = 2.5f;

    [Header("UI Elements: Energy Bar")]
    public Image energyBarFill;
    [Tooltip("(Optional) Parent RectTransform of the MP bar to widen smoothly when Max MP increases.")]
    public RectTransform energyBarContainer;
    [Tooltip("(Optional) Text element displaying current/max MP (e.g. 100 / 120).")]
    public TextMeshProUGUI energyText;
    [Tooltip("Maximum width multiplier so the MP bar never stretches off-screen.")]
    [SerializeField] private float maxEnergyBarWidthMultiplier = 2.5f;

    [Header("Life Gem Key Guide")]
    [SerializeField] private CanvasGroup potionKeyBadgeGroup;
    [SerializeField] private RectTransform potionKeyBadgeTransform;
    [SerializeField] private Image potionKeyLowHpGlow;
    [SerializeField] private float potionBadgeInactiveAlpha = 0.4f;
    [SerializeField] private float potionGlowPulseSpeed = 6f;

    [Header("Bar Feel Settings")]
    [Tooltip("Smoothly animate bar fill changes. Set 0 for instant snap.")]
    [SerializeField] private float barLerpSpeed = 12f;
    [Tooltip("How long the delayed damage bar holds before catching up.")]
    [SerializeField] private float damageDelayDuration = 0.35f;
    [Tooltip("Speed at which the delayed damage bar drains down to the current HP.")]
    [SerializeField] private float damageCatchupSpeed = 4.5f;
    [Tooltip("Speed at which HP and MP containers widen after collecting Max upgrades.")]
    [SerializeField] private float containerResizeSpeed = 8f;

    [Header("Health & Energy Juice")]
    [SerializeField] private float healthShakeDuration = 0.16f;
    [SerializeField] private float healthShakeMagnitude = 5f;
    [Range(0f, 0.5f)][SerializeField] private float lowHealthThreshold = 0.25f;
    [SerializeField] private Color lowHealthPulseColor = new Color(1f, 0.35f, 0.35f, 1f);
    [SerializeField] private float lowHealthPulseSpeed = 6f;

    [SerializeField] private float energyFailShakeDuration = 0.22f;
    [SerializeField] private float energyFailShakeMagnitude = 6f;
    [SerializeField] private Color energyFailFlashColor = new Color(1f, 0.28f, 0.35f, 1f);

    [Header("UI Elements: Character Portrait")]
    public Image characterPortraitImage;

    [Header("UI Elements: Skill Carousel")]
    [Header("Skill Carousel Frame & Glow")]
    public Image currentSkillFrame;
    public GameObject currentSkillOuterGlow;
    public Image currentSkillTopPointer;
    public SkillFramePulse currentSkillFramePulse;
    [SerializeField] private Color insufficientMpFrameColor = new Color(0.45f, 0.45f, 0.52f, 0.85f);
    [SerializeField] private Color emptyChargesFrameColor = new Color(0.85f, 0.25f, 0.3f, 0.9f);

    private Color originalSkillFrameColor = Color.white;
    private Color originalTopPointerColor = Color.white;

    public TextMeshProUGUI currentSkillChargesText;
    private PlayerSkillController playerSkillController;
    public Image prevSkillIcon;
    public Image currentSkillIcon;
    public Image nextSkillIcon;
    [Tooltip("Center diamond RectTransform for punch-scale feedback when cycling skills.")]
    public RectTransform currentSkillSlotTransform;
    [SerializeField] private float previewSlotAlpha = 0.55f;
    [SerializeField] private Color insufficientEnergySkillTint = new Color(0.42f, 0.42f, 0.5f, 0.72f);
    [SerializeField] private float switchPunchScale = 1.18f;
    [SerializeField] private float switchPunchReturnSpeed = 14f;
    [SerializeField] private RectTransform prevCycleHintTransform;
    [SerializeField] private RectTransform nextCycleHintTransform;
    [SerializeField] private float switchSlideOffset = 22f;
    [SerializeField] private float switchSlideReturnSpeed = 18f;

    private Vector2 baseCurrentSlotAnchoredPos;
    private bool hasCachedCurrentSlotPos;

    [Header("Skill Cooldown Overlay")]
    public Image currentSkillCooldownOverlay;
    public TextMeshProUGUI currentSkillCooldownText;
    [SerializeField] private float cooldownReadyPunchScale = 1.12f;

    private bool wasSkillOnCooldown;
    private SkillData lastCooldownCheckedSkill;

    [Header("UI Elements: Life Gems (Potions)")]
    public Image[] potionIcons;
    public Sprite gemFullSprite;
    public Sprite gemEmptySprite;
    [SerializeField] private float gemPunchScale = 1.28f;
    [SerializeField] private float gemPunchReturnSpeed = 12f;

    [Header("UI Elements: Currency")]
    public TextMeshProUGUI currencyText;
    [Tooltip("Duration in seconds for the rolling currency counter to reach the new amount.")]
    [SerializeField] private float currencyRollDuration = 0.35f;
    [SerializeField] private float currencyPunchScale = 1.18f;
    [SerializeField] private float currencyPunchReturnSpeed = 14f;

    private SkillData currentDisplayedSkill;

    private float baseHealthBarWidth = -1f;
    private float targetHealthBarWidth = -1f;
    private Vector2 baseHealthBarAnchoredPos;
    private bool hasCachedHealthBarPos;

    private float baseEnergyBarWidth = -1f;
    private float targetEnergyBarWidth = -1f;
    private Vector2 baseEnergyBarAnchoredPos;
    private bool hasCachedEnergyBarPos;

    private float targetHealthFill = 1f;
    private float targetEnergyFill = 1f;
    private float lastKnownHealth = -1f;
    private int lastKnownPotions = -1;

    private float damageDelayTimer = 0f;
    private float healthShakeTimer = 0f;
    private float energyFailTimer = 0f;

    private Color originalHealthFillColor = Color.white;
    private Color originalEnergyFillColor = Color.white;

    private float displayedCurrency = 0f;
    private int targetCurrency = 0;
    private float currencyRollSpeed = 0f;
    private bool hasInitializedCurrency = false;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);

        if (healthBarFill != null)
            originalHealthFillColor = healthBarFill.color;

        if (energyBarFill != null)
            originalEnergyFillColor = energyBarFill.color;

        if (healthBarContainer != null)
        {
            baseHealthBarWidth = healthBarContainer.sizeDelta.x > 0f
                ? healthBarContainer.sizeDelta.x
                : healthBarContainer.rect.width;
            targetHealthBarWidth = baseHealthBarWidth;
        }

        if (energyBarContainer != null)
        {
            baseEnergyBarWidth = energyBarContainer.sizeDelta.x > 0f
                ? energyBarContainer.sizeDelta.x
                : energyBarContainer.rect.width;
            targetEnergyBarWidth = baseEnergyBarWidth;
        }

        if (currentSkillFrame != null)
            originalSkillFrameColor = currentSkillFrame.color;

        if (currentSkillTopPointer != null)
            originalTopPointerColor = currentSkillTopPointer.color;
    }

    private void OnEnable()
    {
        CoreHealth.OnHealthChanged += UpdateHealthUI;
        PlayerStats.OnStatsChanged += UpdateStatsUI;
    }

    private void OnDisable()
    {
        CoreHealth.OnHealthChanged -= UpdateHealthUI;
        PlayerStats.OnStatsChanged -= UpdateStatsUI;
    }

    private void Start()
    {
        TryFindPlayer();

        if (playerHealth != null)
        {
            if (baseMaxHealth <= 0f)
                baseMaxHealth = Mathf.Max(1f, playerHealth.maxHealth);

            lastKnownHealth = playerHealth.currentHealth;
        }

        if (playerStats != null)
        {
            lastKnownPotions = playerStats.currentPotions;
            targetCurrency = playerStats.currentCurrency;
            displayedCurrency = targetCurrency;
            hasInitializedCurrency = true;
        }

        if (healthBarContainer != null)
        {
            baseHealthBarAnchoredPos = healthBarContainer.anchoredPosition;
            hasCachedHealthBarPos = true;
        }

        if (energyBarContainer != null)
        {
            baseEnergyBarAnchoredPos = energyBarContainer.anchoredPosition;
            hasCachedEnergyBarPos = true;
        }

        UpdateHealthUI();
        UpdateStatsUI();

        if (healthBarFill != null) healthBarFill.fillAmount = targetHealthFill;
        if (healthBarDelayedFill != null) healthBarDelayedFill.fillAmount = targetHealthFill;
        if (energyBarFill != null) energyBarFill.fillAmount = targetEnergyFill;

        if (healthBarContainer != null && targetHealthBarWidth > 0f)
        {
            Vector2 size = healthBarContainer.sizeDelta;
            size.x = targetHealthBarWidth;
            healthBarContainer.sizeDelta = size;
        }

        if (energyBarContainer != null && targetEnergyBarWidth > 0f)
        {
            Vector2 size = energyBarContainer.sizeDelta;
            size.x = targetEnergyBarWidth;
            energyBarContainer.sizeDelta = size;
        }

        if (currencyText != null)
            currencyText.text = targetCurrency.ToString();

        if (currentSkillSlotTransform != null)
        {
            baseCurrentSlotAnchoredPos = currentSkillSlotTransform.anchoredPosition;
            hasCachedCurrentSlotPos = true;
        }

        if (currentSkillCooldownOverlay != null)
            currentSkillCooldownOverlay.fillAmount = 0f;

        if (currentSkillCooldownText != null)
            currentSkillCooldownText.gameObject.SetActive(false);
    }

    private void Update()
    {
        
        UpdateSkillCooldownUI();
        float dt = Time.unscaledDeltaTime;

        if (barLerpSpeed > 0f)
        {
            float step = dt * barLerpSpeed;
            if (healthBarFill != null)
                healthBarFill.fillAmount = Mathf.Lerp(healthBarFill.fillAmount, targetHealthFill, step);
            if (energyBarFill != null)
                energyBarFill.fillAmount = Mathf.Lerp(energyBarFill.fillAmount, targetEnergyFill, step);
        }

        if (healthBarDelayedFill != null)
        {
            if (healthBarDelayedFill.fillAmount < targetHealthFill)
            {
                healthBarDelayedFill.fillAmount = healthBarFill != null
                    ? healthBarFill.fillAmount
                    : targetHealthFill;
                damageDelayTimer = 0f;
            }
            else if (healthBarDelayedFill.fillAmount > targetHealthFill)
            {
                if (damageDelayTimer > 0f)
                {
                    damageDelayTimer -= dt;
                }
                else
                {
                    healthBarDelayedFill.fillAmount = Mathf.MoveTowards(
                        healthBarDelayedFill.fillAmount,
                        targetHealthFill,
                        dt * damageCatchupSpeed * 0.45f
                    );
                }
            }
        }

        SmoothResizeContainer(healthBarContainer, targetHealthBarWidth, dt);
        SmoothResizeContainer(energyBarContainer, targetEnergyBarWidth, dt);

        if (healthBarContainer != null && hasCachedHealthBarPos && healthShakeTimer > 0f)
        {
            healthShakeTimer -= dt;
            if (healthShakeTimer <= 0f)
            {
                healthBarContainer.anchoredPosition = baseHealthBarAnchoredPos;
            }
            else
            {
                float progress = healthShakeTimer / Mathf.Max(0.01f, healthShakeDuration);
                Vector2 jitter = Random.insideUnitCircle * (healthShakeMagnitude * progress);
                healthBarContainer.anchoredPosition = baseHealthBarAnchoredPos + jitter;
            }
        }

        if (energyFailTimer > 0f)
        {
            energyFailTimer -= dt;
            float progress = Mathf.Clamp01(energyFailTimer / Mathf.Max(0.01f, energyFailShakeDuration));

            if (energyBarContainer != null && hasCachedEnergyBarPos)
            {
                if (energyFailTimer <= 0f)
                {
                    energyBarContainer.anchoredPosition = baseEnergyBarAnchoredPos;
                }
                else
                {
                    float shakeX = Mathf.Sin(Time.unscaledTime * 55f) * energyFailShakeMagnitude * progress;
                    energyBarContainer.anchoredPosition = baseEnergyBarAnchoredPos + new Vector2(shakeX, 0f);
                }
            }

            if (energyBarFill != null)
            {
                energyBarFill.color = energyFailTimer <= 0f
                    ? originalEnergyFillColor
                    : Color.Lerp(originalEnergyFillColor, energyFailFlashColor, progress);
            }
        }

        if (healthBarFill != null)
        {
            if (targetHealthFill > 0f && targetHealthFill <= lowHealthThreshold)
            {
                float pulse = (Mathf.Sin(Time.unscaledTime * lowHealthPulseSpeed) + 1f) * 0.5f;
                healthBarFill.color = Color.Lerp(originalHealthFillColor, lowHealthPulseColor, pulse * 0.65f);
            }
            else if (healthBarFill.color != originalHealthFillColor)
            {
                healthBarFill.color = originalHealthFillColor;
            }
        }

        if (potionIcons != null)
        {
            for (int i = 0; i < potionIcons.Length; i++)
            {
                if (potionIcons[i] == null) continue;
                Transform t = potionIcons[i].transform;
                if (t.localScale != Vector3.one)
                {
                    t.localScale = Vector3.Lerp(t.localScale, Vector3.one, dt * gemPunchReturnSpeed);
                    if ((t.localScale - Vector3.one).sqrMagnitude < 0.0001f) t.localScale = Vector3.one;
                }
            }
        }

        if (currencyText != null)
        {
            if (!Mathf.Approximately(displayedCurrency, targetCurrency))
            {
                displayedCurrency = Mathf.MoveTowards(displayedCurrency, targetCurrency, currencyRollSpeed * dt);
                currencyText.text = Mathf.RoundToInt(displayedCurrency).ToString();
            }

            Transform ct = currencyText.transform;
            if (ct.localScale != Vector3.one)
            {
                ct.localScale = Vector3.Lerp(ct.localScale, Vector3.one, dt * currencyPunchReturnSpeed);
                if ((ct.localScale - Vector3.one).sqrMagnitude < 0.0001f) ct.localScale = Vector3.one;
            }
        }

        if (currentSkillSlotTransform != null && currentSkillSlotTransform.localScale != Vector3.one)
        {
            currentSkillSlotTransform.localScale = Vector3.Lerp(
                currentSkillSlotTransform.localScale,
                Vector3.one,
                dt * switchPunchReturnSpeed
            );
            if ((currentSkillSlotTransform.localScale - Vector3.one).sqrMagnitude < 0.0001f)
                currentSkillSlotTransform.localScale = Vector3.one;
        }

        if (currentSkillSlotTransform != null && hasCachedCurrentSlotPos &&
    currentSkillSlotTransform.anchoredPosition != baseCurrentSlotAnchoredPos)
        {
            currentSkillSlotTransform.anchoredPosition = Vector2.Lerp(
                currentSkillSlotTransform.anchoredPosition,
                baseCurrentSlotAnchoredPos,
                dt * switchSlideReturnSpeed
            );
            if ((currentSkillSlotTransform.anchoredPosition - baseCurrentSlotAnchoredPos).sqrMagnitude < 0.05f)
                currentSkillSlotTransform.anchoredPosition = baseCurrentSlotAnchoredPos;
        }

        ReturnScaleToOne(prevCycleHintTransform, dt);
        ReturnScaleToOne(nextCycleHintTransform, dt);

        UpdatePotionKeyGuideVisual(dt);
    }
    public void PlayNotEnoughEnergyFeedback()
    {
        energyFailTimer = energyFailShakeDuration;

        if (currentSkillSlotTransform != null)
        {
            currentSkillSlotTransform.localScale = Vector3.one * 0.88f;
        }
    }

    private void SmoothResizeContainer(RectTransform container, float targetWidth, float dt)
    {
        if (container == null || targetWidth <= 0f) return;

        Vector2 size = container.sizeDelta;
        if (!Mathf.Approximately(size.x, targetWidth))
        {
            size.x = Mathf.Lerp(size.x, targetWidth, dt * containerResizeSpeed);
            if (Mathf.Abs(size.x - targetWidth) < 0.2f) size.x = targetWidth;
            container.sizeDelta = size;
        }
    }

    private void TryFindPlayer()
    {
        if (playerStats == null)
            playerStats = FindAnyObjectByType<PlayerStats>();

        if (playerHealth == null && playerStats != null)
            playerHealth = playerStats.GetComponent<CoreHealth>();

        if (playerSkillController == null && playerStats != null)
            playerSkillController = playerStats.GetComponentInChildren<PlayerSkillController>();
    }

    private void UpdateHealthUI()
    {
        if (playerHealth == null) TryFindPlayer();
        if (playerHealth == null) return;

        float maxHp = Mathf.Max(1f, playerHealth.maxHealth);
        if (baseMaxHealth <= 0f)
            baseMaxHealth = maxHp;

        float currentHp = Mathf.Clamp(playerHealth.currentHealth, 0f, maxHp);
        targetHealthFill = Mathf.Clamp01(currentHp / maxHp);

        if (lastKnownHealth >= 0f && currentHp < lastKnownHealth)
        {
            damageDelayTimer = damageDelayDuration;
            if (healthShakeMagnitude > 0f && healthShakeDuration > 0f)
                healthShakeTimer = healthShakeDuration;
        }
        lastKnownHealth = currentHp;

        if (healthBarFill != null && barLerpSpeed <= 0f)
            healthBarFill.fillAmount = targetHealthFill;

        if (healthBarContainer != null && baseHealthBarWidth > 0f && baseMaxHealth > 0f)
        {
            float widthMultiplier = Mathf.Clamp(maxHp / baseMaxHealth, 1f, maxHealthBarWidthMultiplier);
            targetHealthBarWidth = baseHealthBarWidth * widthMultiplier;
        }

        if (healthText != null)
            healthText.text = $"{Mathf.RoundToInt(currentHp)} / {Mathf.RoundToInt(maxHp)}";

    }
    private void UpdatePotionKeyGuideVisual(float dt)
    {
        ReturnScaleToOne(potionKeyBadgeTransform, dt);

        if (playerHealth == null || playerStats == null) return;

        bool hasPotions = playerStats.currentPotions > 0;
        bool needsHeal = playerHealth.currentHealth < playerHealth.maxHealth;
        bool canUsePotion = hasPotions && needsHeal;
        bool isLowHealthWarning = hasPotions && targetHealthFill > 0f && targetHealthFill <= lowHealthThreshold;

        if (potionKeyBadgeGroup != null)
        {
            float targetAlpha = canUsePotion ? 1f : potionBadgeInactiveAlpha;
            potionKeyBadgeGroup.alpha = Mathf.MoveTowards(potionKeyBadgeGroup.alpha, targetAlpha, dt * 10f);
        }

        if (potionKeyLowHpGlow != null)
        {
            potionKeyLowHpGlow.gameObject.SetActive(isLowHealthWarning);
            if (isLowHealthWarning)
            {
                float pulse = (Mathf.Sin(Time.unscaledTime * potionGlowPulseSpeed) + 1f) * 0.5f;
                Color c = potionKeyLowHpGlow.color;
                c.a = Mathf.Lerp(0.2f, 0.85f, pulse);
                potionKeyLowHpGlow.color = c;
            }
        }
    }

    private void UpdateStatsUI()
    {
        if (playerStats == null) TryFindPlayer();
        if (playerStats == null) return;

        float maxMp = Mathf.Max(1f, playerStats.maxEnergy);
        targetEnergyFill = Mathf.Clamp01(playerStats.currentEnergy / maxMp);

        if (energyBarFill != null && barLerpSpeed <= 0f)
            energyBarFill.fillAmount = targetEnergyFill;

        if (energyBarContainer != null && baseEnergyBarWidth > 0f && playerStats.baseMaxEnergy > 0f)
        {
            float widthMultiplier = Mathf.Clamp(maxMp / playerStats.baseMaxEnergy, 1f, maxEnergyBarWidthMultiplier);
            targetEnergyBarWidth = baseEnergyBarWidth * widthMultiplier;
        }

        if (energyText != null)
            energyText.text = $"{Mathf.RoundToInt(playerStats.currentEnergy)} / {Mathf.RoundToInt(maxMp)}";

        UpdateCurrentSkillAffordability();

        if (potionIcons != null)
        {
            int newPotions = playerStats.currentPotions;

            for (int i = 0; i < potionIcons.Length; i++)
            {
                if (potionIcons[i] == null) continue;

                bool withinMaxSlots = i < playerStats.maxPotions;
                potionIcons[i].gameObject.SetActive(withinMaxSlots);

                if (withinMaxSlots)
                {
                    potionIcons[i].sprite = (i < newPotions) ? gemFullSprite : gemEmptySprite;

                    if (lastKnownPotions >= 0 && newPotions != lastKnownPotions)
                    {
                        bool gemWasConsumed = (newPotions < lastKnownPotions && i >= newPotions && i < lastKnownPotions);
                        bool gemWasRefilled = (newPotions > lastKnownPotions && i >= lastKnownPotions && i < newPotions);
                        if (gemWasConsumed || gemWasRefilled)
                        {
                            if (potionKeyBadgeTransform != null)
                            {
                                potionKeyBadgeTransform.localScale = Vector3.one * gemPunchScale;
                            }
                        }
                    }
                }
            }

            lastKnownPotions = newPotions;
        }

        if (currencyText != null)
        {
            int newCurrency = playerStats.currentCurrency;
            if (!hasInitializedCurrency)
            {
                targetCurrency = newCurrency;
                displayedCurrency = newCurrency;
                currencyText.text = newCurrency.ToString();
                hasInitializedCurrency = true;
            }
            else if (newCurrency != targetCurrency)
            {
                targetCurrency = newCurrency;
                float diff = Mathf.Abs(targetCurrency - displayedCurrency);
                currencyRollSpeed = Mathf.Max(20f, diff / Mathf.Max(0.05f, currencyRollDuration));
                currencyText.transform.localScale = Vector3.one * currencyPunchScale;
            }
        }
    }

    public void UpdateSkillIcon(Sprite newSkillSprite)
    {
        if (currentSkillIcon != null && newSkillSprite != null)
        {
            currentSkillIcon.sprite = newSkillSprite;
        }
    }
    private void UpdateSkillCooldownUI()
    {
        if (playerSkillController == null) TryFindPlayer();
        if (playerSkillController == null) return;

        bool hasSkill = currentDisplayedSkill != null;
        bool isOnCooldown = hasSkill && playerSkillController.IsSkillOnCooldown(currentDisplayedSkill);

        if (currentSkillCooldownOverlay != null)
        {
            currentSkillCooldownOverlay.fillAmount = isOnCooldown
                ? playerSkillController.GetCooldownNormalized(currentDisplayedSkill)
                : 0f;
        }

        if (currentSkillCooldownText != null)
        {
            currentSkillCooldownText.gameObject.SetActive(isOnCooldown);
            if (isOnCooldown)
            {
                float remaining = playerSkillController.GetCooldownRemaining(currentDisplayedSkill);
                currentSkillCooldownText.text = remaining >= 1f
                    ? Mathf.CeilToInt(remaining).ToString()
                    : remaining.ToString("0.0");
            }
        }

        bool sameSkill = currentDisplayedSkill == lastCooldownCheckedSkill;
        if (sameSkill && wasSkillOnCooldown && !isOnCooldown && hasSkill && currentSkillSlotTransform != null)
        {
            currentSkillSlotTransform.localScale = Vector3.one * cooldownReadyPunchScale;
        }

        wasSkillOnCooldown = isOnCooldown;
        lastCooldownCheckedSkill = currentDisplayedSkill;
    }

    public void UpdateSkillCarousel(SkillData prevSkill, SkillData currentSkill, SkillData nextSkill, bool playSwitchFeedback = false, int switchDirection = 0)
    {
        currentDisplayedSkill = currentSkill;

        ApplySkillSlotIcon(prevSkillIcon, prevSkill, previewSlotAlpha);
        ApplySkillSlotIcon(currentSkillIcon, currentSkill, 1f);
        ApplySkillSlotIcon(nextSkillIcon, nextSkill, previewSlotAlpha);

        UpdateCurrentSkillAffordability();

        if (playSwitchFeedback && currentSkillSlotTransform != null)
        {
            currentSkillSlotTransform.localScale = Vector3.one * switchPunchScale;

            if (hasCachedCurrentSlotPos && switchDirection != 0)
            {
                currentSkillSlotTransform.anchoredPosition =
                    baseCurrentSlotAnchoredPos + new Vector2(switchDirection * switchSlideOffset, 0f);
            }

            RectTransform activeHint = switchDirection < 0 ? prevCycleHintTransform : (switchDirection > 0 ? nextCycleHintTransform : null);
            if (activeHint != null)
            {
                activeHint.localScale = Vector3.one * 1.25f;
            }
        }
    }

    private void UpdateCurrentSkillAffordability()
    {
        if (currentSkillIcon == null || !currentSkillIcon.enabled)
        {
            if (currentSkillChargesText != null) currentSkillChargesText.gameObject.SetActive(false);
            ApplySkillFrameState(hasSkill: false, canAffordMp: false, hasCharges: false);
            return;
        }

        bool canAffordMp = true;
        bool hasCharges = true;

        if (currentDisplayedSkill is ActiveSkillData activeSkill)
        {
            if (playerStats != null)
                canAffordMp = playerStats.currentEnergy >= activeSkill.mpCost;

            if (playerSkillController != null && activeSkill.maxCharges > 0)
            {
                int cur = playerSkillController.GetCurrentCharges(activeSkill);
                hasCharges = cur > 0;
                if (currentSkillChargesText != null)
                {
                    currentSkillChargesText.gameObject.SetActive(true);
                    currentSkillChargesText.text = $"{cur}/{activeSkill.maxCharges}";
                    currentSkillChargesText.color = hasCharges ? Color.white : energyFailFlashColor;
                }
            }
            else if (currentSkillChargesText != null)
            {
                currentSkillChargesText.gameObject.SetActive(false);
            }
        }
        else if (currentSkillChargesText != null)
        {
            currentSkillChargesText.gameObject.SetActive(false);
        }

        bool isReady = canAffordMp && hasCharges;
        currentSkillIcon.color = isReady ? Color.white : insufficientEnergySkillTint;
        ApplySkillFrameState(hasSkill: true, canAffordMp: canAffordMp, hasCharges: hasCharges);
    }

    private void ApplySkillFrameState(bool hasSkill, bool canAffordMp, bool hasCharges)
    {
        bool isReady = hasSkill && canAffordMp && hasCharges;

        if (currentSkillOuterGlow != null)
            currentSkillOuterGlow.SetActive(isReady);

        if (currentSkillFramePulse != null)
            currentSkillFramePulse.enabled = isReady;

        Color targetFrameColor;
        if (!hasSkill)
        {
            targetFrameColor = insufficientMpFrameColor;
        }
        else if (!hasCharges)
        {
            targetFrameColor = emptyChargesFrameColor;
        }
        else if (!canAffordMp)
        {
            targetFrameColor = insufficientMpFrameColor;
        }
        else
        {
            targetFrameColor = originalSkillFrameColor;
        }

        if (currentSkillFrame != null)
            currentSkillFrame.color = targetFrameColor;

        if (currentSkillTopPointer != null)
        {
            currentSkillTopPointer.gameObject.SetActive(hasSkill);
            currentSkillTopPointer.color = isReady ? originalTopPointerColor : targetFrameColor;
        }
    }

    private void ApplySkillSlotIcon(Image targetImage, SkillData skill, float alpha)
    {
        if (targetImage == null) return;

        if (skill != null && skill.skillIcon != null)
        {
            targetImage.sprite = skill.skillIcon;
            Color c = Color.white;
            c.a = alpha;
            targetImage.color = c;
            targetImage.enabled = true;
        }
        else
        {
            targetImage.sprite = null;
            targetImage.enabled = false;
        }
    }

    public void UpdatePortrait(Sprite portraitSprite)
    {
        if (characterPortraitImage != null && portraitSprite != null)
        {
            characterPortraitImage.sprite = portraitSprite;
        }
    }

    private void ReturnScaleToOne(RectTransform target, float dt)
    {
        if (target == null || target.localScale == Vector3.one) return;
        target.localScale = Vector3.Lerp(target.localScale, Vector3.one, dt * switchPunchReturnSpeed);
        if ((target.localScale - Vector3.one).sqrMagnitude < 0.0001f) target.localScale = Vector3.one;
    }
}