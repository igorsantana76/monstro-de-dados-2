using System.Runtime.ExceptionServices;

namespace Game.Core;

/// <summary>A piece of work split into slices by <see cref="Workers.For"/>.</summary>
public interface IJob
{
    void Run(int from, int to);
}

/// <summary>
/// A small group of worker threads owned by the game. The main thread also takes slices. Workers are created once and
/// sleep between calls; <see cref="None"/> runs everything in order on the calling thread and is safe to share.
/// </summary>
public sealed class Workers : IDisposable
{
    /// <summary>One thread (the main one), no worker is ever created. Safe for parallel tests to share.</summary>
    public static readonly Workers None = new(single: true);

    [ThreadStatic] private static bool t_inFor;

    /// <summary>Counts the main thread: 1 means no worker and all work runs in order.</summary>
    public int Threads { get; }

    private readonly bool _single;
    private readonly Thread[] _threads = [];
    private readonly SemaphoreSlim? _wake;
    private readonly ManualResetEventSlim? _done;
    private readonly int? _shuffleSeed;
    private readonly Func<int>? _currentCore;
    private readonly Func<int, bool>? _pinCpu;
    private readonly int[]? _workerCpus;
    private readonly int[] _workerCores = [];
    private int[]? _order;
    private bool _useOrder;
    private IJob? _job;
    private int _count, _sliceSize, _slices, _nextSlice, _remaining;
    private Exception? _error;
    private volatile bool _stop;
    private int _disposed;

    private Workers(bool single)
    {
        _single = true;
        Threads = 1;
    }

    /// <param name="threads">Total threads, counting the main one.</param>
    /// <param name="shuffleSeed">For tests: when set, slices are handed out in a shuffled order.</param>
    /// <param name="currentCore">Optional probe of the CPU core a worker runs on (Switch diagnostics).</param>
    /// <param name="pinCpu">Pins the calling worker to a logical CPU; null leaves the system in charge.</param>
    /// <param name="workerCpus">One logical CPU for each worker, in worker order (the main one is not here).</param>
    public Workers(int threads, int? shuffleSeed = null, Func<int>? currentCore = null,
        Func<int, bool>? pinCpu = null, IReadOnlyList<int>? workerCpus = null)
    {
        if (threads < 1) throw new ArgumentOutOfRangeException(nameof(threads));
        if ((pinCpu is null) != (workerCpus is null))
            throw new ArgumentException("pinCpu and workerCpus go together");
        if (workerCpus is not null && workerCpus.Count != Math.Max(0, threads - 1))
            throw new ArgumentException("one CPU for each worker", nameof(workerCpus));
        Threads = threads;
        _shuffleSeed = shuffleSeed;
        _currentCore = currentCore;
        _pinCpu = pinCpu;
        _workerCpus = workerCpus is null ? null : [.. workerCpus];
        _workerCores = new int[Math.Max(0, threads - 1)];
        Array.Fill(_workerCores, -1);
        if (threads == 1) return;

        _wake = new SemaphoreSlim(0);
        _done = new ManualResetEventSlim(false, 0);
        _threads = new Thread[threads - 1];
        for (int i = 0; i < _threads.Length; i++)
        {
            int index = i;
            var thread = new Thread(() => WorkerLoop(index)) { IsBackground = true, Name = $"worker {i + 1}" };
            _threads[i] = thread;
            thread.Start();
        }
    }

    /// <summary>Core seen by each worker on its first wake, or -1 where the platform does not tell.</summary>
    public int[] GetWorkerCores() => [.. _workerCores];

    /// <summary>Automatic total threads on a PC: logical cores minus one, from 1 to 4.</summary>
    public static int Automatic(int logicalCores) => Math.Clamp(logicalCores - 1, 1, 4);

    /// <summary>Runs job in slices of at most slice items. All slices finish before returning.</summary>
    public void For(int count, int slice, IJob job)
    {
        if (Volatile.Read(ref _disposed) != 0) throw new ObjectDisposedException(nameof(Workers));
        if (t_inFor) throw new InvalidOperationException("Workers.For cannot be called inside another For");
        if (count <= 0) return;

        if (Threads <= 1 || _single)
        {
            t_inFor = true;
            try { job.Run(0, count); }
            finally { t_inFor = false; }
            return;
        }

        slice = Math.Max(1, slice);
        _job = job;
        _count = count;
        _sliceSize = slice;
        _slices = (count + slice - 1) / slice;
        _nextSlice = -1;
        _error = null;
        (_order, _useOrder) = PrepareOrder(_slices);
        _remaining = _threads.Length;
        _done!.Reset();

        t_inFor = true;
        try
        {
            _wake!.Release(_threads.Length);
            Drain(job);

            var spin = new SpinWait();
            while (Volatile.Read(ref _remaining) > 0 && spin.Count < 8) spin.SpinOnce();
            if (Volatile.Read(ref _remaining) > 0) _done.Wait();

            if (Volatile.Read(ref _error) is { } error) ExceptionDispatchInfo.Capture(error).Throw();
        }
        finally
        {
            _job = null;
            _order = null;
            t_inFor = false;
        }
    }

    private (int[]? Order, bool Use) PrepareOrder(int slices)
    {
        if (_shuffleSeed is not int seed) return (null, false);
        if (_order is null || _order.Length < slices) _order = new int[slices];
        for (int i = 0; i < slices; i++) _order[i] = i;
        var random = new Random(seed ^ (slices * 7919));
        for (int i = slices - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (_order[i], _order[j]) = (_order[j], _order[i]);
        }
        return (_order, true);
    }

    private void Drain(IJob job)
    {
        while (true)
        {
            int at = Interlocked.Increment(ref _nextSlice);
            if (at >= _slices) return;
            int sliceIndex = _useOrder && _order is { } order ? order[at] : at;
            int from = sliceIndex * _sliceSize;
            int to = Math.Min(_count, from + _sliceSize);
            try { job.Run(from, to); }
            catch (Exception error) { Interlocked.CompareExchange(ref _error, error, null); }
        }
    }

    private void WorkerLoop(int index)
    {
        if (_pinCpu is not null && _workerCpus is not null)
        {
            try { _pinCpu(_workerCpus[index]); }
            catch (Exception) { /* a refused pin only leaves the system in charge */ }
        }
        while (true)
        {
            _wake!.Wait();
            if (_stop) return;
            if (_currentCore is not null && Volatile.Read(ref _workerCores[index]) < 0)
            {
                try
                {
                    int core = _currentCore();
                    if (core >= 0) Volatile.Write(ref _workerCores[index], core);
                }
                catch (Exception) { }
            }
            t_inFor = true;
            try
            {
                Drain(_job!);
            }
            catch (Exception error)
            {
                Interlocked.CompareExchange(ref _error, error, null);
            }
            finally
            {
                t_inFor = false;
                if (Interlocked.Decrement(ref _remaining) == 0) _done!.Set();
            }
        }
    }

    public void Dispose()
    {
        if (_single) return;
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _stop = true;
        if (_threads.Length > 0)
        {
            try { _wake!.Release(_threads.Length); } catch (ObjectDisposedException) { }
            foreach (Thread thread in _threads) thread.Join();
        }
        _wake?.Dispose();
        _done?.Dispose();
    }
}
