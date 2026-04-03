using Unity.Netcode;
using Unity.Collections;
using Unity.Mathematics;
using XRMultiplayer.Audit.Models;

namespace XRMultiplayer.Audit.Core
{
    public struct AuditEventPayload : INetworkSerializable
    {
        public AuditEventType type;

        public FixedString128Bytes sessionId;
        public FixedString128Bytes playerName;

        public FixedString128Bytes scene;
        public FixedString128Bytes zone;
        public FixedString128Bytes target;

        public bool hasPosition;
        public float posX;
        public float posY;
        public float posZ;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref type);

            serializer.SerializeValue(ref sessionId);
            serializer.SerializeValue(ref playerName);

            serializer.SerializeValue(ref scene);
            serializer.SerializeValue(ref zone);
            serializer.SerializeValue(ref target);

            serializer.SerializeValue(ref hasPosition);
            serializer.SerializeValue(ref posX);
            serializer.SerializeValue(ref posY);
            serializer.SerializeValue(ref posZ);
        }
    }
}
