using UnityEngine;

/// <summary>
/// VFX overlay & aura ungu-emas saat Ultimate Reality Marble aktif:
/// - Atmospheric purple-gold arena wash + vignette border + twinkling stars di seluruh arena
/// - Aura halo ungu-emas berdenyut di sekitar Archer
/// - Crest 3 panah emas singkat saat aktivasi agar momen +2 panah & +100% ASPD terasa epik.
/// </summary>
public class RealityMarbleAuraVFX : MonoBehaviour
{
    [Header("Crest Sprite (Optional - 3 Golden Arrows)")]
    [SerializeField] private Sprite crestSprite;

    [Header("Timing")]
    [SerializeField, Min(0.05f)] private float fadeInDuration = 0.35f;
    [SerializeField, Min(0.05f)] private float fadeOutDuration = 0.45f;
    [SerializeField, Min(0.1f)] private float crestFlashDuration = 0.85f;

    [Header("Colors")]
    [SerializeField] private Color cosmicOverlayColor = new Color(0.28f, 0.08f, 0.48f, 0.36f);
    [SerializeField] private Color borderGoldPurpleColor = new Color(0.95f, 0.72f, 0.28f, 0.55f);
    [SerializeField] private Color archerAuraColor = new Color(0.82f, 0.38f, 1f, 0.75f);
    [SerializeField] private Color archerGoldRingColor = new Color(1f, 0.86f, 0.35f, 0.85f);

    private static Sprite cachedCosmicOverlaySprite;
    private static Sprite cachedAuraGlowSprite;
    private static Sprite cachedGoldRingSprite;

    private SpriteRenderer overlayRenderer;
    private SpriteRenderer borderRenderer;
    private SpriteRenderer archerGlowRenderer;
    private SpriteRenderer archerRingRenderer;
    private SpriteRenderer crestRenderer;
    private Transform[] starTransforms;
    private SpriteRenderer[] starRenderers;
    private float[] starPhases;

    private float elapsed;
    private bool isFadingOut;
    private float fadeOutTimer;
    private float currentMasterAlpha;

    private void Awake()
    {
        BuildVisuals();
    }

    private void BuildVisuals()
    {
        Camera cam = Camera.main;
        Vector3 camPos = cam != null ? new Vector3(cam.transform.position.x, cam.transform.position.y, 0f) : Vector3.zero;
        float worldHeight = cam != null && cam.orthographic ? cam.orthographicSize * 2f : 10f;
        float worldWidth = cam != null && cam.orthographic ? worldHeight * cam.aspect : 6f;

        // 1. Full-arena purple cosmic wash + golden starry vignette
        GameObject overlayObj = new GameObject("CosmicArenaOverlay");
        overlayObj.transform.SetParent(transform, false);
        overlayObj.transform.position = camPos;
        overlayObj.transform.localScale = new Vector3(worldWidth * 1.15f, worldHeight * 1.15f, 1f);
        overlayRenderer = overlayObj.AddComponent<SpriteRenderer>();
        overlayRenderer.sprite = GetCosmicOverlaySprite();
        overlayRenderer.color = new Color(cosmicOverlayColor.r, cosmicOverlayColor.g, cosmicOverlayColor.b, 0f);
        overlayRenderer.sortingOrder = -5;

        // 2. Golden-purple energy border frame around screen edge
        GameObject borderObj = new GameObject("GoldenVignetteFrame");
        borderObj.transform.SetParent(transform, false);
        borderObj.transform.position = camPos;
        borderObj.transform.localScale = new Vector3(worldWidth * 1.05f, worldHeight * 1.05f, 1f);
        borderRenderer = borderObj.AddComponent<SpriteRenderer>();
        borderRenderer.sprite = GetCosmicOverlaySprite();
        borderRenderer.color = new Color(borderGoldPurpleColor.r, borderGoldPurpleColor.g, borderGoldPurpleColor.b, 0f);
        borderRenderer.sortingOrder = 10;

        // 3. Pulsing purple-gold aura right around the Archer on the wall
        Vector3 archerPos = transform.position + new Vector3(0f, 0.85f, 0f);

        GameObject auraObj = new GameObject("ArcherPurpleAura");
        auraObj.transform.SetParent(transform, false);
        auraObj.transform.position = archerPos;
        auraObj.transform.localScale = new Vector3(2.4f, 2.4f, 1f);
        archerGlowRenderer = auraObj.AddComponent<SpriteRenderer>();
        archerGlowRenderer.sprite = GetAuraGlowSprite();
        archerGlowRenderer.color = new Color(archerAuraColor.r, archerAuraColor.g, archerAuraColor.b, 0f);
        archerGlowRenderer.sortingOrder = 1;

        GameObject ringObj = new GameObject("ArcherGoldRing");
        ringObj.transform.SetParent(transform, false);
        ringObj.transform.position = archerPos;
        ringObj.transform.localScale = new Vector3(1.85f, 1.85f, 1f);
        archerRingRenderer = ringObj.AddComponent<SpriteRenderer>();
        archerRingRenderer.sprite = GetGoldRingSprite();
        archerRingRenderer.color = new Color(archerGoldRingColor.r, archerGoldRingColor.g, archerGoldRingColor.b, 0f);
        archerRingRenderer.sortingOrder = 3;

        // 4. Twinkling constellation stars drifting across the arena
        const int starCount = 18;
        starTransforms = new Transform[starCount];
        starRenderers = new SpriteRenderer[starCount];
        starPhases = new float[starCount];

        for (int i = 0; i < starCount; i++)
        {
            GameObject starObj = new GameObject($"Star_{i}");
            starObj.transform.SetParent(transform, false);
            float sx = camPos.x + Random.Range(-worldWidth * 0.45f, worldWidth * 0.45f);
            float sy = camPos.y + Random.Range(-worldHeight * 0.42f, worldHeight * 0.44f);
            starObj.transform.position = new Vector3(sx, sy, 0f);
            float s = Random.Range(0.14f, 0.30f);
            starObj.transform.localScale = new Vector3(s, s, 1f);

            SpriteRenderer sr = starObj.AddComponent<SpriteRenderer>();
            sr.sprite = GetAuraGlowSprite();
            sr.sortingOrder = -4;
            sr.color = (i % 2 == 0)
                ? new Color(1f, 0.90f, 0.45f, 0f)
                : new Color(0.85f, 0.58f, 1f, 0f);

            starTransforms[i] = starObj.transform;
            starRenderers[i] = sr;
            starPhases[i] = Random.Range(0f, Mathf.PI * 2f);
        }

        // 5. Dramatic golden 3-arrows activation crest flash above Archer
        if (crestSprite != null)
        {
            GameObject crestObj = new GameObject("ActivationCrest");
            crestObj.transform.SetParent(transform, false);
            crestObj.transform.position = archerPos + new Vector3(0f, 1.2f, 0f);
            crestObj.transform.rotation = Quaternion.Euler(0f, 0f, 90f); // Hadap ke atas (+Y)
            crestObj.transform.localScale = new Vector3(0.24f, 0.24f, 1f);

            crestRenderer = crestObj.AddComponent<SpriteRenderer>();
            crestRenderer.sprite = crestSprite;
            crestRenderer.sortingOrder = 9;
            crestRenderer.color = new Color(1f, 0.95f, 0.72f, 0.95f);
        }
    }

    public void FadeOutAndDestroy()
    {
        if (isFadingOut) return;
        isFadingOut = true;
        fadeOutTimer = fadeOutDuration;
    }

    private void Update()
    {
        elapsed += Time.deltaTime;

        if (isFadingOut)
        {
            fadeOutTimer -= Time.deltaTime;
            currentMasterAlpha = Mathf.Clamp01(fadeOutTimer / fadeOutDuration);
            if (fadeOutTimer <= 0f)
            {
                Destroy(gameObject);
                return;
            }
        }
        else
        {
            currentMasterAlpha = Mathf.Clamp01(elapsed / fadeInDuration);
        }

        float pulse = 0.88f + Mathf.Sin(elapsed * 4.5f) * 0.12f;

        if (overlayRenderer != null)
        {
            Color c = cosmicOverlayColor;
            c.a = cosmicOverlayColor.a * currentMasterAlpha * pulse;
            overlayRenderer.color = c;
        }

        if (borderRenderer != null)
        {
            Color c = Color.Lerp(
                new Color(0.62f, 0.22f, 0.95f, borderGoldPurpleColor.a),
                borderGoldPurpleColor,
                0.5f + 0.5f * Mathf.Sin(elapsed * 3.5f)
            );
            c.a *= currentMasterAlpha * 0.75f;
            borderRenderer.color = c;
        }

        if (archerGlowRenderer != null)
        {
            float s = 2.35f + Mathf.Sin(elapsed * 6f) * 0.25f;
            archerGlowRenderer.transform.localScale = new Vector3(s, s, 1f);
            Color c = archerAuraColor;
            c.a = archerAuraColor.a * currentMasterAlpha * pulse;
            archerGlowRenderer.color = c;
        }

        if (archerRingRenderer != null)
        {
            archerRingRenderer.transform.Rotate(0f, 0f, 45f * Time.deltaTime);
            float s = 1.75f + Mathf.Sin(elapsed * 5f) * 0.12f;
            archerRingRenderer.transform.localScale = new Vector3(s, s, 1f);
            Color c = archerGoldRingColor;
            c.a = archerGoldRingColor.a * currentMasterAlpha;
            archerRingRenderer.color = c;
        }

        if (starRenderers != null)
        {
            for (int i = 0; i < starRenderers.Length; i++)
            {
                if (starRenderers[i] == null) continue;

                float twinkle = 0.25f + 0.75f * Mathf.Pow(0.5f + 0.5f * Mathf.Sin(elapsed * 4.2f + starPhases[i]), 2f);
                Color c = starRenderers[i].color;
                c.a = twinkle * 0.85f * currentMasterAlpha;
                starRenderers[i].color = c;

                starTransforms[i].position += Vector3.up * (0.14f * Time.deltaTime);
            }
        }

        if (crestRenderer != null)
        {
            float ct = Mathf.Clamp01(elapsed / crestFlashDuration);
            float scale = Mathf.Lerp(0.16f, 0.34f, 1f - Mathf.Pow(1f - ct, 3f));
            crestRenderer.transform.localScale = new Vector3(scale, scale, 1f);
            crestRenderer.transform.position += Vector3.up * (0.55f * Time.deltaTime);
            Color c = crestRenderer.color;
            c.a = (1f - ct) * 0.92f;
            crestRenderer.color = c;

            if (ct >= 1f)
            {
                Destroy(crestRenderer.gameObject);
                crestRenderer = null;
            }
        }
    }

    private static Sprite GetCosmicOverlaySprite()
    {
        if (cachedCosmicOverlaySprite != null) return cachedCosmicOverlaySprite;

        const int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        for (int y = 0; y < size; y++)
        {
            float ny = (y / (float)(size - 1)) * 2f - 1f;
            for (int x = 0; x < size; x++)
            {
                float nx = (x / (float)(size - 1)) * 2f - 1f;
                float edge = Mathf.Max(Mathf.Abs(nx), Mathf.Abs(ny));
                // Base subtle tint across entire arena + stronger luminous vignette near edges
                float vignette = Mathf.Pow(Mathf.Clamp01((edge - 0.35f) / 0.65f), 1.8f);
                float alpha = Mathf.Clamp01(0.28f + vignette * 0.72f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        tex.Apply();
        cachedCosmicOverlaySprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return cachedCosmicOverlaySprite;
    }

    private static Sprite GetAuraGlowSprite()
    {
        if (cachedAuraGlowSprite != null) return cachedAuraGlowSprite;

        const int size = 96;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
        float maxR = size * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), center) / maxR;
                float a = Mathf.Pow(Mathf.Clamp01(1f - d), 2f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }

        tex.Apply();
        cachedAuraGlowSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return cachedAuraGlowSprite;
    }

    private static Sprite GetGoldRingSprite()
    {
        if (cachedGoldRingSprite != null) return cachedGoldRingSprite;

        const int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
        float maxR = size * 0.48f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 delta = new Vector2(x, y) - center;
                float d = delta.magnitude / maxR;
                float angle = Mathf.Atan2(delta.y, delta.x);
                float ticks = 0.65f + 0.35f * Mathf.Sin(angle * 8f);
                float ring = Mathf.Exp(-Mathf.Pow((d - 0.88f) / 0.055f, 2f)) * ticks;
                float inner = Mathf.Exp(-Mathf.Pow((d - 0.72f) / 0.025f, 2f)) * 0.55f;
                float a = d <= 1f ? Mathf.Clamp01(ring + inner) : 0f;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }

        tex.Apply();
        cachedGoldRingSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return cachedGoldRingSprite;
    }
}
