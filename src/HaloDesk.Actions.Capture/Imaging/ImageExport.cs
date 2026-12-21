using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media.Imaging;
using HaloDesk.Core.Files;

namespace HaloDesk.Actions.Capture.Imaging;

/// <summary>Puts finished screenshots on the clipboard or on disk. Call on the UI thread.</summary>
internal static class ImageExport
{
    private const int ClipboardAttempts = 5;

    /// <summary>Copies the image to the clipboard as a bitmap and as PNG (which keeps quality in Office, browsers and chat apps).</summary>
    /// <param name="image">The image.</param>
    /// <returns><see langword="true"/> if the clipboard was set.</returns>
    public static async Task<bool> CopyToClipboardAsync(BitmapSource image)
    {
        // copy: true flushes the data to the clipboard, so the stream can be disposed afterwards.
        using var png = new MemoryStream();
        BitmapConversions.WritePng(image, png);
        var data = new DataObject();
        data.SetImage(image);
        data.SetData("PNG", png, autoConvert: false);

        for (var attempt = 1; attempt <= ClipboardAttempts; attempt++)
        {
            try
            {
                Clipboard.SetDataObject(data, copy: true);
                return true;
            }
            catch (ExternalException) when (attempt < ClipboardAttempts)
            {
                // Another app has the clipboard open (often a clipboard manager); it usually lets go within milliseconds.
                await Task.Delay(50).ConfigureAwait(true);
            }
            catch (ExternalException)
            {
                return false;
            }
        }

        return false;
    }

    /// <summary>Saves the image as PNG under a new, unused name in <paramref name="folder"/>.</summary>
    /// <param name="image">The image.</param>
    /// <param name="folder">Screenshot folder (created if missing).</param>
    /// <param name="timestamp">Capture time, used in the name.</param>
    /// <returns>The saved path.</returns>
    public static string SaveNew(BitmapSource image, string folder, DateTime timestamp)
    {
        var path = CaptureNames.Reserve(folder, timestamp, ".png");
        try
        {
            using var stream = new FileStream(path, FileMode.Truncate, FileAccess.Write, FileShare.None);
            BitmapConversions.WritePng(image, stream);
            return path;
        }
        catch
        {
            OutputPaths.Release(path);
            throw;
        }
    }

    /// <summary>
    /// Saves the image to a path the user picked in a Save dialog (which already asked before replacing a file).
    /// The format follows the extension: <c>.jpg</c>/<c>.jpeg</c> is JPEG, anything else PNG.
    /// </summary>
    /// <param name="image">The image.</param>
    /// <param name="path">Destination.</param>
    /// <param name="jpegQuality">JPEG quality.</param>
    public static void SaveTo(BitmapSource image, string path, int jpegQuality)
    {
        // Write next to the target first so a failure never leaves a half-written file in place of an existing one.
        var temp = path + ".halodesk-tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                var ext = Path.GetExtension(path);
                if (ext.Equals(".jpg", StringComparison.OrdinalIgnoreCase) || ext.Equals(".jpeg", StringComparison.OrdinalIgnoreCase))
                {
                    BitmapConversions.WriteJpeg(image, stream, jpegQuality);
                }
                else
                {
                    BitmapConversions.WritePng(image, stream);
                }
            }

            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            OutputPaths.Release(File.Exists(temp) ? temp : null);
        }
    }
}
