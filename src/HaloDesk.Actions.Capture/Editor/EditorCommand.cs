namespace HaloDesk.Actions.Capture.Editor;

/// <summary>Everything the editor's tool ring, keyboard shortcuts and buttons can do.</summary>
internal enum EditorCommand
{
    /// <summary>Select the crop tool.</summary>
    Crop,

    /// <summary>Select the text tool.</summary>
    Text,

    /// <summary>Select the rectangle tool.</summary>
    Rectangle,

    /// <summary>Select the arrow tool.</summary>
    Arrow,

    /// <summary>Select the ellipse tool.</summary>
    Ellipse,

    /// <summary>Select the pen.</summary>
    Pen,

    /// <summary>Select the highlighter.</summary>
    Highlight,

    /// <summary>Select the pixelate ("blur") tool.</summary>
    Blur,

    /// <summary>Rotate the screenshot 90° clockwise.</summary>
    Rotate,

    /// <summary>Copy the result to the clipboard and close.</summary>
    Copy,

    /// <summary>Save as PNG to the screenshot folder and close.</summary>
    Save,

    /// <summary>Choose where to save, then close.</summary>
    SaveAs,

    /// <summary>Open the screenshot folder (selecting the last saved file).</summary>
    OpenFolder,

    /// <summary>Undo.</summary>
    Undo,

    /// <summary>Redo.</summary>
    Redo,
}

/// <summary>Drawing tools.</summary>
internal enum EditorTool
{
    /// <summary>Drag to crop.</summary>
    Crop,

    /// <summary>Click to type.</summary>
    Text,

    /// <summary>Drag a rectangle.</summary>
    Rectangle,

    /// <summary>Drag an arrow.</summary>
    Arrow,

    /// <summary>Drag an ellipse.</summary>
    Ellipse,

    /// <summary>Freehand pen.</summary>
    Pen,

    /// <summary>Freehand highlighter.</summary>
    Highlight,

    /// <summary>Drag to pixelate.</summary>
    Blur,
}
