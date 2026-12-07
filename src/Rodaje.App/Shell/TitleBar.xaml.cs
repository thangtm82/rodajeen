using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Services.Crashes;
using Rodaje.App.Services.Settings;
using Rodaje.App.Services.Shortcuts;
using Rodaje.App.Services.Templates;
using Rodaje.App.Theme;
using Rodaje.App.Views.Inspector;
using Rodaje.Engine.Timeline;

namespace Rodaje.App.Shell;

/// <summary>Barra de título: los menús lanzan acciones por su identificador (Tag), así muestran la tecla vigente.</summary>
internal sealed partial class TitleBar : UserControl
{
    private EditorServices? _services;
    private ProjectTemplateStore? _templates;

    public TitleBar()
    {
        InitializeComponent();
        ApplyShellText();
        // 6 px en vez de los 10 de WinUI (fijados con StaticResource en su plantilla): a media pantalla cabe hasta «Ayuda».
        foreach (MenuBarItem top in Menu.Items)
        {
            top.Loaded += (_, _) =>
            {
                if (FindContentButton(top) is { } button)
                {
                    button.Padding = new Thickness(6, 4, 6, 4);
                }
            };
        }

        UpstreamCredit.Content = UpstreamAttribution.ShortCredit;
        ToolTipService.SetToolTip(UpstreamCredit, UpstreamAttribution.Notice);
        AutomationProperties.SetName(UpstreamCredit, UpstreamAttribution.Notice);
        SizeChanged += (_, e) =>
        {
            bool narrow = e.NewSize.Width < 1100;
            StatsText.Visibility = e.NewSize.Width < 1500 ? Visibility.Collapsed : Visibility.Visible;
            CreditArea.Visibility = Brand.Visibility = ProjectInfo.Visibility =
                narrow ? Visibility.Collapsed : Visibility.Visible;
            ProjectColumn.Width = narrow ? new GridLength(24) : new GridLength(1, GridUnitType.Star);
            MenuColumn.Width = narrow ? new GridLength(1, GridUnitType.Star) : GridLength.Auto;
        };
    }

    /// <summary>Se pidió una pestaña del panel derecho desde el menú Ver.</summary>
    public event EventHandler<InspectorView.Tab>? InspectorTabRequested;

    public event EventHandler? MarkersPanelRequested;
    public event EventHandler? TranscriptPanelRequested;

    /// <summary>Se eligió Salir.</summary>
    public event EventHandler? ExitRequested;

    public EditorSession? Session { get; private set; }

    public void Attach(EditorServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        _services = services;
        Session = services.Session;
        Session.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(EditorSession.SaveStateText))
            {
                UpdateProjectState();
            }
        };
        UpdateProjectState();
        Session.TransportChanged += (_, _) => UpdateStats();
        Session.HistoryChanged += (_, _) => UpdateUndoText();
        services.ShortcutRegistry.Changed += (_, _) => UpdateAccelerators();
        LoadTemplates();
        UpdateAccelerators();
        UpdateUndoText();
        UpdateChecks();
        UpdateStats();
        Bindings.Update();
        AttachCollab(services);
    }

    private void UpdateStats()
    {
        if (_services is null)
        {
            return;
        }

        string gpu = _services.Player.DeviceDescription;
        long dropped = _services.Session.Transport.FramesDropped;
        UiText text = UiText.Current;
        string frames = dropped switch
        {
            0 => text.Get("Shell.Stats.DropNone"),
            1 => text.Get("Shell.Stats.DropOne"),
            _ => text.Format("Shell.Stats.DropMany", dropped),
        };
        string shortGpu = GpuNameFormatter.Abbreviate(gpu);
        StatsText.Text = shortGpu.Length == 0 ? "" : $"{shortGpu} · {frames}";
        string fullStats = gpu.Length == 0 ? "" : $"{gpu} · {frames}";
        ToolTipService.SetToolTip(StatsText, fullStats.Length == 0 ? null : fullStats);
    }

    private void UpdateProjectState()
    {
        if (Session is { } session)
        {
            SaveStateLabel.Text = UiText.Current.Get(session.IsDirty ? "Shell.State.Dirty"
                : session.FilePath is null ? "Shell.State.New" : "Shell.State.Saved");
        }
    }

    private void UpdateUndoText()
    {
        if (Session is null)
        {
            return;
        }

        UiText text = UiText.Current;
        UndoItem.Text = Session.HistoryActionLabel(text, redo: false) is { } undo
            ? text.Format("Shell.UndoAction", undo) : text.Get("Shell.Menu.Node.UndoItem");
        RedoItem.Text = Session.HistoryActionLabel(text, redo: true) is { } redo
            ? text.Format("Shell.RedoAction", redo) : text.Get("Shell.Menu.Node.RedoItem");
        UndoItem.IsEnabled = Session.CanUndo;
        RedoItem.IsEnabled = Session.CanRedo;
    }

    private void UpdateAccelerators()
    {
        if (_services is null)
        {
            return;
        }

        foreach (MenuBarItem top in Menu.Items)
        {
            foreach (MenuFlyoutItemBase item in top.Items)
            {
                if (item is MenuFlyoutItem { Tag: string id } entry && !id.Contains(':', StringComparison.Ordinal) && _services.ShortcutRegistry.Find(id) is not null)
                {
                    entry.KeyboardAcceleratorTextOverride = _services.ShortcutRegistry.GetKeyText(id, KeyNames.Display);
                }
            }
        }

        UpdateChecks();
    }

    private void UpdateChecks()
    {
        if (_services is null)
        {
            return;
        }

        // Las preferencias persistentes se editan desde Archivo > Preferencias.
    }

    private void OnActionClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string id } && _services is not null && !_services.Shortcuts.Invoke(id))
        {
            _services.Session.Notify(NotificationSeverity.Informational, UiText.Current.Get("Shell.Project.Unavailable"), UiText.Current.Get("Shell.Project.UnavailableBody"));
        }
    }

    private void OnMarkersClick(object sender, RoutedEventArgs e) => MarkersPanelRequested?.Invoke(this, EventArgs.Empty);
    private void OnTranscriptClick(object sender, RoutedEventArgs e) => TranscriptPanelRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>
    /// Rehace Archivo › Proyectos recientes con los de <paramref name="settings"/>. No comprueba que existan (una
    /// unidad de red caída congelaría la ventana): el que falte se quita al hacer clic. La ventana lo llama al unirse
    /// y cada vez que se abre o se guarda un proyecto.
    /// </summary>
    internal void RefreshRecentProjects(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        IReadOnlyList<RecentProjectEntry> entries = RecentProjects.Build(settings.RecentProjects);
        RecentMenu.Items.Clear();
        RecentMenu.IsEnabled = entries.Count > 0;
        foreach (RecentProjectEntry entry in entries)
        {
            var item = new MenuFlyoutItem { Text = entry.Label, Tag = entry.Path };
            ToolTipService.SetToolTip(item, entry.Path);
            item.Click += OnRecentProjectClick;
            RecentMenu.Items.Add(item);
        }

        if (entries.Count == 0)
        {
            return;
        }

        RecentMenu.Items.Add(new MenuFlyoutSeparator());
        var clear = new MenuFlyoutItem { Text = UiText.Current.Get("Shell.Recent.Clear") };
        // Vaciar rehace este menú: después del clic de su elemento (tarea 91).
        clear.Click += (_, _) => DispatcherQueue.RunAfterEvent(() =>
        {
            settings.RecentProjects.Clear();
            RefreshRecentProjects(settings);
        });
        RecentMenu.Items.Add(clear);
    }

    private void OnRecentProjectClick(object sender, RoutedEventArgs e) => UiTask.Run(OnRecentProjectClickAsync(sender));

    private async Task OnRecentProjectClickAsync(object sender)
    {
        if (sender is not FrameworkElement { Tag: string path } || _services is null)
        {
            return;
        }

        if (!await Task.Run(() => File.Exists(path)))
        {
            _services.Session.Notify(NotificationSeverity.Warning, UiText.Current.Get("Shell.Recent.Missing"), UiText.Current.Format("Shell.Recent.MissingBody", path));
            RecentProjectMissing?.Invoke(this, path);
            return;
        }

        try
        {
            await _services.Session.OpenProjectAsync(path);
        }
#pragma warning disable CA1031 // Un clic en el menú no debe tumbar la aplicación: el error se muestra en la ventana.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            UiTask.Report(ex, notify: false);
            _services.Session.Notify(NotificationSeverity.Error, UiText.Current.Get("Shell.Project.OpenFailed"), ex.Message);
        }
    }

    /// <summary>Un reciente ya no existe: la ventana lo quita de los ajustes y rehace el menú.</summary>
    public event EventHandler<string>? RecentProjectMissing;

    private void OnInspectorClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string tag } && Enum.TryParse(tag.AsSpan("inspector:".Length), out InspectorView.Tab tab))
        {
            InspectorTabRequested?.Invoke(this, tab);
        }
    }

    private void LoadTemplates()
    {
        _templates = new ProjectTemplateStore(ProjectTemplateStore.DefaultPath);
        if (_templates.Load() is { } warning)
        {
            _services?.Session.Notify(NotificationSeverity.Warning, UiText.Current.Get("Shell.Template.Title"), warning);
        }

        BuildTemplatesMenu();
    }

    /// <summary>Las de fábrica, las propias y, si hay propias, «Borrar plantilla propia».</summary>
    private void BuildTemplatesMenu()
    {
        TemplatesMenu.Items.Clear();
        if (_templates is null)
        {
            return;
        }

        foreach (ProjectTemplate template in BuiltInTemplates.All)
        {
            TemplatesMenu.Items.Add(TemplateItem(template, OnTemplateClick));
        }

        if (_templates.UserTemplates.Count == 0)
        {
            return;
        }

        TemplatesMenu.Items.Add(new MenuFlyoutSeparator());
        var delete = new MenuFlyoutSubItem { Text = UiText.Current.Get("Shell.Template.DeleteMenu") };
        foreach (ProjectTemplate template in _templates.UserTemplates)
        {
            TemplatesMenu.Items.Add(TemplateItem(template, OnTemplateClick));
            delete.Items.Add(TemplateItem(template, OnDeleteTemplateClick));
        }

        TemplatesMenu.Items.Add(new MenuFlyoutSeparator());
        TemplatesMenu.Items.Add(delete);
    }

    private static MenuFlyoutItem TemplateItem(ProjectTemplate template, RoutedEventHandler click)
    {
        UiText text = UiText.Current;
        var item = new MenuFlyoutItem { Text = ProjectTemplateText.Name(text, template), Tag = template.Id };
        ToolTipService.SetToolTip(item, ProjectTemplateText.Summary(text, template));
        item.Click += click;
        return item;
    }

    private void OnTemplateClick(object sender, RoutedEventArgs e) => UiTask.Run(OnTemplateClickAsync(sender));

    private async Task OnTemplateClickAsync(object sender)
    {
        if (sender is not FrameworkElement { Tag: string id } || _services is null || _templates?.Find(id) is not { } template)
        {
            return;
        }

        try
        {
            await _services.Session.NewProjectFromTemplateAsync(template);
        }
#pragma warning disable CA1031 // Un clic en el menú no debe tumbar la aplicación: el error se muestra en la ventana.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            UiTask.Report(ex, notify: false);
            _services.Session.Notify(NotificationSeverity.Error, UiText.Current.Get("Shell.Project.CreateFailed"), ex.Message);
        }
    }

    /// <summary>Borra una plantilla propia después de confirmarlo (no se puede deshacer).</summary>
    private void OnDeleteTemplateClick(object sender, RoutedEventArgs e) => UiTask.Run(OnDeleteTemplateClickAsync(sender));

    private async Task OnDeleteTemplateClickAsync(object sender)
    {
        if (sender is not FrameworkElement { Tag: string id } || _services is null || _templates is null)
        {
            return;
        }

        try
        {
            if (!await _services.Session.DeleteUserTemplateAsync(_templates, id))
            {
                return;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _services.Session.Notify(NotificationSeverity.Error, UiText.Current.Get("Shell.Template.DeleteFailed"), ex.Message);
        }

        BuildTemplatesMenu();
    }

    /// <summary>Pide un nombre y guarda el formato y las pistas de la secuencia abierta como plantilla propia.</summary>
    private void OnSaveTemplateClick(object sender, RoutedEventArgs e) => UiTask.Run(OnSaveTemplateClickAsync(sender, e));

    private async Task OnSaveTemplateClickAsync(object sender, RoutedEventArgs e)
    {
        if (DialogGate.IsOpen || _services is not { } services || _templates is not { } templates || XamlRoot is null)
        {
            return;
        }

        UiText text = UiText.Current;
        var nameBox = new TextBox { PlaceholderText = text.Get("Shell.Template.NameExample"), MaxLength = ProjectTemplate.MaxNameLength };
        AutomationProperties.SetName(nameBox, text.Get("Shell.Template.Name"));
        var content = new StackPanel { Spacing = 8 };
        content.Children.Add(new TextBlock
        {
            Text = text.Get("Shell.Template.SaveBody"),
            TextWrapping = TextWrapping.Wrap,
        });
        var problem = new TextBlock { TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
        content.Children.Add(nameBox);
        content.Children.Add(problem);
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = text.Get("Shell.Template.SaveTitle"),
            Content = content,
            PrimaryButtonText = text.Get("Shell.Template.Save"),
            CloseButtonText = text.Get("Shell.Template.Cancel"),
            DefaultButton = ContentDialogButton.Primary,
            IsPrimaryButtonEnabled = false,
        };
        nameBox.TextChanged += (_, _) => dialog.IsPrimaryButtonEnabled = !string.IsNullOrWhiteSpace(nameBox.Text);

        // Se guarda antes de cerrar: si el nombre no vale (el de una de fábrica), el diálogo sigue abierto con lo escrito.
        ProjectTemplate? saved = null;
        dialog.PrimaryButtonClick += (_, args) =>
        {
            try
            {
                saved = templates.Save(services.Session.CreateTemplateFromSequence(nameBox.Text));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
            {
                problem.Text = ex.Message;
                problem.Visibility = Visibility.Visible;
                args.Cancel = true;
            }
        };

        if (await DialogGate.ShowAsync(dialog) != ContentDialogResult.Primary || saved is null)
        {
            return;
        }

        services.Session.Notify(NotificationSeverity.Success, text.Get("Shell.Template.SavedTitle"), text.Format("Shell.Template.SavedBody", saved.Name, ProjectTemplateText.Summary(text, saved)));
        BuildTemplatesMenu();
    }

    private void OnQualityClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string tag } && _services is not null && Enum.TryParse(tag, out PreviewQuality quality))
        {
            _services.SetPreviewQuality(quality);
        }
    }

    private void OnExportClick(object sender, RoutedEventArgs e) => _services?.Shortcuts.Invoke(ActionIds.Export);

    private void OnExitClick(object sender, RoutedEventArgs e) => ExitRequested?.Invoke(this, EventArgs.Empty);

    private void OnUpstreamClick(object sender, RoutedEventArgs e) => OpenUpstream();

    private void OpenUpstream()
    {
        try
        {
            using Process? _ = Rodaje.App.Shell.SystemAccess.Start(new ProcessStartInfo(UpstreamAttribution.RepositoryUrl) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            _services?.Session.Notify(NotificationSeverity.Warning, UiText.Current.Get("Shell.Upstream.Title"), UiText.Current.Format("Shell.Upstream.OpenFailed", UpstreamAttribution.RepositoryUrl));
        }
    }

    private void OnGeneratedFolderClick(object sender, RoutedEventArgs e) => UiTask.Run(OnGeneratedFolderClickAsync(sender, e));

    private async Task OnGeneratedFolderClickAsync(object sender, RoutedEventArgs e)
    {
        if (DialogGate.IsOpen || _services is not { } services || XamlRoot is null)
        {
            return;
        }

        UiText text = UiText.Current;
        var body = new StackPanel { Spacing = 8, MaxWidth = 460 };
        body.Children.Add(new TextBlock
        {
            Text = text.Get("GeneratedFolder.DialogBody"),
            TextWrapping = TextWrapping.Wrap,
        });
        body.Children.Add(new Views.Shared.GeneratedFolderRow(services).Element);
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = text.Get("GeneratedFolder.DialogTitle"),
            Content = body,
            CloseButtonText = text.Get("GeneratedFolder.Done"),
        };
        await DialogGate.ShowAsync(dialog);
    }

    private void OnAboutClick(object sender, RoutedEventArgs e) => UiTask.Run(OnAboutClickAsync(sender, e));

    private async Task OnAboutClickAsync(object sender, RoutedEventArgs e)
    {
        if (XamlRoot is null)
        {
            return;
        }

        var link = new HyperlinkButton { Content = UpstreamAttribution.RepositoryUrl, Padding = new Thickness(0) };
        link.Click += (_, _) => OpenUpstream();
        string? version = typeof(TitleBar).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        var name = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        name.Children.Add(new TextBlock { Text = "RodajeEN", Style = ThemeResources.Style("SubtitleTextStyle") });
        name.Children.Add(new TextBlock { Text = UiText.Current.Format("Shell.About.Version", version ?? ""), Style = ThemeResources.Style("LabelTextStyle"), IsTextSelectionEnabled = true });
        var header = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16 };
        header.Children.Add(new AppLogo { Width = 64, Height = 64 });
        header.Children.Add(name);
        var body = new StackPanel { Spacing = 12, MaxWidth = 460 };
        body.Children.Add(header);
        body.Children.Add(new Border { Height = 1, Margin = new Thickness(0, 4, 0, 4), Background = ThemeResources.Brush("StrokeBrush") });
        body.Children.Add(new TextBlock { Text = UpstreamAttribution.Notice, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true });
        body.Children.Add(link);
        body.Children.Add(new TextBlock { Text = UpstreamAttribution.Copyright, TextWrapping = TextWrapping.Wrap, Style = ThemeResources.Style("LabelTextStyle"), TextTrimming = TextTrimming.None });
        body.Children.Add(new TextBlock { Text = UpstreamAttribution.LicenseLine, TextWrapping = TextWrapping.Wrap, Style = ThemeResources.Style("CaptionTextStyle"), TextTrimming = TextTrimming.None });
        body.Children.Add(new TextBlock { Text = UpstreamAttribution.FfmpegCredit, TextWrapping = TextWrapping.Wrap, Style = ThemeResources.Style("CaptionTextStyle"), TextTrimming = TextTrimming.None });
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = UiText.Current.Get("Shell.About"),
            Content = body,
            CloseButtonText = UiText.Current.Get("Shell.Close"),
            DefaultButton = ContentDialogButton.Close,
        };
        await DialogGate.ShowAsync(dialog);
    }

    private static Button? FindContentButton(DependencyObject parent)
    {
        for (int i = 0; i < Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            DependencyObject child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(parent, i);
            if (child is Button { Name: "ContentButton" } button)
            {
                return button;
            }

            if (FindContentButton(child) is { } found)
            {
                return found;
            }
        }

        return null;
    }
}
