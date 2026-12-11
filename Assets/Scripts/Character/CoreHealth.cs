using UnityEngine;
using UnityEngine.Events;
using System;
using System.Collections;

public class CoreHealth : MonoBehaviour, IDamageable
{
    [Header("Health Settings")]
    [Tooltip("Maximum health points of the entity.")]
    public int maxHealth = 100;
    public int currentHealth { get; private set; }
    public bool IsDead => isDead;

    [Header("Hurtbox & I-Frames Settings")]
    [Tooltip("Assign the specific collider designated as the hurtbox. If left unassigned, any collider on this object will take damage.")]
    [SerializeField] private Collider2D designatedHurtbox;
    [Tooltip("Duration of invincibility after taking damage to prevent double hits (set 0 for enemies if needed).")]
    [SerializeField] private float invincibilityDuration = 0.2f;

    [Header("Tech Art / FX Events")]
    public UnityEvent OnTakDamage;
    public UnityEvent OnDeath;

    private bool isDead;
    private bool isInvincible;
    private Coroutine invincibilityCoroutine;

    public static event Action OnHealthChanged;
    public static event Action<GameObject> OnPlayerDeathGlobal;

    public event Func<bool> OnBeforeDeath;

    private void Awake()
    {
        currentHealth = maxHealth;
        isDead = false;

        if (designatedHurtbox != null)
        {
            designatedHurtbox.isTrigger = true;
        }
    }

    public void InitializeMaxHealth(int newMaxHealth)
    {
        maxHealth = newMaxHealth;
        currentHealth = maxHealth;
        OnHealthChanged?.Invoke();
    }

    public bool CanBeDamagedBy(Collider2D col) => IsValidHurtbox(col);

    public bool IsValidHurtbox(Collider2D col)
    {
        if (isDead || isInvincible) return false;
        if (designatedHurtbox != null)
        {
            return col == designatedHurtbox;
        }
        return true;
    }

    public void SetInvincible(bool invincible)
    {
        isInvincible = invincible;
    }

    public void Heal(int amount)
    {
        if (isDead) return;

        currentHealth = Mathf.Min(currentHealth + amount, maxHealth);
        OnHealthChanged?.Invoke();
        Debug.Log($"{gameObject.name} healed {amount} HP! Current HP: {currentHealth}");
    }

    public void UpgradeMaxHealth(int amount)
    {
        if (isDead) return;

        maxHealth += amount;
        currentHealth = maxHealth;
        OnHealthChanged?.Invoke();
        Debug.Log($"{gameObject.name} upgraded Max HP by {amount}! New Max HP: {maxHealth}");
    }

    public void TakeDamage(int amount)
    {
        if (isInvincible || isDead) return;

        currentHealth -= amount;
        OnTakDamage?.Invoke();
        Debug.Log($"{gameObject.name} took {amount} damage! HP: {currentHealth}");

        if (currentHealth <= 0)
        {
            if (OnBeforeDeath != null && OnBeforeDeath.Invoke())
            {
                currentHealth = 1;
                OnHealthChanged?.Invoke();
                return;
            }

            Die();
        }
        else if (invincibilityDuration > 0f)
        {
            StartInvincibility(invincibilityDuration);
        }

        Player player = GetComponentInParent<Player>();
        if (player != null)
        {
            player.TriggerCombatState();
        }
        OnHealthChanged?.Invoke();
    }
    private void StartInvincibility(float duration)
    {
        if (duration <= 0f) return;

        if (invincibilityCoroutine != null) StopCoroutine(invincibilityCoroutine);
        invincibilityCoroutine = StartCoroutine(InvincibilityRoutine(duration));
    }
    private IEnumerator InvincibilityRoutine(float duration)
    {
        isInvincible = true;

        bool handledByPlayerFeedback = GetComponent<PlayerDamageFeedback>() != null;
        if (handledByPlayerFeedback)
        {
            yield return new WaitForSeconds(duration);
            isInvincible = false;
            invincibilityCoroutine = null;
            yield break;
        }

        Transform visual = transform.Find("PlayerVisual") ?? transform.Find("Visual") ?? transform;
        SpriteRenderer[] renderers = visual.GetComponentsInChildren<SpriteRenderer>(true);

        float elapsed = 0f;
        const float blinkInterval = 0.08f;
        bool dim = false;

        while (elapsed < duration)
        {
            dim = !dim;
            float alpha = dim ? 0.4f : 1f;
            foreach (SpriteRenderer sr in renderers)
            {
                if (sr == null) continue;
                Color c = sr.color;
                c.a = alpha;
                sr.color = c;
            }

            yield return new WaitForSeconds(blinkInterval);
            elapsed += blinkInterval;
        }

        foreach (SpriteRenderer sr in renderers)
        {
            if (sr == null) continue;
            Color c = sr.color;
            c.a = 1f;
            sr.color = c;
        }

        isInvincible = false;
        invincibilityCoroutine = null;
    }

    public void Die()
    {
        if (isDead) return;
        isDead = true;

        OnDeath?.Invoke();
        Debug.Log($"{gameObject.name} is Dead!");

        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.simulated = false;
        }

        if (designatedHurtbox != null) designatedHurtbox.enabled = false;

        Player player = GetComponent<Player>();
        if (player != null)
        {
            player.enabled = false;
            if (player.InputHandler != null) player.InputHandler.enabled = false;

            OnPlayerDeathGlobal?.Invoke(gameObject);
        }

        Enemy enemy = GetComponent<Enemy>();
        if (enemy != null)
        {
            if (enemy is EliteEnemy elite)
            {
                elite.ClearActiveOrbs();
            }
            enemy.enabled = false;
        }
    }

    public void Revive()
    {
        if (invincibilityCoroutine != null)
        {
            StopCoroutine(invincibilityCoroutine);
            invincibilityCoroutine = null;
        }

        isDead = false;
        isInvincible = false;
        currentHealth = maxHealth;

        if (designatedHurtbox != null)
        {
            designatedHurtbox.enabled = true;
        }

        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.simulated = true;
            rb.linearVelocity = Vector2.zero;
        }

        Transform visual = transform.Find("PlayerVisual") ?? transform.Find("Visual");
        if (visual != null)
        {
            BouncyDeathFX deathFX = visual.GetComponent<BouncyDeathFX>();
            if (deathFX != null) deathFX.StopAllCoroutines();

            visual.gameObject.SetActive(true);
            visual.localScale = Vector3.one;

            SpriteRenderer sr = visual.GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                sr.enabled = true;
                sr.color = Color.white;
            }
        }

        OnHealthChanged?.Invoke();
    }

    public void SetHealth(int amount)
    {
        currentHealth = Mathf.Clamp(amount, 0, maxHealth);
        OnHealthChanged?.Invoke();
    }
    public void LoadSavedHealth(int savedMaxHealth, int savedCurrentHealth)
    {
        if (savedMaxHealth > 0)
        {
            maxHealth = savedMaxHealth;
        }
        currentHealth = Mathf.Clamp(savedCurrentHealth, 0, maxHealth);
        OnHealthChanged?.Invoke();
    }
    public bool TakeHazardDamage(int damage, float newIFrameDuration = 1.0f)
    {
        if (isDead || currentHealth <= 0) return true;

        currentHealth = Mathf.Max(0, currentHealth - damage);
        OnTakDamage?.Invoke();

        Player player = GetComponentInParent<Player>();
        if (player != null)
        {
            player.TriggerCombatState();
        }

        OnHealthChanged?.Invoke();

        if (currentHealth <= 0)
        {
            Die();
            return true;
        }

        StartInvincibility(newIFrameDuration);
        return false;
    }
}