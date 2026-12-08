namespace VRCBoxerCoach.Core.VRChat;

/// <summary>
/// The user's ring in the boxing world, from <see cref="BoxingWorldReader"/>'s events: what the Status tab shows,
/// and what's saved at the start of a recording (DESIGN.md §9.4).
/// </summary>
public sealed class BoxingWorldState
{
    private readonly Dictionary<string, string> _values = [];

    /// <summary>The latest <c>ring</c>, <c>ringOwner</c> and <c>ringState</c>. Empty when the user isn't in a ring.</summary>
    public IReadOnlyDictionary<string, string> Values => _values;

    public void Apply(RingEvent ringEvent)
    {
        if (ringEvent.Name == BoxingWorldReader.MatchEndName) return;

        // A new ring (or none) makes the old ring's values meaningless.
        if (ringEvent.Name == BoxingWorldReader.RingName) _values.Clear();
        if (ringEvent.Value.Length > 0) _values[ringEvent.Name] = ringEvent.Value;
    }

    public void Clear() => _values.Clear();

    /// <summary>For example "ring 1, blue corner", or null when the user isn't in a ring.</summary>
    public string? Description
    {
        get
        {
            if (!_values.TryGetValue(BoxingWorldReader.RingName, out string? ring)) return null;

            string[] parts = ring.Split(' ');
            if (parts.Length != 2) return null;

            string text = $"ring {parts[0]}, {parts[1]} corner";
            if (_values.GetValueOrDefault(BoxingWorldReader.RingOwnerName) == "true") text += ", ring owner";
            return text;
        }
    }
}
