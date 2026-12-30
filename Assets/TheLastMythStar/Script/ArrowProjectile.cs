using System;
using UnityEngine;

public enum ArrowVisualStyle
{
    Normal = 0,
    RealityMarble = 1,
    ArrowPhantasm = 2
}

public class ArrowProjectile : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField, Min(1f)] private float speed = 18f;
    [SerializeField, Min(0.1f)] private float maxLifetime = 3f;
    [SerializeField, Min(0.05f)] private float fallbackHitRadius = 0.45f;

    [Header("Visual Polish")]
    [SerializeField] private SpriteRenderer arrowRenderer;
    [SerializeField] private float normalScaleMultiplier = 1f;
    [SerializeField] private float critScaleMultiplier = 1.18f;
    [SerializeField] private float realityMarbleScaleMultiplier = 1.12f;
    [SerializeField] private float brokenPhantasmScaleMultiplier = 1.55f;

    private static Sprite cachedSoftGlowSprite;
    private static Material cachedTrailMaterial;

    private Enemy target;
    private Vector2 moveDirection = Vector2.up;
    private float damage;
    private bool isCrit;
    private float armorPenetration;
    private Action<Enemy, Vector3> onHitCallback;
    private float lifetimeTimer;
    private bool hasHit;
    private bool isInitialized;
    private Vector3 baseLocalScale;
    private TrailRenderer trailRenderer;
    private SpriteRenderer glowRenderer;

    private void Awake()
    {
        if (arrowRenderer == null)
        {
            arrowRenderer = GetComponent<SpriteRenderer>();
        }

        baseLocalScale = transform.localScale;
    }

    public void Initialize(
        Enemy targetEnemy,
        Vector2 initialDirection,
        float arrowDamage,
        bool isCriticalHit,
        float armorPen = 0f,
        Action<Enemy, Vector3> onHit = null,
        ArrowVisualStyle visualStyle = ArrowVisualStyle.Normal)
    {
        target = targetEnemy;
        moveDirection = initialDirection.sqrMagnitude > 0.0001f
            ? initialDirection.normalized
            : Vector2.up;

        damage = arrowDamage;
        isCrit = isCriticalHit;
        armorPenetration = Mathf.Clamp01(armorPen);
        onHitCallback = onHit;
        lifetimeTimer = maxLifetime;
        hasHit = false;
        isInitialized = true;

        ApplyVisualStyle(visualStyle, isCriticalHit);
        UpdateRotation();
    }

    private void ApplyVisualStyle(ArrowVisualStyle style, bool crit)
    {
        if (arrowRenderer == null) arrowRenderer = GetComponent<SpriteRenderer>();

        float scaleMul = normalScaleMultiplier;
        Color spriteColor = new Color(1f, 0.96f, 0.78f, 1f);
        Color glowColor = new Color(1f, 0.82f, 0.25f, 0.65f);
        Color trailStart = new Color(1f, 0.92f, 0.45f, 0.92f);
        Color trailEnd = new Color(1f, 0.68f, 0.12f, 0f);
        float trailWidth = 0.16f;
        float trailTime = 0.16f;

        if (style == ArrowVisualStyle.ArrowPhantasm)
        {
            scaleMul = brokenPhantasmScaleMultiplier;
            spriteColor = new Color(1f, 0.32f, 0.22f, 1f);
            glowColor = new Color(1f, 0.25f, 0.12f, 0.85f);
            trailStart = new Color(1f, 0.42f, 0.15f, 1f);
            trailEnd = new Color(0.85f, 0.08f, 0.05f, 0f);
            trailWidth = 0.30f;
            trailTime = 0.24f;
        }
        else if (style == ArrowVisualStyle.RealityMarble)
        {
            scaleMul = crit ? critScaleMultiplier * 1.08f : realityMarbleScaleMultiplier;
            spriteColor = new Color(1f, 0.97f, 0.84f, 1f);
            glowColor = crit
                ? new Color(1f, 0.86f, 0.32f, 0.85f)
                : new Color(0.95f, 0.72f, 1f, 0.78f);
            trailStart = new Color(1f, 0.92f, 0.55f, 0.95f);
            trailEnd = new Color(0.68f, 0.32f, 1f, 0f);
            trailWidth = crit ? 0.24f : 0.20f;
            trailTime = 0.22f;
        }
        else if (crit)
        {
            scaleMul = critScaleMultiplier;
            spriteColor = new Color(1f, 0.98f, 0.86f, 1f);
            glowColor = new Color(1f, 0.78f, 0.18f, 0.82f);
            trailStart = new Color(1f, 0.96f, 0.62f, 1f);
            trailEnd = new Color(1f, 0.55f, 0.1f, 0f);
            trailWidth = 0.22f;
            trailTime = 0.20f;
        }

        transform.localScale = new Vector3(
            baseLocalScale.x * scaleMul,
            baseLocalScale.y * scaleMul,
            baseLocalScale.z
        );

        if (arrowRenderer != null)
        {
            arrowRenderer.color = spriteColor;
            arrowRenderer.sortingOrder = 6;
        }

        EnsureGlowChild(glowColor);
        EnsureTrail(trailStart, trailEnd, trailWidth, trailTime);
    }

    private void EnsureGlowChild(Color glowColor)
    {
        if (glowRenderer == null)
        {
            GameObject glowObj = new GameObject("ArrowGlow");
            glowObj.transform.SetParent(transform, false);
            glowObj.transform.localPosition = new Vector3(0f, 0.15f, 0f);
            glowObj.transform.localScale = new Vector3(2.4f, 3.2f, 1f);

            glowRenderer = glowObj.AddComponent<SpriteRenderer>();
            glowRenderer.sprite = GetSoftGlowSprite();
            glowRenderer.sortingOrder = 5;
        }

        glowRenderer.color = glowColor;
    }

    private void EnsureTrail(Color startColor, Color endColor, float width, float time)
    {
        if (trailRenderer == null)
        {
            GameObject trailObj = new GameObject("ArrowTrail");
            trailObj.transform.SetParent(transform, false);
            trailObj.transform.localPosition = new Vector3(0f, -0.35f, 0f);

            trailRenderer = trailObj.AddComponent<TrailRenderer>();
            trailRenderer.sortingOrder = 4;
            trailRenderer.minVertexDistance = 0.05f;
            trailRenderer.numCapVertices = 3;
            trailRenderer.material = GetTrailMaterial();
        }

        trailRenderer.time = time;
        trailRenderer.startWidth = width;
        trailRenderer.endWidth = 0.01f;

        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(startColor, 0f),
                new GradientColorKey(endColor, 1f)
            },
            new[]
            {
                new GradientAlphaKey(startColor.a, 0f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        trailRenderer.colorGradient = gradient;
        trailRenderer.Clear();
    }

    private void Update()
    {
        if (!isInitialized || hasHit) return;

        lifetimeTimer -= Time.deltaTime;
        if (lifetimeTimer <= 0f)
        {
            Destroy(gameObject);
            return;
        }

        // Track target selama masih hidup; jika target sudah mati di tengah jalan, lanjut lurus
        if (target != null && !target.IsDead)
        {
            Vector2 toTarget = (Vector2)target.transform.position - (Vector2)transform.position;
            float stepDistance = speed * Time.deltaTime;

            if (toTarget.sqrMagnitude <= Mathf.Max(fallbackHitRadius * fallbackHitRadius, stepDistance * stepDistance))
            {
                HitEnemy(target);
                return;
            }

            // Smooth homing blend agar fan spread Reality Marble tetap terlihat melengkung elegan
            Vector2 desiredDir = toTarget.normalized;
            moveDirection = Vector2.Lerp(moveDirection, desiredDir, Mathf.Clamp01(Time.deltaTime * 18f)).normalized;
            UpdateRotation();
        }

        transform.position += (Vector3)(moveDirection * (speed * Time.deltaTime));
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!isInitialized || hasHit) return;

        if (other.TryGetComponent<Enemy>(out Enemy hitEnemy) && !hitEnemy.IsDead)
        {
            HitEnemy(hitEnemy);
        }
    }

    private void HitEnemy(Enemy enemy)
    {
        if (hasHit || enemy == null || enemy.IsDead) return;

        hasHit = true;
        Vector3 hitPosition = enemy.transform.position;
        enemy.TakeDamage(damage, isCrit, armorPenetration);
        AudioManager.Instance?.PlayArrowHit(isCrit, armorPenetration > 0f);
        onHitCallback?.Invoke(enemy, hitPosition);

        // Lepaskan trail agar jejak cahaya tidak terpotong mendadak saat panah mengenai musuh
        if (trailRenderer != null)
        {
            trailRenderer.transform.SetParent(null, true);
            trailRenderer.autodestruct = true;
        }

        Destroy(gameObject);
    }

    private void UpdateRotation()
    {
        transform.up = moveDirection;
    }

    private static Material GetTrailMaterial()
    {
        if (cachedTrailMaterial != null) return cachedTrailMaterial;

        Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        cachedTrailMaterial = new Material(shader);
        return cachedTrailMaterial;
    }

    private static Sprite GetSoftGlowSprite()
    {
        if (cachedSoftGlowSprite != null) return cachedSoftGlowSprite;

        const int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
        float maxRadius = size * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), center) / maxRadius;
                float alpha = Mathf.Pow(Mathf.Clamp01(1f - dist), 2.2f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        tex.Apply();
        cachedSoftGlowSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 64f);
        return cachedSoftGlowSprite;
    }
}
