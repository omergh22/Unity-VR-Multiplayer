using UnityEngine;
using UnityEngine.InputSystem;

public class WhiteboardPainter : MonoBehaviour
{
    [Header("Render Target (shared)")]
    public RenderTexture targetRT;

    [Header("Draw Surface (REQUIRED)")]
    public Collider drawCollider;

    [Header("Brush")]
    [Range(1, 128)] public int brushSize = 12;
    public Color brushColor = Color.black;

    [Header("Stroke Smoothing")]
    [Range(1, 16)] public int stampSpacingPixels = 2;

    [Header("XR Ray (optional)")]
    public Transform rayOrigin;
    public float maxDistance = 10f;
    public LayerMask paintPhysicsMask;

    [Header("Input (optional)")]
    public InputActionReference drawAction;

    [Header("Editor Fallback")]
    public bool allowMouseInEditor = true;

    Texture2D _canvas;
    Material _blitMat;

    bool _wasDrawingLastFrame = false;
    int _lastX, _lastY;

    void Awake()
    {
        if (targetRT == null)
        {
            Debug.LogError("WhiteboardPainter: targetRT not assigned");
            enabled = false;
            return;
        }

        if (drawCollider == null)
        {
            Debug.LogError("WhiteboardPainter: drawCollider not assigned");
            enabled = false;
            return;
        }

        _canvas = new Texture2D(targetRT.width, targetRT.height, TextureFormat.RGBA32, false, false);

        _blitMat = new Material(Shader.Find("Unlit/Texture"));
        _blitMat.mainTexture = _canvas;

        Clear(Color.white); // Safe now (PushToRT uses _blitMat)

        Debug.Log("WhiteboardPainter: Initialized OK");
    }

    void OnEnable()
    {
        if (drawAction != null) drawAction.action.Enable();
    }

    void OnDisable()
    {
        if (drawAction != null) drawAction.action.Disable();
    }

    void Update()
    {
        bool wantsDraw = false;

        if (drawAction != null && drawAction.action.ReadValue<float>() > 0.1f)
            wantsDraw = true;

#if UNITY_EDITOR
        if (allowMouseInEditor && Mouse.current != null && Mouse.current.leftButton.isPressed)
            wantsDraw = true;
#endif

        if (!wantsDraw)
        {
            _wasDrawingLastFrame = false;
            return;
        }

        Ray ray;

#if UNITY_EDITOR
        if (allowMouseInEditor && Mouse.current != null && Mouse.current.leftButton.isPressed)
        {
            if (Camera.main == null) return;
            Vector2 mp = Mouse.current.position.ReadValue();
            ray = Camera.main.ScreenPointToRay(mp);
        }
        else
#endif
        {
            if (rayOrigin == null) return;
            ray = new Ray(rayOrigin.position, rayOrigin.forward);
        }

        if (!Physics.Raycast(ray, out RaycastHit hit, maxDistance, paintPhysicsMask))
            return;

        if (hit.collider != drawCollider)
            return;

        Vector2 uv = hit.textureCoord;
        int x = Mathf.RoundToInt(uv.x * (_canvas.width - 1));
        int y = Mathf.RoundToInt(uv.y * (_canvas.height - 1));

        if (_wasDrawingLastFrame)
            DrawLineStamped(_lastX, _lastY, x, y, brushSize, brushColor, stampSpacingPixels);
        else
            DrawCircle(x, y, brushSize, brushColor);

        _lastX = x;
        _lastY = y;
        _wasDrawingLastFrame = true;

        _canvas.Apply(false);
        PushToRT();
    }

    void DrawLineStamped(int x0, int y0, int x1, int y1, int r, Color col, int spacingPx)
    {
        int dx = x1 - x0;
        int dy = y1 - y0;

        int steps = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy));
        if (steps == 0)
        {
            DrawCircle(x0, y0, r, col);
            return;
        }

        int stamps = Mathf.Max(1, steps / Mathf.Max(1, spacingPx));

        for (int i = 0; i <= stamps; i++)
        {
            float t = (float)i / stamps;
            int x = Mathf.RoundToInt(Mathf.Lerp(x0, x1, t));
            int y = Mathf.RoundToInt(Mathf.Lerp(y0, y1, t));
            DrawCircle(x, y, r, col);
        }
    }

    // Corrected aspect brush: prevents "horizontal dash" stamps
    void DrawCircle(int cx, int cy, int r, Color col)
    {
        // aspect = width/height (e.g. 1024/2048 = 0.5)
        float aspect = (float)_canvas.width / _canvas.height;

        // We treat r as the radius in Y-pixels, and scale X-radius to match UV spacing
        float rx = Mathf.Max(1f, r * aspect); // <- KEY FIX (multiply, not divide)
        float ry = r;

        int minX = Mathf.FloorToInt(cx - rx);
        int maxX = Mathf.CeilToInt(cx + rx);
        int minY = Mathf.FloorToInt(cy - ry);
        int maxY = Mathf.CeilToInt(cy + ry);

        float invRx2 = 1f / (rx * rx);
        float invRy2 = 1f / (ry * ry);

        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                float dx = x - cx;
                float dy = y - cy;

                // Ellipse equation (aspect-correct)
                if ((dx * dx) * invRx2 + (dy * dy) * invRy2 > 1f) continue;

                if (x < 0 || x >= _canvas.width || y < 0 || y >= _canvas.height)
                    continue;

                _canvas.SetPixel(x, y, col);
            }
        }
    }


    public void Clear(Color c)
    {
        Color[] pixels = new Color[_canvas.width * _canvas.height];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = c;
        _canvas.SetPixels(pixels);
        _canvas.Apply(false);
        PushToRT();
    }

    void PushToRT()
    {
        if (_blitMat == null) return;

        var prev = RenderTexture.active;
        RenderTexture.active = targetRT;
        Graphics.Blit(_canvas, targetRT, _blitMat);
        RenderTexture.active = prev;
    }
}
