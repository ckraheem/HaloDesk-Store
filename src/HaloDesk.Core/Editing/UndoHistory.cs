namespace HaloDesk.Core.Editing;

/// <summary>
/// A linear undo/redo history of immutable states. <see cref="Push"/> records a new current state and clears the redo list.
/// The oldest states are dropped once <see cref="Capacity"/> undo steps are stored.
/// </summary>
/// <typeparam name="T">State type; treat states as immutable.</typeparam>
public sealed class UndoHistory<T>
{
    private readonly LinkedList<T> _undo = new();
    private readonly Stack<T> _redo = new();

    /// <summary>Initializes a new instance of the <see cref="UndoHistory{T}"/> class.</summary>
    /// <param name="initial">The starting state.</param>
    /// <param name="capacity">Most undo steps kept.</param>
    public UndoHistory(T initial, int capacity = 50)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        Current = initial;
        Capacity = capacity;
    }

    /// <summary>Raised after <see cref="Current"/> changes.</summary>
    public event EventHandler? Changed;

    /// <summary>Gets the current state.</summary>
    public T Current { get; private set; }

    /// <summary>Gets the most undo steps kept.</summary>
    public int Capacity { get; }

    /// <summary>Gets a value indicating whether <see cref="Undo"/> would change the state.</summary>
    public bool CanUndo => _undo.Count > 0;

    /// <summary>Gets a value indicating whether <see cref="Redo"/> would change the state.</summary>
    public bool CanRedo => _redo.Count > 0;

    /// <summary>Gets the number of undo steps stored.</summary>
    public int UndoCount => _undo.Count;

    /// <summary>Makes <paramref name="state"/> current. The previous state can be restored with <see cref="Undo"/>.</summary>
    /// <param name="state">The new state.</param>
    public void Push(T state)
    {
        _undo.AddLast(Current);
        if (_undo.Count > Capacity)
        {
            _undo.RemoveFirst();
        }

        _redo.Clear();
        Current = state;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Restores the previous state.</summary>
    /// <returns><see langword="true"/> if there was one.</returns>
    public bool Undo()
    {
        if (_undo.Last is not { } last)
        {
            return false;
        }

        _undo.RemoveLast();
        _redo.Push(Current);
        Current = last.Value;
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>Re-applies the last undone state.</summary>
    /// <returns><see langword="true"/> if there was one.</returns>
    public bool Redo()
    {
        if (!_redo.TryPop(out var next))
        {
            return false;
        }

        _undo.AddLast(Current);
        Current = next;
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }
}
