using System.Collections.Concurrent;
using Game.Core;

namespace Game.Core.Tests;

public sealed class WorkersTests
{
    private sealed class CollectJob(int[] seen, int expectedThread = 0) : IJob
    {
        public void Run(int from, int to)
        {
            if (expectedThread != 0 && Environment.CurrentManagedThreadId != expectedThread)
                throw new InvalidOperationException("ran on the wrong thread");
            for (int i = from; i < to; i++) seen[i]++;
        }
    }

    private sealed class SumJob(long[] values, long[] result) : IJob
    {
        public void Run(int from, int to)
        {
            for (int i = from; i < to; i++) result[i] = values[i] * 3 + 1;
        }
    }

    [Fact]
    public void NoneRunsEverythingInOrderOnTheCallingThread()
    {
        int[] seen = new int[17];
        Workers.None.For(seen.Length, 4, new CollectJob(seen, Environment.CurrentManagedThreadId));
        Assert.All(seen, v => Assert.Equal(1, v));
    }

    [Theory]
    [InlineData(1, 4)]
    [InlineData(2, 1)]
    [InlineData(4, 8)]
    [InlineData(8, 2)]
    public void EveryItemIsVisitedExactlyOnce(int threads, int slice)
    {
        using var workers = new Workers(threads);
        int[] seen = new int[513];
        workers.For(seen.Length, slice, new CollectJob(seen));
        Assert.All(seen, v => Assert.Equal(1, v));
    }

    [Fact]
    public void ParallelWorkMatchesSequentialWork()
    {
        long[] values = [.. Enumerable.Range(0, 1000).Select(i => (long)i * 17 - 5)];
        long[] expected = new long[values.Length];
        new SumJob(values, expected).Run(0, values.Length);
        foreach (int threads in new[] { 2, 3, 4, 8 })
        {
            using var workers = new Workers(threads, shuffleSeed: threads);
            long[] actual = new long[values.Length];
            workers.For(values.Length, 64, new SumJob(values, actual));
            Assert.Equal(expected, actual);
        }
    }

    [Fact]
    public void MoreWorkersThanSlicesAndZeroItemsAreSafe()
    {
        using var workers = new Workers(8);
        int[] seen = new int[3];
        workers.For(seen.Length, 64, new CollectJob(seen));
        Assert.All(seen, v => Assert.Equal(1, v));
        workers.For(0, 64, new CollectJob([]));
        workers.For(-5, 64, new CollectJob([]));
    }

    [Fact]
    public void NestedForThrows()
    {
        using var workers = new Workers(4);
        Assert.Throws<InvalidOperationException>(() =>
            workers.For(10, 2, new NestedJob(workers)));
        Assert.Throws<InvalidOperationException>(() =>
            Workers.None.For(10, 2, new NestedJob(Workers.None)));
    }

    private sealed class NestedJob(Workers workers) : IJob
    {
        public void Run(int from, int to) => workers.For(4, 1, new CollectJob(new int[4]));
    }

    [Fact]
    public void FirstErrorIsThrownAfterEverySliceRuns()
    {
        using var workers = new Workers(4);
        int calls = 0;
        var job = new FailingJob(() => Interlocked.Increment(ref calls));
        var error = Assert.Throws<InvalidOperationException>(() => workers.For(100, 10, job));
        Assert.Equal("slice error", error.Message);
        Assert.Equal(10, Volatile.Read(ref calls));

        // The group stays usable after an error.
        int[] seen = new int[40];
        workers.For(seen.Length, 8, new CollectJob(seen));
        Assert.All(seen, v => Assert.Equal(1, v));
    }

    private sealed class FailingJob(Action called) : IJob
    {
        public void Run(int from, int to)
        {
            called();
            if (from == 20) throw new InvalidOperationException("slice error");
        }
    }

    [Fact]
    public void DisposeCanBeCalledTwiceAndRejectsNewWork()
    {
        var workers = new Workers(3);
        workers.Dispose();
        workers.Dispose();
        Assert.Throws<ObjectDisposedException>(() => workers.For(10, 2, new CollectJob(new int[10])));
    }

    [Fact]
    public void EachWorkerIsPinnedOnceOnItsOwnThread()
    {
        int main = Environment.CurrentManagedThreadId;
        var pinned = new ConcurrentDictionary<int, int>();
        using var workers = new Workers(4, pinCpu: cpu =>
        {
            Assert.NotEqual(main, Environment.CurrentManagedThreadId);
            pinned.TryAdd(cpu, Environment.CurrentManagedThreadId);
            return true;
        }, workerCpus: [2, 4, 6]);
        int[] seen = new int[40];
        workers.For(seen.Length, 8, new CollectJob(seen));
        Assert.Equal([2, 4, 6], [.. pinned.Keys.Order()]);
        Assert.Equal(3, pinned.Values.Distinct().Count());
        Assert.All(seen, v => Assert.Equal(1, v));
    }

    [Fact]
    public void PinFailureOrExceptionDoesNotStopWork()
    {
        using var workers = new Workers(3, pinCpu: cpu =>
            cpu == 2 ? throw new InvalidOperationException("no") : false, workerCpus: [2, 4]);
        int[] seen = new int[20];
        workers.For(seen.Length, 5, new CollectJob(seen));
        Assert.All(seen, v => Assert.Equal(1, v));
    }

    [Fact]
    public void PinAndCpuListMustMatch()
    {
        Assert.Throws<ArgumentException>(() => new Workers(3, pinCpu: _ => true));
        Assert.Throws<ArgumentException>(() => new Workers(3, pinCpu: _ => true, workerCpus: [1]));
        Assert.Throws<ArgumentException>(() => new Workers(3, workerCpus: [1, 2]));
    }

    [Fact]
    public void AutomaticUsesCoresMinusOneFromOneToFour()
    {
        Assert.Equal(1, Workers.Automatic(1));
        Assert.Equal(1, Workers.Automatic(2));
        Assert.Equal(2, Workers.Automatic(3));
        Assert.Equal(3, Workers.Automatic(4));
        Assert.Equal(4, Workers.Automatic(8));
        Assert.Equal(4, Workers.Automatic(64));
    }
}
