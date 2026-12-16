using System.Threading.Channels;

namespace Patchbay.Tests.Support;

public static class TestExtensions
{
    /// <summary>Upper bound for anything a test waits for; reaching it means the test failed, not that it was slow.</summary>
    public static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    public static Task<T> Soon<T>(this Task<T> task) => task.WaitAsync(Patience);

    public static Task Soon(this Task task) => task.WaitAsync(Patience);

    public static Task<T> Soon<T>(this ValueTask<T> task) => task.AsTask().WaitAsync(Patience);

    /// <summary>Reads state changes until <paramref name="state"/> shows up and returns everything read.</summary>
    public static async Task<List<ConnectionState>> ReadUntilAsync(this ChannelReader<ConnectionState> changes, ConnectionState state)
    {
        var seen = new List<ConnectionState>();
        while (true)
        {
            var next = await changes.ReadAsync().Soon();
            seen.Add(next);
            if (next == state)
            {
                return seen;
            }
        }
    }

    /// <summary>Polls <paramref name="condition"/> until it holds; fails after <see cref="Patience"/>.</summary>
    public static async Task WaitUntil(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + Patience;
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException("The condition did not hold in time.");
            }

            await Task.Delay(5);
        }
    }

    public static async Task<List<T>> ReadAllToListAsync<T>(this ChannelReader<T> reader)
    {
        var all = new List<T>();
        await foreach (var item in reader.ReadAllAsync())
        {
            all.Add(item);
        }

        return all;
    }
}
