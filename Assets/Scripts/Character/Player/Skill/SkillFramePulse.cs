using UnityEngine;
using UnityEngine.UI;

public class SkillFramePulse : MonoBehaviour
{
    [SerializeField] private Image frameImage;
    [SerializeField] private float pulseSpeed = 4f;
    [SerializeField] private float minAlpha = 0.65f;
    [SerializeField] private float maxAlpha = 1f;
    [SerializeField] private float scaleBreath = 0.03f;

    private Vector3 baseScale;

    private void Awake()
    {
        if (frameImage == null) frameImage = GetComponent<Image>();
        baseScale = transform.localScale;
    }

    private void Update()
    {
        float wave = (Mathf.Sin(Time.unscaledTime * pulseSpeed) + 1f) * 0.5f;

        if (frameImage != null)
        {
            Color c = frameImage.color;
            c.a = Mathf.Lerp(minAlpha, maxAlpha, wave);
            frameImage.color = c;
        }

        transform.localScale = baseScale * (1f + wave * scaleBreath);
    }
}