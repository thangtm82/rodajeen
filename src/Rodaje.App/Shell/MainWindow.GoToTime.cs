using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Theme;
using Rodaje.App.Views.Player;
using Rodaje.Core.Timing;
using Rodaje.Engine.Presentation;

namespace Rodaje.App.Shell;

/// <summary>«Ir a tiempo» (Ctrl+J): un cuadro para escribir un tiempo o un salto y llevar ahí el cursor.</summary>
#pragma warning disable CA1001 // Lo descartable se libera en OnClosed (MainWindow.xaml.cs).
internal sealed partial class MainWindow
#pragma warning restore CA1001
{
    private async Task GoToTimeAsync()
    {
        if (DialogGate.IsOpen || Root.XamlRoot is null)
        {
            return;
        }

        UiText text = UiText.Current;
        EditorSession session = Session;
        var box = new TextBox
        {
            Text = Timecode.Format(session.ProgramPosition.SnapToFrame(session.Sequence.FrameRate)),
            PlaceholderText = ViewerText.TimeExamples(text),
            MinWidth = 260,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(box, text.Get("Viewer.Go.Input"));
        box.SelectAll();
        var hint = new TextBlock
        {
            Text = text.Get("Viewer.Go.Hint"),
            TextWrapping = TextWrapping.Wrap,
            Style = ThemeResources.Style("CaptionTextStyle"),
        };
        var problem = new TextBlock { TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed, Text = text.Get("Viewer.Go.Invalid") };
        var content = new StackPanel { Spacing = 8, MaxWidth = 360 };
        content.Children.Add(box);
        content.Children.Add(hint);
        content.Children.Add(problem);
        var dialog = new ContentDialog
        {
            XamlRoot = Root.XamlRoot,
            Title = text.Get("Viewer.Go.Title"),
            Content = content,
            PrimaryButtonText = text.Get("Viewer.Go.Submit"),
            CloseButtonText = text.Get("Viewer.Cancel"),
            DefaultButton = ContentDialogButton.Primary,
        };

        // Si lo escrito no es un tiempo, el cuadro sigue abierto con el aviso; la vista previa del cursor se queda donde estaba.
        dialog.PrimaryButtonClick += (_, args) =>
        {
            bool moved = session.GoToTime(box.Text);
            problem.Visibility = moved ? Visibility.Collapsed : Visibility.Visible;
            args.Cancel = !moved;
        };
        box.TextChanged += (_, _) =>
        {
            Rational rate = session.Sequence.FrameRate;
            dialog.IsPrimaryButtonEnabled = TimeInput.TryParse(box.Text, rate, session.ProgramPosition, out _);
        };
        box.Loaded += (_, _) => box.Focus(FocusState.Programmatic);
        await DialogGate.ShowAsync(dialog);
    }
}
