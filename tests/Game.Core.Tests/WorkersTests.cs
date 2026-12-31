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
        // A worker pins itself as its thread starts. Each one waits here for the others, or two quick ones could do all the work before the third exists.
        using var all = new CountdownEvent(3);
        using var workers = new Workers(4, pinCpu: cpu =>
        {
            Assert.NotEqual(main, Environment.CurrentManagedThreadId);
            pinned.TryAdd(cpu, Environment.CurrentManagedThreadId);
            all.Signal();
            all.Wait(TimeSpan.FromSeconds(30));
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

    /// <summary>
    /// The last worker used to count itself out first and give the signal after; when it was held up between the two, that signal ended the
    /// wait of the next round, which then returned with slices still running.
    /// </summary>
    [Fact]
    public void RoundsInARowNeverReturnEarly()
    {
        using var workers = new Workers(3, beforeSignal: () => Thread.Sleep(1));
        int[] seen = new int[12];
        var job = new SlowJob(seen);
        for (int round = 1; round <= 150; round++)
        {
            workers.For(seen.Length, 1, job);
            for (int i = 0; i < seen.Length; i++) Assert.Equal(round, Volatile.Read(ref seen[i]));
        }
    }

    private sealed class SlowJob(int[] seen) : IJob
    {
        public void Run(int from, int to)
        {
            Thread.SpinWait(20_000);
            Interlocked.Increment(ref seen[from]);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(8)]
    public void ATaskRunsBesideTheCallerAndSharesItsLoops(int threads)
    {
        using var workers = new Workers(threads);
        int[] seen = new int[301];
        int caller = Environment.CurrentManagedThreadId, ran = 0;
        for (int round = 1; round <= 300; round++)
        {
            workers.Start(() =>
            {
                ran = Environment.CurrentManagedThreadId;
                for (int i = 0; i < 3; i++) workers.For(seen.Length, 7, new CollectJob(seen));
            });
            workers.Join();
            workers.Join(); // nothing to wait for
            Assert.Equal(threads == 1, ran == caller);
            workers.For(seen.Length, 7, new CollectJob(seen));
            Assert.All(seen, v => Assert.Equal(round * 4, v));
        }
    }

    /// <summary>Whoever waits for a task takes part in its loops, from whatever moment it begins to wait.</summary>
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(6)]
    public void TheCallerHelpsTheTaskItWaitsFor(int threads)
    {
        using var workers = new Workers(threads, shuffleSeed: threads);
        int[] seen = new int[24];
        int caller = Environment.CurrentManagedThreadId, helped = 0;
        var job = new NotingJob(seen, () => { if (Environment.CurrentManagedThreadId == caller) Interlocked.Increment(ref helped); });
        for (int round = 1; round <= 2000; round++)
        {
            workers.Start(() =>
            {
                for (int i = 0; i < 3; i++) workers.For(seen.Length, 1, job);
            });
            Thread.SpinWait(round % 50 * 40);
            workers.Join();
            for (int i = 0; i < seen.Length; i++) Assert.Equal(round * 3, seen[i]);
        }
        Assert.True(helped > 0);
    }

    private sealed class NotingJob(int[] seen, Action called) : IJob
    {
        public void Run(int from, int to)
        {
            called();
            Thread.SpinWait(200);
            for (int i = from; i < to; i++) seen[i]++;
        }
    }

    [Fact]
    public void OnlyTheTaskUsesTheWorkersUntilItIsJoined()
    {
        using var workers = new Workers(3);
        using var go = new ManualResetEventSlim();
        workers.Start(go.Wait);
        Assert.Throws<InvalidOperationException>(() => workers.For(10, 2, new CollectJob(new int[10])));
        Assert.Throws<InvalidOperationException>(() => workers.Start(() => { }));
        go.Set();
        workers.Join();
        workers.For(10, 2, new CollectJob(new int[10]));
    }

    [Fact]
    public void AnErrorInATaskIsThrownByJoinOnce()
    {
        using var workers = new Workers(3);
        workers.Start(() => throw new InvalidOperationException("task error"));
        Assert.Equal("task error", Assert.Throws<InvalidOperationException>(workers.Join).Message);
        workers.Join();
        workers.Start(() => workers.For(100, 10, new FailingJob(() => { })));
        Assert.Equal("slice error", Assert.Throws<InvalidOperationException>(workers.Join).Message);
    }

    [Fact]
    public void DisposeWaitsForTheOpenTask()
    {
        var workers = new Workers(3);
        bool ended = false;
        workers.Start(() => { Thread.Sleep(30); ended = true; });
        workers.Dispose();
        Assert.True(ended);
    }
}
