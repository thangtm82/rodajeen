using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Services.Format;
using Rodaje.App.Services.Settings;
using Rodaje.App.Services.Shortcuts;
using Rodaje.App.Shell;
using Rodaje.App.Views.Inspector;
using Rodaje.Core.Model;

namespace Rodaje.App.Views.Player;

/// <summary>Identificadores de las acciones del reproductor; se guardan en <c>atajos.json</c>, no se renombran.</summary>
internal static class PlayerActionIds
{
    public const string ShuttleReverse = ActionIds.ShuttleReverse;
    public const string ShuttleStop = ActionIds.ShuttleStop;
    public const string ShuttleForward = ActionIds.ShuttleForward;
    public const string FullScreen = PlayerShortcuts.FullScreen;
    public const string SafeAreas = PlayerShortcuts.SafeAreas;
    public const string ProjectFormat = PlayerShortcuts.ProjectFormat;
}

/// <summary>
/// Reproductor: cabecera con el formato, el zoom y los avisos (lanzadera, proxy), el <see cref="SwapChainPanel"/> que
/// llena el hilo de render con los márgenes seguros encima, los medidores y el transporte.
/// </summary>
internal sealed partial class PlayerView : UserControl, IEditorView
{
    private const string PlayGlyphText = "";
    private const string PauseGlyphText = "";

    private readonly UiText _viewerText = UiText.Current;
    private readonly List<IDisposable> _bindings = [];
    private EditorServices? _services;
    private PlayerEngine? _engine;
    private ShortcutRouter? _shortcuts;
    private string? _error;
    private double _zoom;
    private bool _usesProxy;
    private SequenceColorSpace _hdrBadgeSpace;
    private bool _hdrBadgeScRgb;
    private int _shuttleRate;
    private int _previewDivisor = 1;
    private bool _hintForSelfTest;

    public PlayerView()
    {
        InitializeComponent();
        ApplyViewerText();
        ApplySafeZoneText();
    }

    private void ApplyViewerText()
    {
        ViewerTitle.Text = _viewerText.Get("Viewer.Title");
        ProxyLabel.Text = _viewerText.Get("Viewer.Proxy");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(FormatButton, _viewerText.Get("Viewer.ProjectFormat"));
        ToolTipService.SetToolTip(ProxyBadge, _viewerText.Get("Viewer.ProxyTip"));
        ToolTipService.SetToolTip(QualityButton, _viewerText.Get("Viewer.QualityTip"));
        ToolTipService.SetToolTip(ZoomButton, _viewerText.Get("Viewer.ZoomTip"));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(OverlayPlayButton, _viewerText.Get("Viewer.PlayPause"));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(OverlaySeek, _viewerText.Get("Viewer.Position"));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(PreviousFrameButton, _viewerText.Get("Viewer.PreviousFrame"));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(NextFrameButton, _viewerText.Get("Viewer.NextFrame"));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(PlayButton, _viewerText.Get("Viewer.PlayPause"));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(CaptureButton, _viewerText.Get("Viewer.Capture"));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(FullScreenButton, _viewerText.Get("Viewer.FullScreen"));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(CompareButton, _viewerText.Get("Viewer.Compare"));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(ScopesButton, _viewerText.Get("Viewer.Scopes"));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(TitleEditBox, _viewerText.Get("Viewer.TitleEditor"));
        ToolTipService.SetToolTip(CompareButton, _viewerText.Get("Viewer.CompareTip"));
        ToolTipService.SetToolTip(CompareGrip, _viewerText.Get("Viewer.CompareDrag"));
        ToolTipService.SetToolTip(ScopesButton, _viewerText.Get("Viewer.ScopesTip"));
        CompareBefore.Text = _viewerText.Get("Viewer.CompareBefore");
        CompareAfter.Text = _viewerText.Get("Viewer.CompareAfter");
        QualityAutoItem.Text = _viewerText.Get("Viewer.Quality.Auto");
        QualityFullItem.Text = _viewerText.Get("Viewer.Quality.Full");
        QualityHalfItem.Text = _viewerText.Get("Viewer.Quality.Half");
        QualityQuarterItem.Text = _viewerText.Get("Viewer.Quality.Quarter");
        ZoomFitItem.Text = _viewerText.Get("Viewer.Zoom.Fit");
        ZoomHalfItem.Text = _viewerText.Get("Viewer.Zoom.Half");
        ZoomFullItem.Text = _viewerText.Get("Viewer.Zoom.Full");
        QualityButton.Content = QualityAutoItem.Text;
        ZoomButton.Content = ZoomFitItem.Text;
    }

    public EditorSession? Session { get; private set; }

    public bool IsFullScreen { get; private set; }

    public void Attach(EditorServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        _services = services;
        Session = services.Session;
        _shortcuts = services.Shortcuts;
        _engine = services.Player;
        DispatcherQueue dispatcher = DispatcherQueue;
        AttachViewer(_engine, dispatcher);
        _engine.Failed += failure => dispatcher.RunLater(() => ShowError(failure));
        _engine.Warning += message => dispatcher.RunLater(() =>
            Session.Notify(NotificationSeverity.Warning, _viewerText.Get("Viewer.Title"), message));
        if (_engine.Failure is { } early)
        {
            ShowError(early);
        }

        RegisterActions(services);
        AttachTrimPreview(services);
        AttachFullScreenControls(services);
        AttachFormat(services);
        Shortcuts.MouseShortcutHost.Attach(ViewerArea, MouseContext.Viewer, services, wheel: true,
            axis: (action, _, steps) => action == MouseGestures.ViewerZoom && StepZoom(steps));
        VideoPanel.SizeChanged += (_, _) => OnPanelSizeChanged();
        VideoPanel.CompositionScaleChanged += (_, _) => OnPanelSizeChanged();
        Session.TransportChanged += (_, _) => UpdateTransport();
        Session.ProjectOpened += (_, _) => UpdateFormat();
        Session.ProjectEdited += (_, _) => UpdateFormat();
        services.ShortcutRegistry.Changed += (_, _) => UpdateToolTips();
        services.PreviewQualityChanged += (_, _) => UpdateQuality();
        _engine.SetPreviewQuality(services.Settings.Current.PreviewQuality);
        _engine.TenBitViewer = services.Settings.Current.TenBitViewer;
        _engine.HdrViewer = services.Settings.Current.HdrViewer;
        UpdateQuality();
        AttachSafeZones();
        UpdateSafeAreas();
        AttachTitleHandles();
        AttachMaskHandles();
        AttachTrackHandles();
        AttachImageTools();
        Meters.Attach(services);
        AttachScopes(services);
        UpdateFormat();
        UpdateToolTips();
        Bindings.Update();
    }

    public static string PlayGlyph(bool isPlaying) => isPlaying ? PauseGlyphText : PlayGlyphText;

    /// <summary>Solo la imagen en toda la pantalla, sin cabecera, medidores ni transporte. La ventana oculta lo demás.</summary>
    public void SetFullScreen(bool fullScreen)
    {
        if (fullScreen == IsFullScreen || _services is null)
        {
            return;
        }

        IsFullScreen = fullScreen;
        Visibility chrome = fullScreen ? Visibility.Collapsed : Visibility.Visible;
        Header.Visibility = chrome;
        Transport.Visibility = chrome;
        Meters.Visibility = chrome;
        Scopes.Visibility = fullScreen || ScopesButton.IsChecked != true ? Visibility.Collapsed : Visibility.Visible;
        TransportRow.Height = new GridLength(fullScreen ? 0 : 44);
        Stage.Margin = new Thickness(fullScreen ? 0 : 8);
        _services.Shell.SetPlayerFullScreen(fullScreen);
        OnFullScreenChanged(fullScreen);
    }

    private void RegisterActions(EditorServices services)
    {
        // También el formato del proyecto y el visor en otra pantalla, que se unen en sus propios archivos.
        services.ShortcutRegistry.RegisterRange(PlayerShortcuts.Catalog);

        ShortcutRouter router = services.Shortcuts;
        _bindings.Add(router.Bind(PlayerActionIds.ShuttleReverse, () => _engine!.ShuttleKey(ShuttleKey.Reverse)));
        _bindings.Add(router.Bind(PlayerActionIds.ShuttleStop, () => _engine!.ShuttleKey(ShuttleKey.Stop)));
        _bindings.Add(router.Bind(PlayerActionIds.ShuttleForward, () => _engine!.ShuttleKey(ShuttleKey.Forward)));
        _bindings.Add(router.Bind(PlayerActionIds.FullScreen, () => SetFullScreen(!IsFullScreen)));
        _bindings.Add(router.Bind(PlayerActionIds.SafeAreas, ToggleSafeZones));
    }

    private void OnPanelSizeChanged()
    {
        // Las asas de una capa más grande que el cuadro no se pintan encima de los paneles vecinos: solo en el visor y su margen.
        Thickness m = Stage.Margin;
        Stage.Clip = new Microsoft.UI.Xaml.Media.RectangleGeometry
        {
            Rect = new Windows.Foundation.Rect(-m.Left, -m.Top, Stage.ActualWidth + m.Left + m.Right, Stage.ActualHeight + m.Top + m.Bottom),
        };
        PushPanelSize();
        UpdateSafeAreas();
        UpdateTitleHandles();
        UpdateCropHandles();
        UpdateCompare();
    }

    private void PushPanelSize()
    {
        (float sx, float sy) = PanelScale();
        int width = (int)Math.Round(VideoPanel.ActualWidth * sx);
        int height = (int)Math.Round(VideoPanel.ActualHeight * sy);
        if (width > 0 && height > 0)
        {
            _engine?.RequestResize(width, height, sx, sy);
        }
    }

    private void UpdateTransport()
    {
        if (Session is null)
        {
            return;
        }

        PlaybackSnapshot transport = Session.Transport;
        if (_error is null)
        {
            bool empty = !transport.IsPlaying && !Session.IsSourceActive && Session.Sequence.Duration.Ticks == 0;
            SetStatus(empty || _hintForSelfTest ? _viewerText.Get("Viewer.StartHint") : "");
        }

        if (transport.UsesProxy != _usesProxy)
        {
            _usesProxy = transport.UsesProxy;
            ProxyBadge.Visibility = _usesProxy ? Visibility.Visible : Visibility.Collapsed;
        }

        UpdateHdrBadge();

        if (transport.PreviewDivisor != _previewDivisor)
        {
            _previewDivisor = transport.PreviewDivisor;
            UpdateQuality();
        }

        if (transport.ShuttleRate != _shuttleRate)
        {
            _shuttleRate = transport.ShuttleRate;
            string label = Shuttle.Label(_shuttleRate);
            ShuttleText.Text = label;
            ShuttleBadge.Visibility = label.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    /// <summary>La barra dice si una secuencia HDR se ve en HDR (visor scRGB) o recortada a SDR (sin pantalla HDR o con el visor HDR apagado).</summary>
    private void UpdateHdrBadge()
    {
        SequenceColorSpace space = Session?.Sequence.ColorSpace ?? SequenceColorSpace.Sdr709;
        bool scRgb = _engine?.ViewerIsScRgb == true;
        if (space == _hdrBadgeSpace && scRgb == _hdrBadgeScRgb)
        {
            return;
        }

        _hdrBadgeSpace = space;
        _hdrBadgeScRgb = scRgb;
        HdrBadge.Visibility = space == SequenceColorSpace.Sdr709 ? Visibility.Collapsed : Visibility.Visible;
        string name = ProjectFormats.ColorSpaceName(space);
        HdrText.Text = scRgb ? name : _viewerText.Format("Viewer.Hdr.SdrBadge", name);
        ToolTipService.SetToolTip(HdrBadge, scRgb
            ? _viewerText.Format("Viewer.Hdr.Active", name)
            : _viewerText.Format("Viewer.Hdr.Inactive", name));
    }

    private void UpdateFormat()
    {
        if (Session is null)
        {
            return;
        }

        UpdateFormatButton();
        UpdateTransport();
        UpdateSafeAreas();
        UpdateTitleHandles();
    }

    private static void PlaceRect(FrameworkElement element, PanelRect rect)
    {
        element.Width = rect.Width;
        element.Height = rect.Height;
        Canvas.SetLeft(element, rect.Left);
        Canvas.SetTop(element, rect.Top);
    }

    private void UpdateToolTips()
    {
        if (_shortcuts is null)
        {
            return;
        }

        SetToolTip(PreviousFrameButton, _viewerText.Get("Viewer.PreviousFrame"), ActionIds.PreviousFrame);
        SetToolTip(PlayButton, _viewerText.Get("Viewer.PlayPause"), ActionIds.TogglePlay);
        SetToolTip(NextFrameButton, _viewerText.Get("Viewer.NextFrame"), ActionIds.NextFrame);
        SetToolTip(CaptureButton, _viewerText.Get("Viewer.Capture"), ActionIds.CaptureFrame);
        SetToolTip(FullScreenButton, _viewerText.Get("Viewer.FullScreenTip"), PlayerActionIds.FullScreen);
        SetToolTip(SafeAreasButton, SafeZonesToolTip(), PlayerActionIds.SafeAreas);
    }

    private void SetToolTip(FrameworkElement element, string label, string actionId)
    {
        string keys = _shortcuts!.Registry.GetKeyText(actionId, KeyNames.Display);
        ToolTipService.SetToolTip(element, keys.Length == 0 ? label : _viewerText.Format("Viewer.ShortcutTip", label, keys));
    }

    private void ShowError(PlayerFailure failure)
    {
        _error = failure.Status(_viewerText, OperatingSystem.IsWindows());
        SetStatus(_error);
        ToolTipService.SetToolTip(StatusText, failure.Diagnostic);
    }

    private void OnZoomClick(object sender, RoutedEventArgs e) =>
        SetZoom(ReferenceEquals(sender, ZoomHalfItem) ? ZoomHalfItem : ReferenceEquals(sender, ZoomFullItem) ? ZoomFullItem : ZoomFitItem);

    /// <summary>La rueda del ratón pasa entre Ajustar, 50 % y 100 % (abajo aleja).</summary>
    private bool StepZoom(int steps)
    {
        RadioMenuFlyoutItem[] order = [ZoomFitItem, ZoomHalfItem, ZoomFullItem];
        int at = Array.FindIndex(order, item => item.IsChecked);
        int next = Math.Clamp(at - Math.Sign(steps), 0, order.Length - 1);
        if (next != at)
        {
            SetZoom(order[next]);
        }

        return true;
    }

    private void SetZoom(RadioMenuFlyoutItem item)
    {
        item.IsChecked = true;
        _zoom = ReferenceEquals(item, ZoomHalfItem) ? 0.5 : ReferenceEquals(item, ZoomFullItem) ? 1.0 : 0.0;
        ZoomButton.Content = item.Text;
        _engine?.SetZoom(_zoom);
        UpdateSafeAreas();
        UpdateTitleHandles();
        UpdateCropHandles();
        UpdateCompare();
        UpdateMaskHandles();
        UpdateTrackHandles();
    }

    private void OnQualityClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string tag } && Enum.TryParse(tag, out PreviewQuality quality))
        {
            _services?.SetPreviewQuality(quality);
        }
    }

    /// <summary>La calidad elegida y, si Auto bajó la resolución, a cuánto («Auto · ½»).</summary>
    private void UpdateQuality()
    {
        if (_services is null)
        {
            return;
        }

        PreviewQuality quality = _services.Settings.Current.PreviewQuality;
        QualityAutoItem.IsChecked = quality == PreviewQuality.Auto;
        QualityFullItem.IsChecked = quality == PreviewQuality.Full;
        QualityHalfItem.IsChecked = quality == PreviewQuality.Half;
        QualityQuarterItem.IsChecked = quality == PreviewQuality.Quarter;
        QualityButton.Content = ViewerText.Quality(quality, _previewDivisor, _viewerText);
    }

    private void OnCaptureClick(object sender, RoutedEventArgs e) => _shortcuts?.Invoke(ActionIds.CaptureFrame);

    private void OnFullScreenClick(object sender, RoutedEventArgs e) => _shortcuts?.Invoke(PlayerActionIds.FullScreen);

    private void OnVideoDoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        e.Handled = true;
        // Con las máscaras, doble clic es de ellas; sobre un título, escribir; en el resto del visor, pantalla completa.
        if (!MaskDoubleTapped(e.GetPosition(VideoPanel)) && !TryEditTitleAt(e.GetPosition(VideoPanel)))
        {
            SetFullScreen(!IsFullScreen);
        }
    }

    private void OnPlay(object sender, RoutedEventArgs e) => _shortcuts?.Invoke(ActionIds.TogglePlay);

    private void OnPreviousFrame(object sender, RoutedEventArgs e) => _shortcuts?.Invoke(ActionIds.PreviousFrame);

    private void OnNextFrame(object sender, RoutedEventArgs e) => _shortcuts?.Invoke(ActionIds.NextFrame);
}
