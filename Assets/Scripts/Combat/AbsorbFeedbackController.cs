using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public class AbsorbFeedbackController : MonoBehaviour
{
    public static AbsorbFeedbackController Instance { get; private set; }

    [Header("Beat 2: Essence Wisp Travel")]
    [SerializeField] private float wispTravelDuration = 0.36f;
    [SerializeField] private float wispArcHeight = 1.15f;
    [SerializeField] private float wispHeadRadius = 0.14f;
    [SerializeField] private float wispTrailWidth = 0.16f;
    [SerializeField] private float wispTrailTime = 0.22f;
    [SerializeField] private Color defaultWispColor = new Color(1f, 0.85f, 0.35f, 1f);
    [SerializeField] private Color refillWispColor = new Color(0.35f, 0.85f, 1f, 1f);
    [SerializeField] private GameObject optionalWispPrefab;

    [Header("Beat 3: Player Receive Feel")]
    [SerializeField] private float receiveHitstopDuration = 0.055f;
    [SerializeField] private float receiveShakeDuration = 0.12f;
    [SerializeField] private float receiveShakeMagnitude = 0.11f;
    [SerializeField] private GameObject receiveImpactVfxPrefab;

    private static Material sharedWispMaterial;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void PlayAbsorbSequence(
        Vector3 startWorldPos,
        Transform playerTarget,
        bool isRefill,
        Color? accentColor = null,
        Action onWispArrived = null)
    {
        StartCoroutine(AbsorbSequenceRoutine(startWorldPos, playerTarget, isRefill, accentColor, onWispArrived));
    }

    private IEnumerator AbsorbSequenceRoutine(
        Vector3 startPos,
        Transform playerTarget,
        bool isRefill,
        Color? accentColor,
        Action onWispArrived)
    {
        FindAnyObjectByType<CameraController>()?.SetAbsorbZoom(false);

        if (playerTarget != null)
        {
            playerTarget.GetComponentInChildren<HitFlash>()?.TriggerFlash(0.14f);
        }
        Color wispColor = accentColor ?? (isRefill ? refillWispColor : defaultWispColor);

        GameObject wispObj = CreateWispObject(startPos, wispColor);
        float elapsed = 0f;

        while (elapsed < wispTravelDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, wispTravelDuration));
            float easedT = t * t * (3f - 2f * t);

            Vector3 targetPos = GetPlayerReceivePoint(playerTarget, startPos);
            Vector3 linearPos = Vector3.Lerp(startPos, targetPos, easedT);
            float arcLift = Mathf.Sin(t * Mathf.PI) * wispArcHeight;

            if (wispObj != null)
            {
                wispObj.transform.position = linearPos + new Vector3(0f, arcLift, 0f);
            }

            yield return null;
        }

        Vector3 finalReceivePos = GetPlayerReceivePoint(playerTarget, startPos);
        if (wispObj != null)
        {
            wispObj.transform.position = finalReceivePos;
            DisableWispHead(wispObj);
            Destroy(wispObj, wispTrailTime + 0.35f);
        }

        if (GameFeelManager.Instance != null && receiveHitstopDuration > 0f)
        {
            GameFeelManager.Instance.TriggerHitstop(receiveHitstopDuration);
        }

        if (GameFeelManager.Instance != null && Camera.main != null && receiveShakeDuration > 0f)
        {
            GameFeelManager.Instance.TriggerShake(receiveShakeDuration, receiveShakeMagnitude, Camera.main.transform);
        }

        if (receiveImpactVfxPrefab != null)
        {
            GameObject vfx = Instantiate(receiveImpactVfxPrefab, finalReceivePos, Quaternion.identity);
            ApplyColorToVfx(vfx, wispColor);
            StartCoroutine(FadeOutLightsRoutine(vfx, 0.22f));
            Destroy(vfx, 1.2f);
        }

        onWispArrived?.Invoke();
    }

    private Vector3 GetPlayerReceivePoint(Transform playerTarget, Vector3 fallback)
    {
        if (playerTarget == null) return fallback;
        return playerTarget.position + new Vector3(0f, 0.85f, 0f);
    }

    private GameObject CreateWispObject(Vector3 startPos, Color color)
    {
        if (optionalWispPrefab != null)
        {
            GameObject prefabObj = Instantiate(optionalWispPrefab, startPos, Quaternion.identity);
            ApplyColorToVfx(prefabObj, color);
            return prefabObj;
        }

        GameObject obj = new GameObject("EssenceWisp_VFX");
        obj.transform.position = startPos;

        TrailRenderer trail = obj.AddComponent<TrailRenderer>();
        trail.sharedMaterial = GetSharedWispMaterial();
        trail.time = wispTrailTime;
        trail.minVertexDistance = 0.04f;
        trail.startWidth = wispTrailWidth;
        trail.endWidth = 0.01f;
        trail.numCapVertices = 6;

        Gradient grad = new Gradient();
        grad.SetKeys(
            new[]
            {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(color, 0.35f),
                new GradientColorKey(color, 1f)
            },
            new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(0.85f, 0.5f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        trail.colorGradient = grad;
        trail.sortingOrder = 25;

        LineRenderer core = obj.AddComponent<LineRenderer>();
        core.sharedMaterial = GetSharedWispMaterial();
        core.useWorldSpace = false;
        core.loop = true;
        core.positionCount = 12;
        core.startWidth = wispHeadRadius * 0.65f;
        core.endWidth = wispHeadRadius * 0.65f;
        core.startColor = Color.white;
        core.endColor = color;
        core.sortingOrder = 26;

        for (int i = 0; i < 12; i++)
        {
            float angle = (i / 12f) * Mathf.PI * 2f;
            core.SetPosition(i, new Vector3(Mathf.Cos(angle) * wispHeadRadius, Mathf.Sin(angle) * wispHeadRadius, 0f));
        }

        return obj;
    }

    private static Material GetSharedWispMaterial()
    {
        if (sharedWispMaterial == null)
        {
            Shader s = Shader.Find("Sprites/Default");
            sharedWispMaterial = new Material(s);
        }
        return sharedWispMaterial;
    }
    private void ApplyColorToVfx(GameObject root, Color color)
    {
        if (root == null) return;

        foreach (SpriteRenderer sr in root.GetComponentsInChildren<SpriteRenderer>(true))
        {
            sr.color = color;
        }

        foreach (Light2D light2D in root.GetComponentsInChildren<Light2D>(true))
        {
            light2D.color = color;
        }

        foreach (ParticleSystem ps in root.GetComponentsInChildren<ParticleSystem>(true))
        {
            var main = ps.main;
            main.startColor = color * 1.5f;
        }

        Gradient grad = new Gradient();
        grad.SetKeys(
            new[]
            {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(color, 0.35f),
                new GradientColorKey(color, 1f)
            },
            new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(0.85f, 0.5f),
                new GradientAlphaKey(0f, 1f)
            }
        );

        foreach (TrailRenderer tr in root.GetComponentsInChildren<TrailRenderer>(true))
        {
            tr.colorGradient = grad;
        }
    }

    private void DisableWispHead(GameObject wispRoot)
    {
        foreach (SpriteRenderer sr in wispRoot.GetComponentsInChildren<SpriteRenderer>(true))
            sr.enabled = false;

        foreach (LineRenderer lr in wispRoot.GetComponentsInChildren<LineRenderer>(true))
            lr.enabled = false;

        foreach (Light2D light2D in wispRoot.GetComponentsInChildren<Light2D>(true))
            light2D.enabled = false;

        foreach (ParticleSystem ps in wispRoot.GetComponentsInChildren<ParticleSystem>(true))
            ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    private IEnumerator FadeOutLightsRoutine(GameObject vfxRoot, float duration)
    {
        if (vfxRoot == null) yield break;

        Light2D[] lights = vfxRoot.GetComponentsInChildren<Light2D>(true);
        if (lights.Length == 0) yield break;

        float[] startIntensities = new float[lights.Length];
        for (int i = 0; i < lights.Length; i++)
            startIntensities[i] = lights[i].intensity;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, duration));
            float fade = 1f - t;

            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null)
                    lights[i].intensity = startIntensities[i] * fade;
            }
            yield return null;
        }

        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i] != null) lights[i].intensity = 0f;
        }
    }
}