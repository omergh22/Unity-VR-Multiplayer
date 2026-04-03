using System;
using XRMultiplayer.Audit.Models;

namespace XRMultiplayer.Audit.Models
{
    [Serializable]
    public class AuditEventRecord
    {
        // Technical fields (for parsing)
        public string timestampIso;
        public string sessionId;
        public ulong clientId;
        public string playerName;
        public AuditEventType type;
        public string scene;
        public string zone;
        public string target;
        public bool hasPosition;
        public float posX;
        public float posY;
        public float posZ;

        // Human-readable fields (for display)
        public string typeName;
        public string timestampReadable;
        public string positionReadable;
        public string description;
    }
}
