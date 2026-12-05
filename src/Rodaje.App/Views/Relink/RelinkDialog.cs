using Rodaje.App.Localization;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Automation;
using Rodaje.App.Services;
using Rodaje.App.Services.Crashes;
using Rodaje.App.Services.Relink;
using Rodaje.App.Services.Settings;
using Rodaje.App.Shell;
using Rodaje.App.Theme;
using Rodaje.Core.Editing;
using Rodaje.Core.Model;
using Rodaje.Core.Timing;

namespace Rodaje.App.Views.Relink;

/// <summary>
/// «Faltan medios»: al abrir un proyecto cuyos archivos se movieron o renombraron, la lista de lo que falta, «Buscar en
/// carpeta» (encuentra todos de una vez) y «Elegir…» para cada uno. Todo se aplica en un paso del historial; si se deja
/// para más tarde, un aviso permite volver a abrirlo. La lógica está en <see cref="MediaRelinkService"/>.
/// </summary>
internal static class RelinkDialog
{
    private static Func<Task>? s_reopen;
    private static MediaRelinkService? s_relink;

    /// <summary>Muestra el diálogo cada vez que se abre un proyecto con medios que faltan.</summary>
    public static void Attach(EditorServices services, nint hwnd)
    {
        ArgumentNullException.ThrowIfNull(services);
        var relink = new MediaRelinkService(new FfmpegMediaProber());
        s_relink = relink;
        relink.Attach(services.Session, missing => ShowAsync(services, hwnd, relink, missing));
        s_reopen = async () =>
        {
            Project project = services.Session.Project;
            IReadOnlyList<MediaRef> missing = await relink.FindMissingAsync(project);
            if (!ReferenceEquals(project, services.Session.Project))
            {
                return;
            }

            if (missing.Count > 0)
            {
                await ShowAsync(services, hwnd, relink, missing);
            }
            else
            {
                var labels = new RelinkText(UiText.Current);
                services.Session.Notify(NotificationSeverity.Success, labels.Get("NoMissingTitle"), labels.Get("NoMissingBody"));
            }
        };
    }

    /// <summary>«Volver a enlazar…» de la biblioteca: mira qué falta ahora y abre el diálogo.</summary>
    public static Task ReopenAsync() => s_reopen?.Invoke() ?? Task.CompletedTask;

    /// <summary>Mientras dure, abrir ese proyecto no lanza este diálogo (ver <see cref="MediaRelinkService.SkipCheckWhileOpening"/>).</summary>
    public static IDisposable? SkipCheckWhileOpening(string projectFile)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectFile);
        return s_relink?.SkipCheckWhileOpening(projectFile);
    }

    private sealed class Row(MediaRef media, TextBlock status, Button pick, Button confirm, TextBox replacement)
    {
        public MediaRef Media { get; } = media;

        public TextBlock Status { get; } = status;

        public Button Pick { get; } = pick;

        /// <summary>«Confirmar», visible solo cuando hay un archivo con otro nombre propuesto para el medio.</summary>
        public Button Confirm { get; } = confirm;

        public void SetReplacement(string? path)
        {
            replacement.Text = path ?? "";
            replacement.Visibility = path is null ? Visibility.Collapsed : Visibility.Visible;
        }

        /// <summary>Carpeta donde empieza «Elegir…» (la de un candidato dudoso, si lo hubo).</summary>
        public string? StartFolder { get; set; }
    }

    public static async Task ShowAsync(EditorServices services, nint hwnd, MediaRelinkService relink, IReadOnlyList<MediaRef> missing)
    {
        EditorSession session = services.Session;
        Project project = session.Project;
        if (services.Shell.XamlRoot is not { } root || DialogGate.IsOpen)
        {
            NotifyRemaining(services, hwnd, relink, missing);
            return;
        }

        var labels = new RelinkText(UiText.Current);
        var pending = new Dictionary<string, MediaRelinkTarget>(StringComparer.Ordinal);

        // Encontrados con otro nombre: no se comparó el contenido, así que esperan a que el usuario los confirme.
        var proposed = new Dictionary<string, string>(StringComparer.Ordinal);
        var rows = new List<Row>();
        // 480 y no 520: un ContentDialog deja unos 500 px útiles (548 menos el margen) y lo que sobra se cortaba («Elegir…»).
        var panel = new StackPanel { Spacing = 8, MinWidth = 480 };
        panel.Children.Add(new TextBlock
        {
            Text = labels.Get(missing.Count == 1 ? "IntroOne" : "IntroMany"),
            TextWrapping = TextWrapping.Wrap,
        });

        var list = new StackPanel { Spacing = 8 };
        foreach (MediaRef media in missing)
        {
            var grid = new Grid { ColumnSpacing = 12 };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var text = new StackPanel();
            int clips = MediaRelinkEdits.CountClips(project, media.Id);
            text.Children.Add(new TextBlock { Text = labels.Name(media), FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            if (MediaRelinkService.DisplayPath(media) is { } shownPath)
            {
                text.Children.Add(PathBox(labels.Get("OriginalPath"), shownPath));
            }

            var status = new TextBlock { Text = clips == 1 ? UiText.Current.Get("Shell.Relink.ClipOne") : UiText.Current.Format("Shell.Relink.ClipMany", clips), FontSize = ThemeResources.Size("BodyFontSize"), TextWrapping = TextWrapping.Wrap };
            text.Children.Add(status);
            TextBox replacement = PathBox(labels.Get("ProposedPath"), "");
            replacement.Visibility = Visibility.Collapsed;
            text.Children.Add(replacement);
            var pick = new Button { Content = UiText.Current.Get("Shell.Relink.Pick"), VerticalAlignment = VerticalAlignment.Center };
            var confirm = new Button { Content = UiText.Current.Get("Shell.Relink.Confirm"), VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            buttons.Children.Add(confirm);
            buttons.Children.Add(pick);
            Grid.SetColumn(buttons, 1);
            grid.Children.Add(text);
            grid.Children.Add(buttons);
            list.Children.Add(grid);
            AutomationProperties.SetName(pick, labels.Get("Pick") + " " + labels.Name(media));
            AutomationProperties.SetName(confirm, labels.Get("Confirm") + " " + labels.Name(media));
            rows.Add(new Row(media, status, pick, confirm, replacement));
        }

        panel.Children.Add(new ScrollViewer { Content = list, MaxHeight = 320 });
        var search = new Button { Content = UiText.Current.Get("Shell.Relink.Search") };
        var progress = new Views.Shared.OperationProgressView { Width = 360, ShowMessage = false, ShowCancel = false };
        var summary = new TextBlock { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        var actions = new Grid { ColumnSpacing = 12 };
        actions.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        actions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        actions.Children.Add(search);
        Grid.SetColumn(summary, 1);
        actions.Children.Add(summary);
        panel.Children.Add(actions);
        panel.Children.Add(progress);

        var dialog = new ContentDialog
        {
            XamlRoot = root,
            Title = missing.Count == 1 ? UiText.Current.Get("Shell.Relink.One") : UiText.Current.Format("Shell.Relink.Many", missing.Count),
            Content = panel,
            PrimaryButtonText = UiText.Current.Get("Shell.Relink.Relink"),
            CloseButtonText = UiText.Current.Get("Shell.Relink.Later"),
            DefaultButton = ContentDialogButton.Primary,
            IsPrimaryButtonEnabled = false,
        };

        var cancel = new CancellationTokenSource();
        bool searching = false;
        Rodaje.App.Services.Operations.OperationProgress? searchProgress = null;

        void Refresh()
        {
            dialog.IsPrimaryButtonEnabled = pending.Count > 0 && !searching;
            search.IsEnabled = !searching && pending.Count + proposed.Count < missing.Count;
            progress.Operation = searching ? searchProgress : null;
            foreach (Row row in rows)
            {
                row.Pick.IsEnabled = !searching;
                row.Confirm.IsEnabled = !searching;
                row.Confirm.Visibility = proposed.ContainsKey(row.Media.Id) ? Visibility.Visible : Visibility.Collapsed;
            }

            if (!searching)
            {
                summary.Text = labels.Ready(pending.Count, proposed.Count, missing.Count);
            }
        }

        async Task SearchAsync(string folder)
        {
            List<MediaRef> wanted = [.. missing.Where(m => !pending.ContainsKey(m.Id) && !proposed.ContainsKey(m.Id))];
            if (wanted.Count == 0)
            {
                return;
            }

            searching = true;
            summary.Text = labels.Get("Searching");
            searchProgress = new Rodaje.App.Services.Operations.OperationProgress();
            searchProgress.Report(null, labels.Get("Searching"));
            Refresh();
            try
            {
                var scanned = new Progress<int>(n =>
                {
                    string count = n == 1 ? labels.Get("ScannedOne") : labels.Format("ScannedMany", n);
                    summary.Text = labels.Get("Searching") + " " + count;
                    searchProgress?.Report(null, count);
                });
                RelinkSearchResult result = await relink.SearchAsync(
                    project, wanted, folder, scanned, MediaRelinkService.TakenPaths(pending.Values, proposed.Values), cancel.Token);
                foreach (RelinkMatch match in result.Found)
                {
                    Row row = rows.First(r => r.Media.Id == match.MediaId);
                    (string status, string path) = labels.Candidate(match);
                    row.Status.Text = status;
                    row.SetReplacement(path);
                    if (match.NeedsConfirmation)
                    {
                        proposed[match.MediaId] = match.Path;
                        continue;
                    }

                    pending[match.MediaId] = match.Target;
                }

                foreach ((string id, IReadOnlyList<string> candidates) in result.Ambiguous)
                {
                    Row row = rows.First(r => r.Media.Id == id);
                    row.Status.Text = labels.Format("Ambiguous", candidates.Count);
                    row.StartFolder = Path.GetDirectoryName(candidates[0]);
                }

                searching = false;
                Refresh();
                int left = missing.Count - pending.Count - proposed.Count;
                summary.Text = labels.SearchComplete(result, proposed.Count, left);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                searching = false;
                Refresh();
                summary.Text = labels.Format("SearchFailed", ex.Message);
            }
            finally
            {
                if (searching)
                {
                    searching = false;
                    Refresh();
                }
            }
        }

        search.Click += (_, _) =>
        {
            string? folder = FolderDialog.Pick(hwnd, labels.Get("SearchFolderTitle"), services.Settings.Current.LastMediaFolder);
            if (folder is not null)
            {
                services.Settings.Current.LastMediaFolder = folder;
                UiTask.Run(SearchAsync(folder));
            }
        };

        foreach (Row row in rows)
        {
            row.Pick.Click += (_, _) => UiTask.Run(PickAsync(row));
            row.Confirm.Click += (_, _) =>
            {
                if (proposed.Remove(row.Media.Id, out string? path))
                {
                    pending[row.Media.Id] = new MediaRelinkTarget(row.Media.Id, path);
                    row.Status.Text = labels.Get("ConfirmedRenamed");
                    Refresh();
                }
            };
        }

        async Task PickAsync(Row row)
        {
            string name = labels.Name(row.Media);
            string extension = MediaRelinkService.DisplayPath(row.Media) is { } shown ? Path.GetExtension(MediaRelinkSearch.FileName(shown)) : "";
            (string Name, string Spec)[] filters = extension.Length > 1
                ? [(labels.Format("ExtensionFilter", extension), "*" + extension), FileDialogs.MediaFilter, FileDialogs.AllFilter]
                : [FileDialogs.MediaFilter, FileDialogs.AllFilter];
            IReadOnlyList<string> picked = FileDialogs.Open(hwnd, labels.Format("PickFileTitle", name), multiple: false,
                FileDialogFolderPolicy.OpenFolder(services.Settings.Current), filters);
            FileDialogFolderPolicy.RememberOpen(services.Settings.Current, picked.Count > 0 ? picked[0] : null);
            if (picked.Count == 0)
            {
                return;
            }

            searching = true;
            Refresh();
            (MediaRelinkTarget? target, RelinkProblem? problem) = await relink.CheckFileDetailsAsync(
                project, row.Media, picked[0], MediaRelinkService.PendingForOthers(pending.Values, row.Media.Id));
            searching = false;
            if (target is null)
            {
                row.Status.Text = labels.Problem(problem);
                Refresh();
                return;
            }

            pending[row.Media.Id] = target;
            proposed.Remove(row.Media.Id);

            // Lo elegido a mano manda: si ese archivo estaba propuesto para otro medio, deja de estarlo.
            foreach (Row other in rows.Where(r => r != row && proposed.TryGetValue(r.Media.Id, out string? p)
                && string.Equals(p, target.Path, StringComparison.OrdinalIgnoreCase)).ToList())
            {
                proposed.Remove(other.Media.Id);
                other.Status.Text = labels.Format("ProposedTaken", name);
                other.SetReplacement(null);
            }

            row.Status.Text = labels.Get(target.Probe is null ? "Chosen" : "ChosenDifferent");
            row.SetReplacement(target.Path);
            Refresh();

            // Lo habitual es que se haya movido la carpeta entera: se buscan ahí los demás.
            if (Path.GetDirectoryName(picked[0]) is { } folder)
            {
                services.Settings.Current.LastMediaFolder = folder;
                await SearchAsync(folder);
            }
        }

        Refresh();
        ContentDialogResult? answer = await DialogGate.ShowAsync(dialog);
        await cancel.CancelAsync();
        cancel.Dispose();
        if (!ReferenceEquals(project, session.Project))
        {
            return;
        }

        bool applied = answer == ContentDialogResult.Primary
            && MediaRelinkService.Apply(session, [.. missing.Where(m => pending.ContainsKey(m.Id)).Select(m => pending[m.Id])]);
        List<MediaRef> remaining = [.. missing.Where(m => !applied || !pending.ContainsKey(m.Id))];
        if (remaining.Count > 0)
        {
            NotifyRemaining(services, hwnd, relink, remaining);
        }
        else if (applied)
        {
            session.Notify(NotificationSeverity.Success, UiText.Current.Get("Shell.Relink.Success"),
                pending.Count == 1 ? UiText.Current.Get("Shell.Relink.SuccessOne") : UiText.Current.Format("Shell.Relink.SuccessMany", pending.Count));
        }
    }

    private static TextBox PathBox(string label, string path)
    {
        var box = new TextBox
        {
            Header = label,
            Text = path,
            IsReadOnly = true,
            TextWrapping = TextWrapping.Wrap,
            FontSize = ThemeResources.Size("BodyFontSize"),
        };
        AutomationProperties.SetName(box, label);
        return box;
    }

    /// <summary>Un aviso con «Volver a enlazar», que vuelve a mirar qué falta (pudo cambiar) y abre el diálogo.</summary>
    private static void NotifyRemaining(EditorServices services, nint hwnd, MediaRelinkService relink, IReadOnlyList<MediaRef> missing)
    {
        EditorSession session = services.Session;
        MediaRelinkService.NotifyMissing(session, missing, new NotificationAction(UiText.Current.Get("Shell.Relink.Relink"), () => UiTask.Run(ReopenAsync())));

        async Task ReopenAsync()
        {
            Project project = session.Project;
            IReadOnlyList<MediaRef> now = await relink.FindMissingAsync(project);
            if (!ReferenceEquals(project, session.Project))
            {
                return;
            }

            if (now.Count > 0)
            {
                await ShowAsync(services, hwnd, relink, now);
                return;
            }

            // Los archivos volvieron a su sitio fuera de Rodaje (la ruta no cambió, así que no hubo edición): el reproductor
            // pudo quedarse con ese medio como fallido; se recarga la secuencia en la misma posición para que lo reabra.
            bool reloaded = false;
            if (services.Player.LatestStats is { FailedMedia: > 0 })
            {
                Time position = session.Position;
                services.Player.Load(project.Clone(), session.SequenceId);
                services.Player.Seek(position);
                reloaded = true;
            }

            var labels = new RelinkText(UiText.Current);
            session.Notify(NotificationSeverity.Success, labels.Get("NoMissingTitle"),
                labels.Get(reloaded ? "RestoredPreview" : "NothingToRelink"));
        }
    }
}
