using System.Globalization;
using System.Text;
using System.Text.Json;
using Markdig.Extensions.Tables;
using Markdig.Parsers;
using Markdig.Renderers.Normalize;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using SemanticCompareOptions = Valleysoft.Dredge.Commands.Image.CompareOptions;

namespace Valleysoft.Dredge;

internal static class CompareMarkdownRenderer
{
    private const int MaximumDetailLength = 512;

    internal static string Render(CompareResult result, int limit)
    {
        MarkdownDocument document = new();
        string status = !result.Complete ? "Incomplete" : result.AreEqual == true ? "Equal" : "Different";
        AddHeading(document, 1, "Image comparison");
        AddStatus(document, status);
        AddTable(document,
            ["Input", "Requested", "Source identity", "Platform"],
            [
                ["Base", result.Base.Requested, result.Base.Identity, result.Base.Platform],
                ["Target", result.Target.Requested, result.Target.Identity, result.Target.Platform]
            ]);

        string[] scopes = [.. SemanticCompareOptions.AllScopes
            .Where(scope => scope != "sizes" && result.Options.Scopes.Contains(scope))];
        if (scopes.Length > 0)
        {
            AddTable(document,
                ["Scope", "Result", "Added", "Removed", "Changed"],
                scopes.Select(scope =>
                {
                    CompareSection section = result.Sections[scope];
                    string outcome = section.AreEqual switch
                    {
                        true => "Equal",
                        false => "Different",
                        null when section.Coverage == "notRequested" => "Not requested",
                        null => "Unknown"
                    };
                    if (scope == "packages" && result.Packages.Any(static item => !item.Definitive))
                    {
                        outcome += " (includes observed changes)";
                    }
                    return new[]
                    {
                        scope, outcome, section.Added.ToString(CultureInfo.InvariantCulture),
                        section.Removed.ToString(CultureInfo.InvariantCulture),
                        section.Changed.ToString(CultureInfo.InvariantCulture)
                    };
                }),
                [false, false, true, true, true]);
        }

        if (result.IgnoredFileDifferences > 0)
        {
            AddParagraph(document,
                $"Ignored filesystem differences: {result.IgnoredFileDifferences.ToString(CultureInfo.InvariantCulture)}");
        }

        AddSizes(document, result);
        AddDetails(document, result, limit);
        return RenderDocument(document);
    }

    private static void AddSizes(MarkdownDocument document, CompareResult result)
    {
        if (!result.Options.Scopes.Contains("sizes") || result.Sizes.Count == 0)
        {
            return;
        }

        AddHeading(document, 2, "Sizes");
        AddTable(document,
            ["Measurement", "Base", "Target", "Change"],
            result.Sizes
                .OrderBy(static item => item.Name, StringComparer.Ordinal)
                .Select(static size =>
                {
                    string estimate = size.Estimate ? " (estimate)" : "";
                    string coverage = size.Coverage switch
                    {
                        "available" => "",
                        "partial" => " (partial coverage)",
                        _ => $" ({size.Coverage} coverage)"
                    };
                    return new[]
                    {
                        HumanizeSize(size.Name), CompareSizeFormatter.FormatBytes(size.BaseBytes),
                        CompareSizeFormatter.FormatBytes(size.TargetBytes),
                        CompareSizeFormatter.FormatDelta(size.DeltaBytes) + estimate + coverage
                    };
                }),
            [false, true, true, true]);
    }

    private static void AddDetails(MarkdownDocument document, CompareResult result, int limit)
    {
        List<(string Scope, IEnumerable<string[]> Rows, int Count)> details = [];
        if (result.Options.Scopes.Contains("files"))
        {
            details.Add(("Files",
                result.Files.Select(static item => new[]
                {
                    item.Path, item.Kind, string.Join(", ", item.Reasons)
                }),
                result.Files.Count));
        }
        if (result.Options.Scopes.Contains("packages"))
        {
            details.Add(("Packages",
                result.Packages.Select(static item => new[]
                {
                    item.Name, item.Ecosystem,
                    item.Definitive ? item.Kind : $"{item.Kind} (observed)",
                    Versions(item.Base), Versions(item.Target), item.Scope
                }),
                result.Packages.Count));
        }
        if (result.Options.Scopes.Contains("config"))
        {
            details.Add(("Configuration",
                result.Config.Select(static item => new[]
                {
                    item.Path, item.Kind, Value(item.Base), Value(item.Target)
                }),
                result.Config.Count));
        }
        if (result.Options.Scopes.Contains("layers"))
        {
            details.Add(("Layers",
                result.Layers.Select(static item => new[]
                {
                    item.Path, item.Kind, Value(item.Base), Value(item.Target)
                }),
                result.Layers.Count));
        }

        int detailCount = details.Sum(static group => group.Count);
        if (detailCount == 0)
        {
            return;
        }

        AddHeading(document, 2, "Changes");
        List<(string Scope, string[] Values)> shownDetails = SelectDetails(details, limit);
        foreach (IGrouping<string, (string Scope, string[] Values)> group in
            shownDetails.GroupBy(static item => item.Scope))
        {
            AddHeading(document, 3, group.Key);
            string[] headers = group.Key switch
            {
                "Files" => ["Path", "Change", "Reasons"],
                "Packages" => ["Package", "Ecosystem", "Change", "Base", "Target", "Scope"],
                _ => ["Path", "Change", "Base", "Target"]
            };
            AddTable(document, headers,
                group.Select(static item => item.Values.Select(Truncate).ToArray()));
        }

        if (shownDetails.Count < detailCount)
        {
            AddParagraph(document,
                $"Showing {shownDetails.Count.ToString(CultureInfo.InvariantCulture)} of {detailCount.ToString(CultureInfo.InvariantCulture)} changes.");
        }
    }

    private static List<(string Scope, string[] Values)> SelectDetails(
        List<(string Scope, IEnumerable<string[]> Rows, int Count)> details,
        int limit)
    {
        List<(string Scope, string[] Values)> selected = [];
        IEnumerator<string[]>[] enumerators = details
            .Select(static group => group.Rows.GetEnumerator())
            .ToArray();
        try
        {
            bool added;
            do
            {
                added = false;
                for (int index = 0; index < enumerators.Length; index++)
                {
                    if ((limit != -1 && selected.Count >= limit) || !enumerators[index].MoveNext())
                    {
                        continue;
                    }

                    selected.Add((details[index].Scope, [.. enumerators[index].Current.Select(Truncate)]));
                    added = true;
                }
            }
            while (added && (limit == -1 || selected.Count < limit));
        }
        finally
        {
            foreach (IEnumerator<string[]> enumerator in enumerators)
            {
                enumerator.Dispose();
            }
        }
        return selected;
    }

    private static void AddHeading(MarkdownDocument document, int level, string text)
    {
        HeadingBlock heading = new(new HeadingBlockParser())
        {
            HeaderChar = '#',
            Level = level,
            Inline = Content(text)
        };
        document.Add(heading);
    }

    private static void AddParagraph(MarkdownDocument document, string text)
    {
        ParagraphBlock paragraph = new()
        {
            Inline = Content(text)
        };
        document.Add(paragraph);
    }

    private static void AddStatus(MarkdownDocument document, string status)
    {
        ContainerInline content = new();
        EmphasisInline bold = new() { DelimiterChar = '*', DelimiterCount = 2 };
        bold.AppendChild(new LiteralInline("Status:"));
        content.AppendChild(bold);
        content.AppendChild(new LiteralInline(" " + status));
        document.Add(new ParagraphBlock { Inline = content });
    }

    private static void AddTable(
        MarkdownDocument document,
        string[] headers,
        IEnumerable<string[]> rows,
        bool[]? rightAligned = null)
    {
        Table table = new();
        for (int index = 0; index < headers.Length; index++)
        {
            table.ColumnDefinitions.Add(new TableColumnDefinition
            {
                Alignment = rightAligned?[index] == true ? TableColumnAlign.Right : TableColumnAlign.Left
            });
        }

        TableRow header = new() { IsHeader = true };
        foreach (string value in headers)
        {
            header.Add(CreateCell(value));
        }
        table.Add(header);

        foreach (string[] values in rows)
        {
            if (values.Length != headers.Length)
            {
                throw new InvalidOperationException("Markdown table rows must match their header column count.");
            }

            TableRow row = new();
            foreach (string value in values)
            {
                row.Add(CreateCell(value));
            }
            table.Add(row);
        }
        document.Add(table);
    }

    private static TableCell CreateCell(string value)
    {
        TableCell cell = new();
        cell.Add(new ParagraphBlock { Inline = Content(value) });
        return cell;
    }

    private static ContainerInline Content(string value)
    {
        ContainerInline content = new();
        content.AppendChild(new LiteralInline(Cell(value)));
        return content;
    }

    private static string RenderDocument(MarkdownDocument document)
    {
        using StringWriter output = new(CultureInfo.InvariantCulture);
        NormalizeRenderer renderer = new(output);
        renderer.ObjectRenderers.Add(new NormalizeTableRenderer());
        renderer.Render(document);
        output.Flush();
        return output.ToString();
    }

    private static string Versions(ComparePackageFact? package) =>
        package is null ? "(none)" : string.Join(", ", package.Versions);

    private static string Value(JsonElement? element)
    {
        if (element is null)
        {
            return "(missing)";
        }
        return element.Value.GetRawText();
    }

    private static string HumanizeSize(string value) =>
        value switch
        {
            "registryCompressedLayerBytes" => "Registry compressed layer bytes",
            "totalLayerFilePayloadBytes" => "Total layer file payload",
            "effectiveLiveContentBytes" => "Effective live content",
            "hiddenContentBytes" => "Hidden content",
            "targetOnlyUniqueRegistryBlobBytes" => "Target-only unique registry blobs",
            _ => value
        };

    private static string Truncate(string value)
    {
        if (value.Length <= MaximumDetailLength)
        {
            return value;
        }
        int length = MaximumDetailLength - 3;
        if (char.IsHighSurrogate(value[length - 1]))
        {
            length--;
        }
        return value[..length] + "...";
    }

    private static string Cell(string value)
    {
        StringBuilder escaped = new(value.Length);
        foreach (char character in value)
        {
            if (char.IsControl(character) || char.GetUnicodeCategory(character) == UnicodeCategory.Format)
            {
                escaped.Append($"\\u{(int)character:X4}");
            }
            else
            {
                escaped.Append(character switch
                {
                    '\\' => "\\\\",
                    '`' => "\\`",
                    '*' => "\\*",
                    '_' => "\\_",
                    '{' => "\\{",
                    '}' => "\\}",
                    '[' => "\\[",
                    ']' => "\\]",
                    '(' => "\\(",
                    ')' => "\\)",
                    '#' => "\\#",
                    '+' => "\\+",
                    '-' => "\\-",
                    '.' => "\\.",
                    '!' => "\\!",
                    '|' => "\\|",
                    '<' => "&lt;",
                    '>' => "&gt;",
                    '&' => "&amp;",
                    _ => character.ToString()
                });
            }
        }
        return escaped.ToString();
    }
}
