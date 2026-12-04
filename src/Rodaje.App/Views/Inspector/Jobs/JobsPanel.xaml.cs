using System.Collections.ObjectModel;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Rodaje.App.Localization;
using Rodaje.App.Services.Inspector;
using Rodaje.App.Shell;
using Rodaje.Media.Proxies;

namespace Rodaje.App.Views.Inspector.Jobs;

/// <summary>Una fila de trabajo tal como se muestra.</summary>
internal sealed partial class JobItem(JobRow row, UiText text)
{
    public string SourcePath { get; } = row.SourcePath;

    public string Title { get; } = row.Title;

    public string Status { get; } = row.Status;

    public string CancelHelp { get; } = JobsText.Format(text, "Proxy.CancelItem", row.SourcePath);

    public Rodaje.App.Services.Operations.OperationProgress? Operation { get; } = row.Operation;

    public Visibility ActiveVisibility { get; } = row.IsActive ? Visibility.Visible : Visibility.Collapsed;

    public double ErrorOpacity { get; } = row.IsError ? 1 : 0;

    public double PlainOpacity { get; } = row.IsError ? 0 : 1;
}

/// <summary>Trabajos de proxies (del <see cref="MediaSourceResolver"/> del reproductor) con su progreso y cancelar.</summary>
/// <remarks>El reproductor crea los proxies en su hilo cuando abre la secuencia; hasta entonces se mira cada segundo.</remarks>
internal sealed partial class JobsPanel : UserControl, IEditorView
{
    private readonly UiText _text = UiText.Current;
    private readonly ProxyJobList _jobs;
    private readonly DispatcherQueue _dispatcher = DispatcherQueue.GetForCurrentThread();
    private DispatcherQueueTimer? _lookup;
    private MediaSourceResolver? _resolver;
    private int _activeModuleCount;
    private int _activeExportCount;

    public JobsPanel()
    {
        _jobs = new ProxyJobList(_text);
        InitializeComponent();
        ProxyTitle.Text = JobsText.Get(_text, "Proxy.Title");
        ClearButton.Content = JobsText.Get(_text, "Proxy.ClearFinished");
        ToolTipService.SetToolTip(ClearButton, JobsText.Get(_text, "Proxy.ClearFinishedHelp"));
        EmptyText.Text = JobsText.Get(_text, "Proxy.Empty");
        AutomationProperties.SetName(List, JobsText.Get(_text, "Proxy.ListName"));
        RenderCacheTitle.Text = JobsText.Get(_text, "Render.Title");
        ToolTipService.SetToolTip(RenderCacheCancel, JobsText.Get(_text, "Render.CancelHelp"));
        AutomationProperties.SetName(RenderCacheCancel, JobsText.Get(_text, "Render.CancelHelp"));
    }

    /// <summary>Cambió cuántos trabajos hay en curso (para el título de la pestaña).</summary>
    public event EventHandler<int>? ActiveCountChanged;

    public int ActiveCount => _jobs.ActiveCount + _activeModuleCount + _activeExportCount + _activeRenderCache;

    public ObservableCollection<JobItem> Items { get; } = [];

    public void Attach(EditorServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        _lookup = _dispatcher.CreateTimer();
        _lookup.Interval = TimeSpan.FromSeconds(1);
        _lookup.Tick += (_, _) => Connect(services);
        _lookup.Start();
        Connect(services);
        Modules.Attach(services);
        Modules.ActiveCountChanged += (_, active) =>
        {
            _activeModuleCount = active;
            PublishActiveCount();
        };
        AttachRenderCache(services);
        Exports.Attach(services);
        Exports.ActiveCountChanged += (_, active) =>
        {
            _activeExportCount = active;
            PublishActiveCount();
        };
        Show();
        Bindings.Update();
    }

    private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (!ReferenceEquals(sender, List) || args.ItemContainer.ContentTemplateRoot is not FrameworkElement root || root.FindName("ProgressSlot") is not Border slot)
        {
            return;
        }

        slot.Child = !args.InRecycleQueue && args.Item is JobItem { Operation: { } operation }
            ? new Shared.OperationProgressView { Operation = operation, ShowPercent = false, ShowMessage = false, ShowCancel = false }
            : null;
    }

    private void Connect(EditorServices services)
    {
        if (services.Player.ProxyResolver is not { } resolver)
        {
            return;
        }

        _lookup?.Stop();
        _resolver = resolver;
        resolver.StatusChanged += OnStatusChanged;
        bool changed = false;
        foreach (ProxyStatus status in resolver.Snapshot())
        {
            changed |= _jobs.Apply(status);
        }

        if (changed)
        {
            Show();
        }
    }

    // Llega desde hilos de trabajo: se pasa al de la interfaz.
    private void OnStatusChanged(object? sender, ProxyStatusChangedEventArgs e)
    {
        ProxyStatus status = e.Status;
        _dispatcher.RunLater(() =>
        {
            if (_jobs.Apply(status))
            {
                Show();
            }
        });
    }

    private void Show()
    {
        Items.Clear();
        foreach (JobRow row in _jobs.Rows)
        {
            Items.Add(new JobItem(row, _text));
        }

        int active = _jobs.ActiveCount;
        int finished = _jobs.Rows.Count - active;
        EmptyText.Visibility = _jobs.Rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        ClearButton.IsEnabled = finished > 0;
        ProxySummary.Text = JobsText.ProxySummary(_text, active, _resolver is not { CanGenerate: false });
        PublishActiveCount();
    }

    private void PublishActiveCount() => ActiveCountChanged?.Invoke(this, ActiveCount);

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string source })
        {
            _resolver?.Cancel(source);
        }
    }

    private void OnClearClick(object sender, RoutedEventArgs e)
    {
        if (_jobs.ClearFinished())
        {
            Show();
        }
    }
}
