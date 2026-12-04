using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Services.Collab;
using Rodaje.App.Services.Crashes;
using Rodaje.App.Services.Format;
using Rodaje.App.Services.Inspector;
using Rodaje.App.Services.LongActions;
using Rodaje.App.Services.Settings;
using Rodaje.App.Shell;
using Rodaje.App.Views.Inspector;
using Rodaje.Core.Timing;
using Rodaje.Export;
using Rodaje.Export.Running;
using Rodaje.Media.Export;

namespace Rodaje.App.Views.Export;

/// <summary>
/// El diálogo de exportar, como página encima del editor. Cada vez que se abre arma un <see cref="ExportDialogModel"/>
/// con la secuencia, la selección y lo recordado; al exportar pasa la petición (con una copia del proyecto) a la cola y
/// se cierra: la edición sigue mientras exporta.
/// </summary>
internal sealed partial class ExportView : UserControl
{
    private static readonly (string LabelKey, LoudnessTarget? Value)[] LoudnessChoices =
    [
        ("Loudness.Off", null),
        ("Loudness.Platforms", LoudnessTarget.Platforms),
        ("Loudness.Podcast", new LoudnessTarget(-16)),
        ("Loudness.Broadcast", LoudnessTarget.EbuR128),
    ];

    private static readonly ExportFit[] FitChoices = [ExportFit.Bars, ExportFit.Crop, ExportFit.Stretch];

    private readonly UiText _text = UiText.Current;
    private readonly EditorServices _services;
    private readonly ExportJobList _jobs;
    private readonly nint _hwnd;
    private ExportDialogModel? _model;
    private bool _refreshing;
    private bool _refreshQueued;

    private IReadOnlyList<ExportContainer> _containers = [];
    private IReadOnlyList<ExportCodec> _videoCodecs = [];
    private IReadOnlyList<EncoderSpec> _videoEncoders = [];
    private IReadOnlyList<RateChoice> _rates = [];
    private IReadOnlyList<SizeChoice> _sizes = [];
    private IReadOnlyList<int> _bitDepths = [];
    private IReadOnlyList<ChromaSubsampling> _chromas = [];
    private IReadOnlyList<string?> _profiles = [];
    private IReadOnlyList<string?> _speedPresets = [];
    private IReadOnlyList<ExportCodec> _audioCodecs = [];
    private IReadOnlyList<int> _sampleRates = [];
    private IReadOnlyList<int> _channels = [];

    public ExportView(EditorServices services, ExportJobList jobs, nint hwnd)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(jobs);
        _services = services;
        _jobs = jobs;
        _hwnd = hwnd;
        InitializeComponent();
        ApplyDialogText();
        ApplyAdvancedText();
        // El formato de WinRT sigue el idioma de Windows: en es-CO rechazaba «1.5» y leía «1.000» como mil.
        RateValueBox.NumberFormatter = new TypedNumberFormatter(2, _text.NumberFormat);
        RateMaxBox.NumberFormatter = new TypedNumberFormatter(2, _text.NumberFormat);
        KeyframeBox.NumberFormatter = new TypedNumberFormatter(1, _text.NumberFormat);
        AudioRateBox.NumberFormatter = new TypedNumberFormatter(0, _text.NumberFormat);
        PerformanceFastTitle.Text = L("Performance.High");
        PerformanceFastDetail.Text = L("Performance.HighHelp");
        PerformanceLowTitle.Text = L("Performance.Low");
        PerformanceLowDetail.Text = L("Performance.LowHelp");
    }

    private string L(string key) => ExportDialogText.Get(_text, key);

    private string LF(string key, params object[] arguments) => ExportDialogText.Format(_text, key, arguments);

    private void ApplyDialogText()
    {
        PresetHeading.Text = L("PresetHeading");
        SavePresetAction.Content = L("SavePresetAction");
        ImportPresetAction.Content = L("ImportPresetAction");
        ExportPresetButton.Content = L("ExportPresetButton");
        RemovePresetButton.Content = L("RemovePresetButton");
        OutputHeading.Text = L("OutputHeading");
        BrowseAction.Content = L("BrowseAction");
        RangeHeading.Text = L("RangeHeading");
        FormatHeading.Text = L("FormatHeading");
        PresetFormatAction.Content = L("ChangeFormat");
        ProjectFormatAction.Content = L("ChangeFormat");
        AdvancedHeading.Text = L("AdvancedHeading");
        PerformanceHeading.Text = L("PerformanceHeading");
        EstimateHeading.Text = L("EstimateHeading");
        CancelAction.Content = L("CancelAction");
        ProjectsButton.Content = L("ProjectsButton");
        VersionsButton.Content = L("VersionsButton");
        HostExportButton.Content = L("HostExportButton");
        ExportButton.Content = L("ExportButton");
        ToolTipService.SetToolTip(StandardSizeButton, L("StandardSizeButtonHelp"));
        ToolTipService.SetToolTip(ProjectsButton, L("ProjectsButtonHelp"));
        ToolTipService.SetToolTip(VersionsButton, L("VersionsButtonHelp"));
        ToolTipService.SetToolTip(HostExportButton, L("HostExportButtonHelp"));
        AutomationProperties.SetName(PathBox, L("OutputPath"));
        AutomationProperties.SetName(RangeBox, L("RangeHeading"));
        AutomationProperties.SetName(AdvancedToggle, L("AdvancedHeading"));
        AutomationProperties.SetName(PerformanceFast, L("Performance.High"));
        AutomationProperties.SetHelpText(PerformanceFast, L("Performance.HighHelp"));
        AutomationProperties.SetName(PerformanceLow, L("Performance.Low"));
        AutomationProperties.SetHelpText(PerformanceLow, L("Performance.LowHelp"));
    }

    private string A(string key) => ExportAdvancedText.Get(_text, key);

    private string AF(string key, params object[] arguments) => ExportAdvancedText.Format(_text, key, arguments);

    private void ApplyAdvancedText()
    {
        ContainerHeading.Text = A("ContainerHeading");
        ContainerLabel.Text = A("ContainerLabel");
        FastStartBox.Content = A("FastStartBox");
        ChaptersBox.Content = A("ChaptersBox");
        RenderCacheBox.Content = A("RenderCacheBox");
        SubtitlesLabel.Text = A("SubtitlesLabel");
        VideoHeading.Text = A("VideoHeading");
        VideoCodecLabel.Text = A("CodecHeading");
        EncoderLabel.Text = A("EncoderLabel");
        RateLabel.Text = A("RateLabel");
        SizeLabel.Text = A("SizeLabel");
        FitLabel.Text = A("FitLabel");
        FrameRateLabel.Text = A("FrameRateLabel");
        BitDepthLabel.Text = A("BitDepthLabel");
        ChromaLabel.Text = A("ChromaLabel");
        ProfileLabel.Text = A("ProfileLabel");
        SpeedPresetLabel.Text = A("SpeedPresetLabel");
        KeyframeLabel.Text = A("KeyframeLabel");
        MeasureLightBox.Content = A("MeasureLightBox");
        AudioHeading.Text = A("AudioHeading");
        AudioCodecLabel.Text = A("CodecHeading");
        AudioRateLabel.Text = A("AudioRateLabel");
        SampleRateLabel.Text = A("SampleRateLabel");
        ChannelsLabel.Text = A("ChannelsLabel");
        LoudnessLabel.Text = A("LoudnessLabel");
        CommandButton.Content = A("CommandButton");
        CommandHint.Text = A("CommandHint");
        ToolTipService.SetToolTip(RenderCacheBox, A("RenderCacheBoxHelp"));
        ToolTipService.SetToolTip(SubtitlesBox, A("SubtitlesBoxHelp"));
        ToolTipService.SetToolTip(ChromaBox, A("ChromaBoxHelp"));
        ToolTipService.SetToolTip(MeasureLightBox, A("MeasureLightBoxHelp"));
        ToolTipService.SetToolTip(CommandButton, A("CommandButtonHelp"));
        AutomationProperties.SetName(ContainerBox, A("ContainerLabel"));
        AutomationProperties.SetName(SubtitlesBox, A("SubtitlesLabel"));
        AutomationProperties.SetName(VideoSwitch, A("VideoHeading"));
        AutomationProperties.SetName(AudioSwitch, A("AudioHeading"));
        AutomationProperties.SetName(VideoCodecBox, A("CodecHeading"));
        AutomationProperties.SetName(EncoderBox, A("EncoderLabel"));
        AutomationProperties.SetName(RateBox, A("RateLabel"));
        AutomationProperties.SetName(SizeBox, A("SizeLabel"));
        AutomationProperties.SetName(FitBox, A("FitLabel"));
        AutomationProperties.SetName(FrameRateBox, A("FrameRateLabel"));
        AutomationProperties.SetName(BitDepthBox, A("BitDepthLabel"));
        AutomationProperties.SetName(ChromaBox, A("ChromaLabel"));
        AutomationProperties.SetName(ProfileBox, A("ProfileLabel"));
        AutomationProperties.SetName(SpeedPresetBox, A("SpeedPresetLabel"));
        AutomationProperties.SetName(KeyframeBox, A("KeyframeLabel"));
        AutomationProperties.SetName(AudioCodecBox, A("CodecHeading"));
        AutomationProperties.SetName(AudioRateBox, A("AudioRateLabel"));
        AutomationProperties.SetName(SampleRateBox, A("SampleRateLabel"));
        AutomationProperties.SetName(ChannelsBox, A("ChannelsLabel"));
        AutomationProperties.SetName(LoudnessBox, A("LoudnessLabel"));
        AutomationProperties.SetName(RateValueBox, A("RateValue"));
        AutomationProperties.SetName(RateMaxBox, A("RateMaximum"));
        AutomationProperties.SetHelpText(SubtitlesBox, A("SubtitlesBoxHelp"));
    }

    /// <summary>Pide cerrar la página (Cancelar, o tras lanzar la exportación).</summary>
    public event EventHandler? CloseRequested;

    /// <summary>Se lanzó una exportación.</summary>
    public event EventHandler<ExportEntry>? Started;

    /// <summary>El modelo actual, para la autoprueba.</summary>
    internal ExportDialogModel? Model => _model;

    /// <summary>
    /// Autoprueba: pulsa las tarjetas y elige cada rango como lo haría la persona (por el par de automatización, que lanza el
    /// mismo Click) y comprueba que cada elección queda marcada. Devuelve el fallo o <c>null</c>.
    /// </summary>
    /// <summary>Si ya están dibujadas las tarjetas de esos preajustes (la sonda de codificadores terminó).</summary>
    internal bool HasPresetCards(IEnumerable<string> presetIds) =>
        presetIds.All(id => PresetCards.Children.OfType<Button>().Any(b => b.Tag as string == id));

    internal async Task<string?> CheckSwitchingAsync(IReadOnlyList<string> presetIds)
    {
        foreach (string id in presetIds)
        {
            if (PresetCards.Children.OfType<Button>().FirstOrDefault(b => (string)b.Tag == id) is not { } card)
            {
                return $"falta la tarjeta «{id}»";
            }

            new ButtonAutomationPeer(card).Invoke();
            await Task.Delay(200);
            Button? marked = PresetCards.Children.OfType<Button>().FirstOrDefault(b => b.BorderThickness.Left > 1);
            if (_model?.PresetId != id || marked?.Tag as string != id)
            {
                return $"la tarjeta «{id}» no quedó elegida (modelo: {_model?.PresetId}, marcada: {marked?.Tag})";
            }

            if (ExportPresetLibrary.Factory.FirstOrDefault(p => p.Id == id) is { } preset
                && (!string.Equals(AutomationProperties.GetName(card), ExportDialogText.Preset(_text, preset).Name, StringComparison.Ordinal)
                    || !string.Equals(AutomationProperties.GetItemStatus(card), L("Selected"), StringComparison.Ordinal)))
            {
                return $"la tarjeta «{id}» no expuso su nombre localizado o estado elegido";
            }
        }

        for (int i = RangeBox.Items.Count - 1; i >= 0; i--)
        {
            RangeBox.SelectedIndex = i;
            await Task.Delay(150);
            if (_model?.RangeIndex != i || RangeBox.SelectedIndex != i)
            {
                return $"el rango {i} no quedó elegido";
            }
        }

        return null;
    }

    /// <summary>Arma el diálogo con el estado de ahora: secuencia, selección, codificadores y lo recordado.</summary>
    public async Task OpenAsync()
    {
        EditorSession session = _services.Session;
        ExportButton.IsEnabled = false;
        ProjectsButton.IsEnabled = false;
        VersionsButton.IsEnabled = false;
        HostExportButton.IsEnabled = false;
        FooterNote.Text = L("CheckingEncoders");
        IReadOnlyList<EncoderSpec> encoders = await _jobs.Runner.GetEncodersAsync();
        string? projectFolder = session.FilePath is { } file ? Path.GetDirectoryName(file) : null;
        IReadOnlyList<string> proxyOnly = [.. session.Project.Media
            .Where(m => m.Path.Length > 0 && RoomProxies.IsRoomProxyPath(m.ResolvePath(projectFolder ?? Directory.GetCurrentDirectory())))
            .Select(m => m.Name is { Length: > 0 } name ? name : Path.GetFileNameWithoutExtension(m.Path))];
        RoomState room = _services.Collab?.Room.State ?? RoomState.Closed;
        _model = new ExportDialogModel(_services.Settings.Current.Export, session.Sequence, session.SelectedClipIds, encoders, session.ProjectName,
            projectFolder, new SequenceMarks(session.SequenceIn, session.SequenceOut), proxyOnly, _text)
        {
            PendingOutputs = [.. _jobs.Entries.Where(e => !e.IsFinished).Select(e => e.OutputPath)],
            RoomGuest = room is { IsHost: false, InRoom: true },
            CanAskHostExport = room is { IsHost: false } && room.CanEdit,
            MissingOriginals = room is { IsHost: false, InRoom: true } && MediaPlaceholders.MissingOriginals(session.Project),
        };
        _model.Changed += (_, _) => QueueRefresh();
        ShowAdvanced(_services.Settings.Current.Export.AdvancedOpen);
        Refresh();
        ExportButton.Focus(FocusState.Programmatic);
    }

    /// <summary>Despliega o pliega «Avanzado» sin recordarlo (la autoprueba lo abre para dibujarlo con AOT).</summary>
    internal void ShowAdvanced(bool open)
    {
        AdvancedToggle.IsChecked = open;
        AdvancedPanel.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        AdvancedGlyph.Glyph = open ? "" : "";
    }

    /// <summary>
    /// Redibuja después del evento que cambió el modelo, nunca dentro: rehacer la lista de un ComboBox o quitar la tarjeta
    /// pulsada mientras WinUI todavía atiende su clic dejaba el control sin responder al siguiente (el error de «no deja
    /// elegir otro»).
    /// </summary>
    private void QueueRefresh()
    {
        if (_refreshQueued)
        {
            return;
        }

        _refreshQueued = true;
        DispatcherQueue.RunAfterEvent(() =>
        {
            _refreshQueued = false;
            Refresh();
        });
    }

    /// <summary>
    /// Un refresco que llegó con la lista abierta no tocó ese desplegable (ver <c>Fill</c>): al cerrarse, otro refresco
    /// lo pone al día, también si se cerró sin elegir nada.
    /// </summary>
    private void OnDropDownClosed(object sender, object e) => QueueRefresh();

    private void Refresh()
    {
        if (_model is not { } model)
        {
            return;
        }

        _refreshing = true;
        try
        {
            RefreshPresets(model);
            RefreshSimple(model);
            RefreshVideo(model);
            RefreshAudio(model);
            RefreshSide(model);
        }
        finally
        {
            _refreshing = false;
        }
    }

    private void RefreshPresets(ExportDialogModel model)
    {
        var cards = model.Presets
            .Select(p =>
            {
                (string name, string description) = ExportDialogText.Preset(_text, p);
                return (Id: p.Id, Name: name, Description: description, Size: model.PresetSizeLabel(p, _text));
            })
            .Append((Id: ExportPresetLibrary.CustomId, Name: L("Preset.Custom.Name"), Description: L("Preset.Custom.Description"), Size: ""))
            .ToList();
        if (ComboChoices.NeedsRebuild(PresetCards.Children.Select(c => (c as Button)?.Tag as string ?? ""), cards.Select(c => c.Id)))
        {
            PresetCards.Children.Clear();
            foreach ((string id, string name, string description, string size) in cards)
            {
                PresetCards.Children.Add(PresetCard(id, name, description, size));
            }
        }

        foreach (Button card in PresetCards.Children.OfType<Button>())
        {
            bool selected = (string)card.Tag == model.PresetId;
            card.BorderThickness = new Thickness(selected ? 2 : 1);
            card.BorderBrush = (Brush)Application.Current.Resources[selected ? "AccentBrush" : "ControlBorderBrush"];
            AutomationProperties.SetItemStatus(card, selected ? L("Selected") : "");
        }

        bool userPreset = model.Presets.Any(p => p.Id == model.PresetId && p.Origin == ExportPresetOrigin.User);
        RemovePresetButton.IsEnabled = userPreset;
        ExportPresetButton.IsEnabled = model.PresetId != ExportPresetLibrary.CustomId;
    }

    // El tamaño real depende solo de la secuencia: la tarjeta no cambia de texto al elegirla.
    private Button PresetCard(string id, string name, string description, string size)
    {
        var text = new StackPanel { Spacing = 2 };
        text.Children.Add(new TextBlock { Text = name, Style = (Style)Application.Current.Resources["PanelTitleTextStyle"], TextTrimming = TextTrimming.CharacterEllipsis });
        if (size.Length > 0)
        {
            text.Children.Add(new TextBlock { Text = size, Style = (Style)Application.Current.Resources["CaptionTextStyle"], TextTrimming = TextTrimming.CharacterEllipsis });
            description = LF("Preset.WithSize", size, description);
        }

        text.Children.Add(new TextBlock
        {
            Text = description, Style = (Style)Application.Current.Resources["CaptionTextStyle"], TextWrapping = TextWrapping.Wrap,
            TextTrimming = TextTrimming.CharacterEllipsis, MaxLines = size.Length > 0 ? 1 : 2,
        });
        var card = new Button
        {
            Content = text, Tag = id, Width = 176, Height = 70, Padding = new Thickness(10, 6, 10, 6),
            HorizontalContentAlignment = HorizontalAlignment.Left, VerticalContentAlignment = VerticalAlignment.Top,
        };
        AutomationProperties.SetName(card, name);
        AutomationProperties.SetHelpText(card, description);
        ToolTipService.SetToolTip(card, description);
        card.Click += OnPresetClick;
        return card;
    }

    private void RefreshSimple(ExportDialogModel model)
    {
        if (PathBox.FocusState == FocusState.Unfocused)
        {
            PathBox.Text = model.OutputPath;
        }

        string? pathNote = ExportDialogText.OutputNote(_text, model.OutputCheck);
        PathNote.Text = pathNote ?? "";
        PathNote.Visibility = pathNote is null ? Visibility.Collapsed : Visibility.Visible;

        Fill(RangeBox, model.Ranges.Select(r => r.Label), model.RangeIndex);
        SummaryText.Text = Summary(model);

        if (model.StandardSuggestion is var (w, h))
        {
            (int ow, int oh) = model.OutputSize;
            StandardSizeText.Text = LF("Size.Nonstandard", ow, oh);
            StandardSizeButton.Content = LF("Size.Use", w, h);
            StandardSizePanel.Visibility = Visibility.Visible;
        }
        else
        {
            StandardSizePanel.Visibility = Visibility.Collapsed;
        }

        string? presetNote = model.GetPresetShapeNote(_text);
        PresetShapeText.Text = presetNote ?? "";
        PresetShapePanel.Visibility = presetNote is null ? Visibility.Collapsed : Visibility.Visible;
        ProjectFormatText.Text = LF("Format.Current", ExportGeometry.DisplayAspectName(model.SequenceWidth, model.SequenceHeight, _text.NumberFormat),
            model.SequenceWidth, model.SequenceHeight, ExportDialogText.Number(_text, model.SequenceFrameRate.ToDouble(), 3))
            + (model.GetHdrNote(_text) is { } hdr ? $" · {ProjectFormats.ColorSpaceName(model.SequenceColorSpace)}. {hdr}" : "");
    }

    private void RefreshVideo(ExportDialogModel model)
    {
        ExportSettings s = model.Settings;
        _containers = ExportChoices.Containers(model.Encoders);
        Fill(ContainerBox, _containers.Select(value => ExportAdvancedText.Container(_text, value)), Index(_containers, s.Container));
        FastStartBox.IsChecked = s.FastStart;
        FastStartBox.IsEnabled = s.Container is ExportContainer.Mp4 or ExportContainer.Mov or ExportContainer.M4a;
        ChaptersBox.IsChecked = s.ChaptersFromMarkers;
        ChaptersBox.IsEnabled = s.Container is ExportContainer.Mp4 or ExportContainer.Mov or ExportContainer.Mkv;
        RenderCacheBox.IsChecked = s.UseRenderCache;
        Visibility subtitles = model.HasSubtitles ? Visibility.Visible : Visibility.Collapsed;
        SubtitlesLabel.Visibility = SubtitlesBox.Visibility = subtitles;
        Fill(SubtitlesBox, SubtitleModes.Select(m => ExportAdvancedText.Subtitle(_text, m)), model.AllowsSoftSubtitles ? Array.IndexOf(SubtitleModes, s.Subtitles) : 0);
        SubtitlesBox.IsEnabled = model.AllowsSoftSubtitles;

        _videoCodecs = ExportChoices.VideoCodecs(s.Container, model.Encoders);
        VideoSwitch.IsOn = s.Video is not null;
        VideoSwitch.IsEnabled = _videoCodecs.Count > 0 && s.Container.AllowsAudio();
        VideoGrid.Visibility = s.Video is null ? Visibility.Collapsed : Visibility.Visible;
        FitBox.IsEnabled = false;
        if (s.Video is not { } video || model.VideoEncoder is not { } encoder)
        {
            return;
        }

        Fill(VideoCodecBox, _videoCodecs.Select(value => ExportAdvancedText.Codec(_text, value)), Index(_videoCodecs, video.Codec));
        _videoEncoders = ExportChoices.EncodersFor(video.Codec, model.Encoders);
        Fill(EncoderBox, _videoEncoders.Select(value => ExportAdvancedText.Encoder(_text, value)), Index(_videoEncoders, encoder));

        _rates = ExportChoices.RateChoices(encoder);
        RateChoice rate = ExportChoices.RateChoiceOf(video.RateControl.Mode, video.RateControl.TargetSizeBytes is not null);
        Fill(RateBox, _rates.Select(value => ExportAdvancedText.Rate(_text, value)), Index(_rates, rate));
        ShowRateValues(video.RateControl, rate, encoder);

        _sizes = model.SizeChoices;
        Fill(SizeBox, _sizes.Select(z => z.Label), IndexOf(_sizes, z => z.Width == video.Width && z.Height == video.Height));
        Fill(FitBox, FitChoices.Select(f => ExportAdvancedText.Fit(_text, f)), Array.IndexOf(FitChoices, video.Fit));
        FitBox.IsEnabled = model.ShapeDiffers;
        Fill(FrameRateBox, model.FrameRateLabels, IndexOf(ExportGeometry.FrameRates, f => f.Rate == video.FrameRate));

        _bitDepths = ExportChoices.BitDepths(encoder);
        Fill(BitDepthBox, _bitDepths.Select(b => $"{b} bits"), Index(_bitDepths, video.BitDepth));
        _chromas = ExportChoices.Chromas(encoder, video.BitDepth);
        Fill(ChromaBox, _chromas.Select(ExportChoices.ChromaName), Math.Max(0, Index(_chromas, video.Chroma)));
        ChromaBox.IsEnabled = _chromas.Count > 1;
        ExportPixelFormat? pixels = encoder.PixelFormatFor(video.BitDepth, video.Chroma, video.Alpha);
        _profiles = [null, .. ExportChoices.Profiles(encoder, pixels).Select(p => p.Id)];
        Fill(ProfileBox, _profiles.Select(id => id is null ? A("Profile.Automatic") : encoder.Profiles.First(p => p.Id == id).Name), Index(_profiles, video.Profile));
        ProfileBox.IsEnabled = _profiles.Count > 1;
        _speedPresets = [null, .. encoder.SpeedPresets];
        Fill(SpeedPresetBox, _speedPresets.Select(p => p ?? (encoder.DefaultSpeedPreset is { } d ? AF("Speed.DefaultWithValue", d) : A("Speed.Default"))),
            Index(_speedPresets, video.SpeedPreset));
        SpeedPresetBox.IsEnabled = _speedPresets.Count > 1;
        KeyframeBox.IsEnabled = !encoder.IntraOnly;
        KeyframeBox.Value = video.Gop.KeyframeSeconds ?? double.NaN;
        MeasureLightBox.Visibility = model.OffersLightMeasurement ? Visibility.Visible : Visibility.Collapsed;
        MeasureLightBox.IsChecked = video.MeasureLightLevels;
    }

    private void ShowRateValues(RateControl rate, RateChoice choice, EncoderSpec encoder)
    {
        RateMaxBox.Visibility = choice == RateChoice.Vbr ? Visibility.Visible : Visibility.Collapsed;
        RateValueBox.Visibility = choice is RateChoice.Lossless or RateChoice.ProfileDefined ? Visibility.Collapsed : Visibility.Visible;
        switch (choice)
        {
            case RateChoice.Quality when encoder.Quality is { } scale:
                RateValueBox.Minimum = scale.Min;
                RateValueBox.Maximum = scale.Max;
                RateValueBox.Value = rate.Quality ?? scale.Default;
                RateUnit.Text = AF(scale.LowerIsBetter ? "Rate.LowerBetter" : "Rate.HigherBetter", scale.Name,
                    ExportDialogText.Number(_text, scale.Min), ExportDialogText.Number(_text, scale.Max));
                break;
            case RateChoice.Vbr:
                SetMbps(RateValueBox, rate.BitrateKbps);
                SetMbps(RateMaxBox, rate.MaxBitrateKbps ?? rate.BitrateKbps);
                RateUnit.Text = A("Rate.MbpsAverageMaximum");
                break;
            case RateChoice.Cbr:
                SetMbps(RateValueBox, rate.BitrateKbps);
                RateUnit.Text = "Mbps";
                break;
            case RateChoice.TargetSize:
                RateValueBox.Minimum = 1;
                RateValueBox.Maximum = 1_000_000;
                RateValueBox.Value = (rate.TargetSizeBytes ?? 0) / 1e6;
                RateUnit.Text = A("Rate.TwoPass");
                break;
            default:
                RateUnit.Text = ExportAdvancedText.Rate(_text, choice);
                break;
        }
    }

    private static void SetMbps(NumberBox box, int? kbps)
    {
        box.Minimum = 0.1;
        box.Maximum = 1000;
        box.Value = (kbps ?? 0) / 1000.0;
    }

    private void RefreshAudio(ExportDialogModel model)
    {
        ExportSettings s = model.Settings;
        _audioCodecs = ExportChoices.AudioCodecs(s.Container, model.Encoders);
        AudioSwitch.IsOn = s.Audio is not null;
        AudioSwitch.IsEnabled = _audioCodecs.Count > 0 && !s.Container.IsAudioOnly();
        AudioGrid.Visibility = s.Audio is null ? Visibility.Collapsed : Visibility.Visible;
        if (s.Audio is not { } audio || model.AudioEncoder is not { } encoder)
        {
            return;
        }

        Fill(AudioCodecBox, _audioCodecs.Select(value => ExportAdvancedText.Codec(_text, value)), Index(_audioCodecs, audio.Codec));
        bool lossless = audio.RateControl.Mode == RateControlMode.Lossless;
        AudioRateBox.Visibility = lossless ? Visibility.Collapsed : Visibility.Visible;
        AudioRateBox.Value = audio.RateControl.BitrateKbps ?? double.NaN;
        AudioRateUnit.Text = lossless ? A("Rate.Lossless") : "kbps";
        _sampleRates = ExportChoices.SampleRates(encoder);
        Fill(SampleRateBox, _sampleRates.Select(r => ExportDialogText.Number(_text, r / 1000.0) + " kHz"), Index(_sampleRates, audio.SampleRate));
        _channels = ExportChoices.Channels(encoder);
        Fill(ChannelsBox, _channels.Select(c => c switch { 1 => L("Summary.Mono"), 2 => L("Summary.Stereo"), 6 => "5.1", _ => LF("Summary.Channels", c) }), Index(_channels, audio.Channels));
        Fill(LoudnessBox, LoudnessChoices.Select(l => A(l.LabelKey)), Array.FindIndex(LoudnessChoices, l => l.Value?.Lufs == audio.Loudness?.Lufs));
    }

    private void RefreshSide(ExportDialogModel model)
    {
        PerformanceFast.IsChecked = model.Performance == ExportPerformance.Fastest;
        PerformanceLow.IsChecked = model.Performance == ExportPerformance.Background;
        ExportEstimate estimate = model.Estimate;
        EstimateText.Text = (estimate.Approximate ? "≈ " : "") + ExportDialogText.Bytes(_text, estimate.Bytes);
        EstimateDetail.Text = LF(model.Performance == ExportPerformance.Fastest ? "Estimate.High" : "Estimate.Low", ExportText.Duration(estimate.Time))
            + (estimate.Approximate ? " " + L("Estimate.Approximate") : "");
        RefreshStreamCopy(model);
        ShowAdjustments(model);
        IReadOnlyList<string> problems = model.GetProblems(_text);
        ProblemsText.Text = string.Join("\n", problems);
        ProblemsText.Visibility = problems.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        ExportButton.IsEnabled = problems.Count == 0;
        ProjectsButton.IsEnabled = problems.Count == 0;
        VersionsButton.IsEnabled = model.VersionProblems.Count == 0;
        HostExportButton.Visibility = model.RoomGuest ? Visibility.Visible : Visibility.Collapsed;
        HostExportButton.IsEnabled = model.CanExportOnHost;
        FooterNote.Text = _jobs.Runner.IsSimulation
            ? L("Simulation")
            : _jobs.ActiveCount > 0 ? L("WillQueue") : "";
    }

    /// <summary>«MP4 · H.264 por GPU (h264_nvenc) · 1920×1080 · 30 fps · VBR 12 Mbps · AAC 192 kbps estéreo».</summary>
    private string Summary(ExportDialogModel model)
    {
        ExportSettings s = model.Settings;
        var parts = new List<string> { ExportAdvancedText.Container(_text, s.Container) };
        if (s.Video is { } video && model.VideoEncoder is { } encoder)
        {
            string where = L(encoder.IsHardware ? "Summary.Gpu" : encoder.Vendor == EncoderVendor.Microsoft ? "Summary.Windows" : "Summary.Cpu");
            parts.Add(LF("Summary.Encoder", ExportAdvancedText.Codec(_text, video.Codec), where, encoder.Id));
            parts.Add(model.SizeLabel(model.OutputSize, _text));
            parts.Add($"{ExportDialogText.Number(_text, model.FrameRate.ToDouble(), 3)} fps");
            if (video.BitDepth != 8)
            {
                parts.Add($"{video.BitDepth} bits");
            }

            if (video.Chroma != ChromaSubsampling.Chroma420)
            {
                parts.Add(ExportChoices.ChromaName(video.Chroma));
            }

            RateControl rate = video.RateControl;
            parts.Add(ExportChoices.RateChoiceOf(rate.Mode, rate.TargetSizeBytes is not null) switch
            {
                RateChoice.Vbr => $"VBR {ExportDialogText.Number(_text, (rate.BitrateKbps ?? 0) / 1000.0)} Mbps",
                RateChoice.Cbr => $"CBR {ExportDialogText.Number(_text, (rate.BitrateKbps ?? 0) / 1000.0)} Mbps",
                RateChoice.TargetSize => LF("Summary.TargetSize", ExportDialogText.Bytes(_text, rate.TargetSizeBytes ?? 0)),
                RateChoice.Quality when encoder.Quality is { } q => $"{q.Name} {ExportDialogText.Number(_text, rate.Quality ?? q.Default)}",
                RateChoice.Lossless => L("Summary.Lossless"),
                _ => video.Profile is { } p && encoder.Profiles.FirstOrDefault(x => x.Id == p) is { } profile ? profile.Name : L("Summary.DefaultProfile"),
            });
        }

        if (s.Audio is { } audio)
        {
            string channels = audio.Channels switch { 1 => L("Summary.Mono"), 2 => L("Summary.Stereo"), 6 => "5.1", _ => LF("Summary.Channels", audio.Channels) };
            string rate = audio.RateControl.Mode == RateControlMode.Lossless ? L("Summary.Lossless") : $"{audio.RateControl.BitrateKbps} kbps";
            parts.Add($"{ExportAdvancedText.Codec(_text, audio.Codec)} {rate} {channels}"
                + (audio.Loudness is { } l ? $", {ExportDialogText.Number(_text, l.Lufs)} LUFS" : ""));
        }
        else if (s.Video is not null)
        {
            parts.Add(L("Summary.NoAudio"));
        }

        // Con una secuencia HDR, si sale en HDR o cae a SDR se dice aquí y no solo en Avanzado, que suele estar plegado.
        return string.Join(" · ", parts) + (model.GetHdrNote(_text) is { } hdr ? $"\n{hdr}" : "");
    }

    /// <summary>Pone las opciones y la elegida; si las opciones no cambiaron, solo mueve la elección (ver <see cref="QueueRefresh"/>).</summary>
    /// <remarks>
    /// Con la lista abierta no se toca nada: cambiar los elementos o la elección de un desplegable abierto de WinUI puede
    /// cerrar la app sin rastro (tarea 91); el próximo refresco lo pone al día (<see cref="OnDropDownClosed"/>). La decisión es
    /// la de los demás desplegables (<see cref="ComboBoxChoices"/>): al rehacer, quita la elección antes de vaciar.
    /// </remarks>
    private static void Fill(ComboBox box, IEnumerable<string> labels, int selected)
    {
        var shown = ComboChoices.FromLabels(box.Items.Select(i => (i as ComboBoxItem)?.Content as string ?? ""));
        var next = ComboChoices.FromLabels(labels);
        _ = ComboBoxChoices.Show(box, shown, next, selected, i => new ComboBoxItem { Content = next.Labels[i] });
    }

    private static int IndexOf<T>(IReadOnlyList<T> items, Func<T, bool> match)
    {
        for (int i = 0; i < items.Count; i++)
        {
            if (match(items[i]))
            {
                return i;
            }
        }

        return -1;
    }

    private static int Index<T>(IReadOnlyList<T> items, T value) => IndexOf(items, x => EqualityComparer<T>.Default.Equals(x, value));

    private bool TryChange(ComboBox box, out int index)
    {
        index = box.SelectedIndex;
        return !_refreshing && _model is not null && index >= 0;
    }

    private void UpdateVideo(Func<VideoExportSettings, VideoExportSettings> change) =>
        _model?.Update(s => s.Video is { } v ? s with { Video = change(v) } : s);

    private void UpdateAudio(Func<AudioExportSettings, AudioExportSettings> change) =>
        _model?.Update(s => s.Audio is { } a ? s with { Audio = change(a) } : s);

    private void OnPresetClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string id })
        {
            _model?.SelectPreset(id);
        }
    }

    private void OnRangeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (TryChange(RangeBox, out int index) && index != _model!.RangeIndex)
        {
            _model.SetRange(index);
        }
    }

    private void OnPathLostFocus(object sender, RoutedEventArgs e) => _model?.SetOutputPath(PathBox.Text);

    private void OnPathKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Enter)
        {
            OnExportClick(sender, e);
            e.Handled = true;
        }
    }

    private void OnBrowseClick(object sender, RoutedEventArgs e)
    {
        if (_model is not { } model)
        {
            return;
        }

        string extension = ExportRanges.Extension(model.Settings);
        EditorSession session = _services.Session;
        string? projectFolder = session.FilePath is { } projectFile ? Path.GetDirectoryName(projectFile) : null;
        string? path = FileDialogs.Save(_hwnd, L("OutputPicker"), Path.GetFileName(model.OutputPath), extension,
            FileDialogFolderPolicy.SaveFolder(_services.Settings.Current, SaveDialogKind.Export, projectFolder),
            ($"{ExportAdvancedText.Container(_text, model.Settings.Container)} (*.{extension})", "*." + extension));
        if (path is not null)
        {
            FileDialogFolderPolicy.RememberSave(_services.Settings.Current, SaveDialogKind.Export, path);
            _services.Settings.SaveIfChanged();
            model.SetOutputPath(path);
            PathBox.Text = model.OutputPath;
        }
    }

    /// <summary>Guarda el borrador actual antes de abrir el formato del proyecto para poder retomarlo al volver.</summary>
    private void OnChangeProjectFormatClick(object sender, RoutedEventArgs e)
    {
        _model?.RememberDraft();
        try
        {
            _services.Settings.SaveIfChanged();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _services.Session.Notify(NotificationSeverity.Warning, "Preferencias de exportación", "No se pudo guardar el borrador de exportación: " + ex.Message);
        }

        CloseRequested?.Invoke(this, EventArgs.Empty);
        DispatcherQueue.RunLater(() => _services.Shortcuts.Invoke(Views.Player.PlayerActionIds.ProjectFormat));
    }

    private void OnAdvancedClick(object sender, RoutedEventArgs e)
    {
        bool open = AdvancedToggle.IsChecked == true;
        ShowAdvanced(open);
        _services.Settings.Current.Export.AdvancedOpen = open;
    }

    private void OnContainerChanged(object sender, SelectionChangedEventArgs e)
    {
        if (TryChange(ContainerBox, out int index))
        {
            ExportContainer container = _containers[index];
            _model!.Update(s => s with { Container = container });
        }
    }

    private void OnFastStartClick(object sender, RoutedEventArgs e) => _model?.Update(s => s with { FastStart = FastStartBox.IsChecked == true });

    private static readonly SubtitleExport[] SubtitleModes = [SubtitleExport.Burned, SubtitleExport.Both, SubtitleExport.Embedded];

    private void OnSubtitlesChanged(object sender, SelectionChangedEventArgs e)
    {
        if (TryChange(SubtitlesBox, out int index))
        {
            SubtitleExport mode = SubtitleModes[index];
            _model!.Update(s => s with { Subtitles = mode });
        }
    }

    private void OnChaptersClick(object sender, RoutedEventArgs e) =>
        _model?.Update(s => s with { ChaptersFromMarkers = ChaptersBox.IsChecked == true });

    private void OnRenderCacheClick(object sender, RoutedEventArgs e) =>
        _model?.Update(s => s with { UseRenderCache = RenderCacheBox.IsChecked == true });

    private void OnVideoToggled(object sender, RoutedEventArgs e)
    {
        if (!_refreshing && _model is { } model && VideoSwitch.IsOn != (model.Settings.Video is not null))
        {
            model.SetVideoEnabled(VideoSwitch.IsOn);
        }
    }

    private void OnAudioToggled(object sender, RoutedEventArgs e)
    {
        if (!_refreshing && _model is { } model && AudioSwitch.IsOn != (model.Settings.Audio is not null))
        {
            model.SetAudioEnabled(AudioSwitch.IsOn);
        }
    }

    private void OnVideoCodecChanged(object sender, SelectionChangedEventArgs e)
    {
        if (TryChange(VideoCodecBox, out int index) && _model!.Settings.Video is { } video && video.Codec != _videoCodecs[index])
        {
            ExportCodec codec = _videoCodecs[index];
            VideoExportSettings fresh = ExportSettingsEditor.DefaultVideo(codec, _model.Encoders);
            UpdateVideo(v => fresh with { Width = v.Width, Height = v.Height, Fit = v.Fit, FrameRate = v.FrameRate, Crop = v.Crop });
        }
    }

    private void OnEncoderChanged(object sender, SelectionChangedEventArgs e)
    {
        if (TryChange(EncoderBox, out int index))
        {
            string id = _videoEncoders[index].Id;
            UpdateVideo(v => v with { EncoderId = id });
        }
    }

    private void OnRateChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!TryChange(RateBox, out int index) || _model is not { Settings.Video: { } video } model)
        {
            return;
        }

        (int w, int h) = model.OutputSize;
        int kbps = ExportSettingsEditor.SuggestedVideoKbps(video.Codec, w, h, model.FrameRate.ToDouble());
        RateControl rate = _rates[index] switch
        {
            RateChoice.Vbr => RateControl.Vbr(kbps, kbps * 3 / 2),
            RateChoice.Cbr => RateControl.Cbr(kbps),
            RateChoice.TargetSize => RateControl.TargetSize(Math.Max(1_000_000, model.Estimate.Bytes)),
            RateChoice.Lossless => RateControl.Lossless,
            RateChoice.ProfileDefined => RateControl.ProfileDefined,
            _ => RateControl.ConstantQuality(),
        };
        UpdateVideo(v => v with { RateControl = rate });
    }

    private void OnRateValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (_refreshing || double.IsNaN(args.NewValue) || _model?.Settings.Video is not { } video)
        {
            return;
        }

        double value = args.NewValue;
        RateControl rate = video.RateControl;
        rate = ExportChoices.RateChoiceOf(rate.Mode, rate.TargetSizeBytes is not null) switch
        {
            RateChoice.Quality => rate with { Quality = Math.Round(value) },
            RateChoice.Vbr => rate with { BitrateKbps = Kbps(value), MaxBitrateKbps = Math.Max(rate.MaxBitrateKbps ?? 0, Kbps(value)) },
            RateChoice.Cbr => rate with { BitrateKbps = Kbps(value), MaxBitrateKbps = Kbps(value) },
            RateChoice.TargetSize => rate with { TargetSizeBytes = (long)Math.Round(Math.Max(1, value) * 1e6) },
            _ => rate,
        };
        UpdateVideo(v => v with { RateControl = rate });
    }

    private void OnRateMaxChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (!_refreshing && !double.IsNaN(args.NewValue) && _model?.Settings.Video is { } video)
        {
            UpdateVideo(v => v with { RateControl = video.RateControl with { MaxBitrateKbps = Kbps(args.NewValue) } });
        }
    }

    private static int Kbps(double mbps) => (int)Math.Max(1, Math.Round(mbps * 1000));

    private void OnUseStandardSizeClick(object sender, RoutedEventArgs e) => _model?.UseStandardSize();

    private void OnSizeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (TryChange(SizeBox, out int index))
        {
            SizeChoice size = _sizes[index];
            UpdateVideo(v => v with { Width = size.Width, Height = size.Height });
        }
    }

    private void OnFitChanged(object sender, SelectionChangedEventArgs e)
    {
        if (TryChange(FitBox, out int index))
        {
            ExportFit fit = FitChoices[index];
            UpdateVideo(v => v with { Fit = fit });
        }
    }

    private void OnFrameRateChanged(object sender, SelectionChangedEventArgs e)
    {
        if (TryChange(FrameRateBox, out int index))
        {
            Rational? rate = ExportGeometry.FrameRates[index].Rate;
            UpdateVideo(v => v with { FrameRate = rate });
        }
    }

    private void OnBitDepthChanged(object sender, SelectionChangedEventArgs e)
    {
        if (TryChange(BitDepthBox, out int index))
        {
            int bits = _bitDepths[index];
            UpdateVideo(v => v with { BitDepth = bits });
        }
    }

    private void OnChromaChanged(object sender, SelectionChangedEventArgs e)
    {
        if (TryChange(ChromaBox, out int index) && index < _chromas.Count)
        {
            ChromaSubsampling chroma = _chromas[index];
            UpdateVideo(v => v with { Chroma = chroma });
        }
    }

    /// <summary>«Copiar la línea de ffmpeg»: los argumentos de la exportación con estos ajustes, al portapapeles.</summary>
    private void OnCopyCommandClick(object sender, RoutedEventArgs e)
    {
        if (_model is not { } model)
        {
            return;
        }

        model.SetOutputPath(PathBox.Text);
        if (!model.CanExport)
        {
            _services.Session.Notify(NotificationSeverity.Informational, A("Command.Title"), A("Command.FixSettings"));
            return;
        }

        EditorSession session = _services.Session;
        string? projectFolder = session.FilePath is { } file ? Path.GetDirectoryName(file) : null;
        string text;
        try
        {
            ExportRequest request = model.CreatePreviewRequest(session.Project.Clone(), session.SequenceId, projectFolder);
            text = ExportCommandLine.Text(ExportPlan.Create(request, model.Encoders));
        }
        catch (Exception ex) when (ex is ExportException or ArgumentException or InvalidOperationException)
        {
            session.Notify(NotificationSeverity.Warning, A("Command.Failed"), ex.Message);
            return;
        }

        var package = new global::Windows.ApplicationModel.DataTransfer.DataPackage();
        package.SetText(text);
        Rodaje.App.Shell.SystemAccess.SetClipboard(package);
        session.Notify(NotificationSeverity.Success, A("Command.Copied"),
            A("Command.Details"));
    }

    private void OnProfileChanged(object sender, SelectionChangedEventArgs e)
    {
        if (TryChange(ProfileBox, out int index))
        {
            string? profile = _profiles[index];
            UpdateVideo(v => v with { Profile = profile });
        }
    }

    private void OnSpeedPresetChanged(object sender, SelectionChangedEventArgs e)
    {
        if (TryChange(SpeedPresetBox, out int index))
        {
            string? preset = _speedPresets[index];
            UpdateVideo(v => v with { SpeedPreset = preset });
        }
    }

    private void OnMeasureLightClick(object sender, RoutedEventArgs e) => UpdateVideo(v => v with { MeasureLightLevels = MeasureLightBox.IsChecked == true });

    private void OnKeyframeChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (!_refreshing && !double.IsNaN(args.NewValue))
        {
            double seconds = Math.Clamp(args.NewValue, 0.1, 60);
            UpdateVideo(v => v with { Gop = v.Gop with { KeyframeSeconds = seconds } });
        }
    }

    private void OnAudioCodecChanged(object sender, SelectionChangedEventArgs e)
    {
        if (TryChange(AudioCodecBox, out int index) && _model!.Settings.Audio is { } audio && audio.Codec != _audioCodecs[index])
        {
            AudioExportSettings fresh = ExportSettingsEditor.DefaultAudio(_audioCodecs[index], _model.Encoders);
            UpdateAudio(a => fresh with { SampleRate = a.SampleRate, Channels = a.Channels, Loudness = a.Loudness });
        }
    }

    private void OnAudioRateChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (!_refreshing && !double.IsNaN(args.NewValue))
        {
            int kbps = (int)Math.Round(Math.Clamp(args.NewValue, 32, 512));
            UpdateAudio(a => a with { RateControl = a.RateControl with { BitrateKbps = kbps } });
        }
    }

    private void OnSampleRateChanged(object sender, SelectionChangedEventArgs e)
    {
        if (TryChange(SampleRateBox, out int index))
        {
            int rate = _sampleRates[index];
            UpdateAudio(a => a with { SampleRate = rate });
        }
    }

    private void OnChannelsChanged(object sender, SelectionChangedEventArgs e)
    {
        if (TryChange(ChannelsBox, out int index))
        {
            int channels = _channels[index];
            UpdateAudio(a => a with { Channels = channels });
        }
    }

    private void OnLoudnessChanged(object sender, SelectionChangedEventArgs e)
    {
        if (TryChange(LoudnessBox, out int index))
        {
            LoudnessTarget? target = LoudnessChoices[index].Value;
            UpdateAudio(a => a with { Loudness = target });
        }
    }

    private void OnPerformanceChecked(object sender, RoutedEventArgs e)
    {
        if (!_refreshing && sender is RadioButton { Tag: string tag } && Enum.TryParse(tag, out ExportPerformance performance))
        {
            _model?.SetPerformance(performance);
        }
    }

    private void OnSavePresetClick(object sender, RoutedEventArgs e) => UiTask.Run(OnSavePresetClickAsync(sender, e));

    private async Task OnSavePresetClickAsync(object sender, RoutedEventArgs e)
    {
        if (_model is not { } model || XamlRoot is null)
        {
            return;
        }

        var name = new TextBox { PlaceholderText = L("Preset.Example"), Text = "" };
        AutomationProperties.SetName(name, L("Preset.Name"));
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot, Title = L("Preset.SaveTitle"), Content = name, PrimaryButtonText = L("Save"), CloseButtonText = L("CancelAction"),
            DefaultButton = ContentDialogButton.Primary,
        };
        if (await DialogGate.ShowAsync(dialog) != ContentDialogResult.Primary || string.IsNullOrWhiteSpace(name.Text))
        {
            return;
        }

        if (ExportPresetLibrary.FindUserPreset(_services.Settings.Current.Export, name.Text) is { } existing && XamlRoot is not null)
        {
            var confirm = new ContentDialog
            {
                XamlRoot = XamlRoot, Title = LF("Preset.ReplaceTitle", existing.Name),
                Content = L("Preset.ReplaceBody"),
                PrimaryButtonText = L("Replace"), CloseButtonText = L("CancelAction"), DefaultButton = ContentDialogButton.Close,
            };
            if (await DialogGate.ShowAsync(confirm) != ContentDialogResult.Primary)
            {
                return;
            }
        }

        try
        {
            ExportPreset preset = model.SavePreset(name.Text);
            _services.Session.Notify(NotificationSeverity.Success, L("Preset.Saved"), LF("Preset.Added", preset.Name));
        }
        catch (InvalidOperationException ex)
        {
            _services.Session.Notify(NotificationSeverity.Warning, L("Preset.List"), ex.Message);
        }
    }

    private void OnImportPresetClick(object sender, RoutedEventArgs e)
    {
        if (_model is not { } model)
        {
            return;
        }

        IReadOnlyList<string> picked = FileDialogs.Open(_hwnd, L("Preset.ImportTitle"), multiple: false,
            FileDialogFolderPolicy.OpenFolder(_services.Settings.Current),
            (L("Preset.FileType"), "*" + ExportPresetLibrary.FileExtension));
        FileDialogFolderPolicy.RememberOpen(_services.Settings.Current, picked.Count > 0 ? picked[0] : null);
        if (picked.Count == 0)
        {
            return;
        }

        try
        {
            ExportPreset preset = ExportPresetLibrary.Import(_services.Settings.Current.Export, picked[0]);
            model.SelectPreset(preset.Id);
            _services.Session.Notify(NotificationSeverity.Success, L("Preset.Imported"), LF("Preset.Added", preset.Name));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException)
        {
            _services.Session.Notify(NotificationSeverity.Warning, L("Preset.ImportFailed"), ex.Message);
        }
    }

    private void OnExportPresetClick(object sender, RoutedEventArgs e)
    {
        if (_model is not { } model || ExportPresetLibrary.Find(_services.Settings.Current.Export, model.PresetId) is not { } preset)
        {
            return;
        }

        string suggested = Path.ChangeExtension(ExportRanges.SuggestFileName(preset.Name, model.Settings), ExportPresetLibrary.FileExtension);
        string? projectFolder = _services.Session.FilePath is { } projectFile ? Path.GetDirectoryName(projectFile) : null;
        string? path = FileDialogs.Save(_hwnd, L("Preset.WriteTitle"), suggested, ExportPresetLibrary.FileExtension.TrimStart('.'),
            FileDialogFolderPolicy.SaveFolder(_services.Settings.Current, SaveDialogKind.ExportPreset, projectFolder),
            (L("Preset.FileType"), "*" + ExportPresetLibrary.FileExtension));
        if (path is null)
        {
            return;
        }

        FileDialogFolderPolicy.RememberSave(_services.Settings.Current, SaveDialogKind.ExportPreset, path);
        _services.Settings.SaveIfChanged();

        try
        {
            ExportPresetLibrary.WriteFile(preset, path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _services.Session.Notify(NotificationSeverity.Warning, L("Preset.WriteFailed"), ex.Message);
        }
    }

    private void OnRemovePresetClick(object sender, RoutedEventArgs e) => UiTask.Run(OnRemovePresetClickAsync());

    private async Task OnRemovePresetClickAsync()
    {
        if (_model is not { } model || XamlRoot is not { } root || DialogGate.IsOpen
            || ExportPresetLibrary.Find(_services.Settings.Current.Export, model.PresetId) is not { Origin: ExportPresetOrigin.User } preset)
        {
            return;
        }

        var dialog = new ContentDialog
        {
            XamlRoot = root,
            Title = L("Preset.RemoveTitle"),
            Content = LF("Preset.RemoveBody", preset.Name),
            PrimaryButtonText = L("Preset.RemoveAction"),
            CloseButtonText = L("CancelAction"),
            DefaultButton = ContentDialogButton.Close,
        };
        if (await DialogGate.ShowAsync(dialog) == ContentDialogResult.Primary
            && ReferenceEquals(_model, model) && model.PresetId == preset.Id)
        {
            model.RemovePreset(preset.Id);
        }
    }

    private void OnCancelClick(object sender, RoutedEventArgs e) => CloseRequested?.Invoke(this, EventArgs.Empty);

    private void OnExportClick(object sender, RoutedEventArgs e) => UiTask.Run(OnExportClickAsync(sender, e));

    private async Task OnExportClickAsync(object sender, RoutedEventArgs e)
    {
        if (_model is not { } model)
        {
            return;
        }

        model.SetOutputPath(PathBox.Text);
        if (!model.CanExport)
        {
            return;
        }

        if (model.OutputCheck == OutputCheck.Exists && XamlRoot is not null)
        {
            var confirm = new ContentDialog
            {
                XamlRoot = XamlRoot, Title = L("Output.ReplaceTitle"),
                Content = LF("Output.ReplaceBody", Path.GetFileName(model.OutputPath)),
                PrimaryButtonText = L("Replace"), CloseButtonText = L("CancelAction"), DefaultButton = ContentDialogButton.Close,
            };
            if (await DialogGate.ShowAsync(confirm) != ContentDialogResult.Primary)
            {
                return;
            }
        }

        EditorSession session = _services.Session;
        string? projectFolder = session.FilePath is { } file ? Path.GetDirectoryName(file) : null;
        ExportRequest request = model.CreateRequest(session.Project.Clone(), session.SequenceId, projectFolder);
        ExportEntry entry = _jobs.Enqueue(request);
        Started?.Invoke(this, entry);
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    private void OnHostExportClick(object sender, RoutedEventArgs e) => UiTask.Run(OnHostExportClickAsync());

    /// <summary>
    /// «Exportar en el anfitrión»: manda el pedido (solo ajustes, rango y nombre sugerido, sin rutas) y sigue su progreso
    /// en la barra de avisos; el archivo queda en el equipo de quien hospeda la sala.
    /// </summary>
    private async Task OnHostExportClickAsync()
    {
        if (_model is not { } model || _services.Collab is not { } collab)
        {
            return;
        }

        model.SetOutputPath(PathBox.Text);
        if (!model.CanExportOnHost)
        {
            return;
        }

        EditorSession session = _services.Session;
        string sequenceId = session.SequenceId;
        string suggestedName = Path.GetFileName(model.OutputPath);
        ExportSettings settings = model.ResolvedSettings();
        ExportRange? range = model.Ranges[model.RangeIndex].Range;
        // Se cierra ya: la espera y el avance siguen en la barra de avisos, con Cancelar.
        CloseRequested?.Invoke(this, EventArgs.Empty);
        using LongActionScope? scope = _services.LongActions.TryBegin(
            "exportar.anfitrion", "Exportar en el anfitrión", "La exportación se hace en el equipo de quien hospeda la sala.",
            canCancel: true, showAfter: LongActionService.QuickOperationDelay);
        try
        {
            string fileName = await ExportShareGuest.RequestAsync(collab.Room, sequenceId, suggestedName, settings, range,
                scope?.Operation, scope?.Token ?? CancellationToken.None);
            session.Notify(NotificationSeverity.Success, "Exportado en el anfitrión",
                $"«{fileName}» quedó en el equipo de quien hospeda la sala. El archivo está allí: pídeselo si lo necesitas.");
        }
        catch (OperationCanceledException)
        {
            session.Notify(NotificationSeverity.Informational, "Exportar en el anfitrión", "Cancelado: no quedó nada exportando allí.");
        }
        catch (CollabException ex)
        {
            session.Notify(NotificationSeverity.Warning, "No se pudo exportar en el anfitrión", ex.Message);
        }
    }
}
