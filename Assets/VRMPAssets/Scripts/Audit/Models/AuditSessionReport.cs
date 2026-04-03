using System;
using System.Collections.Generic;

namespace XRMultiplayer.Audit.Models
{
    [Serializable]
    public class PlayerEventGroup
    {
        public string playerName;
        public List<AuditEventRecord> events = new();
    }

    [Serializable]
    public class AuditSessionReport
    {
        // Technical fields
        public string sessionId;
        public string startedAtIso;
        public string endedAtIso;
        public string scene;

        // Human-readable fields
        public string startedAtReadable;
        public string endedAtReadable;
        public string durationReadable;
        public int totalEvents;
        public int totalPlayers;
        public string summary;

        public List<AuditEventRecord> timeline = new();
        public List<PlayerEventGroup> perPlayer = new();
    }
}
