using System;
using System.IO;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor.Recorder;
using UnityEditor.Recorder.Input;
#endif

using XRMultiplayer.Audit.Core;
using XRMultiplayer.Audit.Models;
using XRMultiplayer;
using UnityEngine.SceneManagement;

public class SessionRecorderBehaviour : MonoBehaviour
{
    [Header("Capture Source")]
    [Tooltip("Drag your ceiling camera here. If null or errors occur, will fallback to GameView.")]
    public Camera recordingCamera;

    [Header("Output")]
    public string outputFolderRelativeToProject = "Recordings";
    public int width = 1920;
    public int height = 1080;
    public bool recordAudio = true;

    [Header("Integration")]
    [Tooltip("Message Board to show recording status (auto-found if not assigned)")]
    public NetworkMessageBoard messageBoard;

    public bool IsRecording { get; private set; }
    public string LastSavedPath { get; private set; }
    public string CurrentFileName { get; private set; }

#if UNITY_EDITOR
    private RecorderController _controller;
    private MovieRecorderSettings _movieSettings;
    private RenderTexture _recordingRenderTexture;
    private RenderTexture _previousCameraTargetTexture; // Store original camera target
#endif

    private void Awake()
    {
        // Auto-find message board if not assigned
        if (messageBoard == null)
        {
            messageBoard = FindFirstObjectByType<NetworkMessageBoard>();
        }
        
        // Auto-find recording camera if not assigned (look for cameras with "recording", "ceiling", or "overhead" in name)
        if (recordingCamera == null)
        {
            Camera[] allCameras = FindObjectsByType<Camera>(FindObjectsSortMode.None);
            foreach (Camera cam in allCameras)
            {
                string camName = cam.name.ToLower();
                // Skip main camera and XR cameras
                if (camName.Contains("main") || camName.Contains("xr") || camName.Contains("player"))
                    continue;
                    
                // Look for recording/ceiling/overhead cameras
                if (camName.Contains("recording") || camName.Contains("ceiling") || camName.Contains("overhead"))
                {
                    recordingCamera = cam;
                    Debug.Log($"[SessionRecorderBehaviour] Auto-found recording camera: {cam.name}");
                    break;
                }
            }
            
            // If still not found, try to find any camera that's not the main camera
            if (recordingCamera == null && allCameras.Length > 1)
            {
                foreach (Camera cam in allCameras)
                {
                    string camName = cam.name.ToLower();
                    if (!camName.Contains("main") && !camName.Contains("xr") && !camName.Contains("player"))
                    {
                        recordingCamera = cam;
                        Debug.Log($"[SessionRecorderBehaviour] Auto-selected camera: {cam.name}");
                        break;
                    }
                }
            }
        }
    }

    private void OnDestroy()
    {
        // Auto-stop recording if still recording when destroyed
        if (IsRecording)
        {
            Debug.Log("[SessionRecorderBehaviour] Auto-stopping recording on destroy...");
            StopRecording();
        }
    }

    private void OnApplicationQuit()
    {
        // Auto-stop recording if still recording when quitting
        if (IsRecording)
        {
            Debug.Log("[SessionRecorderBehaviour] Auto-stopping recording on application quit...");
            StopRecording();
        }
    }

    private void Update()
    {
        // Ensure camera renders to RenderTexture every frame while recording
        // This is important for URP where cameras with targetTexture might not render automatically
        if (IsRecording && recordingCamera != null && _recordingRenderTexture != null)
        {
            if (recordingCamera.targetTexture == _recordingRenderTexture && recordingCamera.enabled)
            {
                recordingCamera.Render();
            }
        }
    }

    public void StartRecording(string fileNameNoExt)
    {
#if UNITY_EDITOR
        if (IsRecording)
        {
            Debug.LogWarning("[SessionRecorderBehaviour] Already recording! Stop current recording first.");
            return;
        }

        CurrentFileName = fileNameNoExt ?? $"Recording_{DateTime.Now:yyyyMMdd_HHmmss}";

        // Make sure folder exists
        var folderAbs = Path.Combine(Directory.GetCurrentDirectory(), outputFolderRelativeToProject);
        Directory.CreateDirectory(folderAbs);

        // Detect URP - camera recording may have compatibility issues with URP
        bool isURP = UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline != null;
        
        // Try to use camera recording if available, even with URP (we'll fallback if it fails)
        bool useCamera = false;
        if (recordingCamera != null && recordingCamera.gameObject.activeInHierarchy)
        {
            useCamera = true;
            
            // Ensure camera is enabled for recording
            if (!recordingCamera.enabled)
            {
                recordingCamera.enabled = true;
                Debug.Log("[SessionRecorderBehaviour] Enabled recording camera for recording.");
            }
            
            // Make sure camera depth is set appropriately (higher than player cameras)
            if (recordingCamera.depth < 10)
            {
                recordingCamera.depth = 10;
                Debug.Log($"[SessionRecorderBehaviour] Set camera depth to {recordingCamera.depth}.");
            }
            
            // For URP, log a warning but attempt camera recording anyway
            if (isURP)
            {
                Debug.Log($"[SessionRecorderBehaviour] URP detected. Attempting camera recording from '{recordingCamera.name}' (will fallback to GameView if errors occur).");
                Debug.Log($"[SessionRecorderBehaviour] Note: If you see rendering errors, ensure the camera is a Base camera (not Overlay) in URP settings.");
            }
        }
        else if (recordingCamera == null)
        {
            Debug.LogWarning("[SessionRecorderBehaviour] No recording camera assigned. Using GameView as input source.");
        }
        else
        {
            Debug.LogWarning($"[SessionRecorderBehaviour] Recording camera '{recordingCamera.name}' is not active in hierarchy. Using GameView as input source.");
        }

        try
        {
            // Recorder setup
            _movieSettings = ScriptableObject.CreateInstance<MovieRecorderSettings>();
            _movieSettings.name = "VRSessionMovie";
            _movieSettings.Enabled = true;

            // Output file pattern (Recorder appends frame/time)
            _movieSettings.OutputFile = Path.Combine(outputFolderRelativeToProject, CurrentFileName);

            if (useCamera)
            {
                // Use RenderTexture approach for URP compatibility
                // This bypasses URP rendering pipeline issues with Unity Recorder's CameraInputSettings
                
                // Verify camera is ready
                if (!recordingCamera.enabled)
                {
                    Debug.LogWarning($"[SessionRecorderBehaviour] Camera '{recordingCamera.name}' is disabled! Enabling it...");
                    recordingCamera.enabled = true;
                }
                
                if (!recordingCamera.gameObject.activeInHierarchy)
                {
                    Debug.LogWarning($"[SessionRecorderBehaviour] Camera '{recordingCamera.name}' GameObject is inactive! Activating it...");
                    recordingCamera.gameObject.SetActive(true);
                }
                
                // Create RenderTexture for recording
                _recordingRenderTexture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
                _recordingRenderTexture.name = "RecordingRenderTexture";
                _recordingRenderTexture.Create();
                
                // Store original camera target (if any) and assign our RenderTexture
                _previousCameraTargetTexture = recordingCamera.targetTexture;
                recordingCamera.targetTexture = _recordingRenderTexture;
                
                // Force camera to render immediately to populate the RenderTexture
                // This ensures the RenderTexture has content before recording starts
                recordingCamera.Render();
                
                Debug.Log($"[SessionRecorderBehaviour] Camera '{recordingCamera.name}' status: enabled={recordingCamera.enabled}, active={recordingCamera.gameObject.activeInHierarchy}, depth={recordingCamera.depth}");
                Debug.Log($"[SessionRecorderBehaviour] Created RenderTexture ({width}x{height}) and assigned to camera '{recordingCamera.name}'.");
                Debug.Log($"[SessionRecorderBehaviour] Camera culling mask: {recordingCamera.cullingMask}, clear flags: {recordingCamera.clearFlags}");
                
                // Use RenderTextureInputSettings instead of CameraInputSettings for URP compatibility
                var renderTextureInput = new RenderTextureInputSettings();
                renderTextureInput.RenderTexture = _recordingRenderTexture;
                // OutputWidth/OutputHeight are automatically derived from RenderTexture dimensions
                renderTextureInput.FlipFinalOutput = false;
                _movieSettings.ImageInputSettings = renderTextureInput;
                
                Debug.Log($"[SessionRecorderBehaviour] ✓ Configured to use RenderTexture from Camera '{recordingCamera.name}' as input source ({width}x{height}).");
            }
            else
            {
                // Fallback to GameView
                var gameViewInput = new GameViewInputSettings();
                gameViewInput.OutputWidth = width;
                gameViewInput.OutputHeight = height;
                _movieSettings.ImageInputSettings = gameViewInput;
                Debug.Log($"[SessionRecorderBehaviour] Camera not available, using GameView as input source ({width}x{height}).");
            }

            // Audio
            _movieSettings.AudioInputSettings.PreserveAudio = recordAudio;

            var controllerSettings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
            controllerSettings.AddRecorderSettings(_movieSettings);
            controllerSettings.SetRecordModeToManual();

            _controller = new RecorderController(controllerSettings);

            // Build a friendly "last saved path" guess (Recorder will add extension)
            LastSavedPath = Path.Combine(folderAbs, CurrentFileName + ".mp4");

            // Prepare and start recording with error handling
            try
            {
                Debug.Log($"[SessionRecorderBehaviour] Preparing recording with input type: {(useCamera ? "Camera" : "GameView")}...");
                
                // If using camera, ensure it renders at least once before starting recording
                if (useCamera && recordingCamera != null && _recordingRenderTexture != null)
                {
                    // Force an initial render to populate the RenderTexture
                    recordingCamera.Render();
                    Debug.Log($"[SessionRecorderBehaviour] Forced initial camera render to populate RenderTexture.");
                }
                
                _controller.PrepareRecording();
                
                Debug.Log($"[SessionRecorderBehaviour] Starting recording...");
                bool success = _controller.StartRecording();
                
                if (!success)
                {
                    Debug.LogError($"[SessionRecorderBehaviour] ✗ Failed to start recording! Input type was: {(useCamera ? "Camera" : "GameView")}");
                    // If camera was used, try GameView fallback
                    if (useCamera)
                    {
                        Debug.LogWarning("[SessionRecorderBehaviour] Camera recording failed. Falling back to GameView...");
                        TryGameViewFallback();
                    }
                    else
                    {
                        Cleanup();
                    }
                    return;
                }

                IsRecording = true;
                string inputType = useCamera ? $"Camera '{recordingCamera.name}'" : "GameView";
                Debug.Log($"[SessionRecorderBehaviour] ✓ Recording started successfully using {inputType}: {_movieSettings.OutputFile}");

                // Log to audit system
                LogRecordingStart();

                // Update message board
                string sourceInfo = useCamera ? $" (from {recordingCamera.name})" : " (GameView)";
                UpdateMessageBoard($"<b>[RECORDING]</b> Started: {CurrentFileName}{sourceInfo}");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SessionRecorderBehaviour] Error starting recording: {ex.Message}\n{ex.StackTrace}");
                
                // If camera recording failed, try fallback to GameView
                if (useCamera)
                {
                    Debug.LogWarning("[SessionRecorderBehaviour] Camera recording failed, attempting fallback to GameView...");
                    TryGameViewFallback();
                }
                else
                {
                    Cleanup();
                }
            }
        }
        catch (Exception ex)
        {
            Debug.LogError($"[SessionRecorderBehaviour] Critical error setting up recorder: {ex.Message}\n{ex.StackTrace}");
            Cleanup();
        }
#else
        Debug.LogWarning("Recording works in Editor Play Mode only (Unity Recorder is Editor-side).");
#endif
    }

    public void StopRecording()
    {
#if UNITY_EDITOR
        if (!IsRecording)
        {
            Debug.LogWarning("[SessionRecorderBehaviour] Not recording, nothing to stop.");
            return;
        }

        try
        {
            _controller?.StopRecording();
            IsRecording = false;
            Debug.Log($"[SessionRecorderBehaviour] Recording stopped. File: {LastSavedPath}");

            // Log to audit system
            LogRecordingStop();

            // Update message board
            UpdateMessageBoard($"<b>[RECORDING]</b> Stopped: {CurrentFileName}");

            // Cleanup (this will restore camera target texture and release RenderTexture)
            Cleanup();
        }
        catch (Exception ex)
        {
            Debug.LogError($"[SessionRecorderBehaviour] Error stopping recording: {ex.Message}\n{ex.StackTrace}");
            IsRecording = false;
            Cleanup();
        }
#else
        Debug.LogWarning("Recording works in Editor Play Mode only.");
#endif
    }

#if UNITY_EDITOR
    private void Cleanup()
    {
        // Restore camera's original target texture
        if (recordingCamera != null && _previousCameraTargetTexture != null)
        {
            recordingCamera.targetTexture = _previousCameraTargetTexture;
            Debug.Log($"[SessionRecorderBehaviour] Restored camera '{recordingCamera.name}' original target texture.");
        }
        else if (recordingCamera != null)
        {
            recordingCamera.targetTexture = null;
            Debug.Log($"[SessionRecorderBehaviour] Cleared camera '{recordingCamera.name}' target texture.");
        }
        
        // Release RenderTexture
        if (_recordingRenderTexture != null)
        {
            _recordingRenderTexture.Release();
            DestroyImmediate(_recordingRenderTexture);
            _recordingRenderTexture = null;
            Debug.Log("[SessionRecorderBehaviour] Released and destroyed recording RenderTexture.");
        }
        
        _previousCameraTargetTexture = null;
        _controller = null;
        _movieSettings = null;
    }
#endif

    private void LogRecordingStart()
    {
        try
        {
            if (AuditClient.Instance != null)
            {
                // Get position if camera is available
                Vector3? position = null;
                if (recordingCamera != null && recordingCamera.transform != null)
                {
                    position = recordingCamera.transform.position;
                }

                AuditClient.Instance.Log(
                    AuditEventType.RECORDING_START,
                    target: $"Recording: {CurrentFileName}",
                    zone: "Recording",
                    position: position
                );
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[SessionRecorderBehaviour] Failed to log recording start to audit: {ex.Message}");
        }
    }

    private void LogRecordingStop()
    {
        try
        {
            if (AuditClient.Instance != null)
            {
                // Get position if camera is available
                Vector3? position = null;
                if (recordingCamera != null && recordingCamera.transform != null)
                {
                    position = recordingCamera.transform.position;
                }

                AuditClient.Instance.Log(
                    AuditEventType.RECORDING_STOP,
                    target: $"Recording: {CurrentFileName}",
                    zone: "Recording",
                    position: position
                );
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[SessionRecorderBehaviour] Failed to log recording stop to audit: {ex.Message}");
        }
    }

    private void UpdateMessageBoard(string message)
    {
        try
        {
            if (messageBoard == null)
            {
                messageBoard = FindFirstObjectByType<NetworkMessageBoard>();
            }

            if (messageBoard != null && messageBoard.IsSpawned)
            {
                messageBoard.SubmitSystemText(message);
            }
            else
            {
                Debug.LogWarning("[SessionRecorderBehaviour] Message Board not available or not spawned.");
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[SessionRecorderBehaviour] Failed to update message board: {ex.Message}");
        }
    }

#if UNITY_EDITOR
    private void TryGameViewFallback()
    {
        try
        {
            // Cleanup RenderTexture setup first
            if (recordingCamera != null && _previousCameraTargetTexture != null)
            {
                recordingCamera.targetTexture = _previousCameraTargetTexture;
            }
            else if (recordingCamera != null)
            {
                recordingCamera.targetTexture = null;
            }
            
            if (_recordingRenderTexture != null)
            {
                _recordingRenderTexture.Release();
                DestroyImmediate(_recordingRenderTexture);
                _recordingRenderTexture = null;
            }
            
            _previousCameraTargetTexture = null;
            
            // Retry with GameView
            _movieSettings = ScriptableObject.CreateInstance<MovieRecorderSettings>();
            _movieSettings.name = "VRSessionMovie";
            _movieSettings.Enabled = true;
            _movieSettings.OutputFile = Path.Combine(outputFolderRelativeToProject, CurrentFileName);
            
            var gameViewInput = new GameViewInputSettings();
            gameViewInput.OutputWidth = width;
            gameViewInput.OutputHeight = height;
            _movieSettings.ImageInputSettings = gameViewInput;
            
            // Audio
            _movieSettings.AudioInputSettings.PreserveAudio = recordAudio;
            
            var fallbackControllerSettings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
            fallbackControllerSettings.AddRecorderSettings(_movieSettings);
            fallbackControllerSettings.SetRecordModeToManual();
            _controller = new RecorderController(fallbackControllerSettings);
            
            _controller.PrepareRecording();
            bool success = _controller.StartRecording();
            
            if (success)
            {
                IsRecording = true;
                Debug.Log("[SessionRecorderBehaviour] Successfully started recording with GameView fallback (URP compatibility).");
                LogRecordingStart();
                UpdateMessageBoard($"<b>[RECORDING]</b> Started: {CurrentFileName} (GameView fallback)");
            }
            else
            {
                Debug.LogError("[SessionRecorderBehaviour] Fallback to GameView also failed!");
                Cleanup();
            }
        }
        catch (Exception fallbackEx)
        {
            Debug.LogError($"[SessionRecorderBehaviour] Fallback to GameView failed: {fallbackEx.Message}");
            Cleanup();
        }
    }
#endif
}
