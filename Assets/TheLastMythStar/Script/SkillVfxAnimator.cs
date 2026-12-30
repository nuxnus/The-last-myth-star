using UnityEngine;

public enum SkillVfxStyle
{
    BrokenPhantasmExplosion = 0,
    RainOfBladesField = 1,
    BindingChainsField = 2
}

/// <summary>
/// Animator VFX ringan untuk skill aktif (Broken Phantasm ledakan merah, Rain of Blades hujan pedang,
/// dan Binding Chains rantai emas) yang memadukan sprite Skill.png dengan ring shockwave/glow prosedural.
/// </summary>
public class SkillVfxAnimator : MonoBehaviour
{
    [SerializeField] private SkillVfxStyle style = SkillVfxStyle.BrokenPhantasmExplosion;
    [SerializeField] private SpriteRenderer mainSpriteRenderer;
    [SerializeField] private Color ringColor = new Color(1f, 0.25f, 0.15f, 0.9f);
    [SerializeField] private Color glowColor = new Color(1f, 0.45f, 0.18f, 0.7f);
    [SerializeField, Min(0.1f)] private float burstDuration = 0.65f;

    private static Sprite cachedRingSprite;
    private static Sprite cachedGlowSprite;

    private SpriteRenderer ringRenderer;
    private SpriteRenderer glowRenderer;
    private Transform mainSpriteTransform;
    private Vector3 mainSpriteBaseScale;
    private Vector3 mainSpriteBaseLocalPos;
    private float elapsed;

    private void Awake()
    {
        if (mainSpriteRenderer == null)
        {
            mainSpriteRenderer = GetComponentInChildren<SpriteRenderer>();
        }

        if (mainSpriteRenderer != null)
        {
            mainSpriteTransform = mainSpriteRenderer.transform;
            mainSpriteBaseScale = mainSpriteTransform.localScale;
            mainSpriteBaseLocalPos = mainSpriteTransform.localPosition;
        }

        BuildProceduralLayers();
    }

    private void BuildProceduralLayers()
    {
        // Shockwave / AoE Ground Ring (ukuran normalized 1x1 agar ikut diameter root dari BaseSkill)
        GameObject ringObj = new GameObject("VfxRing");
        ringObj.transform.SetParent(transform, false);
        ringObj.transform.localScale = Vector3.one;
        ringRenderer = ringObj.AddComponent<SpriteRenderer>();
        ringRenderer.sprite = GetRingSprite();
        ringRenderer.color = ringColor;
        ringRenderer.sortingOrder = style == SkillVfxStyle.BrokenPhantasmExplosion ? 8 : 0;

        // Soft radial flash / aura fill
        GameObject glowObj = new GameObject("VfxGlow");
        glowObj.transform.SetParent(transform, false);
        glowObj.transform.localScale = Vector3.one;
        glowRenderer = glowObj.AddComponent<SpriteRenderer>();
        glowRenderer.sprite = GetGlowSprite();
        glowRenderer.color = glowColor;
        glowRenderer.sortingOrder = style == SkillVfxStyle.BrokenPhantasmExplosion ? 7 : -1;
    }

    private void Update()
    {
        elapsed += Time.deltaTime;

        switch (style)
        {
            case SkillVfxStyle.BrokenPhantasmExplosion:
                AnimateBrokenPhantasm();
                break;

            case SkillVfxStyle.RainOfBladesField:
                AnimateRainOfBlades();
                break;

            case SkillVfxStyle.BindingChainsField:
                AnimateBindingChains();
                break;
        }
    }

    private void AnimateBrokenPhantasm()
    {
        float t = Mathf.Clamp01(elapsed / burstDuration);
        float easeOut = 1f - Mathf.Pow(1f - t, 3f);

        // Expanding crimson shockwave ring
        if (ringRenderer != null)
        {
            float ringScale = Mathf.Lerp(0.25f, 1.35f, easeOut);
            ringRenderer.transform.localScale = new Vector3(ringScale, ringScale, 1f);
            Color c = ringColor;
            c.a = ringColor.a * (1f - t);
            ringRenderer.color = c;
        }

        // Intense fiery burst core that flashes & dissipates
        if (glowRenderer != null)
        {
            float glowScale = Mathf.Lerp(0.45f, 1.25f, easeOut);
            glowRenderer.transform.localScale = new Vector3(glowScale, glowScale, 1f);
            Color c = glowColor;
            c.a = glowColor.a * Mathf.Pow(1f - t, 1.4f);
            glowRenderer.color = c;
        }

        // Exploding red arrow sprite pop-in + slight shatter expansion + fade
        if (mainSpriteRenderer != null && mainSpriteTransform != null)
        {
            float pop = t < 0.18f
                ? Mathf.Lerp(0.55f, 1.22f, t / 0.18f)
                : Mathf.Lerp(1.22f, 1.05f, (t - 0.18f) / 0.82f);
            mainSpriteTransform.localScale = mainSpriteBaseScale * pop;

            float alpha = t < 0.55f ? 1f : Mathf.Clamp01(1f - (t - 0.55f) / 0.45f);
            mainSpriteRenderer.color = new Color(1f, 0.92f, 0.88f, alpha);
        }
    }

    private void AnimateRainOfBlades()
    {
        // Pulsing cyan ground circle
        if (ringRenderer != null)
        {
            float pulse = 0.96f + Mathf.Sin(elapsed * 7f) * 0.04f;
            ringRenderer.transform.localScale = new Vector3(pulse, pulse, 1f);
            ringRenderer.transform.Rotate(0f, 0f, -35f * Time.deltaTime);
            Color c = ringColor;
            c.a = ringColor.a * (0.72f + Mathf.Sin(elapsed * 9f) * 0.18f);
            ringRenderer.color = c;
        }

        if (glowRenderer != null)
        {
            Color c = glowColor;
            c.a = glowColor.a * (0.45f + Mathf.Sin(elapsed * 6f) * 0.12f);
            glowRenderer.color = c;
        }

        // Repeating swift downward falling blade volley matching 0.3s tick cadence
        if (mainSpriteRenderer != null && mainSpriteTransform != null)
        {
            float cycle = (elapsed * 3.33f) % 1f;
            float yOffset = Mathf.Lerp(0.32f, -0.10f, cycle);
            mainSpriteTransform.localPosition = mainSpriteBaseLocalPos + new Vector3(0f, yOffset, 0f);

            float alpha = cycle < 0.15f
                ? cycle / 0.15f
                : (cycle > 0.80f ? (1f - cycle) / 0.20f : 1f);
            mainSpriteRenderer.color = new Color(0.92f, 0.98f, 1f, alpha * 0.95f);
        }
    }

    private void AnimateBindingChains()
    {
        float snapT = Mathf.Clamp01(elapsed / 0.18f);
        float snapScale = Mathf.Lerp(1.38f, 1.0f, 1f - Mathf.Pow(1f - snapT, 3f));

        if (ringRenderer != null)
        {
            ringRenderer.transform.localScale = new Vector3(snapScale, snapScale, 1f);
            ringRenderer.transform.Rotate(0f, 0f, 22f * Time.deltaTime);
            Color c = ringColor;
            c.a = ringColor.a * (0.75f + Mathf.Sin(elapsed * 8f) * 0.18f);
            ringRenderer.color = c;
        }

        if (glowRenderer != null)
        {
            Color c = glowColor;
            c.a = glowColor.a * (0.5f + Mathf.Sin(elapsed * 7f) * 0.15f);
            glowRenderer.color = c;
        }

        if (mainSpriteRenderer != null && mainSpriteTransform != null)
        {
            float breath = snapScale * (1f + Mathf.Sin(elapsed * 10f) * 0.03f);
            mainSpriteTransform.localScale = mainSpriteBaseScale * breath;
            mainSpriteRenderer.color = new Color(1f, 0.96f, 0.82f, 0.95f);
        }
    }

    private static Sprite GetRingSprite()
    {
        if (cachedRingSprite != null) return cachedRingSprite;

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
                float d = Vector2.Distance(new Vector2(x, y), center) / maxR;
                // Crisp outer ring + thin inner rune ring
                float outerRing = Mathf.Exp(-Mathf.Pow((d - 0.92f) / 0.055f, 2f));
                float innerRing = Mathf.Exp(-Mathf.Pow((d - 0.78f) / 0.025f, 2f)) * 0.55f;
                float a = Mathf.Clamp01(outerRing + innerRing);
                if (d > 1.0f) a = 0f;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }

        tex.Apply();
        cachedRingSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return cachedRingSprite;
    }

    private static Sprite GetGlowSprite()
    {
        if (cachedGlowSprite != null) return cachedGlowSprite;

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
                float a = Mathf.Pow(Mathf.Clamp01(1f - d), 1.8f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }

        tex.Apply();
        cachedGlowSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return cachedGlowSprite;
    }
}
