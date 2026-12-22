using System;
using System.Threading;
using System.Threading.Tasks;

namespace __NAMESPACE__.AcceptanceTests.Support;

/// <summary>
/// Suppresses the paced passes of recurring jobs inside an acceptance host until
/// the scenario opens the gate. A scenario registers one gate instance in the
/// factory service collection, seeds its data through the public API, and then
/// opens the gate so exactly the passes it admits run. No scenario polls or
/// sleeps for a pass: the gate is the deterministic seam between seeding and work.
/// </summary>
public sealed class BackgroundPassGate
{
    private readonly object _sync = new();
    private TaskCompletionSource _opened;
    private bool _isOpen;
    private int _admittedPasses;

    /// <summary>Creates the gate, open unless the scenario starts it suppressed.</summary>
    /// <param name="isOpen">Whether a pass may run before the scenario opens the gate.</param>
    public BackgroundPassGate(bool isOpen = true)
    {
        _isOpen = isOpen;
        _opened = NewSource(isOpen);
    }

    /// <summary>Creates a gate that suppresses every pass until the scenario opens it.</summary>
    /// <returns>The suppressed gate to register in the acceptance host.</returns>
    public static BackgroundPassGate Suppressed() => new(isOpen: false);

    /// <summary>Gets whether a pass may run now.</summary>
    public bool IsOpen
    {
        get
        {
            lock (_sync)
            {
                return _isOpen;
            }
        }
    }

    /// <summary>Gets how many passes the gate has admitted so far.</summary>
    public int AdmittedPasses
    {
        get
        {
            lock (_sync)
            {
                return _admittedPasses;
            }
        }
    }

    /// <summary>Admits the passes that follow and releases every pass waiting at the gate.</summary>
    public void Open()
    {
        lock (_sync)
        {
            if (_isOpen)
            {
                return;
            }

            _isOpen = true;
            _opened.TrySetResult();
        }
    }

    /// <summary>Suppresses the passes that follow until the gate opens again.</summary>
    public void Close()
    {
        lock (_sync)
        {
            if (!_isOpen)
            {
                return;
            }

            _isOpen = false;
            _opened = NewSource(isOpen: false);
        }
    }

    /// <summary>Answers whether one paced pass may run now, counting the pass when it may.</summary>
    /// <returns>True when the pass may run; false when the pass must skip its work.</returns>
    public bool TryEnter()
    {
        lock (_sync)
        {
            if (!_isOpen)
            {
                return false;
            }

            _admittedPasses++;
            return true;
        }
    }

    /// <summary>Waits until the gate opens, counting the pass when the gate admits it.</summary>
    /// <param name="cancellationToken">The token that ends the wait when the host shuts the pass down.</param>
    /// <returns>True when the gate admitted the pass; false when the wait ended before the gate opened.</returns>
    public async Task<bool> WaitAsync(CancellationToken cancellationToken = default)
    {
        Task opened;
        lock (_sync)
        {
            if (_isOpen)
            {
                _admittedPasses++;
                return true;
            }

            opened = _opened.Task;
        }

        try
        {
            await opened.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return false;
        }

        // The awaited task completed, so Open() admitted this pass. Count it
        // even when Close() ran before this continuation resumed.
        lock (_sync)
        {
            _admittedPasses++;
            return true;
        }
    }

    /// <summary>Creates the completion source of one gate state.</summary>
    /// <param name="isOpen">Whether the source starts already opened.</param>
    /// <returns>The source for the gate state.</returns>
    private static TaskCompletionSource NewSource(bool isOpen)
    {
        var source = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        if (isOpen)
        {
            source.TrySetResult();
        }

        return source;
    }
}
