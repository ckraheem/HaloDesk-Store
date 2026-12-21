using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace HaloDesk.Core.Rings.Editing;

/// <summary>
/// Base of the ring editor's draft model: property change notification for binding, plus a <see cref="Changed"/> event that
/// bubbles up from nested drafts and collections so the editor knows when anything in the document changed.
/// </summary>
public abstract class EditableBase : INotifyPropertyChanged
{
    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Raised when this draft or anything inside it changes.</summary>
    public event EventHandler? Changed;

    /// <summary>Sets a field and raises <see cref="PropertyChanged"/> and <see cref="Changed"/> if the value changed.</summary>
    /// <typeparam name="T">Field type.</typeparam>
    /// <param name="field">The field.</param>
    /// <param name="value">New value.</param>
    /// <param name="name">Property name.</param>
    /// <returns><see langword="true"/> if it changed.</returns>
    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(name);
        RaiseChanged();
        return true;
    }

    /// <summary>Raises <see cref="PropertyChanged"/>.</summary>
    /// <param name="name">Property name.</param>
    protected void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    /// <summary>Raises <see cref="Changed"/>.</summary>
    protected void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);

    /// <summary>Creates a collection whose changes (and its items' changes, for drafts) raise <see cref="Changed"/>.</summary>
    /// <typeparam name="T">Item type.</typeparam>
    /// <param name="items">Initial items.</param>
    /// <returns>The collection.</returns>
    protected ObservableCollection<T> Track<T>(IEnumerable<T> items)
    {
        var collection = new ObservableCollection<T>(items);
        foreach (var item in collection)
        {
            Attach(item);
        }

        collection.CollectionChanged += (_, e) =>
        {
            if (e.Action == NotifyCollectionChangedAction.Reset)
            {
                foreach (var item in collection)
                {
                    Attach(item);
                }
            }

            foreach (var item in e.OldItems?.OfType<EditableBase>() ?? [])
            {
                item.Changed -= OnChildChanged;
            }

            foreach (var item in e.NewItems?.OfType<object>() ?? [])
            {
                Attach(item);
            }

            RaiseChanged();
        };
        return collection;
    }

    private void Attach(object? item)
    {
        if (item is EditableBase child)
        {
            child.Changed -= OnChildChanged;
            child.Changed += OnChildChanged;
        }
    }

    private void OnChildChanged(object? sender, EventArgs e) => RaiseChanged();
}
