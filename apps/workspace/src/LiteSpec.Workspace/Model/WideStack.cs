using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.ExceptionServices;

namespace LiteSpec.Cli.Model;

/// <summary>
///     Runs model work on threads with an explicit stack size. The readers and checks walk syntax trees, and the
///     compiler's walkers stop with an insufficient-stack failure when a thread's stack runs low. Thread-pool threads
///     take the platform's default size, which is small on musl and in native builds, so the CLI never relies on it.
///     The work runs on a fixed pool of persistent worker threads that carries the wide stack, created once at
///     <see cref="Environment.ProcessorCount" /> threads instead of per call, so concurrent callers cannot multiply
///     the operating-system thread count. A caller that is already on a pool worker runs its items itself, and pool
///     workers never wait for queued work, so the queue always drains and nested calls cannot deadlock.
/// </summary>
/// <follows>litespec/core/model#mark-every-check-with-its-level</follows>
static class WideStack
{
    /// <summary>The stack size of every pool worker thread: 16 MiB, far above what the deepest walk needs.</summary>
    const int StackSize = 16 * 1024 * 1024;

    /// <summary>The work waiting for a pool worker, in the order it was queued.</summary>
    static readonly ConcurrentQueue<Action> WorkQueue = new();

    /// <summary>Counts the queued work items, so a worker wakes as soon as work lands.</summary>
    static readonly SemaphoreSlim WorkSignal = new(0);

    /// <summary>The persistent pool workers, created once with the wide stack and kept for the life of the process.</summary>
    static readonly Thread[] Workers = CreateWorkers();

    /// <summary>True on a pool worker thread, whose stack already has the wide size.</summary>
    [ThreadStatic]
    static bool isWideThread;

    /// <summary>
    ///     Starts work and returns a handle that yields its result. On a pool worker the work runs at once on that
    ///     worker; anywhere else it runs on a free pool worker while the caller carries on.
    /// </summary>
    /// <typeparam name="T">The result type.</typeparam>
    /// <param name="work">The work to run.</param>
    /// <returns>A function that waits for the work and returns its result, rethrowing its failure.</returns>
    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "The failure is captured on the worker thread and rethrown unchanged on the thread that waits for it.")]
    public static Func<T> Start<T>(Func<T> work)
    {
        if (isWideThread)
        {
            T inlineResult = default!;
            ExceptionDispatchInfo? inlineFailure = null;
            try
            {
                inlineResult = work();
            }
            catch (Exception exception)
            {
                inlineFailure = ExceptionDispatchInfo.Capture(exception);
            }

            return () =>
            {
                inlineFailure?.Throw();
                return inlineResult;
            };
        }

        T result = default!;
        ExceptionDispatchInfo? failure = null;
        var done = new ManualResetEventSlim(false);
        Enqueue(() =>
        {
            try
            {
                result = work();
            }
            catch (Exception exception)
            {
                failure = ExceptionDispatchInfo.Capture(exception);
            }
            finally
            {
                done.Set();
            }
        });

        return () =>
        {
            done.Wait();
            failure?.Throw();
            return result;
        };
    }

    /// <summary>
    ///     Runs one action per index, each index taken by the next free participant. A caller on a pool worker runs
    ///     the items itself; any other caller queues helper loops for the pool and waits for them. The pool workers
    ///     never wait for queued work, so every queued helper eventually runs and even a fully busy pool makes
    ///     progress for every caller.
    /// </summary>
    /// <param name="count">The number of indexes, from 0.</param>
    /// <param name="action">The action to run for each index.</param>
    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "The failure is captured on the worker thread and rethrown unchanged on the thread that waits for it.")]
    public static void ForEach(int count, Action<int> action)
    {
        if (count <= 0)
        {
            return;
        }

        var next = -1;
        ExceptionDispatchInfo? failure = null;

        if (isWideThread)
        {
            RunIndexes(count, action, ref next, ref failure);
            failure?.Throw();
            return;
        }

        var helpers = Math.Max(1, Math.Min(Environment.ProcessorCount, count) - 1);
        using var finished = new CountdownEvent(helpers);
        for (var helper = 0; helper < helpers; helper++)
        {
            Enqueue(() =>
            {
                try
                {
                    RunIndexes(count, action, ref next, ref failure);
                }
                finally
                {
                    finished.Signal();
                }
            });
        }

        finished.Wait();
        failure?.Throw();
    }

    /// <summary>Creates and starts one persistent worker per processor, each with the wide stack.</summary>
    /// <returns>The started worker threads, held so the pool stays reachable for the life of the process.</returns>
    static Thread[] CreateWorkers()
    {
        var workers = new Thread[Environment.ProcessorCount];
        for (var index = 0; index < workers.Length; index++)
        {
            workers[index] = new Thread(WorkerLoop, StackSize)
            {
                IsBackground = true,
                Name = $"WideStack worker {index}",
            };
        }

        using (ExecutionContext.SuppressFlow())
        {
            foreach (var worker in workers)
            {
                worker.Start();
            }
        }

        return workers;
    }

    /// <summary>Waits for queued work and runs it until the process ends; workers are background threads.</summary>
    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Each work item captures its own failure before it signals completion; this guard only keeps the worker alive if an item still throws.")]
    static void WorkerLoop()
    {
        isWideThread = true;
        while (true)
        {
            WorkSignal.Wait();
            while (WorkQueue.TryDequeue(out var work))
            {
                try
                {
                    work();
                }
                catch (Exception)
                {
                    // The item reports its own failure; the worker only has to stay alive for the next item.
                }
            }
        }
    }

    /// <summary>Queues work for the next free pool worker.</summary>
    /// <param name="work">The work to run on a pool worker.</param>
    static void Enqueue(Action work)
    {
        var context = ExecutionContext.Capture();
        WorkQueue.Enqueue(context is null
            ? work
            : () => ExecutionContext.Run(context, static state => ((Action)state!)(), work));
        WorkSignal.Release();
    }

    /// <summary>Takes indexes until none remain or one has failed, running the action for each index taken.</summary>
    /// <param name="count">The number of indexes, from 0.</param>
    /// <param name="action">The action to run for each index.</param>
    /// <param name="next">The next index to hand out, shared by every participant and moved only by increment.</param>
    /// <param name="failure">The first failure any participant captured, or null while every action has passed.</param>
    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "The failure is captured on the worker thread and rethrown unchanged on the thread that waits for it.")]
    static void RunIndexes(int count, Action<int> action, ref int next, ref ExceptionDispatchInfo? failure)
    {
        int index;
        while (failure is null && (index = Interlocked.Increment(ref next)) < count)
        {
            try
            {
                action(index);
            }
            catch (Exception exception)
            {
                Interlocked.CompareExchange(ref failure, ExceptionDispatchInfo.Capture(exception), null);
            }
        }
    }
}
