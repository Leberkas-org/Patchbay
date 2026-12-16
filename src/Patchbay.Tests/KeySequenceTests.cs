using Xunit;

namespace Patchbay.Tests;

public sealed class KeySequenceTests
{
    [Fact]
    public void Counts_up_from_zero()
    {
        var keys = new KeySequence<ushort>();

        Assert.Equal([0, 1, 2], new[] { keys.Next(), keys.Next(), keys.Next() });
    }

    [Fact]
    public void A_16_bit_sequence_wraps_after_65535_and_skips_pending_keys()
    {
        var keys = new KeySequence<ushort>(first: 65535);
        var pending = new HashSet<ushort> { 0 };

        Assert.Equal(65535, keys.Next(pending.Contains));
        Assert.Equal(1, keys.Next(pending.Contains));
    }

    [Fact]
    public void A_32_bit_sequence_wraps_at_a_protocol_defined_maximum()
    {
        var keys = new KeySequence<uint>(max: 3, first: 3);

        Assert.Equal(3u, keys.Next());
        Assert.Equal(0u, keys.Next());
    }

    [Fact]
    public void Fails_when_every_key_is_pending()
    {
        var keys = new KeySequence<byte>(max: 3);

        Assert.Throws<InvalidOperationException>(() => keys.Next(_ => true));
    }

    [Fact]
    public void Hands_out_each_key_once_across_threads()
    {
        var keys = new KeySequence<uint>();
        var seen = new System.Collections.Concurrent.ConcurrentBag<uint>();

        Parallel.For(0, 10_000, _ => seen.Add(keys.Next()));

        Assert.Equal(10_000, seen.Distinct().Count());
    }
}
