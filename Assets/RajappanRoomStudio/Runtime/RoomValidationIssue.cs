namespace RajappanRoomStudio
{
    /// <summary>
    /// Severity level for room data validation findings.
    /// </summary>
    public enum RoomValidationSeverity
    {
        Info = 0,
        Warning = 1,
        Error = 2
    }

    /// <summary>
    /// Lightweight immutable finding produced by <see cref="RoomDefinitionValidator"/>.
    /// </summary>
    public readonly struct RoomValidationIssue
    {
        public RoomValidationSeverity Severity { get; }
        public string Field { get; }
        public string Message { get; }

        public RoomValidationIssue(RoomValidationSeverity severity, string field, string message)
        {
            Severity = severity;
            Field = field;
            Message = message;
        }

        public override string ToString()
        {
            return $"[{Severity}] {Field}: {Message}";
        }
    }
}
