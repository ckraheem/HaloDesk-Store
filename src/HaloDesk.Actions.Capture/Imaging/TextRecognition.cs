using System.Runtime.InteropServices.WindowsRuntime;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using HaloDesk.Core.Imaging;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace HaloDesk.Actions.Capture.Imaging;

/// <summary>Reads text in a screenshot with the OCR engine built into Windows. Works offline with the installed OCR languages.</summary>
internal static class TextRecognition
{
    /// <summary>Small captures are enlarged first: the engine reads screen-size text much better at twice the size.</summary>
    private const int UpscaleBelowHeight = 500;

    /// <summary>Recognizes the text in <paramref name="pixels"/>.</summary>
    /// <param name="pixels">Screenshot pixels.</param>
    /// <param name="language">BCP-47 tag such as <c>en-US</c> or <c>ar</c>; <see langword="null"/> uses the Windows display languages.</param>
    /// <returns>The lines of text (possibly empty), or an error message.</returns>
    public static async Task<(string? Text, string? Error)> RecognizeAsync(PixelBuffer pixels, string? language)
    {
        OcrEngine? engine;
        if (string.IsNullOrWhiteSpace(language))
        {
            engine = OcrEngine.TryCreateFromUserProfileLanguages();
        }
        else
        {
            Language lang;
            try
            {
                lang = new Language(language.Trim());
            }
            catch (ArgumentException)
            {
                return (null, $"\"{language}\" is not a language tag (try en-US or ar).");
            }

            engine = OcrEngine.IsLanguageSupported(lang) ? OcrEngine.TryCreateFromLanguage(lang) : null;
        }

        if (engine is null)
        {
            return (null, "No OCR language is installed for that language. Add it in Windows Settings → Time & language → Language (with the optical character recognition feature).");
        }

        var prepared = Prepare(pixels, (int)OcrEngine.MaxImageDimension);
        using var bitmap = SoftwareBitmap.CreateCopyFromBuffer(prepared.Pixels.AsBuffer(), BitmapPixelFormat.Bgra8, prepared.Width, prepared.Height, BitmapAlphaMode.Premultiplied);
        var result = await engine.RecognizeAsync(bitmap);
        var lines = result.Lines.Select(l => l.Text).ToList();
        return (string.Join(Environment.NewLine, lines), null);
    }

    /// <summary>Enlarges small captures and shrinks ones over the engine's size limit.</summary>
    private static PixelBuffer Prepare(PixelBuffer pixels, int maxDimension)
    {
        var scale = pixels.Height < UpscaleBelowHeight ? 2.0 : 1.0;
        var largest = Math.Max(pixels.Width, pixels.Height) * scale;
        if (largest > maxDimension)
        {
            scale = maxDimension / (double)Math.Max(pixels.Width, pixels.Height);
        }

        if (Math.Abs(scale - 1.0) < 0.01)
        {
            return pixels;
        }

        var source = new TransformedBitmap(BitmapConversions.ToBitmapSource(pixels), new ScaleTransform(scale, scale));
        source.Freeze();
        return BitmapConversions.ToPixelBuffer(source);
    }
}
