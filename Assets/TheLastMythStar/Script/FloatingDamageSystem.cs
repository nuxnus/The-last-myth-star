using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Sistem Floating Damage Number ringan berbasis uGUI Screen-Space Overlay dengan object pooling.
/// Otomatis aktif tanpa perlu setup manual di Scene.
/// </summary>
public class FloatingDamageSystem : MonoBehaviour
{
    private class ActivePopup
    {
        public GameObject root;
        public RectTransform rectTransform;
        public Text text;
        public Vector3 worldPosition;
        public Vector3 velocity;
        public float elapsed;
        public float duration;
        public float baseScale;
        public float peakScale;
        public Color baseColor;
    }

    private static FloatingDamageSystem instance;
    private static Font cachedFont;

    private readonly List<ActivePopup> activePopups = new List<ActivePopup>(48);
    private readonly Stack<ActivePopup> pool = new Stack<ActivePopup>(48);

    private Canvas popupCanvas;
    private RectTransform canvasRect;
    private Camera mainCam;

    public static void Spawn(Vector3 worldPosition, float damage, bool isCrit)
    {
        if (damage <= 0f) return;

        EnsureInstance();
        if (instance == null) return;

        instance.SpawnInternal(worldPosition, damage, isCrit);
    }

    private static void EnsureInstance()
    {
        if (instance != null) return;

        GameObject go = new GameObject("FloatingDamageSystem");
        instance = go.AddComponent<FloatingDamageSystem>();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        mainCam = Camera.main;
        BuildCanvas();
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }

    private void BuildCanvas()
    {
        popupCanvas = gameObject.AddComponent<Canvas>();
        popupCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        popupCanvas.sortingOrder = 40;

        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasRect = popupCanvas.GetComponent<RectTransform>();
    }

    private void SpawnInternal(Vector3 worldPosition, float damage, bool isCrit)
    {
        ActivePopup popup = pool.Count > 0 ? pool.Pop() : CreatePopup();

        bool isHeavyBurst = !isCrit && damage >= 75f;
        int roundedDamage = Mathf.Max(1, Mathf.RoundToInt(damage));

        popup.worldPosition = worldPosition + new Vector3(
            Random.Range(-0.22f, 0.22f),
            Random.Range(0.18f, 0.36f),
            0f
        );
        popup.velocity = new Vector3(
            Random.Range(-0.35f, 0.35f),
            isCrit ? 1.55f : 1.18f,
            0f
        );

        popup.elapsed = 0f;
        popup.duration = isCrit ? 0.82f : (isHeavyBurst ? 0.78f : 0.62f);
        popup.baseScale = isCrit ? 1.18f : (isHeavyBurst ? 1.12f : 0.92f);
        popup.peakScale = isCrit ? 1.65f : (isHeavyBurst ? 1.45f : 1.22f);

        if (isCrit)
        {
            popup.baseColor = new Color(1f, 0.84f, 0.22f, 1f);
            popup.text.text = $"{roundedDamage}!";
            popup.text.fontSize = 44;
        }
        else if (isHeavyBurst)
        {
            popup.baseColor = new Color(1f, 0.42f, 0.26f, 1f);
            popup.text.text = roundedDamage.ToString();
            popup.text.fontSize = 42;
        }
        else
        {
            popup.baseColor = new Color(0.98f, 0.98f, 1f, 1f);
            popup.text.text = roundedDamage.ToString();
            popup.text.fontSize = 34;
        }

        popup.text.color = popup.baseColor;
        popup.root.SetActive(true);
        UpdatePopupScreenPosition(popup);
        activePopups.Add(popup);
    }

    private void Update()
    {
        if (activePopups.Count == 0) return;

        if (mainCam == null) mainCam = Camera.main;

        float dt = Time.deltaTime;
        for (int i = activePopups.Count - 1; i >= 0; i--)
        {
            ActivePopup p = activePopups[i];
            p.elapsed += dt;

            if (p.elapsed >= p.duration)
            {
                p.root.SetActive(false);
                pool.Push(p);
                activePopups.RemoveAt(i);
                continue;
            }

            float t = p.elapsed / p.duration;

            // Ease-out upward drift
            float drag = Mathf.Clamp01(1f - t * 0.7f);
            p.worldPosition += p.velocity * (drag * dt);

            // Snappy pop-in scale curve
            float scale;
            if (t < 0.16f)
            {
                scale = Mathf.Lerp(p.baseScale * 0.65f, p.peakScale, t / 0.16f);
            }
            else if (t < 0.38f)
            {
                scale = Mathf.Lerp(p.peakScale, p.baseScale, (t - 0.16f) / 0.22f);
            }
            else
            {
                scale = p.baseScale;
            }

            p.rectTransform.localScale = new Vector3(scale, scale, 1f);

            // Smooth fade-out on the last 35% of lifetime
            float alpha = t < 0.65f ? 1f : Mathf.Clamp01(1f - (t - 0.65f) / 0.35f);
            Color c = p.baseColor;
            c.a = alpha;
            p.text.color = c;

            UpdatePopupScreenPosition(p);
        }
    }

    private void UpdatePopupScreenPosition(ActivePopup popup)
    {
        if (mainCam == null || canvasRect == null) return;

        Vector3 screenPos = mainCam.WorldToScreenPoint(popup.worldPosition);
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
            canvasRect,
            new Vector2(screenPos.x, screenPos.y),
            null,
            out Vector2 localPoint))
        {
            popup.rectTransform.anchoredPosition = localPoint;
        }
    }

    private ActivePopup CreatePopup()
    {
        GameObject obj = new GameObject("DmgPopup");
        obj.transform.SetParent(transform, false);

        RectTransform rt = obj.AddComponent<RectTransform>();
        rt.sizeDelta = new Vector2(220f, 80f);

        Text txt = obj.AddComponent<Text>();
        txt.font = GetBuiltinFont();
        txt.fontStyle = FontStyle.Bold;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.horizontalOverflow = HorizontalWrapMode.Overflow;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        txt.raycastTarget = false;

        Outline outline = obj.AddComponent<Outline>();
        outline.effectColor = new Color(0.05f, 0.06f, 0.1f, 0.95f);
        outline.effectDistance = new Vector2(2.5f, -2.5f);

        Shadow shadow = obj.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.65f);
        shadow.effectDistance = new Vector2(0f, -3.5f);

        return new ActivePopup
        {
            root = obj,
            rectTransform = rt,
            text = txt
        };
    }

    private static Font GetBuiltinFont()
    {
        if (cachedFont != null) return cachedFont;

        cachedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (cachedFont == null)
        {
            cachedFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        return cachedFont;
    }
}
