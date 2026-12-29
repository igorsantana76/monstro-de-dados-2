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
/// One worker may also carry a whole task (<see cref="Start"/>) while the main thread does something else.
/// </summary>
public sealed class Workers : IDisposable
{
    /// <summary>One thread (the main one), no worker is ever created. Safe for parallel tests to share.</summary>
    public static readonly Workers None = new(single: true);

    [ThreadStatic] private static bool t_inFor;
    /// <summary>The group whose task this worker is carrying.</summary>
    [ThreadStatic] private static Workers? t_carrying;

    /// <summary>Counts the main thread: 1 means no worker and all work runs in order.</summary>
    public int Threads { get; }

    private readonly bool _single;
    private readonly Thread[] _threads = [];
    private readonly SemaphoreSlim? _wake;
    private readonly ManualResetEventSlim? _done;
    private readonly int? _shuffleSeed;
    private readonly Action? _beforeSignal;
    private readonly Func<int>? _currentCore;
    private readonly Func<int, bool>? _pinCpu;
    private readonly int[]? _workerCpus;
    private readonly int[] _workerCores = [];
    private int[]? _order;
    private bool _useOrder;
    private IJob? _job;
    private int _count, _sliceSize, _slices, _nextSlice, _remaining;
    private Exception? _error;
    private readonly ManualResetEventSlim? _taskDone;
    private Action? _task;
    private Exception? _taskError;
    private bool _taskOpen;
    // The main thread helps the task while it waits for it: whether it does, a round that is waiting for it, and what wakes it.
    private volatile bool _mainHelps;
    private int _mainRound;
    private readonly SemaphoreSlim? _wakeMain;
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
    /// <param name="beforeSignal">For tests: runs between the last worker being counted out and its signal, where the system may hold it up.</param>
    public Workers(int threads, int? shuffleSeed = null, Func<int>? currentCore = null,
        Func<int, bool>? pinCpu = null, IReadOnlyList<int>? workerCpus = null, Action? beforeSignal = null)
    {
        if (threads < 1) throw new ArgumentOutOfRangeException(nameof(threads));
        if ((pinCpu is null) != (workerCpus is null))
            throw new ArgumentException("pinCpu and workerCpus go together");
        if (workerCpus is not null && workerCpus.Count != Math.Max(0, threads - 1))
            throw new ArgumentException("one CPU for each worker", nameof(workerCpus));
        Threads = threads;
        _shuffleSeed = shuffleSeed;
        _beforeSignal = beforeSignal;
        _currentCore = currentCore;
        _pinCpu = pinCpu;
        _workerCpus = workerCpus is null ? null : [.. workerCpus];
        _workerCores = new int[Math.Max(0, threads - 1)];
        Array.Fill(_workerCores, -1);
        if (threads == 1) return;

        _wake = new SemaphoreSlim(0);
        _done = new ManualResetEventSlim(false, 0);
        _taskDone = new ManualResetEventSlim(false, 0);
        _wakeMain = new SemaphoreSlim(0);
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
        bool carried = t_carrying == this;
        if (_taskOpen && !carried) throw new InvalidOperationException("Workers.For cannot run beside a task: join it first");
        if (count <= 0) return;

        // Inside a task the worker that carries it is the one that calls, and the others help, with the main one if it is waiting.
        int helpers = _threads.Length - (carried ? 1 : 0);
        bool withMain = carried && _mainHelps;
        if (_single || helpers <= 0 && !withMain)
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
        _remaining = withMain ? helpers + 1 : helpers;
        _done!.Reset();

        t_inFor = true;
        try
        {
            if (helpers > 0) _wake!.Release(helpers);
            if (withMain)
            {
                Volatile.Write(ref _mainRound, 1);
                _wakeMain!.Release();
            }
            Drain(job);

            // Always the signal and never only the count: the last worker counts itself out first and signals after, and a signal left
            // behind would end the wait of the next round too soon.
            Await(_done);

            if (Volatile.Read(ref _error) is { } error) ExceptionDispatchInfo.Capture(error).Throw();
        }
        finally
        {
            _job = null;
            _order = null;
            t_inFor = false;
        }
    }

    /// <summary>A very short spin, then real sleep: on the Switch a main thread that only spins can hold a worker back.</summary>
    private static void Await(ManualResetEventSlim signal)
    {
        var spin = new SpinWait();
        while (!signal.IsSet && spin.Count < 8) spin.SpinOnce();
        signal.Wait();
    }

    /// <summary>
    /// Hands a whole task to one worker and returns at once. Until <see cref="Join"/>, only the task may call <see cref="For"/>, which then
    /// runs on that worker and the ones left. Without workers the task runs right here.
    /// </summary>
    public void Start(Action task)
    {
        ArgumentNullException.ThrowIfNull(task);
        if (Volatile.Read(ref _disposed) != 0) throw new ObjectDisposedException(nameof(Workers));
        if (t_inFor || t_carrying is not null) throw new InvalidOperationException("Workers.Start cannot be called by a worker");
        if (_taskOpen) throw new InvalidOperationException("one task at a time: join the last one first");
        if (_threads.Length == 0) { task(); return; }
        _taskError = null;
        _taskDone!.Reset();
        _taskOpen = true;
        Volatile.Write(ref _task, task);
        _wake!.Release();
    }

    /// <summary>Waits for the task of <see cref="Start"/>, if there is one, taking slices of its loops meanwhile, and throws its error here.</summary>
    public void Join()
    {
        if (!_taskOpen || t_carrying == this) return;
        _mainHelps = true;
        Interlocked.MemoryBarrier(); // seen by the worker before the check below: either it wakes this thread at the end, or the end is seen here
        while (!_taskDone!.IsSet)
        {
            _wakeMain!.Wait();
            // Woken by a round or by the end of the task, perhaps of the last one. A round cannot end without this thread, so it is never lost.
            if (Interlocked.Exchange(ref _mainRound, 0) == 0) continue;
            t_inFor = true;
            try { TakeSlices(); }
            finally { t_inFor = false; }
        }
        _mainHelps = false;
        _taskOpen = false;
        if (_taskError is { } error) { _taskError = null; ExceptionDispatchInfo.Capture(error).Throw(); }
    }

    private void Carry(Action task)
    {
        t_carrying = this;
        try { task(); }
        catch (Exception error) { _taskError = error; }
        finally
        {
            t_carrying = null;
            _taskDone!.Set();
            Interlocked.MemoryBarrier();
            if (_mainHelps) _wakeMain!.Release();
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

    /// <summary>The part of a helper in a round; the last one to finish tells who called.</summary>
    private void TakeSlices()
    {
        try { Drain(_job!); }
        catch (Exception error) { Interlocked.CompareExchange(ref _error, error, null); }
        finally
        {
            if (Interlocked.Decrement(ref _remaining) == 0)
            {
                _beforeSignal?.Invoke();
                _done!.Set();
            }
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
            if (Volatile.Read(ref _task) is not null && Interlocked.Exchange(ref _task, null) is { } task) { Carry(task); continue; }
            t_inFor = true;
            try { TakeSlices(); }
            finally { t_inFor = false; }
        }
    }

    public void Dispose()
    {
        if (_single) return;
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        if (_taskOpen) _taskDone!.Wait();
        _stop = true;
        if (_threads.Length > 0)
        {
            try { _wake!.Release(_threads.Length); } catch (ObjectDisposedException) { }
            foreach (Thread thread in _threads) thread.Join();
        }
        _wake?.Dispose();
        _done?.Dispose();
        _taskDone?.Dispose();
        _wakeMain?.Dispose();
    }
}
