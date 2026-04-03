using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Unity.Netcode;

public class FileSharingUI : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private GameObject fileListContainer; // Parent for file list items
    [SerializeField] private Button openButton;
    [SerializeField] private Button closeButton;
    [SerializeField] private TMP_Text selectedFileText;
    [SerializeField] private GameObject fileItemPrefab; // Optional prefab for list items
    
    [Header("Page Navigation (for PDF/DOCX)")]
    [SerializeField] private Button previousPageButton;
    [SerializeField] private Button nextPageButton;
    [SerializeField] private TMP_Text pageInfoText; // Shows "Page 1 of 5"

    [Header("Whiteboard")]
    [SerializeField] private WhiteboardPainter whiteboardPainter;
    [SerializeField] private WhiteboardNetSync whiteboardNetSync;

    [Header("Settings")]
    [SerializeField] private string sharedFilesFolder = "SharedFiles"; // Relative to project root

    private string _selectedFilePath = null;
    private List<GameObject> _fileListItems = new List<GameObject>();
    private string _sharedFilesPath;

    private void Awake()
    {
        // Auto-find whiteboard components if not assigned
        if (whiteboardPainter == null)
        {
            whiteboardPainter = FindFirstObjectByType<WhiteboardPainter>();
        }
        if (whiteboardNetSync == null)
        {
            whiteboardNetSync = FindFirstObjectByType<WhiteboardNetSync>();
        }

        // Setup shared files folder path
        _sharedFilesPath = Path.Combine(Directory.GetCurrentDirectory(), sharedFilesFolder);
        
        // Create folder if it doesn't exist
        if (!Directory.Exists(_sharedFilesPath))
        {
            Directory.CreateDirectory(_sharedFilesPath);
            Debug.Log($"[FileSharingUI] Created SharedFiles folder: {_sharedFilesPath}");
        }

        // Hook button events
        if (openButton != null)
        {
            openButton.onClick.AddListener(OnOpenClicked);
        }
        if (closeButton != null)
        {
            closeButton.onClick.AddListener(OnCloseClicked);
        }
        if (previousPageButton != null)
        {
            previousPageButton.onClick.AddListener(OnPreviousPageClicked);
            previousPageButton.gameObject.SetActive(false); // Hide initially
        }
        if (nextPageButton != null)
        {
            nextPageButton.onClick.AddListener(OnNextPageClicked);
            nextPageButton.gameObject.SetActive(false); // Hide initially
        }

        // Refresh file list
        RefreshFileList();
    }

    private void OnDestroy()
    {
        if (openButton != null) openButton.onClick.RemoveListener(OnOpenClicked);
        if (closeButton != null) closeButton.onClick.RemoveListener(OnCloseClicked);
        if (previousPageButton != null) previousPageButton.onClick.RemoveListener(OnPreviousPageClicked);
        if (nextPageButton != null) nextPageButton.onClick.RemoveListener(OnNextPageClicked);
    }

    public void RefreshFileList()
    {
        // Clear existing items
        foreach (var item in _fileListItems)
        {
            if (item != null)
            {
                Destroy(item);
            }
        }
        _fileListItems.Clear();

        if (fileListContainer == null)
        {
            Debug.LogError("[FileSharingUI] File List Container is not assigned!");
            return;
        }

        if (!Directory.Exists(_sharedFilesPath))
        {
            Debug.LogWarning($"[FileSharingUI] SharedFiles folder does not exist: {_sharedFilesPath}");
            return;
        }

        // Get all files (show all files, but only images can be opened)
        List<string> allFiles = new List<string>();

        try
        {
            string[] files = Directory.GetFiles(_sharedFilesPath, "*.*", SearchOption.TopDirectoryOnly);
            allFiles.AddRange(files);
        }
        catch (System.Exception ex)
        {
            Debug.LogError($"[FileSharingUI] Error scanning files: {ex.Message}");
        }

        if (allFiles.Count == 0)
        {
            CreateEmptyListMessage("No files found\nin SharedFiles folder");
            return;
        }

        // Sort by filename
        allFiles = allFiles.OrderBy(f => Path.GetFileName(f)).ToList();

        // Create UI items for each file
        foreach (var filePath in allFiles)
        {
            CreateFileListItem(filePath);
        }

        Debug.Log($"[FileSharingUI] Found {allFiles.Count} files");
    }

    private void CreateFileListItem(string filePath)
    {
        string fileName = Path.GetFileName(filePath);

        GameObject itemObj;

        if (fileItemPrefab != null)
        {
            itemObj = Instantiate(fileItemPrefab, fileListContainer.transform);
            // Try to find and update text component in prefab
            TMP_Text prefabText = itemObj.GetComponentInChildren<TMP_Text>();
            if (prefabText != null)
            {
                prefabText.text = fileName;
            }
        }
        else
        {
            // Create simple button item
            itemObj = new GameObject($"FileItem_{fileName}");
            itemObj.transform.SetParent(fileListContainer.transform, false);

            RectTransform rectTransform = itemObj.AddComponent<RectTransform>();
            rectTransform.sizeDelta = new Vector2(0, 40f);
            rectTransform.anchorMin = new Vector2(0, 1);
            rectTransform.anchorMax = new Vector2(1, 1);
            rectTransform.pivot = new Vector2(0.5f, 1f);

            // Add button component
            Button button = itemObj.AddComponent<Button>();
            Image buttonImage = itemObj.AddComponent<Image>();
            buttonImage.color = new Color(0.2f, 0.2f, 0.2f, 0.5f); // Semi-transparent dark background

            // Add text
            GameObject textObj = new GameObject("Text");
            textObj.transform.SetParent(itemObj.transform, false);
            RectTransform textRect = textObj.AddComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.sizeDelta = Vector2.zero;
            textRect.offsetMin = new Vector2(10, 5);
            textRect.offsetMax = new Vector2(-10, -5);

            TMP_Text text = textObj.AddComponent<TextMeshProUGUI>();
            text.text = fileName;
            text.fontSize = 18;
            text.color = Color.white;
            text.alignment = TextAlignmentOptions.Left;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Truncate;

            // Hook button click
            button.onClick.AddListener(() => OnFileSelected(filePath));
        }

        itemObj.SetActive(true);
        _fileListItems.Add(itemObj);
    }

    private void CreateEmptyListMessage(string message)
    {
        GameObject messageObj = new GameObject("EmptyMessage");
        messageObj.transform.SetParent(fileListContainer.transform, false);

        RectTransform rectTransform = messageObj.AddComponent<RectTransform>();
        rectTransform.sizeDelta = new Vector2(0, 40f);
        rectTransform.anchorMin = new Vector2(0, 1);
        rectTransform.anchorMax = new Vector2(1, 1);
        rectTransform.pivot = new Vector2(0.5f, 1f);

        TMP_Text text = messageObj.AddComponent<TextMeshProUGUI>();
        text.text = message;
        text.fontSize = 16;
        text.color = new Color(0.7f, 0.7f, 0.7f);
        text.alignment = TextAlignmentOptions.Center;

        messageObj.SetActive(true);
        _fileListItems.Add(messageObj);
    }

    private void OnFileSelected(string filePath)
    {
        _selectedFilePath = filePath;
        string fileName = Path.GetFileName(filePath);

        if (selectedFileText != null)
        {
            selectedFileText.text = $"Selected: {fileName}";
        }

        Debug.Log($"[FileSharingUI] Selected file: {fileName}");
    }

    private void OnOpenClicked()
    {
        if (string.IsNullOrEmpty(_selectedFilePath))
        {
            Debug.LogWarning("[FileSharingUI] No file selected!");
            return;
        }

        if (!File.Exists(_selectedFilePath))
        {
            Debug.LogError($"[FileSharingUI] File does not exist: {_selectedFilePath}");
            if (selectedFileText != null)
            {
                selectedFileText.text = $"Error: File not found\n(Selected: {Path.GetFileName(_selectedFilePath)})";
            }
            return;
        }

        // Check file type
        string extension = Path.GetExtension(_selectedFilePath).ToLower();
        string[] imageExtensions = { ".png", ".jpg", ".jpeg", ".bmp", ".tga" };
        string[] documentExtensions = { ".pdf", ".docx", ".doc" };
        
        if (whiteboardPainter == null)
        {
            Debug.LogError("[FileSharingUI] WhiteboardPainter is not assigned!");
            return;
        }

        bool success = false;

        if (imageExtensions.Contains(extension))
        {
            // Open image on whiteboard
            success = whiteboardPainter.LoadImageFile(_selectedFilePath);
            
            // Hide page navigation for images
            if (previousPageButton != null) previousPageButton.gameObject.SetActive(false);
            if (nextPageButton != null) nextPageButton.gameObject.SetActive(false);
            if (pageInfoText != null) pageInfoText.gameObject.SetActive(false);

            if (success && whiteboardNetSync != null && whiteboardNetSync.IsSpawned)
            {
                string fileName = Path.GetFileName(_selectedFilePath);
                whiteboardNetSync.RequestDisplayFile(fileName);
            }

            if (success)
            {
                Debug.Log($"[FileSharingUI] Opened image on whiteboard: {_selectedFilePath}");
                if (selectedFileText != null)
                {
                    selectedFileText.text = $"Displaying on whiteboard:\n{Path.GetFileName(_selectedFilePath)}";
                }
            }
        }
        else if (documentExtensions.Contains(extension))
        {
            // Open PDF/DOCX on whiteboard with page navigation
            success = whiteboardPainter.LoadDocumentFile(_selectedFilePath);
            
            if (success)
            {
                // Show page navigation buttons
                if (previousPageButton != null) previousPageButton.gameObject.SetActive(true);
                if (nextPageButton != null) nextPageButton.gameObject.SetActive(true);
                if (pageInfoText != null) pageInfoText.gameObject.SetActive(true);
                
                UpdatePageInfo();
                UpdatePageButtonStates();

                if (whiteboardNetSync != null && whiteboardNetSync.IsSpawned)
                {
                    string fileName = Path.GetFileName(_selectedFilePath);
                    whiteboardNetSync.RequestDisplayFile(fileName);
                }

                Debug.Log($"[FileSharingUI] Opened document on whiteboard: {_selectedFilePath}");
                if (selectedFileText != null)
                {
                    selectedFileText.text = $"Displaying document:\n{Path.GetFileName(_selectedFilePath)}";
                }
            }
            else
            {
                // Hide page navigation if failed
                if (previousPageButton != null) previousPageButton.gameObject.SetActive(false);
                if (nextPageButton != null) nextPageButton.gameObject.SetActive(false);
                if (pageInfoText != null) pageInfoText.gameObject.SetActive(false);
            }
        }
        else
        {
            // Unknown file type - try to open with system default application
            try
            {
                System.Diagnostics.ProcessStartInfo startInfo = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = _selectedFilePath,
                    UseShellExecute = true
                };
                System.Diagnostics.Process.Start(startInfo);
                
                Debug.Log($"[FileSharingUI] Opened file with system default application: {_selectedFilePath}");
                if (selectedFileText != null)
                {
                    selectedFileText.text = $"Opened in external app:\n{Path.GetFileName(_selectedFilePath)}";
                }
                
                // Hide page navigation
                if (previousPageButton != null) previousPageButton.gameObject.SetActive(false);
                if (nextPageButton != null) nextPageButton.gameObject.SetActive(false);
                if (pageInfoText != null) pageInfoText.gameObject.SetActive(false);
                return;
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[FileSharingUI] Failed to open file: {ex.Message}");
                if (selectedFileText != null)
                {
                    selectedFileText.text = $"Error: Could not open file\n(Selected: {Path.GetFileName(_selectedFilePath)})";
                }
            }
        }

        if (!success && (imageExtensions.Contains(extension) || documentExtensions.Contains(extension)))
        {
            Debug.LogError($"[FileSharingUI] Failed to open file on whiteboard: {_selectedFilePath}");
            if (selectedFileText != null)
            {
                selectedFileText.text = $"Error: Failed to load file\n(Selected: {Path.GetFileName(_selectedFilePath)})";
            }
        }
    }

    private void OnCloseClicked()
    {
        if (whiteboardPainter == null)
        {
            Debug.LogError("[FileSharingUI] WhiteboardPainter is not assigned!");
            return;
        }

        // Restore whiteboard locally
        whiteboardPainter.RestorePreviousState();

        // Broadcast to all clients via network
        if (whiteboardNetSync != null && whiteboardNetSync.IsSpawned)
        {
            whiteboardNetSync.RequestCloseFile();
        }

        // Clear selection
        _selectedFilePath = null;
        if (selectedFileText != null)
        {
            selectedFileText.text = "No file selected";
        }

        // Hide page navigation
        if (previousPageButton != null) previousPageButton.gameObject.SetActive(false);
        if (nextPageButton != null) nextPageButton.gameObject.SetActive(false);
        if (pageInfoText != null) pageInfoText.gameObject.SetActive(false);

        Debug.Log("[FileSharingUI] Closed file and restored whiteboard");
    }

    private void OnPreviousPageClicked()
    {
        if (whiteboardPainter == null) return;

        bool success = whiteboardPainter.PreviousPage();
        if (success)
        {
            UpdatePageInfo();
            UpdatePageButtonStates();
            
            // Sync page change across network
            if (whiteboardNetSync != null && whiteboardNetSync.IsSpawned)
            {
                whiteboardNetSync.RequestChangePage(whiteboardPainter.GetCurrentPageNumber() - 1); // 0-based index
            }
        }
    }

    private void OnNextPageClicked()
    {
        if (whiteboardPainter == null) return;

        bool success = whiteboardPainter.NextPage();
        if (success)
        {
            UpdatePageInfo();
            UpdatePageButtonStates();
            
            // Sync page change across network
            if (whiteboardNetSync != null && whiteboardNetSync.IsSpawned)
            {
                whiteboardNetSync.RequestChangePage(whiteboardPainter.GetCurrentPageNumber() - 1); // 0-based index
            }
        }
    }

    private void UpdatePageInfo()
    {
        if (whiteboardPainter == null || pageInfoText == null) return;

        int currentPage = whiteboardPainter.GetCurrentPageNumber();
        int totalPages = whiteboardPainter.GetTotalPages();

        if (totalPages > 0)
        {
            pageInfoText.text = $"Page {currentPage} of {totalPages}";
        }
        else
        {
            pageInfoText.text = "";
        }
    }

    private void UpdatePageButtonStates()
    {
        if (whiteboardPainter == null) return;

        int currentPage = whiteboardPainter.GetCurrentPageNumber();
        int totalPages = whiteboardPainter.GetTotalPages();

        if (previousPageButton != null)
        {
            previousPageButton.interactable = (currentPage > 1);
        }

        if (nextPageButton != null)
        {
            nextPageButton.interactable = (currentPage < totalPages);
        }
    }
}
