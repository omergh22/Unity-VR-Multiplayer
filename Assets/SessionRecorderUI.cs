using TMPro;
using UnityEngine;
using UnityEngine.UI;
using System.IO;
using System.Linq;
using System.Collections.Generic;

public class SessionRecorderUI : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private Button startButton;
    [SerializeField] private Button stopButton;
    [SerializeField] private TMP_Text statusText;    // idle/recording
    [SerializeField] private TMP_Text fileNameText;  // Rec1/Rec2...

    [Header("List UI")]
    [SerializeField] private Button showListButton;
    [SerializeField] private Button hideListButton;
    [SerializeField] private GameObject listContainer; // The content container inside the ScrollView
    [SerializeField] private GameObject recordingItemPrefab; // Prefab for a single recording list item (optional - will create simple text if null)

    [Header("Recorder (your script)")]
    [SerializeField] private SessionRecorderBehaviour recorderBehaviour; // drag your recorder component here

    private bool isListVisible = false;
    private List<GameObject> listItems = new List<GameObject>();

    private void Awake()
    {
        // Hook button clicks
        if (startButton) startButton.onClick.AddListener(OnStartClicked);
        if (stopButton) stopButton.onClick.AddListener(OnStopClicked);
        if (showListButton) showListButton.onClick.AddListener(OnShowListClicked);
        if (hideListButton) hideListButton.onClick.AddListener(OnHideListClicked);

        // Initially hide the list
        if (listContainer != null)
        {
            listContainer.SetActive(false);
        }
        if (hideListButton != null)
        {
            hideListButton.gameObject.SetActive(false);
        }

        RefreshUI();
    }

    private void Update()
    {
        // Sync UI state with recorder state
        if (recorderBehaviour != null)
        {
            bool actuallyRecording = recorderBehaviour.IsRecording;
            if (statusText != null)
            {
                statusText.text = actuallyRecording ? "recording" : "idle";
            }
            
            // Update button states
            if (startButton) startButton.interactable = !actuallyRecording;
            if (stopButton) stopButton.interactable = actuallyRecording;
        }
    }

    private void OnDestroy()
    {
        if (startButton) startButton.onClick.RemoveListener(OnStartClicked);
        if (stopButton) stopButton.onClick.RemoveListener(OnStopClicked);
        if (showListButton) showListButton.onClick.RemoveListener(OnShowListClicked);
        if (hideListButton) hideListButton.onClick.RemoveListener(OnHideListClicked);
    }

    private void OnStartClicked()
    {
        if (recorderBehaviour == null)
        {
            Debug.LogError("[SessionRecorderUI] Recorder Behaviour is not assigned!");
            return;
        }

        if (recorderBehaviour.IsRecording)
        {
            Debug.LogWarning("[SessionRecorderUI] Already recording!");
            return;
        }

        // Generate sequential filename (Rec1, Rec2, Rec3, etc.)
        string folderName = recorderBehaviour != null ? recorderBehaviour.outputFolderRelativeToProject : "Recordings";
        string recordingsFolder = Path.Combine(Directory.GetCurrentDirectory(), folderName);
        int nextNumber = GetNextRecordingNumber(recordingsFolder);
        string fileName = $"Rec{nextNumber}";
        
        // Update UI first (so you see it immediately)
        SetStatus("recording");
        SetFileName(fileName);

        // Call recorder
        recorderBehaviour.StartRecording(fileName);

        RefreshUI();
    }

    private void OnStopClicked()
    {
        if (recorderBehaviour == null)
        {
            Debug.LogError("[SessionRecorderUI] Recorder Behaviour is not assigned!");
            return;
        }

        if (!recorderBehaviour.IsRecording)
        {
            Debug.LogWarning("[SessionRecorderUI] Not recording!");
            return;
        }

        // Call recorder
        recorderBehaviour.StopRecording();

        // Update UI
        SetStatus("idle");

        // Refresh list if visible (new recording might have been created)
        if (isListVisible)
        {
            RefreshRecordingList();
        }

        RefreshUI();
    }

    private void OnShowListClicked()
    {
        if (listContainer == null)
        {
            Debug.LogWarning("[SessionRecorderUI] List Container is not assigned!");
            return;
        }

        Debug.Log("[SessionRecorderUI] Show List button clicked!");
        Debug.Log($"[SessionRecorderUI] ListContainer before: active={listContainer.activeSelf}, enabled={listContainer.activeInHierarchy}");

        isListVisible = true;
        listContainer.SetActive(true);
        
        // Also ensure parent objects are active
        Transform parent = listContainer.transform.parent;
        while (parent != null)
        {
            if (!parent.gameObject.activeSelf)
            {
                Debug.LogWarning($"[SessionRecorderUI] Parent {parent.name} is inactive, activating it!");
                parent.gameObject.SetActive(true);
            }
            parent = parent.parent;
        }
        
        if (showListButton != null) showListButton.gameObject.SetActive(false);
        if (hideListButton != null) hideListButton.gameObject.SetActive(true);

        Debug.Log($"[SessionRecorderUI] ListContainer after: active={listContainer.activeSelf}, enabled={listContainer.activeInHierarchy}");
        
        RefreshRecordingList();
    }

    private void OnHideListClicked()
    {
        if (listContainer == null) return;

        isListVisible = false;
        listContainer.SetActive(false);
        
        if (showListButton != null) showListButton.gameObject.SetActive(true);
        if (hideListButton != null) hideListButton.gameObject.SetActive(false);
    }

    private void RefreshRecordingList()
    {
        if (listContainer == null)
        {
            Debug.LogError("[SessionRecorderUI] List Container is not assigned! Please drag ListContainer GameObject to the List Container field in Inspector.");
            return;
        }

        Debug.Log($"[SessionRecorderUI] RefreshRecordingList called. ListContainer active: {listContainer.activeSelf}");

        // Clear existing items
        foreach (var item in listItems)
        {
            if (item != null)
            {
                Destroy(item);
            }
        }
        listItems.Clear();

        // Get recordings folder path
        string folderName = recorderBehaviour != null ? recorderBehaviour.outputFolderRelativeToProject : "Recordings";
        string projectRoot = Directory.GetCurrentDirectory();
        string recordingsFolder = Path.Combine(projectRoot, folderName);
        
        Debug.Log($"[SessionRecorderUI] Project root: {projectRoot}");
        Debug.Log($"[SessionRecorderUI] Scanning recordings folder: {recordingsFolder}");
        Debug.Log($"[SessionRecorderUI] Folder exists: {Directory.Exists(recordingsFolder)}");

        if (!Directory.Exists(recordingsFolder))
        {
            Debug.LogWarning($"[SessionRecorderUI] Recordings folder does not exist: {recordingsFolder}");
            Debug.LogWarning($"[SessionRecorderUI] Current directory: {Directory.GetCurrentDirectory()}");
            CreateEmptyListMessage($"Folder not found:\n{recordingsFolder}");
            return;
        }

        // List all files in the folder for debugging
        string[] allFiles = Directory.GetFiles(recordingsFolder);
        Debug.Log($"[SessionRecorderUI] Total files in folder: {allFiles.Length}");
        foreach (var file in allFiles)
        {
            Debug.Log($"[SessionRecorderUI] Found file: {file}");
        }

        // Get all video files (mp4, mov, etc.)
        string[] videoExtensions = { "*.mp4", "*.mov", "*.avi", "*.mkv" };
        List<string> recordingFiles = new List<string>();

        foreach (var extension in videoExtensions)
        {
            try
            {
                string[] files = Directory.GetFiles(recordingsFolder, extension, SearchOption.TopDirectoryOnly);
                recordingFiles.AddRange(files);
                Debug.Log($"[SessionRecorderUI] Found {files.Length} files with extension {extension}");
                foreach (var file in files)
                {
                    Debug.Log($"[SessionRecorderUI]   - {file}");
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[SessionRecorderUI] Error scanning for {extension}: {ex.Message}");
            }
        }

        Debug.Log($"[SessionRecorderUI] Total recording files found: {recordingFiles.Count}");
        
        if (recordingFiles.Count == 0)
        {
            Debug.LogWarning($"[SessionRecorderUI] No video files found! Checked extensions: {string.Join(", ", videoExtensions)}");
        }

        if (recordingFiles.Count == 0)
        {
            CreateEmptyListMessage("No recordings found\nin Recordings folder");
            return;
        }

        // Sort by creation time (newest first)
        recordingFiles = recordingFiles.OrderByDescending(f => new FileInfo(f).CreationTime).ToList();

        // Create UI items for each recording
        int itemsCreated = 0;
        foreach (var filePath in recordingFiles)
        {
            CreateRecordingListItem(filePath);
            itemsCreated++;
        }

        Debug.Log($"[SessionRecorderUI] Created {itemsCreated} UI items for {recordingFiles.Count} recordings");
        Debug.Log($"[SessionRecorderUI] ListContainer active: {listContainer.activeSelf}, child count: {listContainer.transform.childCount}");
        
        // Force layout update
        if (listContainer != null)
        {
            RectTransform containerRect = listContainer.GetComponent<RectTransform>();
            UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(containerRect);
            
            // Also force update all child layouts
            foreach (var item in listItems)
            {
                if (item != null)
                {
                    RectTransform itemRect = item.GetComponent<RectTransform>();
                    if (itemRect != null)
                    {
                        UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(itemRect);
                        Debug.Log($"[SessionRecorderUI] Item '{item.name}' rect: pos={itemRect.anchoredPosition}, size={itemRect.sizeDelta}, active={item.activeSelf}");
                    }
                    
                    // Force text mesh update for all text components
                    TMP_Text[] texts = item.GetComponentsInChildren<TMP_Text>();
                    foreach (var txt in texts)
                    {
                        txt.ForceMeshUpdate();
                        Debug.Log($"[SessionRecorderUI] Text '{txt.text}' mesh updated, enabled={txt.enabled}, color={txt.color}");
                    }
                }
            }
            
            Debug.Log($"[SessionRecorderUI] Layout rebuild complete. ListContainer rect: {containerRect.rect}, child count: {containerRect.childCount}");
        }
    }

    private void CreateRecordingListItem(string filePath)
    {
        FileInfo fileInfo = new FileInfo(filePath);
        string fileName = fileInfo.Name;
        
        // Remove file extension for cleaner display
        string displayName = Path.GetFileNameWithoutExtension(fileName);

        GameObject itemObj;

        if (recordingItemPrefab != null)
        {
            // Use prefab if available
            itemObj = Instantiate(recordingItemPrefab, listContainer.transform);
            // Try to find and update text component in prefab
            TMP_Text prefabText = itemObj.GetComponentInChildren<TMP_Text>();
            if (prefabText != null)
            {
                prefabText.text = displayName;
                prefabText.color = Color.white;
            }
        }
        else
        {
            // Create container for the item
            itemObj = new GameObject($"RecordingItem_{displayName}");
            itemObj.transform.SetParent(listContainer.transform, false);

            // Add RectTransform - use top-left anchors for Vertical Layout Group
            RectTransform rectTransform = itemObj.AddComponent<RectTransform>();
            // Top-left anchors work best with Vertical Layout Group
            rectTransform.anchorMin = new Vector2(0, 1);
            rectTransform.anchorMax = new Vector2(1, 1);
            rectTransform.pivot = new Vector2(0.5f, 1f); // Pivot at top
            rectTransform.sizeDelta = new Vector2(0, 50f); // Explicit height - 50 pixels per item
            rectTransform.anchoredPosition = Vector2.zero; // Layout group will position it
            
            // Add LayoutElement to ensure proper sizing
            UnityEngine.UI.LayoutElement layoutElement = itemObj.AddComponent<UnityEngine.UI.LayoutElement>();
            layoutElement.minHeight = 50f;
            layoutElement.preferredHeight = 50f;
            layoutElement.flexibleWidth = 1f; // Allow horizontal stretching
            
            Debug.Log($"[SessionRecorderUI] Item RectTransform: sizeDelta={rectTransform.sizeDelta}, anchoredPosition={rectTransform.anchoredPosition}");

            // Add TextMeshPro text - full width
            GameObject textObj = new GameObject("Text");
            textObj.transform.SetParent(itemObj.transform, false);
            RectTransform textRect = textObj.AddComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero; // Full area
            textRect.anchorMax = Vector2.one;
            textRect.sizeDelta = Vector2.zero;
            textRect.offsetMin = new Vector2(15, 8); // Padding: left, bottom
            textRect.offsetMax = new Vector2(-15, -8); // Padding: right, top (leave space for separator)

            TMP_Text text = textObj.AddComponent<TextMeshProUGUI>();
            text.text = displayName; // Just the name, no extra info
            text.fontSize = 24; // Larger font for better visibility
            text.color = new Color(1f, 1f, 1f, 1f); // Bright white, fully opaque
            text.alignment = TextAlignmentOptions.Left;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Truncate; // Prevent overflow
            text.enableAutoSizing = false; // Disable auto-sizing to ensure size
            
            // Force text to update and be visible
            text.ForceMeshUpdate();
            
            Debug.Log($"[SessionRecorderUI] Text created: '{displayName}', fontSize={text.fontSize}, color={text.color}, enabled={text.enabled}, rect size={textRect.sizeDelta}");
            
            // Force text to be visible
            text.ForceMeshUpdate();

            // Add separator line at the bottom
            GameObject separatorObj = new GameObject("Separator");
            separatorObj.transform.SetParent(itemObj.transform, false);
            RectTransform separatorRect = separatorObj.AddComponent<RectTransform>();
            separatorRect.anchorMin = new Vector2(0, 0); // Bottom
            separatorRect.anchorMax = new Vector2(1, 0); // Bottom edge
            separatorRect.sizeDelta = new Vector2(0, 2f); // 2px high line
            separatorRect.offsetMin = new Vector2(15, 0);
            separatorRect.offsetMax = new Vector2(-15, 0);

            // Add Image component for the line
            UnityEngine.UI.Image separatorImage = separatorObj.AddComponent<UnityEngine.UI.Image>();
            separatorImage.color = new Color(0.8f, 0.8f, 0.8f, 1f); // Bright gray line
        }

        // Ensure the item is active and visible
        itemObj.SetActive(true);
        
        Debug.Log($"[SessionRecorderUI] Created list item for: {displayName}, GameObject active: {itemObj.activeSelf}, parent: {itemObj.transform.parent?.name}");
        listItems.Add(itemObj);
    }

    private void CreateEmptyListMessage(string message)
    {
        GameObject messageObj = new GameObject("EmptyMessage");
        messageObj.transform.SetParent(listContainer.transform, false);

        RectTransform rectTransform = messageObj.AddComponent<RectTransform>();
        rectTransform.sizeDelta = new Vector2(0, 40f);
        rectTransform.anchorMin = new Vector2(0, 1);
        rectTransform.anchorMax = new Vector2(1, 1);
        rectTransform.pivot = new Vector2(0.5f, 1f);

        GameObject textObj = new GameObject("Text");
        textObj.transform.SetParent(messageObj.transform, false);
        RectTransform textRect = textObj.AddComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.sizeDelta = Vector2.zero;
        textRect.offsetMin = new Vector2(15, 5);
        textRect.offsetMax = new Vector2(-15, -5);

        TMP_Text text = textObj.AddComponent<TextMeshProUGUI>();
        text.text = message;
        text.fontSize = 16;
        text.color = new Color(0.9f, 0.9f, 0.9f); // Brighter gray
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.Normal;

        listItems.Add(messageObj);
    }

    private string FormatFileSize(long bytes)
    {
        string[] sizes = { "B", "KB", "MB", "GB" };
        double len = bytes;
        int order = 0;
        while (len >= 1024 && order < sizes.Length - 1)
        {
            order++;
            len = len / 1024;
        }
        return $"{len:0.##} {sizes[order]}";
    }

    private void RefreshUI()
    {
        if (recorderBehaviour != null)
        {
            bool isRecording = recorderBehaviour.IsRecording;
            if (startButton) startButton.interactable = !isRecording;
            if (stopButton) stopButton.interactable = isRecording;
        }
        else
        {
            if (startButton) startButton.interactable = false;
            if (stopButton) stopButton.interactable = false;
        }
    }

    private void SetStatus(string value)
    {
        if (statusText) statusText.text = value;
    }

    private void SetFileName(string value)
    {
        if (fileNameText) fileNameText.text = value;
    }

    private int GetNextRecordingNumber(string recordingsFolder)
    {
        if (!Directory.Exists(recordingsFolder))
        {
            return 1; // Start with Rec1 if folder doesn't exist
        }

        // Get all existing recording files
        string[] videoExtensions = { "*.mp4", "*.mov", "*.avi", "*.mkv" };
        HashSet<int> usedNumbers = new HashSet<int>();

        foreach (var extension in videoExtensions)
        {
            try
            {
                string[] files = Directory.GetFiles(recordingsFolder, extension, SearchOption.TopDirectoryOnly);
                foreach (var file in files)
                {
                    string fileName = Path.GetFileNameWithoutExtension(file);
                    // Try to extract number from "Rec1", "Rec2", etc.
                    if (fileName.StartsWith("Rec", System.StringComparison.OrdinalIgnoreCase))
                    {
                        string numberStr = fileName.Substring(3); // Skip "Rec"
                        if (int.TryParse(numberStr, out int number))
                        {
                            usedNumbers.Add(number);
                        }
                    }
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[SessionRecorderUI] Error scanning for {extension}: {ex.Message}");
            }
        }

        // Find the next available number
        int nextNumber = 1;
        while (usedNumbers.Contains(nextNumber))
        {
            nextNumber++;
        }

        return nextNumber;
    }
}
