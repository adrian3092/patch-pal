using System.Text.Json.Serialization;

namespace PatchPal.Core.History;

/// <summary>One applied (or attempted) upgrade, persisted for the History page.</summary>
public sealed record HistoryEntry(
    DateTimeOffset Timestamp,
    string Name,
    string PackageId,
    string Source,
    string FromVersion,
    string ToVersion,
    bool Success,
    string Message,
    string Log)
{
    /// <summary>Downloaded, but Windows holds the update until the app closes. Not a success yet.</summary>
    public bool Waiting { get; init; }

    /// <summary>Succeeded, but whether Windows is holding the update couldn't be checked; the message says what to do.</summary>
    public bool MayBeHeld { get; init; }

    /// <summary>Whether the History page should show the message and log without being asked.</summary>
    [JsonIgnore]
    public bool HasDetails => !Success || Waiting || MayBeHeld;
}
