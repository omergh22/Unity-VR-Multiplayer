using System;
using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;
using UnityEngine.SceneManagement;
using Unity.Collections;

using XRMultiplayer.Audit.Models;
using XRMultiplayer.Audit.IO;
using XRMultiplayer; // For NetworkMessageBoard

namespace XRMultiplayer.Audit.Core
{
    [RequireComponent(typeof(NetworkObject))]
    public class AuditServer : NetworkBehaviour
    {
        private static AuditServer _instance;
        public static AuditServer FindInstance()
        {
            if (_instance != null) return _instance;
            _instance = FindFirstObjectByType<AuditServer>();
            return _instance;
        }

        [Header("Live Audit (Message Board)")]
        [SerializeField] private NetworkMessageBoard messageBoard; // Assign Message Board UI GameObject in Inspector (or leave empty to auto-find)
        [SerializeField] private bool enableLiveAudit = true;
        
        private bool _messageBoardSearchAttempted = false; // Track if we've tried to find it

        [Header("Live Audit Filtering")]
        [SerializeField] private float drawStartThrottleSeconds = 10.0f; // Increased from 2.0 to 10.0 seconds

        private AuditSessionReport _report;
        private string _sceneName;
        private string _startedAtIso;

        private readonly Dictionary<ulong, string> _clientIdToName = new();
        private readonly Dictionary<string, PlayerEventGroup> _playerGroups = new();
        private readonly Dictionary<ulong, float> _lastDrawStartTimeByClient = new();
        private float _lastNonDrawingEventTime = 0f; // Track when last non-drawing event occurred

        private bool _saved;

        private void Awake()
        {
            _instance = this;
        }

        private bool IsSessionOwnerOrServer()
        {
            // In Distributed Authority mode, check if we're the session owner
            // In traditional server mode, check if we're the server
            if (NetworkManager.Singleton == null) return false;
            
            // Check if we're the session owner (works for Distributed Authority)
            if (NetworkManager.Singleton.LocalClientId == NetworkManager.Singleton.CurrentSessionOwner)
                return true;
            
            // Fallback: check if we're the server (works for traditional server mode)
            return IsServer;
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            
            bool isOwner = IsSessionOwnerOrServer();
            Debug.Log($"[AUDIT] OnNetworkSpawn called. IsServer={IsServer}, IsSessionOwner={isOwner}, LocalClientId={NetworkManager.Singleton?.LocalClientId}, CurrentSessionOwner={NetworkManager.Singleton?.CurrentSessionOwner}");
            
            if (!isOwner) return;

            _sceneName = SceneManager.GetActiveScene().name;
            _startedAtIso = DateTime.UtcNow.ToString("o");
            
            // Initialize last non-drawing event time to session start
            _lastNonDrawingEventTime = Time.time;

            _report = new AuditSessionReport
            {
                sessionId = SafeGetRoomCodeServer(),
                startedAtIso = _startedAtIso,
                endedAtIso = "",
                scene = _sceneName
            };

            ulong ownerId = NetworkManager.Singleton.CurrentSessionOwner;
            if (ownerId == 0) ownerId = NetworkManager.ServerClientId;

            AddServerEvent(new AuditEventRecord
            {
                timestampIso = DateTime.UtcNow.ToString("o"),
                sessionId = _report.sessionId,
                clientId = ownerId,
                playerName = "HOST",
                type = AuditEventType.SESSION_START,
                scene = _sceneName,
                zone = "System",
                target = "AuditServer"
            }, pushLive:true);

            NetworkManager.OnClientDisconnectCallback += OnClientDisconnect;
        }

        public override void OnDestroy()
        {
            base.OnDestroy();
            
            Debug.Log("[AUDIT] OnDestroy called");
            
            if (NetworkManager != null && NetworkManager.Singleton != null)
                NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnect;

            // Try to save even if NetworkManager is null (might be destroyed already)
            // Check if we have a report and haven't saved yet
            if (_report != null && !_saved)
            {
                Debug.Log("[AUDIT] Attempting to save report in OnDestroy");
                SaveReportIfNeeded();
            }
        }

        private void OnApplicationQuit()
        {
            Debug.Log("[AUDIT] OnApplicationQuit called");
            
            // Try to save even if NetworkManager is null
            if (_report != null && !_saved)
            {
                Debug.Log("[AUDIT] Attempting to save report in OnApplicationQuit");
                SaveReportIfNeeded();
            }
        }

        private void OnClientDisconnect(ulong clientId)
        {
            if (!IsSessionOwnerOrServer() || _report == null) return;

            string name = ResolveName(clientId);

            // Try to get player position before the object is destroyed
            Vector3? playerPosition = null;
            bool hasPosition = false;
            float posX = 0, posY = 0, posZ = 0;

            try
            {
                // Try to get the player's NetworkObject before it's destroyed
                if (NetworkManager.Singleton != null)
                {
                    // Try to get from ConnectedClients first (if still connected)
                    if (NetworkManager.Singleton.ConnectedClients.TryGetValue(clientId, out var networkClient) && 
                        networkClient.PlayerObject != null)
                    {
                        var playerObj = networkClient.PlayerObject;
                        var xrPlayer = playerObj.GetComponent<XRINetworkPlayer>();
                        if (xrPlayer != null && xrPlayer.head != null)
                        {
                            playerPosition = xrPlayer.head.position;
                            hasPosition = true;
                            posX = playerPosition.Value.x;
                            posY = playerPosition.Value.y;
                            posZ = playerPosition.Value.z;
                            Debug.Log($"[AUDIT] OnClientDisconnect: Captured position for client {clientId}: ({posX}, {posY}, {posZ})");
                        }
                    }
                    // Fallback: Try to find by searching all XRINetworkPlayer objects
                    else
                    {
                        var allPlayers = FindObjectsByType<XRINetworkPlayer>(FindObjectsSortMode.None);
                        foreach (var player in allPlayers)
                        {
                            if (player.NetworkObject != null && player.NetworkObject.OwnerClientId == clientId)
                            {
                                if (player.head != null)
                                {
                                    playerPosition = player.head.position;
                                    hasPosition = true;
                                    posX = playerPosition.Value.x;
                                    posY = playerPosition.Value.y;
                                    posZ = playerPosition.Value.z;
                                    Debug.Log($"[AUDIT] OnClientDisconnect: Captured position for client {clientId} via FindObjectsByType: ({posX}, {posY}, {posZ})");
                                    break;
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[AUDIT] OnClientDisconnect: Could not capture position for client {clientId}: {ex.Message}");
            }

            AddServerEvent(new AuditEventRecord
            {
                timestampIso = DateTime.UtcNow.ToString("o"),
                sessionId = _report.sessionId,
                clientId = clientId,
                playerName = name,
                type = AuditEventType.LEAVE_ROOM,
                scene = _sceneName,
                zone = "System",
                target = "Session",
                hasPosition = hasPosition,
                posX = posX,
                posY = posY,
                posZ = posZ
            }, pushLive: false);
        }

        // ===== Incoming from clients =====

        public void SubmitEventToServer(AuditEventPayload payload)
        {
            bool isOwner = IsSessionOwnerOrServer();
            Debug.Log($"[AUDIT] SubmitEventToServer called. IsServer={IsServer}, IsSessionOwner={isOwner}, IsSpawned={IsSpawned}, IsClient={IsClient}");
            
            if (isOwner)
            {
                ulong senderId = NetworkManager.Singleton.CurrentSessionOwner;
                if (senderId == 0) senderId = NetworkManager.ServerClientId;
                ProcessIncoming(payload, senderId);
            }
            else
            {
                if (!IsSpawned)
                {
                    Debug.LogError("[AUDIT] Cannot send RPC - NetworkObject not spawned yet!");
                    return;
                }
                SubmitEventRpc(payload);
            }
        }

        // סגנון RPC דומה למה שיש לכם ב-NetworkMessageBoard
        [Rpc(SendTo.Server)]
        private void SubmitEventRpc(AuditEventPayload payload, RpcParams rpcParams = default)
        {
            ProcessIncoming(payload, rpcParams.Receive.SenderClientId);
        }

        private void ProcessIncoming(AuditEventPayload payload, ulong senderClientId)
        {
            bool isOwner = IsSessionOwnerOrServer();
            Debug.Log($"[AUDIT SERVER] ProcessIncoming: type={payload.type}, IsServer={IsServer}, IsSessionOwner={isOwner}, _report null={_report == null}");
            
            if (!isOwner || _report == null) return;

            // Update session ID if it was empty and now we have it
            string newSessionId = SafeGetRoomCodeServer();
            if (string.IsNullOrWhiteSpace(_report.sessionId) && !string.IsNullOrWhiteSpace(newSessionId))
            {
                _report.sessionId = newSessionId;
                // Update all existing events with the new session ID
                UpdateSessionIdInAllEvents(newSessionId);
            }
            else if (!string.IsNullOrWhiteSpace(newSessionId))
            {
                _report.sessionId = newSessionId;
            }

            string incomingName = payload.playerName.ToString();
            if (!string.IsNullOrWhiteSpace(incomingName))
                _clientIdToName[senderClientId] = incomingName;

            string resolvedName = ResolveName(senderClientId);

            // Throttling for WHITEBOARD_DRAW_START:
            // - Log once while continuously drawing (throttle prevents multiple logs)
            // - After another activity is logged, drawing becomes loggable again
            // - This ensures we log drawing once between other activities
            if (payload.type == AuditEventType.WHITEBOARD_DRAW_START)
            {
                float now = Time.time;
                
                // Check if there's been significant activity since the last draw log
                // If yes, allow logging (reset throttle)
                bool hasRecentActivity = false;
                if (_lastDrawStartTimeByClient.TryGetValue(senderClientId, out var lastDrawTime))
                {
                    // If significant activity happened after the last draw log, allow logging
                    if (_lastNonDrawingEventTime > lastDrawTime)
                    {
                        hasRecentActivity = true;
                        Debug.Log($"[AUDIT] Allowing WHITEBOARD_DRAW_START - significant activity detected since last draw");
                    }
                }
                
                // If no recent activity, check time-based throttle
                if (!hasRecentActivity)
                {
                    if (_lastDrawStartTimeByClient.TryGetValue(senderClientId, out var lastDrawTime2) &&
                        (now - lastDrawTime2) < drawStartThrottleSeconds)
                    {
                        Debug.Log($"[AUDIT] Skipping WHITEBOARD_DRAW_START - throttle not passed ({(now - lastDrawTime2):F1}s < {drawStartThrottleSeconds}s)");
                        return; // Skip - throttle not passed
                    }
                }
                
                // Log the draw event
                _lastDrawStartTimeByClient[senderClientId] = now;
                Debug.Log($"[AUDIT] Logging WHITEBOARD_DRAW_START - throttle passed");
            }
            else if (payload.type != AuditEventType.WHITEBOARD_CLEAR)
            {
                // This is a significant non-drawing event (not CLEAR), update the timestamp
                // CLEAR doesn't reset the activity timer - we want real activity like messages, mute, etc.
                _lastNonDrawingEventTime = Time.time;
                Debug.Log($"[AUDIT] Significant activity detected: {payload.type}, updating lastNonDrawingEventTime");
            }

            var rec = new AuditEventRecord
            {
                timestampIso = DateTime.UtcNow.ToString("o"),
                sessionId = string.IsNullOrWhiteSpace(payload.sessionId.ToString()) ? _report.sessionId : payload.sessionId.ToString(),
                clientId = senderClientId,
                playerName = resolvedName,
                type = payload.type,
                scene = payload.scene.ToString(),
                zone = payload.zone.ToString(),
                target = payload.target.ToString(),
                hasPosition = payload.hasPosition
            };

            if (payload.hasPosition)
            {
                rec.posX = payload.posX;
                rec.posY = payload.posY;
                rec.posZ = payload.posZ;
            }

            bool pushLive = IsImportantForLive(rec.type);
            AddServerEvent(rec, pushLive);
        }

        private bool IsImportantForLive(AuditEventType type)
        {
            // Only show truly important events on Message Board:
            // - Session start/end
            // - Player join/leave
            // - Whiteboard clear (significant action)
            // - Recording start/stop (user requested)
            // NOT: MESSAGE_BOARD_POST (redundant - already shows who posted), WHITEBOARD_DRAW_START (too frequent), MUTE/UNMUTE (not critical)
            return type == AuditEventType.SESSION_START
                || type == AuditEventType.SESSION_END
                || type == AuditEventType.JOIN_ROOM
                || type == AuditEventType.LEAVE_ROOM
                || type == AuditEventType.WHITEBOARD_CLEAR
                || type == AuditEventType.RECORDING_START
                || type == AuditEventType.RECORDING_STOP
                || type == AuditEventType.PDF_OPEN
                || type == AuditEventType.PDF_CLOSE;
        }

        private void AddServerEvent(AuditEventRecord rec, bool pushLive)
        {
            if (!IsSessionOwnerOrServer() || _report == null) return;

            // Populate human-readable fields
            PopulateReadableFields(rec);

            _report.timeline.Add(rec);

            if (string.IsNullOrWhiteSpace(rec.playerName))
                rec.playerName = $"Unknown_{rec.clientId}";

            if (!_playerGroups.TryGetValue(rec.playerName, out var group))
            {
                group = new PlayerEventGroup { playerName = rec.playerName };
                _playerGroups[rec.playerName] = group;
                _report.perPlayer.Add(group);
            }

            group.events.Add(rec);

            // Push important events to Message Board live feed
            if (enableLiveAudit && pushLive)
                PushLiveLine(rec);
        }

        private void PopulateReadableFields(AuditEventRecord rec)
        {
            // Type name
            rec.typeName = rec.type switch
            {
                AuditEventType.SESSION_START => "Session Started",
                AuditEventType.SESSION_END => "Session Ended",
                AuditEventType.JOIN_ROOM => "Player Joined",
                AuditEventType.LEAVE_ROOM => "Player Left",
                AuditEventType.WHITEBOARD_DRAW_START => "Started Drawing on Whiteboard",
                AuditEventType.WHITEBOARD_CLEAR => "Cleared Whiteboard",
                AuditEventType.MESSAGE_BOARD_POST => "Posted Message on Board",
                AuditEventType.MUTE_SELF => "Muted Microphone",
                AuditEventType.UNMUTE_SELF => "Unmuted Microphone",
                AuditEventType.RECORDING_START => "Started Recording",
                AuditEventType.RECORDING_STOP => "Stopped Recording",
                AuditEventType.PDF_OPEN => "Opened PDF Document",
                AuditEventType.PDF_CLOSE => "Closed PDF Document",
                _ => rec.type.ToString()
            };

            // Readable timestamp
            if (DateTime.TryParse(rec.timestampIso, out DateTime timestamp))
            {
                rec.timestampReadable = timestamp.ToString("yyyy-MM-dd HH:mm:ss");
            }
            else
            {
                rec.timestampReadable = rec.timestampIso;
            }

            // Readable position
            if (rec.hasPosition)
            {
                rec.positionReadable = $"({rec.posX:F2}, {rec.posY:F2}, {rec.posZ:F2})";
            }
            else
            {
                rec.positionReadable = "No position";
            }

            // Description
            rec.description = BuildDescription(rec);
        }

        private string BuildDescription(AuditEventRecord rec)
        {
            string posInfo = rec.hasPosition ? $" at position {rec.positionReadable}" : "";
            
            return rec.type switch
            {
                AuditEventType.SESSION_START => $"Session '{rec.sessionId}' started in scene '{rec.scene}'",
                AuditEventType.SESSION_END => $"Session '{rec.sessionId}' ended",
                AuditEventType.JOIN_ROOM => $"{rec.playerName} joined the session{posInfo}",
                AuditEventType.LEAVE_ROOM => $"{rec.playerName} left the session{posInfo}",
                    AuditEventType.WHITEBOARD_DRAW_START => $"{rec.playerName} started drawing on {rec.target}{posInfo}",
                    AuditEventType.WHITEBOARD_CLEAR => $"{rec.playerName} cleared the {rec.target}{posInfo}",
                    AuditEventType.MESSAGE_BOARD_POST => $"{rec.playerName} posted a message on {rec.target}{posInfo}",
                    AuditEventType.MUTE_SELF => $"{rec.playerName} muted their microphone{posInfo}",
                    AuditEventType.UNMUTE_SELF => $"{rec.playerName} unmuted their microphone{posInfo}",
                    AuditEventType.RECORDING_START => $"{rec.playerName} started recording: {rec.target}{posInfo}",
                    AuditEventType.RECORDING_STOP => $"{rec.playerName} stopped recording: {rec.target}{posInfo}",
                    AuditEventType.PDF_OPEN => $"{rec.playerName} opened PDF: {rec.target}{posInfo}",
                    AuditEventType.PDF_CLOSE => $"{rec.playerName} closed PDF: {rec.target}{posInfo}",
                    _ => $"{rec.playerName} performed {rec.typeName} on {rec.target} in zone {rec.zone}{posInfo}"
                };
        }

        // ===== LIVE to message board =====

        private void PushLiveLine(AuditEventRecord rec)
        {
            if (!enableLiveAudit)
            {
                Debug.Log("[AUDIT] Live audit is disabled, skipping Message Board feed");
                return;
            }

            // Try to find MessageBoard if not assigned (only search once to avoid performance issues)
            if (messageBoard == null && !_messageBoardSearchAttempted)
            {
                _messageBoardSearchAttempted = true;
                messageBoard = FindFirstObjectByType<NetworkMessageBoard>();
                if (messageBoard != null)
                {
                    Debug.Log($"[Audit] Auto-found MessageBoard in scene: {messageBoard.gameObject.name}");
                }
                else
                {
                    Debug.LogWarning("[Audit] messageBoard reference is NULL and could not find MessageBoard in scene! Please assign Message Board UI GameObject in Inspector.");
                }
            }
            
            if (messageBoard == null)
            {
                Debug.LogWarning("[Audit] Cannot send audit message - MessageBoard not found");
                return;
            }
            
            if (!messageBoard.IsSpawned)
            {
                Debug.LogWarning($"[Audit] MessageBoard is not spawned yet (IsSpawned={messageBoard.IsSpawned}), skipping live feed message. Will retry next time.");
                return;
            }

            Debug.Log($"[AUDIT] Pushing live line to Message Board: {rec.type} | {rec.playerName}");

            string room = string.IsNullOrWhiteSpace(_report.sessionId) ? "?" : _report.sessionId;

            // Create clean, readable messages for important events only
            // Format similar to regular messages: <b>text</b> for bold, <br> for line breaks
            // Using simple formatting that matches SubmitTextLocal format
            string line = rec.type switch
            {
                AuditEventType.SESSION_START => $"<b>[AUDIT]</b> Session started",
                AuditEventType.SESSION_END   => $"<b>[AUDIT]</b> Session ended",
                    AuditEventType.JOIN_ROOM     => $"<b>[AUDIT]</b> <b>{rec.playerName}</b> joined",
                    AuditEventType.LEAVE_ROOM    => $"<b>[AUDIT]</b> <b>{rec.playerName}</b> left",
                    AuditEventType.WHITEBOARD_CLEAR => $"<b>[AUDIT]</b> <b>{(string.IsNullOrWhiteSpace(rec.playerName) ? "Someone" : rec.playerName)}</b> cleared whiteboard",
                    AuditEventType.RECORDING_START => $"<b>[AUDIT]</b> <b>{rec.playerName}</b> started recording",
                    AuditEventType.RECORDING_STOP => $"<b>[AUDIT]</b> <b>{rec.playerName}</b> stopped recording",
                    AuditEventType.PDF_OPEN => $"<b>[AUDIT]</b> <b>{rec.playerName}</b> opened PDF: {rec.target}",
                    AuditEventType.PDF_CLOSE => $"<b>[AUDIT]</b> <b>{rec.playerName}</b> closed PDF: {rec.target}",
                    _ => $"<b>[AUDIT]</b> {rec.typeName} | {rec.playerName}"
                };

            // Ensure line is not empty or whitespace
            if (string.IsNullOrWhiteSpace(line))
            {
                Debug.LogError($"[AUDIT] Generated line is empty or whitespace! Event type: {rec.type}");
                return;
            }

            Debug.Log($"[AUDIT] Sending to MessageBoard: '{line}' (length={line.Length})");
            Debug.Log($"[AUDIT] MessageBoard details: name={messageBoard.gameObject.name}, IsOwner={messageBoard.IsOwner}, OwnerClientId={messageBoard.NetworkObject?.OwnerClientId}, IsSpawned={messageBoard.IsSpawned}");
            
            try
            {
                messageBoard.SubmitSystemText(line);
                Debug.Log($"[AUDIT] ✅ Successfully called SubmitSystemText on MessageBoard with text: '{line}'");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[AUDIT] ❌ Error calling SubmitSystemText: {ex.Message}");
                Debug.LogError($"[AUDIT] Stack trace: {ex.StackTrace}");
            }
        }

        // ===== SAVE JSON =====

        private void SaveReportIfNeeded()
        {
            if (_saved)
            {
                Debug.Log("[AUDIT] Report already saved, skipping");
                return;
            }
            if (_report == null)
            {
                Debug.LogWarning("[AUDIT] Cannot save - report is null");
                return;
            }

            Debug.Log("[AUDIT] Saving report...");
            _report.endedAtIso = DateTime.UtcNow.ToString("o");

            // Populate human-readable fields for the report
            PopulateReportReadableFields();

            ulong ownerId = 0;
            if (NetworkManager.Singleton != null)
            {
                ownerId = NetworkManager.Singleton.CurrentSessionOwner;
                if (ownerId == 0) ownerId = NetworkManager.ServerClientId;
            }
            
            AddServerEvent(new AuditEventRecord
            {
                timestampIso = DateTime.UtcNow.ToString("o"),
                sessionId = _report.sessionId,
                clientId = ownerId,
                playerName = "HOST",
                type = AuditEventType.SESSION_END,
                scene = _sceneName,
                zone = "System",
                target = "AuditServer"
            }, pushLive:false); // Don't push to live feed during shutdown

            AuditFileWriter.SaveToDesktop(_report);
            _saved = true;
            Debug.Log("[AUDIT] Report save completed");
        }

        private void PopulateReportReadableFields()
        {
            if (_report == null) return;

            // Format start time
            if (DateTime.TryParse(_report.startedAtIso, out DateTime startTime))
            {
                _report.startedAtReadable = startTime.ToString("yyyy-MM-dd HH:mm:ss");
            }
            else
            {
                _report.startedAtReadable = _report.startedAtIso;
            }

            // Format end time
            if (DateTime.TryParse(_report.endedAtIso, out DateTime endTime))
            {
                _report.endedAtReadable = endTime.ToString("yyyy-MM-dd HH:mm:ss");
            }
            else
            {
                _report.endedAtReadable = _report.endedAtIso;
            }

            // Calculate duration
            if (DateTime.TryParse(_report.startedAtIso, out startTime) && 
                DateTime.TryParse(_report.endedAtIso, out endTime))
            {
                TimeSpan duration = endTime - startTime;
                if (duration.TotalSeconds < 60)
                {
                    _report.durationReadable = $"{duration.TotalSeconds:F1} seconds";
                }
                else if (duration.TotalMinutes < 60)
                {
                    _report.durationReadable = $"{duration.TotalMinutes:F1} minutes";
                }
                else
                {
                    _report.durationReadable = $"{duration.TotalHours:F1} hours";
                }
            }
            else
            {
                _report.durationReadable = "Unknown";
            }

            // Count events and players
            _report.totalEvents = _report.timeline.Count;
            _report.totalPlayers = _report.perPlayer.Count;

            // Generate summary
            _report.summary = GenerateSummary();
        }

        private string GenerateSummary()
        {
            if (_report == null) return "";

            var summary = new System.Text.StringBuilder();
            summary.AppendLine($"Session: {_report.sessionId}");
            summary.AppendLine($"Scene: {_report.scene}");
            summary.AppendLine($"Duration: {_report.durationReadable}");
            summary.AppendLine($"Total Events: {_report.totalEvents}");
            summary.AppendLine($"Total Players: {_report.totalPlayers}");
            summary.AppendLine();

            // Count event types
            var eventCounts = new Dictionary<AuditEventType, int>();
            foreach (var evt in _report.timeline)
            {
                if (!eventCounts.ContainsKey(evt.type))
                    eventCounts[evt.type] = 0;
                eventCounts[evt.type]++;
            }

            summary.AppendLine("Event Summary:");
            foreach (var kvp in eventCounts)
            {
                string typeName = kvp.Key switch
                {
                    AuditEventType.SESSION_START => "Session Started",
                    AuditEventType.SESSION_END => "Session Ended",
                    AuditEventType.JOIN_ROOM => "Player Joined",
                    AuditEventType.LEAVE_ROOM => "Player Left",
                    AuditEventType.WHITEBOARD_DRAW_START => "Whiteboard Draws",
                    AuditEventType.WHITEBOARD_CLEAR => "Whiteboard Clears",
                    AuditEventType.MESSAGE_BOARD_POST => "Message Board Posts",
                    AuditEventType.MUTE_SELF => "Microphone Muted",
                    AuditEventType.UNMUTE_SELF => "Microphone Unmuted",
                    _ => kvp.Key.ToString()
                };
                summary.AppendLine($"  - {typeName}: {kvp.Value}");
            }

            summary.AppendLine();
            summary.AppendLine("Players:");
            foreach (var playerGroup in _report.perPlayer)
            {
                summary.AppendLine($"  - {playerGroup.playerName}: {playerGroup.events.Count} events");
            }

            return summary.ToString();
        }

        private void UpdateSessionIdInAllEvents(string newSessionId)
        {
            if (_report == null || string.IsNullOrWhiteSpace(newSessionId)) return;

            Debug.Log($"[AUDIT] Updating session ID in all events to: {newSessionId}");

            // Update timeline events
            foreach (var evt in _report.timeline)
            {
                if (string.IsNullOrWhiteSpace(evt.sessionId))
                {
                    evt.sessionId = newSessionId;
                }
            }

            // Update per-player events
            foreach (var playerGroup in _report.perPlayer)
            {
                foreach (var evt in playerGroup.events)
                {
                    if (string.IsNullOrWhiteSpace(evt.sessionId))
                    {
                        evt.sessionId = newSessionId;
                    }
                }
            }
        }

        private string ResolveName(ulong clientId)
        {
            if (_clientIdToName.TryGetValue(clientId, out var name) && !string.IsNullOrWhiteSpace(name))
                return name;

            return $"Unknown_{clientId}";
        }

        private string SafeGetRoomCodeServer()
        {
            try { return XRINetworkGameManager.ConnectedRoomCode; }
            catch { return ""; }
        }
    }
}
