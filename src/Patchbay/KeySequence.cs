using System.Numerics;

namespace Patchbay;

/// <summary>
/// Hands out correlation keys for protocols that number their own requests (Modbus transaction IDs, sequence bytes):
/// counts up from <c>first</c>, wraps to zero after the maximum and skips keys that are still pending. Thread-safe.
/// </summary>
/// <typeparam name="TKey">An integer key type, for example <see cref="ushort"/> or <see cref="uint"/>.</typeparam>
public sealed class KeySequence<TKey> where TKey : struct, IBinaryInteger<TKey>, IMinMaxValue<TKey>
{
    private readonly Lock _lock = new();
    private readonly TKey _max;
    private TKey _next;

    /// <summary>Creates a sequence.</summary>
    /// <param name="max">The largest key before wrapping to zero; <typeparamref name="TKey"/>'s maximum by default.</param>
    /// <param name="first">The first key handed out; zero by default.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="max"/> is negative, or <paramref name="first"/> is outside 0 to <paramref name="max"/>.</exception>
    public KeySequence(TKey? max = null, TKey? first = null)
    {
        _max = max ?? TKey.MaxValue;
        _next = first ?? TKey.Zero;
        if (_max < TKey.Zero)
            throw new ArgumentOutOfRangeException(nameof(max), _max, "Must not be negative.");
        if (_next < TKey.Zero || _next > _max)
            throw new ArgumentOutOfRangeException(nameof(first), _next, "Must be between 0 and max.");
    }

    /// <summary>Returns the next key for which <paramref name="isPending"/> is <c>false</c>.</summary>
    /// <param name="isPending">Tells whether a key is still in use, for example <see cref="RequestTracker{TKey,TRequest,TEvent}.IsPending"/>.</param>
    /// <exception cref="InvalidOperationException">Every key is pending.</exception>
    public TKey Next(Func<TKey, bool>? isPending = null)
    {
        lock (_lock)
        {
            var start = _next;
            do
            {
                var candidate = _next;
                _next = candidate == _max ? TKey.Zero : candidate + TKey.One;
                if (isPending is null || !isPending(candidate))
                {
                    return candidate;
                }
            } while (_next != start);

            throw new InvalidOperationException("Every key is pending.");
        }
    }
}
