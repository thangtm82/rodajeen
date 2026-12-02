using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Services.Crashes;
using Rodaje.App.Services.Inspector;
using Rodaje.App.Services.Shortcuts;
using Rodaje.App.Views.Timeline.Logic;
using Rodaje.Core.Editing;
using Windows.Foundation;

namespace Rodaje.App.Views.Timeline;

/// <summary>Menú contextual de un clip: enlazar o desenlazar, separar audio, y copiar y pegar atributos, y análisis de audio.</summary>
internal sealed partial class TimelineView
{
    /// <summary>Abre el menú del clip en <paramref name="p"/>; la selección ya incluye el clip pulsado.</summary>
    private void ShowClipMenu(Point p)
    {
        EditorSession session = Session!;
        UiText text = UiText.Current;
        var menu = new MenuFlyout();

        LinkAction link = session.LinkActionForSelection;
        var toggleLink = new MenuFlyoutItem
        {
            Text = link == LinkAction.Unlink ? text.Get("Timeline.ClipMenu.Unlink") : text.Get("Timeline.ClipMenu.Link"),
            IsEnabled = link != LinkAction.None,
        };
        toggleLink.Click += (_, _) => session.ToggleLinkSelection();
        menu.Items.Add(toggleLink);

        var detach = new MenuFlyoutItem { Text = text.Get("Timeline.ClipMenu.DetachAudio"), IsEnabled = session.CanDetachAudio };
        detach.Click += (_, _) => session.DetachAudioOfSelection();
        menu.Items.Add(detach);
        menu.Items.Add(new MenuFlyoutSeparator());

        ShortcutRegistry registry = _services!.ShortcutRegistry;
        var copyClips = new MenuFlyoutItem { Text = ShortcutDisplay.Label(ActionIds.CopyClips, "Copiar clips", text), KeyboardAcceleratorTextOverride = registry.GetKeyText(ActionIds.CopyClips, KeyNames.Display) };
        copyClips.Click += (_, _) => session.CopySelection();
        menu.Items.Add(copyClips);
        var duplicate = new MenuFlyoutItem { Text = ShortcutDisplay.Label(ActionIds.DuplicateClips, "Duplicar clip", text), KeyboardAcceleratorTextOverride = registry.GetKeyText(ActionIds.DuplicateClips, KeyNames.Display) };
        duplicate.Click += (_, _) => session.DuplicateSelection();
        menu.Items.Add(duplicate);
        var pasteClips = new MenuFlyoutItem
        {
            Text = ShortcutDisplay.Label(ActionIds.PasteAtCursor, "Pegar en el cursor", text),
            IsEnabled = session.CanPaste,
            KeyboardAcceleratorTextOverride = registry.GetKeyText(ActionIds.PasteAtCursor, KeyNames.Display),
        };
        pasteClips.Click += (_, _) => UiTask.Run(session.PasteAtPlayheadAsync());
        menu.Items.Add(pasteClips);
        var pasteInsert = new MenuFlyoutItem
        {
            Text = ShortcutDisplay.Label(ActionIds.PasteInsert, "Pegar insertando", text),
            IsEnabled = session.CanPaste,
            KeyboardAcceleratorTextOverride = registry.GetKeyText(ActionIds.PasteInsert, KeyNames.Display),
        };
        pasteInsert.Click += (_, _) => UiTask.Run(session.PasteAtPlayheadAsync(insert: true));
        menu.Items.Add(pasteInsert);
        menu.Items.Add(new MenuFlyoutSeparator());

        // Fundidos de audio hasta el cursor: para clips de audio o videos con su audio enlazado.
        bool hasAudio = Rodaje.App.Services.Audio.LoudnessNormalizer.AudioClips(session).Count > 0;
        var fadeIn = new MenuFlyoutItem
        {
            Text = ShortcutDisplay.Label(TimelineShortcuts.FadeInToCursor, "Fundido de entrada hasta el cursor", text),
            IsEnabled = hasAudio,
            KeyboardAcceleratorTextOverride = registry.GetKeyText(TimelineShortcuts.FadeInToCursor, KeyNames.Display),
        };
        fadeIn.Click += (_, _) => session.FadeToPlayhead(FadeHandle.In);
        menu.Items.Add(fadeIn);
        var fadeOut = new MenuFlyoutItem
        {
            Text = ShortcutDisplay.Label(TimelineShortcuts.FadeOutFromCursor, "Fundido de salida desde el cursor", text),
            IsEnabled = hasAudio,
            KeyboardAcceleratorTextOverride = registry.GetKeyText(TimelineShortcuts.FadeOutFromCursor, KeyNames.Display),
        };
        fadeOut.Click += (_, _) => session.FadeToPlayhead(FadeHandle.Out);
        menu.Items.Add(fadeOut);
        menu.Items.Add(new MenuFlyoutSeparator());

        var copy = new MenuFlyoutItem { Text = text.Get("Timeline.ClipMenu.CopyAttributes") };
        copy.Click += (_, _) => session.CopyAttributes();
        menu.Items.Add(copy);

        ClipAttributeKinds available = session.CopiedAttributes?.Available ?? ClipAttributeKinds.None;
        var paste = new MenuFlyoutSubItem { Text = text.Get("Timeline.ClipMenu.PasteAttributes"), IsEnabled = available != ClipAttributeKinds.None };
        bool stillSelection = session.SelectedClipIds.Count > 0 && session.SelectedClipIds.All(id =>
            session.Sequence.FindClip(id) is { Clip: { } clip } && session.Project.FindMedia(clip.MediaId)?.IsStillImage == true);
        foreach ((ClipAttributeKinds kind, string key) in ClipMenuText.AttributeChoices)
        {
            bool applies = kind != ClipAttributeKinds.Speed || !stillSelection;
            var item = new MenuFlyoutItem
            {
                Text = text.Get(key),
                IsEnabled = (available & kind) != ClipAttributeKinds.None && applies,
            };
            if (!applies)
            {
                ToolTipService.SetToolTip(item, text.Get("Timeline.ClipMenu.StillSpeedUnavailable"));
            }

            item.Click += (_, _) => session.PasteAttributes(kind);
            paste.Items.Add(item);
            if (kind == ClipAttributeKinds.All)
            {
                paste.Items.Add(new MenuFlyoutSeparator());
            }
        }

        menu.Items.Add(paste);
        AddKenBurnsItems(menu, text);
        AddCompoundItems(menu, text);
        AddTemplateItems(menu, text);
        AddOrganizeItems(menu, text);
        AddAnalysisItems(menu);
        menu.ShowAt(LanesHost, new FlyoutShowOptions { Position = p });
    }

    private void AddKenBurnsItems(MenuFlyout menu, UiText text)
    {
        EditorSession session = Session!;
        List<string> photoClips = [.. session.SelectedClipIds.Where(id =>
            session.Sequence.FindClip(id) is { Clip: { } clip } && session.Project.FindMedia(clip.MediaId)?.IsStillImage == true)];
        if (photoClips.Count == 0)
        {
            return;
        }

        var kenBurns = new MenuFlyoutSubItem { Text = text.Get("Timeline.ClipMenu.KenBurns") };
        foreach ((string id, string key) in ClipMenuText.MotionChoices)
        {
            var item = new MenuFlyoutItem { Text = text.Get(key) };
            item.Click += (_, _) => session.Execute(MotionPresetCommands.Apply(session.SequenceId, photoClips, id));
            kenBurns.Items.Add(item);
        }

        menu.Items.Add(kenBurns);
    }
}
