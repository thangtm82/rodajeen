using System.Text.Json;
using System.Text.Json.Nodes;
using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Services.Inspector;
using Rodaje.App.Services.MotionTemplates;
using Rodaje.Core.Commands;
using Rodaje.Core.Model;
using Rodaje.Core.Serialization;
using Rodaje.Core.Timing;
using Rodaje.Packages;
using Rodaje.Packages.Content;

namespace Rodaje.App.Tests.MotionTemplates;

public sealed class TemplateLocalizationTests
{
    private const string TitleText = "Hà Nội – 1000 năm Thăng Long {0}";
    private const string TemplateName = "Mẫu Hà Nội {tác giả}";
    private const string OldReference = "rodaje-titles-test@1.0.0/hanoi";
    private const string NewReference = "rodaje-titles-test@2.0.0/hanoi";

    [Theory]
    [InlineData("en", "Template from rodaje-titles-test, version 1.0.0", "Custom template", "Update to 2.0.0",
        "Template updated to 2.0.0", "Choose Màu {của tác giả}", "0.75", "All your values were kept.")]
    [InlineData("es", "Plantilla de rodaje-titles-test, versión 1.0.0", "Plantilla propia", "Actualizar a 2.0.0",
        "Plantilla actualizada a 2.0.0", "Elegir Màu {của tác giả}", "0,75", "Se conservaron todos tus valores.")]
    public static void ChromeUsesAppLocaleWithoutReinterpretingAuthoredText(
        string locale, string source, string own, string update, string updated, string color, string decimalText, string allKept)
    {
        var text = new UiText(locale);
        Assert.Equal(source, TemplateInspectorText.Source(text, OldReference));
        Assert.Equal(own, TemplateInspectorText.Source(text, null));
        Assert.Equal(update, TemplateInspectorText.UpdateAction(text, NewReference));
        Assert.Equal((updated, allKept), TemplateInspectorText.Updated(text, NewReference, []));
        Assert.Equal(color, TemplateInspectorText.Format(text, "Color.Choose", "Màu {của tác giả}"));
        Assert.Equal(decimalText, TypedNumber.Format(0.75, 2, text.NumberFormat));
        Assert.Equal(0.75, TypedNumber.Parse("0.75"));
        Assert.Equal(0.75, TypedNumber.Parse("0,75"));
    }

    [Theory]
    [InlineData("en", "Values not kept: Cargo {de origen}, Tamaño original.", "use their new defaults", "removed fields are no longer available",
        "Update template", "Convert to titles")]
    [InlineData("es", "Valores no conservados: Cargo {de origen}, Tamaño original.", "usan sus nuevos valores por defecto",
        "los campos eliminados ya no están disponibles", "Actualizar la plantilla", "Convertir en títulos")]
    public static void UpgradeConvertAndUndoKeepAuthoredValuesAndLayerTiming(
        string locale, string discarded, string defaults, string removed, string updateHistory, string convertHistory)
    {
        var text = new UiText(locale);
        MotionTemplateEntry v1 = Entry(OldReference, OldDocument());
        MotionTemplateEntry v2 = Entry(NewReference, v1.DocumentText
            .Replace("""{ "id": "cargo", "label": "Cargo {de origen}", "type": "text", "targets": ["layers/cargo/text"] },""", "", StringComparison.Ordinal)
            .Replace("\"max\": 2000", "\"max\": 80", StringComparison.Ordinal)
            .Replace("\"label\": \"Nombre\"", "\"label\": \"Título nuevo\"", StringComparison.Ordinal)
            .Replace("\"label\": \"Tamaño original\"", "\"label\": \"Tamaño nuevo\"", StringComparison.Ordinal));
        Assert.Equal("Título nuevo", v2.Document.Parameters.Single(x => x.Id == "nombre").Label);
        TemplateParameter selection = v2.Document.Parameters.Single(x => x.Id == "peso");
        Assert.Equal("Mảnh {400}", selection.Options[1].Label);
        Assert.Equal(400, selection.Options[1].Value.GetValue<int>());

        var overrides = new Dictionary<string, JsonElement>
        {
            ["nombre"] = TemplateSamples.Json(JsonValue.Create(TitleText)!.ToJsonString()),
            ["cargo"] = TemplateSamples.Json("\"Chú thích\""),
            ["tamano"] = TemplateSamples.Json("96.75"),
            ["peso"] = TemplateSamples.Json("400"),
        };
        GeneratorTemplate old = TemplateInstances.Create(v1.Document, v1.DocumentText, v1.ProjectSource, v1.Name, overrides);
        Assert.Equal(96.75, old.Layers[0].Style.Size);
        (GeneratorTemplate next, IReadOnlyList<string> reset) = TemplateInstances.Update(old, v2);
        Assert.Equal(["Cargo {de origen}", "Tamaño original"], reset);
        string message = TemplateInspectorText.Updated(text, v2.Reference, reset).Message;
        Assert.StartsWith(discarded, message, StringComparison.Ordinal);
        Assert.Contains(defaults, message, StringComparison.Ordinal);
        Assert.Contains(removed, message, StringComparison.Ordinal);
        Assert.Equal(TemplateName, next.Name);
        Assert.Equal(NewReference, next.Source);
        Assert.Equal(v2.DocumentText, next.Document);
        Assert.Equal(["nombre", "peso"], next.Values.Keys.Order());
        Assert.Equal(TitleText, next.Values["nombre"].GetString());
        Assert.Equal(400, next.Values["peso"].GetInt32());
        Assert.Equal((TitleText, 64.0, 400), (next.Layers[0].Text, next.Layers[0].Style.Size, next.Layers[0].Style.Font.Weight));

        var ids = new SequentialIdGenerator();
        Project project = ProjectFactory.CreateDefault("Hà Nội", ids);
        Sequence timeline = project.Sequences[0];
        timeline.VideoTracks.Clear();
        timeline.VideoTracks.Add(new Track { Id = "plate", Name = "Fixed plate", Kind = TrackKind.Video, Clips = [Dummy("fixed")] });
        timeline.VideoTracks.Add(new Track { Id = "template", Name = "Title reveal", Kind = TrackKind.Video });
        timeline.VideoTracks.Add(new Track { Id = "occupied", Name = "Existing overlay", Kind = TrackKind.Video, Clips = [Dummy("above")] });
        var history = new UndoStack(project);
        SequenceEditCommand insert = Edits.InsertGenerator(timeline.Id, "template", Time.FromSeconds(8), Time.FromSeconds(4),
            new ClipGenerator { Kind = GeneratorKinds.Template, Template = old }, ids);
        history.Execute(insert);
        string id = insert.CreatedIds[0];
        string beforeUpdate = ProjectSerializer.Serialize(project);

        SequenceEditCommand replace = Edits.ReplaceTemplate(timeline.Id, id, next, ids);
        history.Execute(replace);
        string beforeConversion = ProjectSerializer.Serialize(project);
        Assert.Equal("Actualizar la plantilla", history.UndoDescription);
        Assert.Equal(updateHistory, HistoryText.CommandCaption(replace).Display(text, replace.Description));
        Assert.Equal(beforeConversion, ProjectSerializer.Serialize(ProjectSerializer.Deserialize(beforeConversion)));

        SequenceEditCommand convert = Edits.ConvertTemplateToTitles(timeline.Id, id, ids);
        history.Execute(convert);
        Assert.Equal("Convertir en títulos", history.UndoDescription);
        Assert.Equal(convertHistory, HistoryText.CommandCaption(convert).Display(text, convert.Description));
        Assert.Equal(3, convert.CreatedIds.Count); // two titles and one new track because the track above is occupied
        Sequence converted = project.Sequences[0];
        Clip first = converted.GetClip(convert.CreatedIds[0]).Clip;
        (Track upper, Clip second) = converted.GetClip(convert.CreatedIds[1]);
        Assert.Equal("Texto", upper.Name);
        Assert.Equal((Time.FromSeconds(8), Time.FromSeconds(11.9)), (first.Start, first.End));
        Assert.Equal((Time.FromSeconds(8.2), Time.FromSeconds(12)), (second.Start, second.End));
        Assert.Equal(TitleText, first.Generator!.Text);
        Assert.Null(first.Generator.Template);
        Assert.Equal("Fixed test layer", converted.GetClip("fixed").Clip.Generator!.Text);

        Assert.True(history.Undo());
        Assert.Equal(beforeConversion, ProjectSerializer.Serialize(project));
        Assert.True(history.Undo());
        Assert.Equal(beforeUpdate, ProjectSerializer.Serialize(project));
    }

    [Fact]
    public static void UnreadableOldDocumentUsesRawParameterIdInDiscardList()
    {
        MotionTemplateEntry v1 = Entry(OldReference, OldDocument());
        GeneratorTemplate old = TemplateInstances.Create(v1.Document, v1.DocumentText, v1.ProjectSource, v1.Name,
            new Dictionary<string, JsonElement>());
        old.Document = "{ not readable";
        old.Values["viejo"] = TemplateSamples.Json("0.75");
        MotionTemplateEntry v2 = Entry(NewReference, OldDocument());
        (GeneratorTemplate result, IReadOnlyList<string> discarded) = TemplateInstances.Update(old, v2);
        Assert.Equal("viejo", Assert.Single(discarded));
        Assert.Empty(result.Values);
        Assert.Contains("viejo", TemplateInspectorText.Updated(new UiText("en"), NewReference, discarded).Message, StringComparison.Ordinal);
    }

    private static string OldDocument() => TemplateSamples.Barra
        .Replace("\"durationSeconds\": 5", "\"durationSeconds\": 4", StringComparison.Ordinal)
        .Replace("\"label\": \"Cargo\"", "\"label\": \"Cargo {de origen}\"", StringComparison.Ordinal)
        .Replace("\"label\": \"Tamaño\"", "\"label\": \"Tamaño original\"", StringComparison.Ordinal)
        .Replace("\"step\": 1, \"targets\": [\"layers/nombre/style/size\"] } ]", """
            "step": 0.25, "targets": ["layers/nombre/style/size"] },
            { "id": "peso", "label": "Nét chữ", "type": "choice",
              "options": [ { "label": "Đậm {700}", "value": 700 }, { "label": "Mảnh {400}", "value": 400 } ],
              "targets": ["layers/nombre/style/font/weight"] } ]
            """, StringComparison.Ordinal);

    private static MotionTemplateEntry Entry(string reference, string document) =>
        new(reference, TemplateName, "", "Nguồn tác giả", PackageOrigin.Installed, ContentReaders.ReadTemplate(document), document);

    private static Clip Dummy(string id) => new()
    {
        Id = id,
        Start = Time.FromSeconds(8),
        SourceIn = Time.Zero,
        SourceOut = Time.FromSeconds(4),
        Generator = new ClipGenerator { Text = "Fixed test layer", Style = new TextStyle() },
    };
}
