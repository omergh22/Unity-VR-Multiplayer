using UnityEngine;
using UnityEngine.SceneManagement;
using XRMultiplayer.Audit.Models;

namespace XRMultiplayer.Audit.Core
{
    public class AuditClient : MonoBehaviour
    {
        public static AuditClient Instance { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public void Log(
            AuditEventType type,
            string target = "",
            string zone = "Classroom",
            Vector3? position = null
        )
        {
            Debug.Log($"[AUDIT CLIENT] Log called: {type}");
            
            var server = AuditServer.FindInstance();
            if (server == null)
            {
                Debug.LogWarning("[Audit] AuditServer not found in scene. Make sure AuditSystem GameObject is in the scene with NetworkObject component.");
                return;
            }
            
            Debug.Log($"[AUDIT CLIENT] Found AuditServer, submitting event: {type}");

            string sessionId = SafeGetRoomCode();
            string playerName = SafeGetPlayerName();
            string scene = SceneManager.GetActiveScene().name;

            var payload = new AuditEventPayload
            {
                type = type,
                sessionId = sessionId ?? "",
                playerName = playerName ?? "",
                scene = scene ?? "",
                zone = zone ?? "",
                target = target ?? "",
                hasPosition = position.HasValue
            };

            if (position.HasValue)
            {
                payload.posX = position.Value.x;
                payload.posY = position.Value.y;
                payload.posZ = position.Value.z;
                Debug.Log($"[AUDIT CLIENT] Position set in payload: ({payload.posX}, {payload.posY}, {payload.posZ})");
            }
            else
            {
                Debug.Log($"[AUDIT CLIENT] No position provided (position is null)");
            }

            Debug.Log($"[AUDIT CLIENT] Payload: type={payload.type}, target='{payload.target}', hasPosition={payload.hasPosition}, posX={payload.posX}, posY={payload.posY}, posZ={payload.posZ}");

            server.SubmitEventToServer(payload);
        }

        private static string SafeGetRoomCode()
        {
            try { return XRINetworkGameManager.ConnectedRoomCode; }
            catch { return ""; }
        }

        private static string SafeGetPlayerName()
        {
            try { return XRINetworkGameManager.LocalPlayerName.Value; }
            catch { return ""; }
        }
    }
}
