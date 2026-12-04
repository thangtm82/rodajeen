using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Services.Crashes;
using Rodaje.App.Shell;
using Rodaje.Core.Model;

namespace Rodaje.App.Views.Timeline;

/// <summary>Secciones y notas de los clips: sus entradas en el menú del clip, sus dos diálogos y la ayuda con la nota entera.</summary>
internal sealed partial class TimelineView
{
    private string? _noteTip;

    private void AddSectionItems(MenuFlyout menu)
    {
        EditorSession session = Session!;
        List<Clip> selected = [.. session.SelectedClipIds.Select(id => session.Sequence.FindClip(id)?.Clip).OfType<Clip>()];
        string? current = selected.FirstOrDefault()?.Section;
        var section = new MenuFlyoutSubItem { Text = UiText.Current.Get("Timeline.Section.Menu") };
        foreach (string name in ClipTags.Sections(session.Sequence))
        {
            var item = new RadioMenuFlyoutItem { Text = name, GroupName = "seccion-clip", IsChecked = name == current };
            item.Click += (_, _) => session.SetSelectionSection(name);
            section.Items.Add(item);
        }

        if (section.Items.Count > 0)
        {
            section.Items.Add(new MenuFlyoutSeparator());
        }

        var create = new MenuFlyoutItem { Text = UiText.Current.Get("Timeline.Section.NewAction") };
        create.Click += (_, _) => UiTask.Run(NewSectionAsync());
        section.Items.Add(create);
        var remove = new MenuFlyoutItem { Text = UiText.Current.Get("Timeline.Section.Remove"), IsEnabled = selected.Exists(c => c.Section is not null) };
        remove.Click += (_, _) => session.SetSelectionSection(null);
        section.Items.Add(remove);
        var select = new MenuFlyoutItem { Text = UiText.Current.Get("Timeline.Section.Select"), IsEnabled = current is not null };
        select.Click += (_, _) => session.SelectSection(current!);
        section.Items.Add(select);
        menu.Items.Add(section);

        var note = new MenuFlyoutItem { Text = UiText.Current.Get("Timeline.Section.NoteAction") };
        note.Click += (_, _) => UiTask.Run(EditNoteAsync(selected.FirstOrDefault()?.Note));
        menu.Items.Add(note);
    }

    private async Task NewSectionAsync()
    {
        var box = new TextBox { PlaceholderText = UiText.Current.Get("Timeline.Section.NamePlaceholder"), MaxLength = Rodaje.Core.Model.Clip.MaxSectionLength, MinWidth = 320 };
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = UiText.Current.Get("Timeline.Section.NewTitle"),
            Content = box,
            PrimaryButtonText = UiText.Current.Get("Timeline.Section.SaveButton"),
            CloseButtonText = UiText.Current.Get("Timeline.Section.CancelButton"),
            DefaultButton = ContentDialogButton.Primary,
        };
        if (await DialogGate.ShowAsync(dialog) == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(box.Text))
        {
            Session?.SetSelectionSection(box.Text);
        }
    }

    private async Task EditNoteAsync(string? current)
    {
        var box = new TextBox
        {
            Text = current ?? "",
            PlaceholderText = UiText.Current.Get("Timeline.Section.NotePlaceholder"),
            MaxLength = Rodaje.Core.Model.Clip.MaxNoteLength,
            TextWrapping = TextWrapping.Wrap,
            MinWidth = 320,
            MinHeight = 80,
        };
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = UiText.Current.Get("Timeline.Section.NoteTitle"),
            Content = box,
            PrimaryButtonText = UiText.Current.Get("Timeline.Section.SaveButton"),
            SecondaryButtonText = UiText.Current.Get("Timeline.Section.RemoveButton"),
            CloseButtonText = UiText.Current.Get("Timeline.Section.CancelButton"),
            DefaultButton = ContentDialogButton.Primary,
        };
        ContentDialogResult? result = await DialogGate.ShowAsync(dialog);
        if (result == ContentDialogResult.Primary)
        {
            Session?.SetSelectionNote(box.Text);
        }
        else if (result == ContentDialogResult.Secondary)
        {
            Session?.SetSelectionNote(null);
        }
    }

    // Los clips no reciben el puntero (ClipsCanvas no entra en las pruebas de impacto): la nota entera es la ayuda del
    // área de pistas mientras el puntero está sobre su clip.
    private void ShowNoteTip(string? note)
    {
        if (!string.Equals(_noteTip, note, StringComparison.Ordinal))
        {
            _noteTip = note;
            ToolTipService.SetToolTip(LanesHost, note);
        }
    }
}
