using HaloDesk.Actions.FileConvert.Documents;
using HaloDesk.Actions.FileConvert.Images;
using HaloDesk.Actions.FileConvert.Media;
using HaloDesk.Actions.FileConvert.Watch;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Rings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace HaloDesk.Actions.FileConvert;

/// <summary>Registers the image, document and media conversion actions, the preset converter and the presets slice provider.</summary>
public static class FileConvertServiceCollectionExtensions
{
    /// <summary>Adds the conversion actions.</summary>
    /// <param name="services">Service collection.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddFileConvertActions(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<PresetConverter>();
        services.AddSingleton<WatchFolderService>();
        services.AddSingleton<IRingItemProvider, PresetRingProvider>();

        return services
            .AddRadialAction<ImageConvertAction>()
            .AddRadialAction<ImageResizeAction>()
            .AddRadialAction<ImageGrayscaleAction>()
            .AddRadialAction<ImageStripMetadataAction>()
            .AddRadialAction<OfficeToPdfAction>()
            .AddRadialAction<PdfMergeAction>()
            .AddRadialAction<PdfSplitAction>()
            .AddRadialAction<PdfRotateAction>()
            .AddRadialAction<PdfPageNumbersAction>()
            .AddRadialAction<PdfToTextAction>()
            .AddRadialAction<WordConvertAction>()
            .AddRadialAction<ExcelConvertAction>()
            .AddRadialAction<SlidesToImagesAction>()
            .AddRadialAction<ImagesToPdfAction>()
            .AddRadialAction<MediaConvertAction>();
    }
}
