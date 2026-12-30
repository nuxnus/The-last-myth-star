using UnityEngine;

/// <summary>
/// Menyesuaikan skala background arena vertikal agar selalu menutupi penuh kamera ortografis
/// tanpa garis hitam di berbagai rasio layar (9:16 mobile maupun Game View editor).
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(SpriteRenderer))]
public class ArenaBackgroundFitter : MonoBehaviour
{
    [SerializeField] private Camera targetCamera;
    [SerializeField, Min(1f)] private float overscanMultiplier = 1.03f;

    private SpriteRenderer spriteRenderer;
    private float lastAspect;
    private float lastOrthoSize;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        FitToCamera();
    }

    private void LateUpdate()
    {
        Camera cam = targetCamera != null ? targetCamera : Camera.main;
        if (cam == null || !cam.orthographic) return;

        if (!Mathf.Approximately(cam.aspect, lastAspect) ||
            !Mathf.Approximately(cam.orthographicSize, lastOrthoSize))
        {
            FitToCamera();
        }
    }

    public void FitToCamera()
    {
        if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer == null || spriteRenderer.sprite == null) return;

        Camera cam = targetCamera != null ? targetCamera : Camera.main;
        if (cam == null || !cam.orthographic) return;

        lastAspect = cam.aspect;
        lastOrthoSize = cam.orthographicSize;

        float worldHeight = cam.orthographicSize * 2f;
        float worldWidth = worldHeight * cam.aspect;

        Vector2 spriteSize = spriteRenderer.sprite.bounds.size;
        if (spriteSize.x <= 0.001f || spriteSize.y <= 0.001f) return;

        // Mode Cover: pastikan lebar maupun tinggi selalu tertutup penuh
        float scaleX = worldWidth / spriteSize.x;
        float scaleY = worldHeight / spriteSize.y;
        float uniformScale = Mathf.Max(scaleX, scaleY) * overscanMultiplier;

        transform.position = new Vector3(cam.transform.position.x, cam.transform.position.y, 1f);
        transform.localScale = new Vector3(uniformScale, uniformScale, 1f);
    }
}
