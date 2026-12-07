using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

const string Allowlist = "build/i18n-guard/allowances.json";

try
{
    if (args is ["--self-test"])
    {
        SelfTest();
        Console.WriteLine("I18n guard self-tests passed.");
        return 0;
    }
    if (args is ["--inventory", var revision])
    {
        string sha = Commit(revision);
        foreach (string path in Git("ls-tree", "-r", "--name-only", "-z", sha, "--", Roots()[0], Roots()[1])
                     .Split('\0', StringSplitOptions.RemoveEmptyEntries).Where(InScope))
        {
            foreach (var hit in Scan(path, Blob(sha, path)))
                Print(path, hit);
        }
        return 0;
    }
    if (args is not [var baseRef, var headRef])
    {
        Console.Error.WriteLine("Usage: I18nGuard BASE HEAD | --inventory REVISION | --self-test");
        return 2;
    }

    string baseline = Commit(baseRef);
    string head = Commit(headRef);
    var allowances = JsonSerializer.Deserialize<Allowance[]>(Blob(head, Allowlist))
        ?? throw new InvalidOperationException("Expected an array of I18n allowances.");
    var exceptions = new Dictionary<(string Path, string Surface, string Text), int>();
    foreach (var a in allowances)
    {
        if (string.IsNullOrWhiteSpace(a.Path) || !InScope(a.Path) || string.IsNullOrWhiteSpace(a.Surface)
            || string.IsNullOrWhiteSpace(a.Text) || string.IsNullOrWhiteSpace(a.Reason) || a.Count < 1
            || !exceptions.TryAdd((a.Path, a.Surface, a.Text), a.Count))
            throw new InvalidOperationException("Every I18n allowance needs a unique exact path/surface/text, a positive Count and a reviewable Reason.");
    }

    int failures = 0, files = 0;
    string[] diff = Git("diff", "--name-status", "-z", "--find-renames", baseline, head, "--", Roots()[0], Roots()[1])
        .Split('\0', StringSplitOptions.RemoveEmptyEntries);
    for (int i = 0; i < diff.Length;)
    {
        string status = diff[i++], oldPath = diff[i++];
        string path = status[0] is 'R' or 'C' ? diff[i++] : oldPath;
        if (status[0] == 'D' || !InScope(path))
            continue;
        if (status[0] is not ('A' or 'C' or 'M' or 'R' or 'T'))
            throw new InvalidOperationException($"Unexpected Git status: {status}.");
        string? oldText = status[0] == 'A' || !InScope(oldPath) || IsXaml(path) != IsXaml(oldPath) ? null : Blob(baseline, oldPath);
        foreach (var hit in Added(Scan(oldPath, oldText), Scan(path, Blob(head, path)),
                     (surface, literal) => exceptions.GetValueOrDefault((path, surface, literal))))
        {
            Print(path, hit);
            failures++;
        }
        files++;
    }

    if (failures == 0)
    {
        Console.WriteLine($"I18n guard: no new hardcoded UI literals in {files} changed source file(s).");
        return 0;
    }

    Console.Error.WriteLine("Use UiText with a paired EN/ES catalog entry, or document an invariant literal in " + Allowlist + ".");
    return 1;
}
catch (Exception ex) when (ex is IOException or InvalidOperationException or JsonException or XmlException)
{
    Console.Error.WriteLine(ex.Message);
    return 2;
}

static string[] Roots() => ["src/Rodaje.App", "src/Rodaje.App.Desktop"];

static string Commit(string name) =>
    Git("rev-parse", "--verify", "--end-of-options", name + "^{commit}").Trim();

static string Blob(string sha, string path) => Git("cat-file", "blob", $"{sha}:{path}");

static string Git(params string[] args)
{
    var info = new ProcessStartInfo("git") { RedirectStandardOutput = true, UseShellExecute = false, StandardOutputEncoding = Encoding.UTF8 };
    foreach (string arg in args)
        info.ArgumentList.Add(arg);
    using var git = Process.Start(info) ?? throw new InvalidOperationException("Could not start Git.");
    string output = git.StandardOutput.ReadToEnd();
    git.WaitForExit();
    if (git.ExitCode != 0)
        throw new InvalidOperationException($"Git {args[0]} exited with {git.ExitCode}.");
    return output;
}

static bool IsXaml(string path) => path.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase);
static bool InScope(string path) =>
    Roots().Any(root => path.StartsWith(root + "/", StringComparison.Ordinal)) &&
    (IsXaml(path) || path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)) &&
    !path.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase) &&
    !path.EndsWith(".g.i.cs", StringComparison.OrdinalIgnoreCase) &&
    !path.EndsWith(".Designer.cs", StringComparison.OrdinalIgnoreCase);

static IReadOnlyList<Hit> Scan(string path, string? source)
{
    if (source is null)
        return [];
    try
    {
        return IsXaml(path) ? Xaml(source) : Code(source);
    }
    catch (XmlException ex)
    {
        throw new InvalidOperationException($"{path}:{ex.LineNumber}: {ex.Message}", ex);
    }
}

static bool DisplayProperty(string type, string property) => property switch
{
    "Text" => type is "TextBlock" or "Run" or "TextBox" or "RichTextBlock" or "MenuFlyoutItem" or "ToggleMenuFlyoutItem" or "RadioMenuFlyoutItem" or "MenuFlyoutSubItem",
    "Content" => type is "Button" or "RepeatButton" or "HyperlinkButton" or "ToggleButton" or "CheckBox" or "RadioButton"
        or "ComboBoxItem" or "NavigationViewItem" or "ContentDialog" or "ToolTip" or "SplitButton" or "ToggleSplitButton",
    "Header" => type is "TextBox" or "NumberBox" or "PasswordBox" or "ComboBox" or "Slider" or "ToggleSwitch"
        or "Expander" or "PivotItem" or "TabViewItem" or "DatePicker" or "TimePicker" or "CalendarDatePicker",
    "PlaceholderText" => type is "TextBox" or "AutoSuggestBox" or "ComboBox" or "PasswordBox" or "NumberBox" or "CalendarDatePicker",
    "Title" => type is "ContentDialog" or "InfoBar" or "TeachingTip" or "Window",
    "PrimaryButtonText" or "SecondaryButtonText" or "CloseButtonText" => type is "ContentDialog",
    "ActionButtonContent" or "CloseButtonContent" or "Subtitle" => type is "TeachingTip",
    "Message" => type is "InfoBar",
    "Label" => type is "AppBarButton" or "AppBarToggleButton" or "SplitView",
    "OnContent" or "OffContent" => type is "ToggleSwitch",
    _ => false,
};

static bool AttachedDisplay(string property) =>
    property is "AutomationProperties.Name" or "AutomationProperties.HelpText" or "ToolTipService.ToolTip";

static string Normalized(string text) => text.Trim();

static void Add(List<Hit> hits, string surface, string text, int line)
{
    string literal = Normalized(text);
    if (literal.Any(char.IsLetter))
        hits.Add(new(surface, literal, line));
}

static IReadOnlyList<Hit> Xaml(string source)
{
    using var input = new StringReader(source);
    using var reader = XmlReader.Create(input, new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
    var doc = XDocument.Load(reader, LoadOptions.SetLineInfo);
    var hits = new List<Hit>();
    foreach (var element in doc.Descendants())
    {
        string type = element.Name.LocalName;
        foreach (var attr in element.Attributes())
        {
            string property = attr.Name.LocalName;
            if (!attr.IsNamespaceDeclaration && (AttachedDisplay(property) || DisplayProperty(type, property)))
                AddXaml(hits, AttachedDisplay(property) ? property : type + "." + property, attr.Value, Line(attr));
        }
        if (element.HasElements)
            continue;
        int dot = type.LastIndexOf('.');
        if (AttachedDisplay(type) || (dot >= 0 && DisplayProperty(type[..dot], type[(dot + 1)..])))
            AddXaml(hits, type, element.Value, Line(element));
        else if (DisplayProperty(type, "Content") || type is "TextBlock" or "Run")
            AddXaml(hits, type + (type is "TextBlock" or "Run" ? ".Text" : ".Content"), element.Value, Line(element));
    }
    return hits;
}

static int Line(XObject node) => ((IXmlLineInfo)node).LineNumber;

static void AddXaml(List<Hit> hits, string surface, string text, int line)
{
    string value = text.Trim();
    if (value.StartsWith("{}", StringComparison.Ordinal))
        Add(hits, surface, value[2..], line); // XAML escapes a leading brace with {}.
    else if (!value.StartsWith('{'))
        Add(hits, surface, value, line);
}

static IReadOnlyList<Hit> Code(string source)
{
    var root = CSharpSyntaxTree.ParseText(source).GetRoot();
    var hits = new List<Hit>();
    foreach (var creation in root.DescendantNodes().OfType<ObjectCreationExpressionSyntax>())
    {
        string? type = creation.Type switch
        {
            SimpleNameSyntax n => n.Identifier.ValueText,
            QualifiedNameSyntax n => n.Right.Identifier.ValueText,
            AliasQualifiedNameSyntax n => n.Name.Identifier.ValueText,
            _ => null,
        };
        if (type is null || creation.Initializer is not { } initializer)
            continue;
        foreach (var assignment in initializer.Expressions.OfType<AssignmentExpressionSyntax>())
        {
            if (assignment.Left is IdentifierNameSyntax name && DisplayProperty(type, name.Identifier.ValueText))
                AddCode(hits, type + "." + name.Identifier.ValueText, assignment.Right);
        }
    }
    // Explicit attached text setters are high-confidence even without a semantic model.
    foreach (var invoke in root.DescendantNodes().OfType<InvocationExpressionSyntax>())
    {
        if (invoke.Expression is not MemberAccessExpressionSyntax member || invoke.ArgumentList.Arguments.Count != 2)
            continue;
        string? surface = (member.Expression.GetLastToken().ValueText, member.Name.Identifier.ValueText) switch
        {
            ("AutomationProperties", "SetName") => "AutomationProperties.Name",
            ("AutomationProperties", "SetHelpText") => "AutomationProperties.HelpText",
            ("ToolTipService", "SetToolTip") => "ToolTipService.ToolTip",
            _ => null,
        };
        if (surface is not null)
            AddCode(hits, surface, invoke.ArgumentList.Arguments[1].Expression);
    }
    return hits;
}

static void AddCode(List<Hit> hits, string surface, ExpressionSyntax expression)
{
    string? value = expression switch
    {
        LiteralExpressionSyntax literal when literal.IsKind(SyntaxKind.StringLiteralExpression) => literal.Token.ValueText,
        InterpolatedStringExpressionSyntax formatted => string.Concat(formatted.Contents.Select(x =>
            x is InterpolatedStringTextSyntax text ? text.TextToken.ValueText : "{}")),
        _ => null,
    };
    if (value is not null)
        Add(hits, surface, value, expression.GetLocation().GetLineSpan().StartLinePosition.Line + 1);
}

static IEnumerable<Hit> Added(IEnumerable<Hit> old, IEnumerable<Hit> current, Func<string, string, int> extra)
{
    var oldCounts = old.GroupBy(h => (h.Surface, h.Text)).ToDictionary(g => g.Key, g => g.Count());
    var seen = new Dictionary<(string, string), int>();
    foreach (var h in current)
    {
        var key = (h.Surface, h.Text);
        int count = seen[key] = seen.GetValueOrDefault(key) + 1;
        if (count > oldCounts.GetValueOrDefault(key) + extra(h.Surface, h.Text))
            yield return h;
    }
}

static void Print(string path, Hit h) =>
    Console.WriteLine($"{path}:{h.Line.ToString(CultureInfo.InvariantCulture)}: {h.Surface} = {JsonSerializer.Serialize(h.Text)}");

static void SelfTest()
{
    const string before = """
        <Panel xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
          <Button Content="Abrir &amp; editar" AutomationProperties.Name="{Binding AccessibleName}"/>
          <TextBlock Text="00:00" />
        </Panel>
        """;
    const string after = """
        <Panel xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
          <!-- <TextBlock Text="Ignored"/> -->
          <Button x:Name="InvariantId" Tag="session.action" Content="Abrir &amp; editar"/>
          <TextBlock Text="{Binding DisplayName}" />
          <Button><Button.Content>Open a project</Button.Content></Button>
          <TextBlock Text="{}A brace {here}" AutomationProperties.HelpText="Accessible hint" />
          <Button Content="Abrir &amp; editar"/>
        </Panel>
        """;
    var findings = Added(Xaml(before), Xaml(after), (_, _) => 0).ToArray();
    if (!findings.Select(h => h.Text).SequenceEqual(["Open a project", "A brace {here}", "Accessible hint", "Abrir & editar"])
        || !findings.Select(h => h.Line).SequenceEqual([5, 6, 6, 7]))
        throw new InvalidOperationException("XAML baseline, bindings, decoded entities, accessibility, duplicate and source line self-test failed.");
    var allowed = Added(Xaml(before), Xaml(after), (_, text) => text == "Abrir & editar" ? 1 : 0);
    if (allowed.Count() != 3 || Added(Xaml(after), Xaml(before), (_, _) => 0).Any())
        throw new InvalidOperationException("Allowance count or unchanged baseline self-test failed.");

    const string code = """"
        // new TextBlock { Text = "Ignore a comment" };
        var span = new TextBlock { Text = UiText.Current.Get("Shell.Test") };
        var box = new Microsoft.UI.Xaml.Controls.ContentDialog
        {
            Title = """A raw title""",
            PrimaryButtonText = @"Try again",
            Content = new TextBlock { Text = $"Open {file}" },
            Tag = "Ignore a stable ID",
        };
        AutomationProperties.SetName(box, "Spoken name");
        ToolTipService.SetToolTip(box, model.RenderedTitle);
        """";
    if (!Code(code).Select(h => h.Text).SequenceEqual(["A raw title", "Try again", "Open {}", "Spoken name"])
        || InScope("tests/Rodaje.App.Tests/Fixture.xaml") || InScope("src/Rodaje.App/Views/Generated.g.cs")
        || !InScope("src/Rodaje.App.Desktop/Pages/Example.xaml"))
        throw new InvalidOperationException("C# render points, interpolation, localization call or file scope self-test failed.");
}

internal sealed record Hit(string Surface, string Text, int Line);
internal sealed record Allowance(string Path, string Surface, string Text, int Count, string Reason);
