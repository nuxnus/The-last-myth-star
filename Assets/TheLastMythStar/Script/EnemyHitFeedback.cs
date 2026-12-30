using UnityEngine;

/// <summary>
/// Feedback visual instan saat musuh terkena damage:
/// - Hit flash putih singkat (0.07s, atau putih-emas 0.10s saat Crit) melalui MaterialPropertyBlock
///   sehingga tidak mengganggu tint warna lain seperti Boss Phase 2 Enrage.
/// - Punch scale ringan saat terkena panah.
/// - Death flash silhouette singkat agar musuh yang mati 1-hit tetap terlihat reaksinya.
/// - Memicu FloatingDamageSystem secara otomatis.
/// </summary>
[RequireComponent(typeof(Enemy))]
public class EnemyHitFeedback : MonoBehaviour
{
    private static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");
    private static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");

    [Header("Hit Flash")]
    [SerializeField, Min(0.02f)] private float normalFlashDuration = 0.075f;
    [SerializeField, Min(0.02f)] private float critFlashDuration = 0.105f;
    [SerializeField] private Color normalFlashColor = Color.white;
    [SerializeField] private Color critFlashColor = new Color(1f, 0.94f, 0.62f, 1f);

    [Header("Impact Punch")]
    [SerializeField, Min(1f)] private float normalPunchScale = 1.10f;
    [SerializeField, Min(1f)] private float critPunchScale = 1.18f;

    private static Material cachedHitFlashMaterial;

    private Enemy enemy;
    private EnemyVisualAnimator visualAnimator;
    private SpriteRenderer spriteRenderer;
    private MaterialPropertyBlock propBlock;
    private Vector3 baseLocalScale;

    private float flashTimer;
    private float currentFlashDuration;
    private float currentPunchScale = 1f;
    private float activePunchMultiplier = 1f;
    private bool wasLastHitCrit;

    /// <summary>
    /// Pengali scale punch sementara akibat terkena serangan (dipakai EnemyVisualAnimator pada visualRoot).
    /// </summary>
    public float CurrentPunchMultiplier => activePunchMultiplier;

    private void Awake()
    {
        enemy = GetComponent<Enemy>();
        visualAnimator = GetComponent<EnemyVisualAnimator>();
        spriteRenderer = ResolveSpriteRenderer();
        propBlock = new MaterialPropertyBlock();
        baseLocalScale = transform.localScale;

        EnsureHitFlashMaterial();
    }

    private void Start()
    {
        if (visualAnimator == null)
        {
            visualAnimator = GetComponent<EnemyVisualAnimator>();
        }

        SpriteRenderer resolved = ResolveSpriteRenderer();
        if (resolved != null && resolved != spriteRenderer)
        {
            spriteRenderer = resolved;
            EnsureHitFlashMaterial();
        }
    }

    private SpriteRenderer ResolveSpriteRenderer()
    {
        if (enemy != null && enemy.VisualSpriteRenderer != null)
        {
            return enemy.VisualSpriteRenderer;
        }

        SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>();
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null && renderers[i].enabled)
            {
                return renderers[i];
            }
        }

        return GetComponent<SpriteRenderer>();
    }

    private void OnEnable()
    {
        if (enemy != null)
        {
            enemy.OnDamaged += HandleDamaged;
            enemy.OnDied += HandleDied;
        }
    }

    private void OnDisable()
    {
        if (enemy != null)
        {
            enemy.OnDamaged -= HandleDamaged;
            enemy.OnDied -= HandleDied;
        }
    }

    private void EnsureHitFlashMaterial()
    {
        if (spriteRenderer == null) return;

        if (spriteRenderer.sharedMaterial != null &&
            spriteRenderer.sharedMaterial.HasProperty(FlashAmountId))
        {
            return;
        }

        if (cachedHitFlashMaterial == null)
        {
            Shader flashShader = Shader.Find("TheLastMythStar/SpriteHitFlash");
            if (flashShader != null)
            {
                cachedHitFlashMaterial = new Material(flashShader);
            }
        }

        if (cachedHitFlashMaterial != null)
        {
            spriteRenderer.sharedMaterial = cachedHitFlashMaterial;
        }
    }

    private void HandleDamaged(Enemy damagedEnemy, float finalDamage, bool isCrit)
    {
        if (spriteRenderer == null || !spriteRenderer.enabled)
        {
            spriteRenderer = ResolveSpriteRenderer();
            EnsureHitFlashMaterial();
        }

        wasLastHitCrit = isCrit;
        currentFlashDuration = isCrit ? critFlashDuration : normalFlashDuration;
        flashTimer = currentFlashDuration;
        currentPunchScale = isCrit ? critPunchScale : normalPunchScale;
        activePunchMultiplier = currentPunchScale;

        ApplyFlash(1f, isCrit ? critFlashColor : normalFlashColor);

        // Jika tidak ada EnemyVisualAnimator, fallback ke root scale; jika ada, visualRoot yang dikalikan CurrentPunchMultiplier
        if (visualAnimator == null)
        {
            transform.localScale = baseLocalScale * currentPunchScale;
        }

        Vector3 damageOrigin = transform.position;
        if (spriteRenderer != null)
        {
            damageOrigin.y += spriteRenderer.bounds.extents.y * 0.65f;
        }

        FloatingDamageSystem.Spawn(damageOrigin, finalDamage, isCrit);
    }

    private void HandleDied(Enemy deadEnemy)
    {
        // Spawn silhouette flash putih singkat agar musuh yang mati 1-hit tetap terlihat impact-nya
        if (spriteRenderer == null || spriteRenderer.sprite == null) return;

        Transform sourceTransform = spriteRenderer.transform;
        GameObject ghost = new GameObject("EnemyDeathFlash");
        ghost.transform.position = sourceTransform.position;
        ghost.transform.rotation = sourceTransform.rotation;
        ghost.transform.localScale = sourceTransform.lossyScale * (wasLastHitCrit ? 1.18f : 1.08f);

        SpriteRenderer ghostRenderer = ghost.AddComponent<SpriteRenderer>();
        ghostRenderer.sprite = spriteRenderer.sprite;
        ghostRenderer.flipX = spriteRenderer.flipX;
        ghostRenderer.flipY = spriteRenderer.flipY;
        ghostRenderer.sortingLayerID = spriteRenderer.sortingLayerID;
        ghostRenderer.sortingOrder = spriteRenderer.sortingOrder + 1;
        ghostRenderer.sharedMaterial = spriteRenderer.sharedMaterial;

        MaterialPropertyBlock ghostBlock = new MaterialPropertyBlock();
        ghostBlock.SetFloat(FlashAmountId, 1f);
        ghostBlock.SetColor(FlashColorId, wasLastHitCrit ? critFlashColor : Color.white);
        ghostRenderer.SetPropertyBlock(ghostBlock);

        DeathFlashFader fader = ghost.AddComponent<DeathFlashFader>();
        fader.Initialize(ghostRenderer, 0.09f);
    }

    private void Update()
    {
        if (flashTimer <= 0f) return;

        flashTimer -= Time.deltaTime;
        float t = currentFlashDuration > 0f ? Mathf.Clamp01(flashTimer / currentFlashDuration) : 0f;

        ApplyFlash(t, wasLastHitCrit ? critFlashColor : normalFlashColor);
        activePunchMultiplier = Mathf.Lerp(1f, currentPunchScale, t);

        if (visualAnimator == null)
        {
            transform.localScale = baseLocalScale * activePunchMultiplier;
        }

        if (flashTimer <= 0f)
        {
            ApplyFlash(0f, normalFlashColor);
            activePunchMultiplier = 1f;
            if (visualAnimator == null)
            {
                transform.localScale = baseLocalScale;
            }
        }
    }

    private void ApplyFlash(float amount, Color color)
    {
        if (spriteRenderer == null) return;

        spriteRenderer.GetPropertyBlock(propBlock);
        propBlock.SetFloat(FlashAmountId, amount);
        propBlock.SetColor(FlashColorId, color);
        spriteRenderer.SetPropertyBlock(propBlock);
    }

    private sealed class DeathFlashFader : MonoBehaviour
    {
        private SpriteRenderer sr;
        private float duration;
        private float elapsed;
        private Vector3 startScale;

        public void Initialize(SpriteRenderer targetRenderer, float fadeDuration)
        {
            sr = targetRenderer;
            duration = Mathf.Max(0.03f, fadeDuration);
            startScale = transform.localScale;
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            if (sr != null)
            {
                Color c = sr.color;
                c.a = 1f - t;
                sr.color = c;
            }

            transform.localScale = startScale * Mathf.Lerp(1f, 1.14f, t);

            if (elapsed >= duration)
            {
                Destroy(gameObject);
            }
        }
    }
}
