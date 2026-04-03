using UnityEngine;
using UnityEngine.UI;

public class WhiteboardColorPicker : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private WhiteboardPainter painter;

    [Header("Buttons (assign in Inspector)")]
    [SerializeField] private Button btnRed;
    [SerializeField] private Button btnGreen;
    [SerializeField] private Button btnBlue;
    [SerializeField] private Button btnEraser;
    [SerializeField] private Button btnClear;

    [Header("Sizes")]
    [SerializeField] private int penSize = 8;
    [SerializeField] private int eraserSize = 24;

    Outline _activeOutline;

    void Start()
    {
        // Turn OFF all outlines first (prevents "all highlighted on play")
        DisableOutline(btnRed);
        DisableOutline(btnGreen);
        DisableOutline(btnBlue);
        DisableOutline(btnEraser);
        DisableOutline(btnClear); // clear should never show active by default

        // Set default tool = Red (and optionally set painter to red too)
        if (painter != null)
        {
            painter.brushColor = Color.red;
            painter.brushSize = penSize;
        }

        SetActive(btnRed);
    }

    public void SetRed()
    {
        Debug.Log("COLOR BUTTON: RED clicked");
        if (painter != null) { painter.brushColor = Color.red; painter.brushSize = penSize; }
        else Debug.LogError("COLOR BUTTON: painter is NULL");

        SetActive(btnRed);
    }

    public void SetGreen()
    {
        Debug.Log("COLOR BUTTON: GREEN clicked");
        if (painter != null) { painter.brushColor = Color.green; painter.brushSize = penSize; }
        else Debug.LogError("COLOR BUTTON: painter is NULL");

        SetActive(btnGreen);
    }

    public void SetBlue()
    {
        Debug.Log("COLOR BUTTON: BLUE clicked");
        if (painter != null) { painter.brushColor = Color.blue; painter.brushSize = penSize; }
        else Debug.LogError("COLOR BUTTON: painter is NULL");

        SetActive(btnBlue);
    }

    public void SetEraser()
    {
        Debug.Log("COLOR BUTTON: ERASER clicked");
        if (painter != null) { painter.brushColor = Color.white; painter.brushSize = eraserSize; }
        else Debug.LogError("COLOR BUTTON: painter is NULL");

        SetActive(btnEraser);
    }

    public void ClearBoard()
    {
        Debug.Log("TOOL: CLEAR clicked");
        if (painter != null) painter.Clear(Color.white);
        else Debug.LogError("ClearBoard: painter is NULL");

        // IMPORTANT: do NOT highlight Clear. Keep current active tool.
        // So we do nothing here.
        DisableOutline(btnClear); // safety: ensure clear is never stuck highlighted
    }

    void SetActive(Button b)
    {
        if (b == null) return;

        // Turn off previous outline
        if (_activeOutline != null) _activeOutline.enabled = false;

        // Enable new outline
        _activeOutline = b.GetComponent<Outline>();
        if (_activeOutline != null) _activeOutline.enabled = true;
    }

    void DisableOutline(Button b)
    {
        if (b == null) return;
        var o = b.GetComponent<Outline>();
        if (o != null) o.enabled = false;
    }
}
