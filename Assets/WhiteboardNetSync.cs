using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using XRMultiplayer.Audit.Core;
using XRMultiplayer.Audit.Models;

public class WhiteboardNetSync : NetworkBehaviour
{
    [SerializeField] private WhiteboardPainter painter;

    // Optional: keep a local history (only for future late-join sync if you want)
    private readonly List<StrokeData> _history = new List<StrokeData>();

    [System.Serializable]
    public struct StrokeData : INetworkSerializable
    {
        public Vector2 uv;
        public byte size;
        public Color32 color;
        public bool isStart;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref uv);
            serializer.SerializeValue(ref size);
            serializer.SerializeValue(ref color);
            serializer.SerializeValue(ref isStart);
        }
    }

    void Awake()
    {
        if (painter == null) painter = GetComponent<WhiteboardPainter>();
    }

    public override void OnNetworkSpawn()
    {
        Debug.Log($"[WB NET] OnNetworkSpawn | IsClient={IsClient} IsServer={IsServer} IsSpawned={IsSpawned} | LocalId={NetworkManager.Singleton.LocalClientId} | Obj={name}");

        if (painter == null)
        {
            Debug.LogError("[WB NET] painter reference missing");
            return;
        }

        painter.OnLocalStroke += HandleLocalStroke;
    }

    public override void OnNetworkDespawn()
    {
        if (painter != null)
            painter.OnLocalStroke -= HandleLocalStroke;
    }

    void HandleLocalStroke(Vector2 uv, bool isStart, byte size, Color32 color)
    {
        if (!IsClient || !IsSpawned) return;

        ulong myId = NetworkManager.Singleton.LocalClientId;

        if (isStart)
        {
            // Get the whiteboard's world position - ensure we have a valid transform
            Vector3? whiteboardPosition = null;
            if (transform != null)
            {
                whiteboardPosition = transform.position;
                Debug.Log($"[AUDIT] Whiteboard position captured: {whiteboardPosition.Value}");
            }
            else
            {
                Debug.LogWarning("[AUDIT] Whiteboard transform is null, cannot capture position");
            }
            
            AuditClient.Instance?.Log(
                AuditEventType.WHITEBOARD_DRAW_START,
                target: "WhiteboardSurface",
                zone: "Classroom",
                position: whiteboardPosition
            );
        }

        // Keep local history (optional)
        _history.Add(new StrokeData { uv = uv, isStart = isStart, size = size, color = color });

        // Broadcast to everyone (Distributed Authority compatible)
        Debug.Log($"[WB NET] Local stroke -> broadcast | from {myId}");
        StrokeRpc(myId, uv, isStart, size, color);
    }

    // Distributed Authority broadcast (no server needed)
    [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Everyone)]
    void StrokeRpc(ulong senderClientId, Vector2 uv, bool isStart, byte size, Color32 color)
    {
        // Sender already drew locally
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.LocalClientId == senderClientId)
            return;

        painter.RemoteStroke(senderClientId, uv, isStart, size, color);
    }

    // -------- Clear sync --------
    public void RequestClear()
    {
        // Always clear locally first
        if (painter != null)
        {
            painter.RemoteClear();
            _history.Clear();
            Debug.Log($"[WB NET] Cleared locally");
        }

        // Try to sync across network if conditions are met
        if (!IsClient || !IsSpawned)
        {
            Debug.LogWarning($"[WB NET] RequestClear: Cannot sync (cleared locally only) | IsClient={IsClient}, IsSpawned={IsSpawned}, NetworkManager={NetworkManager.Singleton != null}");
            return;
        }

        if (NetworkManager.Singleton == null)
        {
            Debug.LogWarning("[WB NET] RequestClear: NetworkManager.Singleton is NULL! (cleared locally only)");
            return;
        }

        ulong myId = NetworkManager.Singleton.LocalClientId;

        // Broadcast to everyone (same pattern as drawing which works)
        Debug.Log($"[WB NET] Clear -> calling RPC | from {myId} | IsClient={IsClient} IsSpawned={IsSpawned} NetworkObjectId={NetworkObjectId}");
        try
        {
            ClearRpc(myId);
            Debug.Log($"[WB NET] ClearRpc called successfully");
        }
        catch (System.Exception ex)
        {
            Debug.LogError($"[WB NET] Failed to call ClearRpc: {ex.Message}\n{ex.StackTrace}");
        }
    }

    [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Everyone)]
    void ClearRpc(ulong senderClientId)
    {
        ulong localId = NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClientId : 0;
        Debug.Log($"[WB NET] ClearRpc RECEIVED | sender={senderClientId} | local={localId} | IsClient={IsClient} IsSpawned={IsSpawned}");
        
        if (painter == null)
        {
            Debug.LogError("[WB NET] ClearRpc: painter is NULL!");
            return;
        }

        // Clear on all clients (sender already cleared locally, but clearing again is harmless and ensures sync)
        painter.RemoteClear();
        _history.Clear();
        Debug.Log($"[WB NET] Cleared whiteboard | sender={senderClientId} | LocalId={localId}");
    }

    // -------- File Display sync --------
    public void RequestDisplayFile(string fileName)
    {
        if (!IsClient || !IsSpawned) return;

        ulong myId = NetworkManager.Singleton.LocalClientId;

        // Find file in SharedFiles folder
        string sharedFilesPath = Path.Combine(Directory.GetCurrentDirectory(), "SharedFiles");
        string filePath = Path.Combine(sharedFilesPath, fileName);

        if (!File.Exists(filePath))
        {
            Debug.LogError($"[WhiteboardNetSync] File not found: {filePath}");
            return;
        }

        // Load locally first
        if (painter != null)
        {
            string extension = Path.GetExtension(filePath).ToLower();
            string[] documentExtensions = { ".pdf", ".docx", ".doc" };
            
            if (documentExtensions.Contains(extension))
            {
                painter.LoadDocumentFile(filePath);
            }
            else
            {
                painter.LoadImageFile(filePath);
            }
        }

        // Broadcast to everyone
        Debug.Log($"[WhiteboardNetSync] Display file -> broadcast: {fileName} | from {myId}");
        DisplayFileRpc(myId, fileName);
    }

    [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Everyone)]
    void DisplayFileRpc(ulong senderClientId, string fileName)
    {
        // Sender already loaded locally
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.LocalClientId == senderClientId)
            return;

        if (painter == null) return;

        string sharedFilesPath = Path.Combine(Directory.GetCurrentDirectory(), "SharedFiles");
        string filePath = Path.Combine(sharedFilesPath, fileName);

        if (File.Exists(filePath))
        {
            string extension = Path.GetExtension(filePath).ToLower();
            string[] documentExtensions = { ".pdf", ".docx", ".doc" };
            
            if (documentExtensions.Contains(extension))
            {
                painter.LoadDocumentFile(filePath);
            }
            else
            {
                painter.LoadImageFile(filePath);
            }
            Debug.Log($"[WhiteboardNetSync] Displayed file on remote client {senderClientId}: {fileName}");
        }
        else
        {
            Debug.LogWarning($"[WhiteboardNetSync] File not found on remote client {senderClientId}: {filePath}");
        }
    }

    public void RequestCloseFile()
    {
        if (!IsClient || !IsSpawned) return;

        ulong myId = NetworkManager.Singleton.LocalClientId;

        // Restore locally first
        if (painter != null)
        {
            painter.RestorePreviousState();
        }

        // Broadcast to everyone
        Debug.Log($"[WhiteboardNetSync] Close file -> broadcast | from {myId}");
        CloseFileRpc(myId);
    }

    [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Everyone)]
    void CloseFileRpc(ulong senderClientId)
    {
        // Sender already restored locally
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.LocalClientId == senderClientId)
            return;

        if (painter != null)
        {
            painter.RestorePreviousState();
            Debug.Log($"[WhiteboardNetSync] Closed file on remote client {senderClientId}");
        }
    }

    // -------- Page Navigation sync --------
    public void RequestChangePage(int pageIndex)
    {
        if (!IsClient || !IsSpawned) return;

        // Change page locally first
        if (painter != null)
        {
            int currentPage = painter.GetCurrentPageNumber() - 1; // Convert to 0-based
            int targetPage = pageIndex;

            // Navigate to target page
            while (currentPage < targetPage && painter.NextPage())
            {
                currentPage++;
            }
            while (currentPage > targetPage && painter.PreviousPage())
            {
                currentPage--;
            }
        }

        // Broadcast to everyone
        Debug.Log($"[WhiteboardNetSync] Change page -> broadcast: {pageIndex}");
        ChangePageRpc(pageIndex);
    }

    [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Everyone)]
    void ChangePageRpc(int pageIndex)
    {
        if (painter == null) return;

        int currentPage = painter.GetCurrentPageNumber() - 1; // Convert to 0-based
        int targetPage = pageIndex;

        // Navigate to target page
        while (currentPage < targetPage && painter.NextPage())
        {
            currentPage++;
        }
        while (currentPage > targetPage && painter.PreviousPage())
        {
            currentPage--;
        }

        Debug.Log($"[WhiteboardNetSync] Changed page on remote client: {pageIndex + 1}");
    }
}
