using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Microsoft.UI.Xaml.Automation;
using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Services.Crashes;
using Rodaje.App.Services.Inspector;
using Rodaje.App.Services.Titles;
using Rodaje.App.Shell;
using Rodaje.App.Theme;
using Rodaje.App.Views.Shared;
using Rodaje.Core.Model;
using Rodaje.Core.Timing;
using Rodaje.Media.Proxies;

namespace Rodaje.App.Views.Inspector.Speed;

/// <summary>La pestaña Velocidad. Las cuentas y las ediciones están en <see cref="SpeedEditor"/> y <see cref="SpeedMath"/>.</summary>
internal sealed partial class SpeedPanel : UserControl, IEditorView
{
    private static readonly TimeSpan KeyboardSettle = TimeSpan.FromMilliseconds(350);

    // La miniatura de «Personalizada» mientras el clip no tiene una curva propia.
    private static readonly SpeedPoint[] CustomGlyph = [new(0, 60), new(3000, 250), new(6500, 40), new(10_000, 200)];

    private const double GlyphWidth = 44;
    private const double GlyphHeight = 18;

    private readonly List<(Button Button, Polyline Glyph)> _curveTiles = [];

    private readonly DispatcherQueueTimer _settle;
    private static readonly ProxyPolicy DefaultPolicy = new();

    private ChoiceList<FrameSampling> _samplingChoices = new();
    private readonly ClosedListRetry _samplingRetry = new();

    private readonly UiText _text = UiText.Current;

    private string Sp(string key) => SpeedText.Get(_text, key);

    private SpeedEditor? _editor;
    private EditorServices? _services;
    private MediaSourceResolver? _resolver;
    private volatile string? _noticePath;
    private string? _clipId;
    private bool _updating;
    private bool _pointerDown;
    private bool _freezeShown;

    public SpeedPanel()
    {
        InitializeComponent();
        ApplyLocalization();
        _settle = DispatcherQueue.GetForCurrentThread().CreateTimer();
        _settle.IsRepeating = false;
        _settle.Tick += (_, _) => FinishChange();

        // El deslizador marca la pulsación como atendida; hace falta verla igual para saber cuándo termina el arrastre.
        RateSlider.AddHandler(PointerPressedEvent, new PointerEventHandler((_, _) => _pointerDown = true), true);
        RateSlider.AddHandler(PointerReleasedEvent, new PointerEventHandler((_, _) => EndPointer()), true);
        RateSlider.AddHandler(PointerCaptureLostEvent, new PointerEventHandler((_, _) => EndPointer()), true);
        RateSlider.LostFocus += (_, _) => FinishChange();

        foreach (Rational rate in SpeedTabValues.Quick)
        {
            // Columnas iguales: con el panel estrecho los botones se encogen en vez de salirse.
            var button = new Button
            {
                Content = SpeedText.Rate(_text, rate),
                Padding = new Thickness(2, 2, 2, 2),
                MinWidth = 0,
                FontSize = ThemeResources.Size("BodyFontSize"),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Tag = rate,
            };
            button.Click += OnQuickClick;
            QuickPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetColumn(button, QuickPanel.Children.Count);
            QuickPanel.Children.Add(button);
        }

        SamplingBox.RetryWhenClosed(_samplingRetry, Refresh);
        BuildCurveTiles();
    }

    private void ApplyLocalization()
    {
        EmptyText.Text = Sp("EmptyText");
        ReverseBadge.Text = Sp("ReverseBadge");
        ToolTipService.SetToolTip(ReverseBadge, Sp("ReverseBadge.Help"));
        RateSection.Title = Sp("RateSection");
        AutomationProperties.SetName(ResetButton, Sp("ResetButton.Name"));
        ToolTipService.SetToolTip(ResetButton, Sp("ResetButton.Help"));
        AutomationProperties.SetName(RateSlider, Sp("RateSlider.Name"));
        AutomationProperties.SetName(RateBox, Sp("RateBox.Name"));
        ToolTipService.SetToolTip(RateBox, Sp("RateBox.Help"));
        SlowTick.Text = Sp("SlowTick");
        DurationLabel.Text = Sp("DurationLabel");
        ToolTipService.SetToolTip(SourceDurationText, Sp("SourceDurationText.Help"));
        AutomationProperties.SetName(DurationBox, Sp("DurationBox.Name"));
        ToolTipService.SetToolTip(DurationBox, Sp("DurationBox.Help"));
        PitchBox.Content = Sp("PitchBox");
        ToolTipService.SetToolTip(PitchBox, Sp("PitchBox.Help"));
        SamplingLabel.Text = Sp("SamplingLabel");
        ToolTipService.SetToolTip(SamplingLabel, Sp("SamplingLabel.Help"));
        AutomationProperties.SetName(SamplingBox, Sp("SamplingBox.Name"));
        ToolTipService.SetToolTip(SamplingBox, Sp("SamplingBox.Help"));
        CurveSection.Title = Sp("CurveSection");
        AutomationProperties.SetName(CurveResetButton, Sp("CurveResetButton.Name"));
        ToolTipService.SetToolTip(CurveResetButton, Sp("CurveResetButton.Help"));
        CurveDurationLabel.Text = Sp("CurveDurationLabel");
        ToolTipService.SetToolTip(CurveDurationText, Sp("CurveDurationText.Help"));
        MoreSection.Title = Sp("MoreSection");
        AutomationProperties.SetName(FreezeButton, Sp("FreezeButton.Name"));
        FreezeLabel.Text = Sp("FreezeLabel");
        FreezeHint.Text = Sp("FreezeHint");
        ReverseBox.Content = Sp("ReverseBox");
        ToolTipService.SetToolTip(ReverseBox, Sp("ReverseBox.Help"));
    }

    // Una baldosa por opción, cuatro por fila, con la forma en miniatura y el nombre debajo.
    private void BuildCurveTiles()
    {
        const int columns = 4;
        for (int c = 0; c < columns; c++)
        {
            PresetGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        }

        IReadOnlyList<CurveOption> options = SpeedEditor.CurveOptions;
        for (int r = 0; r < (options.Count + columns - 1) / columns; r++)
        {
            PresetGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }

        for (int i = 0; i < options.Count; i++)
        {
            CurveOption option = options[i];
            string name = SpeedText.Curve(_text, option.Preset, option.IsCustom);
            var glyph = new Polyline
            {
                Width = GlyphWidth,
                Height = GlyphHeight,
                StrokeThickness = 1.5,
                StrokeLineJoin = PenLineJoin.Round,
                Stroke = (Brush)Application.Current.Resources["VideoClipEdgeBrush"],
                HorizontalAlignment = HorizontalAlignment.Center,
                Points = CurveGlyph.Line(option.Preset is { } preset ? Core.Model.SpeedPresets.Points(preset)
                    : option.IsCustom ? CustomGlyph : SpeedCurveMath.Flat(1), GlyphWidth, GlyphHeight, 2),
            };
            var label = new TextBlock
            {
                Text = name,
                FontSize = ThemeResources.Size("CaptionFontSize"),
                TextTrimming = TextTrimming.CharacterEllipsis,
                TextWrapping = TextWrapping.NoWrap,
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            var content = new StackPanel { Spacing = 2 };
            content.Children.Add(glyph);
            content.Children.Add(label);
            var button = new Button
            {
                Content = content,
                Padding = new Thickness(2, 4, 2, 3),
                MinWidth = 0,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Tag = i,
            };
            AutomationProperties.SetName(button, SpeedText.Format(_text, "Curve.Name", name));
            ToolTipService.SetToolTip(button, option.Preset is not null ? SpeedText.Format(_text, "Curve.Tooltip", name)
                : option.IsCustom ? Sp("Curve.Custom.Help") : Sp("Curve.None.Help"));
            button.Click += OnCurveTileClick;
            Grid.SetColumn(button, i % columns);
            Grid.SetRow(button, i / columns);
            PresetGrid.Children.Add(button);
            _curveTiles.Add((button, glyph));
        }
    }

    public void Attach(EditorServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        _services = services;
        _editor = new SpeedEditor(services.Session, SpeedCommands.Default);
        RateSection.Remember(services.Settings);
        CurveSection.Remember(services.Settings);
        MoreSection.Remember(services.Settings);
        CurveEditor.Attach(_editor);
        EditorSession session = services.Session;
        session.SelectionChanged += (_, _) => Refresh();
        session.ProjectEdited += (_, _) => Refresh();
        session.ProjectOpened += (_, _) => Refresh();
        session.TransportChanged += (_, _) =>
        {
            // Del cursor dependen «Congelar» y la línea del cursor en la curva.
            if (Body.Visibility != Visibility.Visible || _editor.Target() is not { } clip)
            {
                return;
            }

            // El resolvedor de proxies llega cuando arranca el reproductor o cambia con sus ajustes.
            if (!ReferenceEquals(services.Player.ProxyResolver, _resolver))
            {
                ShowReverseNotice(clip);
            }

            if (_editor.CanFreeze(clip) != _freezeShown)
            {
                Refresh();
                return;
            }

            CurveEditor.ShowPlayhead(SpeedCurveMath.AtOf(clip, session.Position));
        };
        Refresh();
    }

    private void Refresh()
    {
        if (_editor is not { } editor)
        {
            return;
        }

        IReadOnlyList<Clip> clips = editor.Targets();
        Clip? clip = editor.Target();
        if (clip?.Id != _clipId)
        {
            FinishChange();
        }

        _clipId = clip?.Id;
        Clip? excluded = clip is null ? InspectorTargets.First(editor.Session)?.Clip : null;
        bool title = excluded?.Generator is not null;
        bool isStill = excluded is not null && editor.Session.Project.FindMedia(excluded.MediaId)?.IsStillImage == true;
        EmptyText.Text = title ? Sp("NoMaterial") : (isStill ? Sp("Still") : Sp("EmptyText"));
        EmptyText.Visibility = clip is null ? Visibility.Visible : Visibility.Collapsed;
        Body.Visibility = clip is null ? Visibility.Collapsed : Visibility.Visible;
        if (clip is null)
        {
            return;
        }

        bool multi = clips.Count > 1;
        bool isMixed = multi && SpeedEditor.IsMixed(clips);
        bool canChangeRate = multi ? clips.All(c => editor.Read(c) is { CanChangeRate: true, HasCurve: false }) : editor.Read(clip).CanChangeRate;

        SpeedState state = editor.Read(clip);
        _updating = true;
        ClipTitle.Text = multi ? SpeedText.Format(_text, "MultiClip", clips.Count) : ClipLabels.Name(editor.Session.Project, clip);
        ToolTipService.SetToolTip(ClipTitle, ClipTitle.Text);
        if (!editor.IsChanging)
        {
            RateSlider.Value = isMixed ? SpeedMath.ToSlider(1.0) : SpeedMath.ToSlider(state.Rate.ToDouble());
        }

        if (RateBox.FocusState == FocusState.Unfocused)
        {
            RateBox.Text = isMixed ? "—" : (state.IsFrozen ? "0×" : SpeedText.Rate(_text, state.Rate));
        }

        if (DurationBox.FocusState == FocusState.Unfocused)
        {
            DurationBox.Text = multi ? "—" : SpeedText.Duration(_text, state.Duration);
        }

        SourceDurationText.Text = multi ? "—" : (state.IsFrozen ? Sp("Frozen") : SpeedText.Duration(_text, state.SourceDuration) + " →");
        RateSlider.IsEnabled = canChangeRate;
        RateBox.IsEnabled = canChangeRate;
        DurationBox.IsEnabled = !multi && state.CanChangeRate;
        foreach (UIElement button in QuickPanel.Children)
        {
            ((Control)button).IsEnabled = RateSlider.IsEnabled;
        }

        ResetButton.IsEnabled = multi ? clips.Any(c => editor.Read(c).CanReset) : state.CanReset;
        PitchBox.IsChecked = state.PreservePitch;
        PitchBox.IsEnabled = !multi && state.CanChangePitch;
        List<SpeedState> states = multi ? clips.Select(editor.Read).ToList() : [state];
        bool canChangeSampling = states.Any(s => s.CanChangeSampling);
        SamplingBox.IsEnabled = canChangeSampling;
        int samplingIndex = SpeedTabValues.SelectedSamplingIndex(states);
        ChoiceList<FrameSampling> samplingChoices = SpeedTabValues.SamplingChoices(_text);
        _samplingChoices = ComboBoxChoices.Show(SamplingBox, _samplingChoices, samplingChoices, samplingIndex, retry: _samplingRetry);
        ReverseBox.IsChecked = state.IsReversed;
        ReverseBox.IsEnabled = !multi && state.CanReverse;
        ReverseBadge.Visibility = !multi && state.IsReversed ? Visibility.Visible : Visibility.Collapsed;
        ReverseHint.Text = multi ? Sp("Reverse.Multi") : (!state.CanReverse ? Sp("Reverse.Frozen") : "");
        MoreSection.Summary = !multi && state.IsReversed ? Sp("ReverseBadge") : "";
        if (multi)
        {
            ReverseNoticePanel.Visibility = Visibility.Collapsed;
        }
        else
        {
            ShowReverseNotice(clip);
        }

        _freezeShown = !multi && editor.CanFreeze(clip);
        FreezeButton.IsEnabled = _freezeShown;
        FreezeHint.Text = multi ? Sp("Freeze.Multi")
            : (!state.IsVideo ? Sp("Freeze.OnlyVideo")
            : state.IsFrozen ? Sp("Freeze.Already")
            : _freezeShown ? Sp("FreezeHint")
            : Sp("Freeze.Move"));

        if (multi)
        {
            CurveSection.Visibility = Visibility.Collapsed;
            NoteText.Text = canChangeRate ? "" : Sp("Rate.MultiDisabled");
            NoteText.Visibility = canChangeRate ? Visibility.Collapsed : Visibility.Visible;
            WarningPanel.Visibility = Visibility.Collapsed;
        }
        else
        {
            CurveSection.Visibility = Visibility.Visible;
            ShowCurve(editor, clip, state);
            ShowNote(state);
            if (!editor.IsChanging)
            {
                ShowWarning(state.IsFrozen ? 1 : state.Rate.ToDouble(), state.HasAudio);
            }
        }

        _updating = false;
    }

    private void ShowCurve(SpeedEditor editor, Clip clip, SpeedState state)
    {
        CurveState curve = SpeedEditor.ReadCurve(clip);
        for (int i = 0; i < _curveTiles.Count; i++)
        {
            (Button button, Polyline glyph) = _curveTiles[i];
            bool chosen = i == curve.Option;
            button.IsEnabled = curve.CanEdit;
            // Lo elegido en gris, como en las listas (D-027).
            if (chosen)
            {
                button.Background = (Brush)Application.Current.Resources["ControlPressedBrush"];
                button.BorderBrush = (Brush)Application.Current.Resources["TextMutedBrush"];
            }
            else
            {
                button.ClearValue(BackgroundProperty);
                button.ClearValue(BorderBrushProperty);
            }

            if (i == CurveState.CustomOption)
            {
                glyph.Points = CurveGlyph.Line(curve.Option == CurveState.CustomOption && curve.Points is { } own ? own : CustomGlyph, GlyphWidth, GlyphHeight, 2);
            }
        }

        bool hasCurve = curve.Points is not null;
        CurveOption current = SpeedEditor.CurveOptions[curve.Option];
        CurveSection.Summary = SpeedText.Curve(_text, current.Preset, current.IsCustom);
        CurveResetButton.IsEnabled = hasCurve && curve.CanEdit;
        CurveEditor.Visibility = hasCurve ? Visibility.Visible : Visibility.Collapsed;
        CurveDurationRow.Visibility = hasCurve ? Visibility.Visible : Visibility.Collapsed;
        CurveDurationText.Text = SpeedText.Duration(_text, state.SourceDuration) + " → " + SpeedText.Duration(_text, state.Duration);
        CurveHint.Text = !curve.CanEdit ? Sp("Curve.Frozen")
            : hasCurve ? Sp("Curve.EditHelp")
            : Sp("Curve.Create");
        if (hasCurve)
        {
            CurveEditor.Show(clip, curve, SpeedCurveMath.AtOf(clip, editor.Session.Position));
        }
    }

    private void OnCurveTileClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: int option })
        {
            _editor?.ChooseCurve(option);
        }
    }

    private void ShowNote(SpeedState state)
    {
        string? note = state.IsFrozen ? Sp("Rate.Frozen")
            : state.HasCurve ? Sp("Rate.WillReplace")
            : null;
        NoteText.Text = note ?? "";
        NoteText.Visibility = note is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void ShowWarning(double rate, bool hasAudio)
    {
        string? warning = SpeedTabValues.AudioWarning(_text, rate, hasAudio);
        WarningText.Text = warning ?? "";
        WarningPanel.Visibility = warning is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void FinishChange()
    {
        _settle.Stop();
        _editor?.EndChange();
    }

    private void EndPointer()
    {
        _pointerDown = false;
        FinishChange();
        Refresh();
    }

    private void OnSliderValueChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (_updating || _editor is not { } editor)
        {
            return;
        }

        if (!editor.IsChanging)
        {
            editor.BeginChange();
        }

        Rational rate = SpeedMath.FromSlider(e.NewValue);
        editor.Change(rate);
        RateBox.Text = SpeedText.Rate(_text, rate);
        ShowWarning(rate.ToDouble(), editor.Read() is { HasAudio: true });
        if (!_pointerDown)
        {
            _settle.Interval = KeyboardSettle;
            _settle.Start();
        }
    }

    private void OnBoxKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Enter)
        {
            e.Handled = true;
            if (ReferenceEquals(sender, RateBox))
            {
                CommitRate();
            }
            else
            {
                CommitDuration();
            }
        }
        else if (e.Key == Windows.System.VirtualKey.Escape)
        {
            e.Handled = true;
            Refresh(sender as TextBox);
        }
    }

    private void OnRateBoxLostFocus(object sender, RoutedEventArgs e) => CommitRate();

    private void OnDurationBoxLostFocus(object sender, RoutedEventArgs e) => CommitDuration();

    private void CommitRate()
    {
        if (_editor is { } editor && SpeedMath.ParseRate(RateBox.Text) is { } rate)
        {
            editor.SetRate(rate);
        }

        Refresh(RateBox);
    }

    private void CommitDuration()
    {
        if (_editor is { } editor && SpeedMath.ParseDuration(DurationBox.Text) is { } duration)
        {
            editor.SetDuration(duration);
        }

        Refresh(DurationBox);
    }

    // Vuelve a escribir el texto de la caja aunque tenga el foco (tras confirmar o con Esc).
    private void Refresh(TextBox? box)
    {
        if (_editor is { } editor && box is not null)
        {
            IReadOnlyList<Clip> clips = editor.Targets();
            bool multi = clips.Count > 1;
            bool isMixed = multi && SpeedEditor.IsMixed(clips);
            SpeedState? state = editor.Read();
            box.Text = ReferenceEquals(box, RateBox)
                ? (isMixed ? "—" : (state is not null ? SpeedText.Rate(_text, state.Rate) : ""))
                : (multi ? "—" : (state is not null ? SpeedText.Duration(_text, state.Duration) : ""));
        }

        Refresh();
    }

    private void OnQuickClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: Rational rate })
        {
            _editor?.SetRate(rate);
        }
    }

    private void OnResetClick(object sender, RoutedEventArgs e) => UiTask.Run(OnResetClickAsync(sender, e));

    private async Task OnResetClickAsync(object sender, RoutedEventArgs e)
    {
        if (_editor is { } editor)
        {
            await editor.ResetAsync(ConfirmCurveRemovalAsync);
        }
    }

    // Como el aviso de D-024: Cancelar es el botón por defecto y Esc también cancela.
    private async Task<bool> ConfirmCurveRemovalAsync()
    {
        if (DialogGate.IsOpen || XamlRoot is null)
        {
            return false;
        }

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = Sp("Reset.Title"),
            Content = new TextBlock
            {
                Text = Sp("Reset.Message"),
                TextWrapping = TextWrapping.Wrap,
            },
            PrimaryButtonText = Sp("Reset.Confirm"),
            CloseButtonText = Sp("Cancel"),
            DefaultButton = ContentDialogButton.Close,
        };
        return await DialogGate.ShowAsync(dialog) == ContentDialogResult.Primary;
    }

    private void OnReverseClick(object sender, RoutedEventArgs e)
    {
        _editor?.SetReverse(ReverseBox.IsChecked == true);
        Refresh();
    }

    /// <summary>El aviso del proxy obligatorio de la reversa, con el estado del proxy de su medio.</summary>
    private void ShowReverseNotice(Clip clip)
    {
        if (_services is not { } services)
        {
            return;
        }

        MediaSourceResolver? resolver = services.Player.ProxyResolver;
        if (!ReferenceEquals(resolver, _resolver))
        {
            if (_resolver is not null)
            {
                _resolver.StatusChanged -= OnProxyStatusChanged;
            }

            _resolver = resolver;
            if (resolver is not null)
            {
                resolver.StatusChanged += OnProxyStatusChanged;
            }
        }

        MediaRef? media = services.Session.Project.FindMedia(clip.MediaId);
        ProxyStatus? status = null;
        if (resolver is not null && media is { Path.Length: > 0 })
        {
            try
            {
                status = resolver.GetStatus(media.Path);
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
            {
            }
        }

        ReverseNotice? notice = ReverseProxyNotice.For(_text, clip, media, status, resolver?.Policy ?? DefaultPolicy);
        _noticePath = notice is null ? null : media?.Path;
        ReverseNoticePanel.Visibility = notice is null ? Visibility.Collapsed : Visibility.Visible;
        if (notice is null)
        {
            return;
        }

        var brush = (Brush)Application.Current.Resources[notice.IsWarning ? "MeterMidBrush" : "TextMutedBrush"];
        ReverseNoticeText.Text = notice.Text;
        ReverseNoticeText.Foreground = brush;
        ReverseNoticeIcon.Foreground = brush;
        ReverseNoticeIcon.Text = notice.IsWarning ? "" : "";
    }

    // Llega desde hilos de trabajo: solo importa el medio del aviso que se ve.
    private void OnProxyStatusChanged(object? sender, ProxyStatusChangedEventArgs e)
    {
        if (_noticePath is not { } path || !string.Equals(path, e.Status.SourcePath, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        DispatcherQueue.RunLater(() =>
        {
            if (_editor?.Target() is { } clip)
            {
                ShowReverseNotice(clip);
            }
        });
    }

    private void OnPitchClick(object sender, RoutedEventArgs e)
    {
        _editor?.SetPreservePitch(PitchBox.IsChecked == true);
        Refresh();
    }

    private void OnSamplingSelected(object sender, SelectionChangedEventArgs e)
    {
        DispatcherQueue.Choose(_samplingChoices, SamplingBox.SelectedIndex, _updating, sampling =>
            () => _editor?.SetFrameSampling(sampling));
    }

    private void OnFreezeClick(object sender, RoutedEventArgs e) => _editor?.Freeze();
}
