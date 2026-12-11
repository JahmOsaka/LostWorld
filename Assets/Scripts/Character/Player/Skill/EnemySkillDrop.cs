using System.Collections;
using UnityEngine;

public class EnemySkillDrop : MonoBehaviour, IDroppable, IRespawnable
{
    private static readonly Color DefaultWhipColor = new Color32(0x43, 0x25, 0x23, 0xFF);
    private static Material sharedWhipMaterial;

    [Header("Skill Drop Settings (GDD: Perish Absorb)")]
    [Tooltip("The skill or ability unlocked/refilled upon absorbing this enemy.")]
    public SkillData skillToDrop;
    [Tooltip("Maximum distance from the player to allow Absorb / Execute.")]
    public float absorbRange = 3.5f;

    [Header("Exhausted / Stagger State")]
    [Tooltip("Total seconds the enemy stays exhausted before recovering HP.")]
    [SerializeField] private float exhaustedDuration = 5.0f;
    [Tooltip("Invincibility grace period at the start of exhaustion to prevent accidental combo kills.")]
    [SerializeField] private float accidentGraceDuration = 0.45f;
    [Tooltip("Final seconds before recovery where the enemy shakes faster as a warning.")]
    [SerializeField] private float recoveryWarningDuration = 1.5f;
    [Tooltip("Fraction of Max HP restored if the enemy recovers (e.g. 0.35 = 35%).")]
    [Range(0.1f, 0.8f)][SerializeField] private float recoverHpPercent = 0.35f;
    [Tooltip("Bonus MP granted when executing an exhausted enemy without Perish.")]
    [SerializeField] private float executeBonusMp = 20f;

    [Header("Target Highlight & Visual Cue")]
    public SpriteHighlight highlightEffect;
    public Color exhaustedPulseColor = new Color(1f, 0.55f, 0.55f, 1f);
    public Color warningPulseColor = new Color(1f, 0.9f, 0.35f, 1f);

    [Header("Tech Art: Rubber Band Whip Bind")]
    public float bandWidthMultiplier = 1.05f;
    public float bindDuration = 1.0f;
    public float whipWidth = 0.07f;
    [Range(1, 4)] public int bandCount = 2;

    [Header("Tech Art: Jelly Struggle (Squash, Stretch & Tilt)")]
    public float jellyWobbleSpeed = 15f;
    public float jellyScaleAmount = 0.18f;
    public float struggleTiltAngle = 14f;
    public float struggleShiftX = 0.05f;

    [Header("Visuals")]
    public GameObject absorbSuccessVFX;

    [Header("References (Auto-assigned if empty)")]
    public Collider2D enemyBodyCollider;
    public CoreHealth enemyHealth;

    private Enemy enemyScript;
    private EnemyContact[] contactDamages;
    private EnemyDropController dropController;
    private Transform enemyVisual;
    private SpriteRenderer enemySpriteRenderer;
    private Color originalSpriteColor = Color.white;
    private Vector3 baseVisualScale = Vector3.one;
    private Vector3 baseVisualLocalPos;
    private Quaternion baseVisualLocalRot = Quaternion.identity;

    private Transform playerTransform;
    private Player playerComp;
    private PlayerSkillController playerSkill;
    private PlayerStats playerStats;

    private Coroutine exhaustedCoroutine;
    private Coroutine absorbCoroutine;
    private bool isExhausted;
    private bool isAbsorbing;
    private bool isHighlighted;

    public DropTrigger TriggerMode => DropTrigger.OnAbsorb;

    private void Awake()
    {
        if (enemyHealth == null) enemyHealth = GetComponent<CoreHealth>();
        enemyScript = GetComponent<Enemy>();
        contactDamages = GetComponentsInChildren<EnemyContact>(true);
        dropController = GetComponent<EnemyDropController>();
        enemySpriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (enemySpriteRenderer != null) originalSpriteColor = enemySpriteRenderer.color;
        if (highlightEffect == null) highlightEffect = GetComponentInChildren<SpriteHighlight>();

        Transform foundVisual = transform.Find("Visual");
        enemyVisual = foundVisual != null
            ? foundVisual
            : (enemySpriteRenderer != null ? enemySpriteRenderer.transform : transform);

        if (enemyVisual != null)
        {
            baseVisualScale = enemyVisual.localScale;
            baseVisualLocalPos = enemyVisual.localPosition;
            baseVisualLocalRot = enemyVisual.localRotation;
        }

        if (enemyBodyCollider == null) enemyBodyCollider = FindBodyCollider();

        if (enemyHealth != null)
        {
            enemyHealth.OnBeforeDeath += HandleBeforeDeath;
            enemyHealth.OnDeath.AddListener(HandleEnemyDied);
        }

        RespawnManager.RegisterRespawnable(this);
    }

    private void Start() => FindPlayerReferences();

    private void OnDisable()
    {
        SetTargetHighlight(false);
        InteractPromptUI.Instance?.Unregister(this);
    }

    private void OnDestroy()
    {
        if (enemyHealth != null)
        {
            enemyHealth.OnBeforeDeath -= HandleBeforeDeath;
            enemyHealth.OnDeath.RemoveListener(HandleEnemyDied);
        }
        RespawnManager.UnregisterRespawnable(this);
    }

    private bool HandleBeforeDeath()
    {
        if (!this.enabled || !gameObject.activeInHierarchy) return false;
        if (isExhausted || isAbsorbing) return false;

        EnterExhaustedState();
        return true;
    }

    private void HandleEnemyDied()
    {
        StopExhaustedState(restoreAI: false);
    }

    private void EnterExhaustedState()
    {
        isExhausted = true;

        if (enemyScript != null)
        {
            enemyScript.DisableAllAttackHitboxes();
            enemyScript.enabled = false;
            if (enemyScript.anim != null) enemyScript.anim.speed = 0f;
        }

        SetContactDamageEnabled(false);

        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null) rb.linearVelocity = Vector2.zero;

        if (exhaustedCoroutine != null) StopCoroutine(exhaustedCoroutine);
        exhaustedCoroutine = StartCoroutine(ExhaustedRoutine());
    }

    private IEnumerator ExhaustedRoutine()
    {
        if (enemyHealth != null && accidentGraceDuration > 0f)
        {
            enemyHealth.SetInvincible(true);
        }

        float elapsed = 0f;
        bool graceEnded = accidentGraceDuration <= 0f;

        while (elapsed < exhaustedDuration && isExhausted && !isAbsorbing)
        {
            elapsed += Time.deltaTime;

            if (!graceEnded && elapsed >= accidentGraceDuration)
            {
                graceEnded = true;
                enemyHealth?.SetInvincible(false);
            }

            float remaining = exhaustedDuration - elapsed;
            bool isWarning = remaining <= recoveryWarningDuration;

            UpdateExhaustedVisual(elapsed, isWarning);
            UpdateInteractPrompt();

            yield return null;
        }

        if (isExhausted && !isAbsorbing)
        {
            RecoverFromExhausted();
        }
    }

    private void UpdateExhaustedVisual(float elapsed, bool isWarning)
    {
        if (enemyVisual != null)
        {
            float breathSpeed = isWarning ? 18f : 5f;
            float wave = Mathf.Sin(elapsed * breathSpeed);
            float scaleX = baseVisualScale.x * (1.08f + wave * 0.04f);
            float scaleY = baseVisualScale.y * (0.85f - wave * 0.04f);
            enemyVisual.localScale = new Vector3(scaleX, scaleY, baseVisualScale.z);

            float shakeX = isWarning ? Mathf.Sin(elapsed * 55f) * 0.04f : 0f;
            enemyVisual.localPosition = baseVisualLocalPos + new Vector3(shakeX, 0f, 0f);
        }

        if (enemySpriteRenderer != null)
        {
            float pulseSpeed = isWarning ? 16f : 6f;
            float pulse = (Mathf.Sin(elapsed * pulseSpeed) + 1f) * 0.5f;
            Color targetCol = isWarning ? warningPulseColor : exhaustedPulseColor;
            enemySpriteRenderer.color = Color.Lerp(originalSpriteColor, targetCol, pulse * 0.65f);
        }
    }

    private void UpdateInteractPrompt()
    {
        if (playerTransform == null || playerSkill == null)
        {
            FindPlayerReferences();
            return;
        }

        float dist = Vector2.Distance(transform.position, playerTransform.position);
        if (dist <= absorbRange)
        {
            string label = BuildPromptLabel();
            InteractPromptUI.Instance?.Register(this, label, StartPromptAction, SetTargetHighlight, "F");
        }
        else
        {
            SetTargetHighlight(false);
            InteractPromptUI.Instance?.Unregister(this);
        }
    }

    private string BuildPromptLabel()
    {
        if (playerSkill != null && playerSkill.hasPerish && skillToDrop != null)
        {
            bool alreadyOwned = playerSkill.HasUnlockedCombatSkill(skillToDrop);
            string name = !string.IsNullOrEmpty(skillToDrop.skillName) ? skillToDrop.skillName : "Essence";
            return alreadyOwned
                ? $"Refill <color=#59D8FF>{name}</color>"
                : $"Absorb <color=#FFD700>{name}</color>";
        }

        return "Execute";
    }

    private void RecoverFromExhausted()
    {
        StopExhaustedState(restoreAI: true);

        if (enemyHealth != null)
        {
            enemyHealth.SetInvincible(false);
            int restoredHp = Mathf.Max(1, Mathf.RoundToInt(enemyHealth.maxHealth * recoverHpPercent));
            enemyHealth.SetHealth(restoredHp);
        }

        GetComponentInChildren<HitFlash>()?.TriggerFlash(0.12f);
    }

    private void StopExhaustedState(bool restoreAI)
    {
        isExhausted = false;

        if (exhaustedCoroutine != null)
        {
            StopCoroutine(exhaustedCoroutine);
            exhaustedCoroutine = null;
        }

        SetTargetHighlight(false);
        InteractPromptUI.Instance?.Unregister(this);
        RestoreVisualTransform();

        if (restoreAI)
        {
            SetContactDamageEnabled(true);
            if (enemyScript != null)
            {
                enemyScript.enabled = true;
                if (enemyScript.anim != null) enemyScript.anim.speed = 1f;
            }
        }
    }

    private void StartPromptAction()
    {
        if (isAbsorbing || !isExhausted) return;

        StopExhaustedState(restoreAI: false);
        enemyHealth?.SetInvincible(true);

        if (playerSkill != null && playerSkill.hasPerish && skillToDrop != null)
        {
            absorbCoroutine = StartCoroutine(AbsorbBindRoutine());
        }
        else
        {
            ExecuteFinisher();
        }
    }

    private void ExecuteFinisher()
    {
        isAbsorbing = true;

        if (playerStats != null && executeBonusMp > 0f)
        {
            playerStats.RestoreEnergy(executeBonusMp);
        }

        if (GameFeelManager.Instance != null)
        {
            GameFeelManager.Instance.TriggerHitstop(0.08f);
            if (Camera.main != null)
                GameFeelManager.Instance.TriggerShake(0.14f, 0.14f, Camera.main.transform);
        }

        if (absorbSuccessVFX != null)
        {
            Instantiate(absorbSuccessVFX, transform.position, Quaternion.identity);
        }

        enemyHealth?.SetInvincible(false);
        if (enemyHealth != null) enemyHealth.Die();
        else Destroy(gameObject);

        this.enabled = false;
    }

    public void OnRespawn()
    {
        if (absorbCoroutine != null)
        {
            StopCoroutine(absorbCoroutine);
            absorbCoroutine = null;
        }

        StopExhaustedState(restoreAI: true);
        isAbsorbing = false;
        this.enabled = true;
    }

    public void ExecuteDrop(Vector3 dropPosition, GameObject collector)
    {
        PlayerSkillController cachedSkillCtrl = playerSkill;
        if (cachedSkillCtrl == null && collector != null)
        {
            cachedSkillCtrl = collector.GetComponentInParent<PlayerSkillController>()
                ?? collector.GetComponentInChildren<PlayerSkillController>();
        }

        if (absorbSuccessVFX != null)
        {
            Instantiate(absorbSuccessVFX, dropPosition, Quaternion.identity);
        }

        if (cachedSkillCtrl == null || skillToDrop == null) return;

        SkillData cachedSkill = skillToDrop;
        Transform targetTransform = playerTransform != null
            ? playerTransform
            : (collector != null ? collector.transform : cachedSkillCtrl.transform);

        bool isRefill = cachedSkillCtrl.IsSkillAlreadyKnown(cachedSkill);
        Color wispTint = isRefill
            ? new Color(0.35f, 0.9f, 1f, 1f)
            : new Color(1f, 0.85f, 0.25f, 1f);

        if (AbsorbFeedbackController.Instance != null && targetTransform != null)
        {
            AbsorbFeedbackController.Instance.PlayAbsorbSequence(
                startWorldPos: dropPosition + Vector3.up * 0.4f,
                playerTarget: targetTransform,
                isRefill: isRefill,
                accentColor: wispTint,
                onWispArrived: () => cachedSkillCtrl.ApplySkillAbsorbResult(cachedSkill, showTutorialIfNew: true)
            );
        }
        else
        {
            cachedSkillCtrl.ApplySkillAbsorbResult(cachedSkill, showTutorialIfNew: true);
        }
    }

    private void FindPlayerReferences()
    {
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            playerTransform = playerObj.transform;
            playerComp = playerObj.GetComponentInParent<Player>() ?? playerObj.GetComponent<Player>();
            playerSkill = playerObj.GetComponentInParent<PlayerSkillController>() ?? playerObj.GetComponentInChildren<PlayerSkillController>();
            playerStats = playerObj.GetComponentInParent<PlayerStats>() ?? playerObj.GetComponentInChildren<PlayerStats>();
        }
    }

    private void SetContactDamageEnabled(bool active)
    {
        if (contactDamages == null) return;
        for (int i = 0; i < contactDamages.Length; i++)
        {
            if (contactDamages[i] != null) contactDamages[i].enabled = active;
        }
    }

    private void RestoreVisualTransform()
    {
        if (enemyVisual != null)
        {
            enemyVisual.localScale = baseVisualScale;
            enemyVisual.localPosition = baseVisualLocalPos;
            enemyVisual.localRotation = baseVisualLocalRot;
        }
        if (enemySpriteRenderer != null)
        {
            enemySpriteRenderer.color = originalSpriteColor;
        }
    }

    private void SetTargetHighlight(bool active)
    {
        if (isHighlighted == active) return;
        isHighlighted = active;

        if (highlightEffect != null)
        {
            if (active) highlightEffect.TurnOnHighlight();
            else highlightEffect.TurnOffHighlight();
        }
    }

    private Color GetWhipColor()
    {
        if (playerComp != null && playerComp.playerData != null)
            return playerComp.playerData.whipBindColor;
        return DefaultWhipColor;
    }

    private static Material GetSharedWhipMaterial()
    {
        if (sharedWhipMaterial == null)
            sharedWhipMaterial = new Material(Shader.Find("Sprites/Default"));
        return sharedWhipMaterial;
    }

    private IEnumerator AbsorbBindRoutine()
    {
        isAbsorbing = true;
        RestoreVisualTransform();
        FindAnyObjectByType<CameraController>()?.SetAbsorbZoom(true);
        if (playerComp != null)
        {
            float dirToEnemy = transform.position.x - playerTransform.position.x;
            if (dirToEnemy != 0) playerComp.CheckIfShouldFlip(Mathf.Sign(dirToEnemy));
            playerComp.RB.linearVelocity = Vector2.zero;
            playerComp.enabled = false;
        }

        Bounds targetBounds = GetBindBounds();
        Vector3 baseCenterOffset = targetBounds.center - transform.position;
        float halfWidth = Mathf.Max(0.15f, targetBounds.extents.x * bandWidthMultiplier);
        float bandSpacing = Mathf.Clamp(targetBounds.extents.y * 0.25f, 0.04f, 0.12f);

        Color activeWhipColor = GetWhipColor();

        GameObject whipLineObj = new GameObject("WhipBindLine_VFX");
        LineRenderer lr = whipLineObj.AddComponent<LineRenderer>();
        lr.sharedMaterial = GetSharedWhipMaterial();
        lr.startColor = activeWhipColor;
        lr.endColor = activeWhipColor;
        lr.startWidth = whipWidth;
        lr.endWidth = whipWidth * 0.85f;
        lr.numCapVertices = 4;
        lr.numCornerVertices = 4;

        if (enemySpriteRenderer != null)
        {
            lr.sortingLayerID = enemySpriteRenderer.sortingLayerID;
            lr.sortingOrder = enemySpriteRenderer.sortingOrder + 2;
        }
        else
        {
            lr.sortingOrder = 20;
        }

        int ropeSegments = 8;
        int pointsPerBand = 12;
        lr.positionCount = ropeSegments + (bandCount * pointsPerBand);

        HitFlash enemyFlash = GetComponentInChildren<HitFlash>();
        float elapsed = 0f;
        float nextFlashTime = 0.15f;

        while (elapsed < bindDuration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / bindDuration);

            float wave = Mathf.Sin(elapsed * jellyWobbleSpeed);
            float secondaryWave = Mathf.Cos(elapsed * jellyWobbleSpeed * 0.7f);

            float constrictX = Mathf.Lerp(1f, 0.72f, progress);
            float bulgeY = Mathf.Lerp(1f, 1.28f, progress);

            float currentScaleX = baseVisualScale.x * (constrictX + wave * jellyScaleAmount * (1f - progress * 0.3f));
            float currentScaleY = baseVisualScale.y * (bulgeY - wave * jellyScaleAmount);
            enemyVisual.localScale = new Vector3(currentScaleX, currentScaleY, baseVisualScale.z);

            float tiltZ = wave * struggleTiltAngle * (0.6f + progress * 0.4f);
            enemyVisual.localRotation = baseVisualLocalRot * Quaternion.Euler(0f, 0f, tiltZ);

            float shiftX = wave * struggleShiftX;
            float shiftY = Mathf.Abs(secondaryWave) * 0.03f;
            enemyVisual.localPosition = baseVisualLocalPos + new Vector3(shiftX, shiftY, 0f);

            float handHeightOffset = (playerComp != null) ? -0.1f : 0f;
            Vector3 handPos = playerTransform != null
                ? playerTransform.position + new Vector3(playerComp != null ? playerComp.FacingDirection * 0.35f : 0f, handHeightOffset, 0f)
                : transform.position;

            Vector3 waistCenter = transform.position + baseCenterOffset + new Vector3(shiftX, shiftY, 0f);
            float extendT = Mathf.Clamp01(progress / 0.12f);
            Vector3 currentTarget = Vector3.Lerp(handPos, waistCenter, extendT);

            for (int i = 0; i < ropeSegments; i++)
            {
                float t = (float)i / (ropeSegments - 1);
                Vector3 pos = Vector3.Lerp(handPos, currentTarget, t);
                float sag = Mathf.Sin(t * Mathf.PI) * Mathf.Lerp(0.08f, 0.01f, progress);
                float tensionVibration = Mathf.Sin(t * Mathf.PI) * wave * 0.025f;
                pos.y += -sag + tensionVibration;
                lr.SetPosition(i, pos);
            }

            float currentBandRadiusX = halfWidth * (constrictX + wave * jellyScaleAmount * 0.5f) * extendT;
            float currentBandRadiusY = 0.045f * extendT;

            for (int b = 0; b < bandCount; b++)
            {
                float bandOffsetY = (b - (bandCount - 1) * 0.5f) * bandSpacing;
                for (int p = 0; p < pointsPerBand; p++)
                {
                    float pt = (float)p / (pointsPerBand - 1);
                    float angle = pt * Mathf.PI * 2f;
                    Vector3 localBandPos = new Vector3(
                        Mathf.Cos(angle) * currentBandRadiusX,
                        bandOffsetY + Mathf.Sin(angle) * currentBandRadiusY,
                        0f
                    );
                    Vector3 rotatedBandPos = Quaternion.Euler(0f, 0f, tiltZ) * localBandPos;
                    lr.SetPosition(ropeSegments + (b * pointsPerBand) + p, currentTarget + rotatedBandPos);
                }
            }

            if (elapsed >= nextFlashTime)
            {
                enemyFlash?.TriggerFlash();
                nextFlashTime = elapsed + Mathf.Lerp(0.25f, 0.1f, progress);
            }

            yield return null;
        }

        if (whipLineObj != null) Destroy(whipLineObj);

        RestoreVisualTransform();
        if (enemyScript != null && enemyScript.anim != null)
            enemyScript.anim.speed = 1f;

        if (playerComp != null)
        {
            playerComp.enabled = true;
            playerComp.StateMachine?.ChangeState(playerComp.IdleState);
        }

        if (GameFeelManager.Instance != null)
        {
            GameFeelManager.Instance.TriggerHitstop(0.08f);
            if (Camera.main != null)
                GameFeelManager.Instance.TriggerShake(0.15f, 0.12f, Camera.main.transform);
        }

        absorbCoroutine = null;

        FinishAbsorb();
    }

    private void FinishAbsorb()
    {
        GameObject collector = playerComp != null ? playerComp.gameObject : null;

        if (dropController != null) dropController.NotifyAbsorbed(collector);
        else ExecuteDrop(transform.position, collector);

        enemyHealth?.SetInvincible(false);
        if (enemyHealth != null) enemyHealth.Die();
        else Destroy(gameObject);

        this.enabled = false;
    }
    private void CompleteAbsorbAfterWisp(GameObject collector)
    {
        if (playerSkill != null && skillToDrop != null)
        {
            playerSkill.ApplySkillAbsorbResult(skillToDrop, showTutorialIfNew: true);
        }
        else if (dropController != null)
        {
            dropController.NotifyAbsorbed(collector);
        }
        else
        {
            ExecuteDrop(transform.position, collector);
        }

        if (absorbSuccessVFX != null)
        {
            Instantiate(absorbSuccessVFX, transform.position, Quaternion.identity);
        }

        enemyHealth?.SetInvincible(false);
        if (enemyHealth != null) enemyHealth.Die();
        else Destroy(gameObject);

        this.enabled = false;
    }
    private Collider2D FindBodyCollider()
    {
        foreach (Collider2D col in GetComponents<Collider2D>())
            if (col != null && !col.isTrigger) return col;
        foreach (Collider2D col in GetComponentsInChildren<Collider2D>())
            if (col != null && !col.isTrigger) return col;
        return GetComponent<Collider2D>();
    }

    private Bounds GetBindBounds()
    {
        if (enemyBodyCollider != null && enemyBodyCollider.enabled) return enemyBodyCollider.bounds;
        if (enemySpriteRenderer != null) return enemySpriteRenderer.bounds;
        return new Bounds(transform.position + Vector3.up * 0.4f, new Vector3(0.8f, 0.8f, 1f));
    }
}