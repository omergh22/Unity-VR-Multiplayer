namespace XRMultiplayer.Audit.Models
{
    public enum AuditEventType
    {
        SESSION_START,
        SESSION_END,

        JOIN_ROOM,
        LEAVE_ROOM,

        WHITEBOARD_DRAW_START,
        WHITEBOARD_CLEAR,

        MESSAGE_BOARD_POST,
        MUTE_SELF,
        UNMUTE_SELF,
        
        RECORDING_START,
        RECORDING_STOP,
        
        PDF_OPEN,
        PDF_CLOSE
    }
}
