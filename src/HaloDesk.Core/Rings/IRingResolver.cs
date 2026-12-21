namespace HaloDesk.Core.Rings;

/// <summary>Picks the ring to show for the captured context.</summary>
public interface IRingResolver
{
    /// <summary>
    /// Picks a ring: first an extension match on <paramref name="selectedFiles"/>, then a process match on
    /// <paramref name="processName"/>, then the <c>default</c> ring. Within a step the highest priority wins, ties go to file order.
    /// </summary>
    /// <param name="document">All rings.</param>
    /// <param name="processName">Foreground process name (with or without <c>.exe</c>).</param>
    /// <param name="selectedFiles">Files selected in Explorer or on the Desktop.</param>
    /// <returns>The ring to show.</returns>
    RingDefinition Resolve(RingsDocument document, string processName, IReadOnlyList<string> selectedFiles);
}
