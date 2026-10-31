namespace SkyshardsQuestMarkers;

/// <summary>Expected failure with a user-facing message (no stack trace is printed).</summary>
internal sealed class PatcherException : Exception
{
    public PatcherException()
    {
    }

    public PatcherException(string message)
        : base(message)
    {
    }

    public PatcherException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Message followed by one bulleted line per detail.</summary>
    public static PatcherException WithDetails(string message, IEnumerable<string> details) =>
        new(message + string.Concat(details.Select(d => $"{Environment.NewLine}   - {d}")));
}
