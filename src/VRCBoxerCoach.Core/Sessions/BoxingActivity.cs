namespace VRCBoxerCoach.Core.Sessions;

/// <summary>
/// Tells boxing from other movement by how often a hand gets fast (DESIGN.md §9.1, D39):
/// boxing means a controller went faster than 3 m/s at least 10 times within 20 seconds.
/// Feed it about 10 times a second. It doesn't allocate memory.
/// </summary>
public sealed class BoxingActivity
{
    /// <summary>Real-world metres per second. Walking and waving rarely get this fast this often.</summary>
    public const float FastHandSpeed = 3f;

    public const int FastMovesNeeded = 10;

    public const double WindowSeconds = 20;

    // When the last few fast moves started, oldest at _next once the ring is full.
    private readonly double[] _fastMoves = new double[FastMovesNeeded];
    private int _count;
    private int _next;
    private bool _wasFast;

    /// <summary>True while the rule holds.</summary>
    public bool IsBoxing { get; private set; }

    /// <summary>The last time the rule held, on the caller's clock, or null if it hasn't yet.</summary>
    public double? LastBoxingSeconds { get; private set; }

    /// <param name="seconds">Any steady clock, in seconds.</param>
    /// <param name="handSpeed">The faster controller's speed, in metres per second.</param>
    public void Add(double seconds, float handSpeed)
    {
        // A fast move starts when the speed goes over the line, so one long fast swing counts once.
        bool fast = handSpeed >= FastHandSpeed;
        if (fast && !_wasFast)
        {
            _fastMoves[_next] = seconds;
            _next = (_next + 1) % FastMovesNeeded;
            if (_count < FastMovesNeeded) _count++;
        }
        _wasFast = fast;

        IsBoxing = _count == FastMovesNeeded && seconds - _fastMoves[_next] <= WindowSeconds;
        if (IsBoxing) LastBoxingSeconds = seconds;
    }

    public void Clear()
    {
        _count = 0;
        _next = 0;
        _wasFast = false;
        IsBoxing = false;
        LastBoxingSeconds = null;
    }
}
