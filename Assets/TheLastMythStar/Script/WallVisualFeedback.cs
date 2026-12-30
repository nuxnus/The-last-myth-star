using UnityEngine;

/// <summary>
/// Feedback visual tembok: mengganti sprite kondisi tembok (utuh / retak / rusak berat)
/// berdasarkan sisa Wall HP dan memicu efek getar + flash singkat saat tembok diserang.
/// </summary>
public class WallVisualFeedback : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private WallHealth wallHealth;
    [SerializeField] private SpriteRenderer wallRenderer;

    [Header("Damage State Sprites")]
    [SerializeField] private Sprite intactSprite;
    [SerializeField] private Sprite damagedSprite;
    [SerializeField] private Sprite heavilyDamagedSprite;

    [Header("Hit Feedback")]
    [SerializeField] private Color hitTint = new Color(1f, 0.55f, 0.5f, 1f);
    [SerializeField, Min(0.02f)] private float hitFlashDuration = 0.12f;
    [SerializeField, Min(0f)] private float shakeIntensity = 0.08f;

    private Vector3 baseLocalPosition;
    private float hitTimer;

    private void Awake()
    {
        if (wallHealth == null) wallHealth = GetComponentInParent<WallHealth>();
        if (wallRenderer == null) wallRenderer = GetComponent<SpriteRenderer>();
        baseLocalPosition = transform.localPosition;
    }

    private void OnEnable()
    {
        if (wallHealth != null)
        {
            wallHealth.OnHealthChanged += HandleHealthChanged;
            wallHealth.OnDamaged += HandleDamaged;
            HandleHealthChanged(wallHealth.CurrentHP, wallHealth.MaxHP);
        }
    }

    private void OnDisable()
    {
        if (wallHealth != null)
        {
            wallHealth.OnHealthChanged -= HandleHealthChanged;
            wallHealth.OnDamaged -= HandleDamaged;
        }
    }

    private void Update()
    {
        if (hitTimer <= 0f) return;

        hitTimer -= Time.deltaTime;
        float t = Mathf.Clamp01(hitTimer / hitFlashDuration);

        if (wallRenderer != null)
        {
            wallRenderer.color = Color.Lerp(Color.white, hitTint, t);
        }

        if (shakeIntensity > 0f)
        {
            Vector2 offset = Random.insideUnitCircle * (shakeIntensity * t);
            transform.localPosition = baseLocalPosition + new Vector3(offset.x, offset.y * 0.5f, 0f);
        }

        if (hitTimer <= 0f)
        {
            if (wallRenderer != null) wallRenderer.color = Color.white;
            transform.localPosition = baseLocalPosition;
        }
    }

    private void HandleDamaged(float damage)
    {
        hitTimer = hitFlashDuration;
    }

    private void HandleHealthChanged(float currentHP, float maxHP)
    {
        if (wallRenderer == null || maxHP <= 0f) return;

        float ratio = currentHP / maxHP;
        if (ratio <= 0.30f && heavilyDamagedSprite != null)
        {
            wallRenderer.sprite = heavilyDamagedSprite;
        }
        else if (ratio <= 0.65f && damagedSprite != null)
        {
            wallRenderer.sprite = damagedSprite;
        }
        else if (intactSprite != null)
        {
            wallRenderer.sprite = intactSprite;
        }
    }
}
