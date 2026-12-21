using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using HaloDesk.Core.Platform;
using HaloDesk.Core.Viewing;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace HaloDesk.Actions.Viewer;

/// <summary>
/// Shows one piece of content in WebView2 with scripts, navigation, pop-ups and (unless allowed) network loads turned off. The
/// toolbar switches the format (Text, HTML, JSON, XML, Markdown), toggles the source view and copies the original text.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1001", Justification = "The WebView2 control is disposed when the window closes.")]
internal sealed class ViewerWindow : Window
{
    /// <summary><c>NavigateToString</c> accepts about 2 MB; larger pages are written to a temporary file instead.</summary>
    private const int MaxInlinePage = 1_500_000;

    private static readonly (ContentKind Kind, string Label)[] Kinds =
    [
        (ContentKind.Text, "Text"),
        (ContentKind.Html, "HTML"),
        (ContentKind.Json, "JSON"),
        (ContentKind.Xml, "XML"),
        (ContentKind.Markdown, "Markdown"),
    ];

    private readonly string _text;
    private readonly bool _dark;
    private readonly IClipboardService _clipboard;
    private readonly CoreWebView2Environment _environment;
    private readonly string _tempFolder;
    private readonly WebView2 _web = new();
    private readonly Dictionary<ContentKind, ToggleButton> _kindButtons = [];
    private readonly ToggleButton _source;
    private readonly ToggleButton _remote;
    private readonly TextBlock _status;
    private ContentKind _kind;
    private bool _allowNavigation;
    private string? _tempFile;

    public ViewerWindow(ViewerContent content, bool dark, IClipboardService clipboard, CoreWebView2Environment environment, string tempFolder)
    {
        _text = content.Text;
        _kind = ContentSniffer.Resolve(content);
        _dark = dark;
        _clipboard = clipboard;
        _environment = environment;
        _tempFolder = tempFolder;

        var palette = dark ? ViewerPalette.Dark : ViewerPalette.Light;
        Title = $"{content.Title} – HaloDesk viewer";
        Background = palette.Window;
        Foreground = palette.Text;
        ShowInTaskbar = true;
        UseLayoutRounding = true;
        MinWidth = 420;
        MinHeight = 260;

        var bar = new DockPanel { LastChildFill = false, Margin = new Thickness(10, 8, 10, 8) };
        bar.Children.Add(new TextBlock
        {
            Text = content.Title,
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(2, 0, 16, 0),
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 280,
        });

        var kinds = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var (kind, label) in Kinds)
        {
            var button = ViewerPalette.Chip(palette, label, $"Show as {label}");
            button.Click += (_, _) => SetKind(kind);
            _kindButtons[kind] = button;
            kinds.Children.Add(button);
        }

        bar.Children.Add(kinds);

        var right = new StackPanel { Orientation = Orientation.Horizontal };
        DockPanel.SetDock(right, Dock.Right);
        _source = ViewerPalette.Chip(palette, "Source", "Show the text itself, with line numbers");
        _source.Click += (_, _) => Render();
        _remote = ViewerPalette.Chip(palette, "Load images", "Let this page load images and styles from the web. Off by default: pages copied from mail can track when they are opened.");
        _remote.Click += (_, _) => Render();
        var copy = ViewerPalette.Button(palette, "Copy", "Copy the original text");
        copy.Click += OnCopy;
        right.Children.Add(_source);
        right.Children.Add(_remote);
        right.Children.Add(copy);
        bar.Children.Add(right);

        _status = new TextBlock { Foreground = palette.Muted, Margin = new Thickness(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(_status, Dock.Right);
        bar.Children.Add(_status);

        var top = new Border { Background = palette.Toolbar, BorderBrush = palette.Border, BorderThickness = new Thickness(0, 0, 0, 1), Child = bar };
        DockPanel.SetDock(top, Dock.Top);
        _web.DefaultBackgroundColor = PageBackground();

        var root = new DockPanel();
        root.Children.Add(top);
        root.Children.Add(_web);
        Content = root;

        Loaded += OnLoaded;
        Closed += OnClosed;
        PreviewKeyDown += OnPreviewKeyDown;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            await _web.EnsureCoreWebView2Async(_environment).ConfigureAwait(true);
            var core = _web.CoreWebView2;
            var settings = core.Settings;
            settings.IsScriptEnabled = false;
            settings.IsWebMessageEnabled = false;
            settings.AreHostObjectsAllowed = false;
            settings.AreDevToolsEnabled = false;
            settings.AreDefaultScriptDialogsEnabled = false;
            settings.IsStatusBarEnabled = false;
            settings.IsGeneralAutofillEnabled = false;
            settings.IsPasswordAutosaveEnabled = false;

            // Pages carry their own colors for each theme. Left on "automatic", WebView2 follows Windows instead and paints
            // unstyled HTML black on near-black whenever Windows is dark, whatever HaloDesk's theme is.
            core.Profile.PreferredColorScheme = CoreWebView2PreferredColorScheme.Light;

            core.NavigationStarting += OnNavigationStarting;
            core.FrameNavigationStarting += (_, args) => args.Cancel = true;
            core.NewWindowRequested += (_, args) => args.Handled = true;
            core.DownloadStarting += (_, args) => args.Cancel = true;
            core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
            core.WebResourceRequested += OnWebResourceRequested;
            Render();
        }
#pragma warning disable CA1031 // A viewer that cannot start shows why instead of crashing the app (AGENTS.md §8).
        catch (Exception ex)
#pragma warning restore CA1031
        {
            _status.Text = $"The viewer could not start: {ex.GetType().Name}";
        }
    }

    private void SetKind(ContentKind kind)
    {
        _kind = kind;
        _source.IsChecked = false;
        Render();
    }

    private void Render()
    {
        foreach (var (kind, button) in _kindButtons)
        {
            button.IsChecked = kind == _kind;
        }

        var showsWeb = _kind is ContentKind.Html or ContentKind.Markdown && _source.IsChecked != true;
        _remote.Visibility = showsWeb ? Visibility.Visible : Visibility.Collapsed;
        if (_web.CoreWebView2 is not { } core)
        {
            return;
        }

        _web.DefaultBackgroundColor = PageBackground();
        var page = ViewerPage.Build(_text, _kind, _dark, _source.IsChecked == true, showsWeb && _remote.IsChecked == true);
        DeleteTempFile();
        _allowNavigation = true;
        if (page.Length <= MaxInlinePage)
        {
            core.NavigateToString(page);
            return;
        }

        Directory.CreateDirectory(_tempFolder);
        _tempFile = Path.Combine(_tempFolder, $"{Guid.NewGuid():N}.html");
        File.WriteAllText(_tempFile, page);
        core.Navigate(new Uri(_tempFile).AbsoluteUri);
    }

    /// <summary>The color behind the page: seen before it loads and wherever the page sets none.</summary>
    private System.Drawing.Color PageBackground()
    {
        var source = _source.IsChecked == true;
        return ViewerPage.IsDark(_text, _kind, _dark, source) ? System.Drawing.Color.FromArgb(0x20, 0x20, 0x20)
            : _kind == ContentKind.Html && !source ? System.Drawing.Color.White
            : System.Drawing.Color.FromArgb(0xFB, 0xFB, 0xFB);
    }

    /// <summary>Only the page the viewer itself loads may navigate; links and redirects are blocked.</summary>
    private void OnNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        if (_allowNavigation)
        {
            _allowNavigation = false;
            return;
        }

        e.Cancel = true;
        if (Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
        {
            _status.Text = "Links are not opened from the viewer";
        }
    }

    private void OnWebResourceRequested(object? sender, CoreWebView2WebResourceRequestedEventArgs e)
    {
        var allowed = _remote.IsChecked == true && _remote.Visibility == Visibility.Visible;
        var uri = e.Request.Uri;
        var remote = uri.StartsWith("http:", StringComparison.OrdinalIgnoreCase) || uri.StartsWith("https:", StringComparison.OrdinalIgnoreCase)
            || uri.StartsWith("ws", StringComparison.OrdinalIgnoreCase) || uri.StartsWith("ftp:", StringComparison.OrdinalIgnoreCase);
        if (remote && !allowed)
        {
            e.Response = _environment.CreateWebResourceResponse(null, 403, "Blocked by HaloDesk", string.Empty);
        }
    }

    /// <summary>Esc closes the viewer. The WebView2 control raises WPF key events for the keys the page does not use.</summary>
    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close();
        }
    }

    private async void OnCopy(object sender, RoutedEventArgs e)
    {
        try
        {
            _status.Text = await _clipboard.SetTextAsync(_text, CancellationToken.None).ConfigureAwait(true) ? "Copied" : "The clipboard is busy";
        }
#pragma warning disable CA1031 // A failed copy only updates the status line.
        catch (Exception)
#pragma warning restore CA1031
        {
            _status.Text = "Could not copy";
        }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _web.Dispose();
        DeleteTempFile();
    }

    private void DeleteTempFile()
    {
        if (_tempFile is null)
        {
            return;
        }

        try
        {
            File.Delete(_tempFile);
        }
        catch (IOException)
        {
            // Still open in WebView2 for a moment; the folder is cleaned on the next start.
        }
        catch (UnauthorizedAccessException)
        {
        }

        _tempFile = null;
    }
}
