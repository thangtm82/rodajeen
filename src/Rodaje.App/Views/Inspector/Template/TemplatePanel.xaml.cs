using System.Text.Json.Nodes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Services.Crashes;
using Rodaje.App.Services.MotionTemplates;
using Rodaje.App.Shell;
using Rodaje.Core.Model;
using Rodaje.Packages;
using Rodaje.Packages.Content;

namespace Rodaje.App.Views.Inspector.Template;

/// <summary>
/// Los parámetros expuestos de la plantilla de movimiento seleccionada (D-064). Cambiar un valor vuelve a instanciar las
/// capas y es un paso del historial (<c>TemplateEdits.SetValues</c>); teclear o arrastrar un deslizador se funden en uno.
/// </summary>
internal sealed partial class TemplatePanel : UserControl, IEditorView
{
    private readonly UiText _text = UiText.Current;
    private readonly List<Action<JsonNode?>> _refreshers = [];
    private EditorServices? _services;
    private string? _clipId;
    private string? _documentText;
    private TemplateDocument? _document;
    private MotionTemplateEntry? _newer;
    private string? _newerFor;
    private bool _updating;
    private bool _active;

    public TemplatePanel()
    {
        InitializeComponent();
        UpdateHint.Text = TemplateInspectorText.Get(_text, "Update.Hint");
        ToolTipService.SetToolTip(UpdateButton, TemplateInspectorText.Get(_text, "Update.Help"));
        ConvertButton.Content = TemplateInspectorText.Get(_text, "Convert.Action");
        ToolTipService.SetToolTip(ConvertButton, TemplateInspectorText.Get(_text, "Convert.Help"));
        ConvertExplanation.Text = TemplateInspectorText.Get(_text, "Convert.Hint");
    }

    /// <summary>Hay una plantilla seleccionada: la pestaña Texto muestra este panel en lugar del de títulos.</summary>
    public bool IsActive => _active;

    public event EventHandler? ActiveChanged;

    public void Attach(EditorServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        _services = services;
        services.Session.SelectionChanged += (_, _) => Refresh();
        services.Session.ProjectEdited += (_, _) => Refresh();
        services.Session.ProjectOpened += (_, _) => Refresh();
        services.Packages.Changed += (_, _) =>
        {
            _newerFor = null;
            Refresh();
        };
        Refresh();
    }

    private void Refresh()
    {
        if (_services is not { } services)
        {
            return;
        }

        Clip? clip = services.Session.SelectedTemplate;
        bool active = clip is not null;
        if (active != _active)
        {
            _active = active;
            ActiveChanged?.Invoke(this, EventArgs.Empty);
        }

        if (clip?.Generator?.Template is not { } template)
        {
            _clipId = null;
            return;
        }

        if (clip.Id != _clipId)
        {
            services.Session.BreakMerge();
            _clipId = clip.Id;
        }

        // Las filas dependen solo del documento: otro clip de la misma plantilla las reutiliza.
        if (template.Document != _documentText)
        {
            _documentText = template.Document;
            try
            {
                _document = ContentReaders.ReadTemplate(template.Document);
            }
            catch (PackageContentException)
            {
                // El proyecto trae un documento que este programa no lee: las capas se siguen viendo, pero no hay campos.
                _document = null;
            }

            BuildRows();
        }

        ClipTitle.Text = template.Name;
        SourceText.Text = TemplateInspectorText.Source(_text, template.Source);
        _updating = true;
        try
        {
            if (_document is { } document)
            {
                for (int i = 0; i < _refreshers.Count; i++)
                {
                    _refreshers[i](TemplateInstances.Current(document, template.Values, document.Parameters[i]));
                }
            }
        }
        finally
        {
            _updating = false;
        }

        ShowUpdate(template.Source);
    }

    private void ShowUpdate(string? source)
    {
        if (_services is not { } services)
        {
            return;
        }

        if (source != _newerFor)
        {
            _newerFor = source;
            _newer = null;
            if (source is not null)
            {
                PackageScan installed = services.Packages.Installed;
                UiTask.Run(FindNewerAsync(installed, source));
            }
        }

        UpdateBar.Visibility = _newer is null ? Visibility.Collapsed : Visibility.Visible;
        if (_newer is { } newer)
        {
            UpdateButton.Content = TemplateInspectorText.UpdateAction(_text, newer.Reference);
        }
    }

    private async Task FindNewerAsync(PackageScan installed, string source)
    {
        MotionTemplateEntry? newer = await Task.Run(() => MotionTemplateCatalog.Newer(installed, source));
        if (_newerFor == source && newer is { Kind: TemplateKind.Title })
        {
            _newer = newer;
            Refresh();
        }
    }

    private void Commit(TemplateParameter parameter, JsonNode value, bool single)
    {
        if (_updating || _services is not { } services || _clipId is not { } clipId)
        {
            return;
        }

        if (single)
        {
            services.Session.BreakMerge();
        }

        services.Session.SetTemplateValue(clipId, parameter.Id, value);
        if (single)
        {
            services.Session.BreakMerge();
        }
    }

    private void EndChange() => _services?.Session.BreakMerge();

    private void OnUpdateClick(object sender, RoutedEventArgs e)
    {
        if (_services is not { } services || _clipId is not { } clipId || _newer is not { } newer)
        {
            return;
        }

        services.Session.BreakMerge();
        if (services.Session.UpdateTemplate(clipId, newer) is { } reset)
        {
            (string title, string message) = TemplateInspectorText.Updated(_text, newer.Reference, reset);
            services.Session.Notify(NotificationSeverity.Success, title, message);
        }
    }

    private void OnConvertClick(object sender, RoutedEventArgs e)
    {
        if (_services is { } services && _clipId is { } clipId)
        {
            services.Session.BreakMerge();
            services.Session.ConvertTemplateToTitles(clipId);
        }
    }
}
