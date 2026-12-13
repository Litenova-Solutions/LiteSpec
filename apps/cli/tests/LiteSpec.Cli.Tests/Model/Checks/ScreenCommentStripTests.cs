using LiteSpec.Cli.Model.Checks.Implementation;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the screen checks comment stripping: URLs inside string and template literals survive intact, and line, block and markup comments outside strings are removed.</summary>
public sealed class ScreenCommentStripTests
{
    /// <summary>A URL in a double-quoted literal keeps its permission, because the <c>//</c> of the URL starts no line comment.</summary>
    /// <proves>litespec/core/access#state-every-permission-with-its-meaning</proves>
    [Fact]
    public void DoubleQuotedUrlSurvivesCommentStripping()
    {
        const string source = """var url = "https://example.test/permission/foo";""";

        Assert.Equal(source, ScreenChecks.CommentStripped(source));
    }

    /// <summary>A URL in a single-quoted literal keeps its permission, because the <c>//</c> of the URL starts no line comment.</summary>
    /// <proves>litespec/core/access#state-every-permission-with-its-meaning</proves>
    [Fact]
    public void SingleQuotedUrlSurvivesCommentStripping()
    {
        const string source = """var url = 'https://example.test/permission/foo';""";

        Assert.Equal(source, ScreenChecks.CommentStripped(source));
    }

    /// <summary>A URL in a template literal keeps its permission, because the <c>//</c> of the URL starts no line comment.</summary>
    /// <proves>litespec/core/access#state-every-permission-with-its-meaning</proves>
    [Fact]
    public void TemplateLiteralUrlSurvivesCommentStripping()
    {
        const string source = """var url = `https://example.test/permission/foo`;""";

        Assert.Equal(source, ScreenChecks.CommentStripped(source));
    }

    /// <summary>An escaped quote inside a double-quoted literal holds the literal open, so the URL keeps its permission and the line comment after the literal is removed.</summary>
    /// <proves>litespec/core/access#state-every-permission-with-its-meaning</proves>
    [Fact]
    public void EscapedQuotesKeepUrlAndTrailingLineCommentIsStripped()
    {
        const string source = """var text = "say \"https://example.test/permission/foo\" now"; // permission/hidden""";

        var stripped = ScreenChecks.CommentStripped(source);

        Assert.Contains("permission/foo", stripped);
        Assert.DoesNotContain("permission/hidden", stripped);
    }

    /// <summary>An escaped quote inside a single-quoted literal holds the literal open, so the URL keeps its permission.</summary>
    /// <proves>litespec/core/access#state-every-permission-with-its-meaning</proves>
    [Fact]
    public void EscapedSingleQuoteKeepsUrl()
    {
        const string source = """var text = 'it\'s https://example.test/permission/foo';""";

        Assert.Equal(source, ScreenChecks.CommentStripped(source));
    }

    /// <summary>A permission named only in a line comment is removed, and the code on the next line stays.</summary>
    /// <proves>litespec/core/access#state-every-permission-with-its-meaning</proves>
    [Fact]
    public void LineCommentPermissionIsStripped()
    {
        const string source = "// permission/hidden\nvar shown = \"permission/shown\";";

        var stripped = ScreenChecks.CommentStripped(source);

        Assert.DoesNotContain("permission/hidden", stripped);
        Assert.Contains("permission/shown", stripped);
        Assert.Equal(source.Length, stripped.Length);
    }

    /// <summary>A permission named only in a block comment is removed, and the code after the comment stays.</summary>
    /// <proves>litespec/core/access#state-every-permission-with-its-meaning</proves>
    [Fact]
    public void BlockCommentPermissionIsStripped()
    {
        const string source = """/* permission/hidden */ var shown = "permission/shown";""";

        var stripped = ScreenChecks.CommentStripped(source);

        Assert.DoesNotContain("permission/hidden", stripped);
        Assert.Contains("permission/shown", stripped);
        Assert.Equal(source.Length, stripped.Length);
    }

    /// <summary>A permission named only in a markup comment is removed, and the markup after the comment stays.</summary>
    /// <proves>litespec/core/access#state-every-permission-with-its-meaning</proves>
    [Fact]
    public void MarkupCommentPermissionIsStripped()
    {
        const string source = """<!-- permission/hidden --><p>permission/shown</p>""";

        var stripped = ScreenChecks.CommentStripped(source);

        Assert.DoesNotContain("permission/hidden", stripped);
        Assert.Contains("permission/shown", stripped);
        Assert.Equal(source.Length, stripped.Length);
    }

    /// <summary>A real line comment on the same line after a URL literal is removed, and the URL keeps its permission.</summary>
    /// <proves>litespec/core/access#state-every-permission-with-its-meaning</proves>
    [Fact]
    public void LineCommentAfterUrlLiteralIsStripped()
    {
        const string source = """var url = "https://example.test/permission/foo"; // permission/hidden""";

        var stripped = ScreenChecks.CommentStripped(source);

        Assert.Contains("permission/foo", stripped);
        Assert.DoesNotContain("permission/hidden", stripped);
    }

    /// <summary>Block, markup and line comment markers inside literals start no comment, so each literal keeps its permission.</summary>
    /// <proves>litespec/core/access#state-every-permission-with-its-meaning</proves>
    [Fact]
    public void CommentMarkersInsideLiteralsSurvive()
    {
        const string block = """var text = "/* permission/foo */";""";
        const string markup = """var text = '<!-- permission/foo -->';""";
        const string line = """var text = `// permission/foo`;""";

        Assert.Equal(block, ScreenChecks.CommentStripped(block));
        Assert.Equal(markup, ScreenChecks.CommentStripped(markup));
        Assert.Equal(line, ScreenChecks.CommentStripped(line));
    }

    /// <summary>Quotes inside line and block comments start no literal, so a permission after the comment stays named.</summary>
    /// <proves>litespec/core/access#state-every-permission-with-its-meaning</proves>
    [Fact]
    public void QuotesInsideCommentsStartNoLiteral()
    {
        const string lineSource = "// \"permission/hidden\"\n\"permission/shown\"";
        const string blockSource = """/* 'permission/hidden' */ "permission/shown" """;

        var lineStripped = ScreenChecks.CommentStripped(lineSource);
        var blockStripped = ScreenChecks.CommentStripped(blockSource);

        Assert.DoesNotContain("permission/hidden", lineStripped);
        Assert.Contains("permission/shown", lineStripped);
        Assert.DoesNotContain("permission/hidden", blockStripped);
        Assert.Contains("permission/shown", blockStripped);
    }

    /// <summary>A URL split by a template interpolation keeps its permission.</summary>
    /// <proves>litespec/core/access#state-every-permission-with-its-meaning</proves>
    [Fact]
    public void TemplateUrlWithInterpolationSurvives()
    {
        const string source = """var url = `https://${host}/permission/foo`;""";

        Assert.Equal(source, ScreenChecks.CommentStripped(source));
    }

    /// <summary>A block comment inside a template interpolation is removed, and the literal text around it stays.</summary>
    /// <proves>litespec/core/access#state-every-permission-with-its-meaning</proves>
    [Fact]
    public void CommentInsideTemplateInterpolationIsStripped()
    {
        const string source = """var host = `${/* permission/hidden */ dryHost}`;""";

        var stripped = ScreenChecks.CommentStripped(source);

        Assert.DoesNotContain("permission/hidden", stripped);
        Assert.Contains("dryHost", stripped);
        Assert.Equal(source.Length, stripped.Length);
    }

    /// <summary>A block comment over several lines keeps the length and each line break, and the code after it stays named.</summary>
    /// <proves>litespec/core/access#state-every-permission-with-its-meaning</proves>
    [Fact]
    public void MultilineBlockCommentKeepsLengthAndLineBreaks()
    {
        const string source = """
            var before = 1;
            /* permission/hidden
               permission/hidden-continued */
            var after = "permission/shown";
            """;

        var stripped = ScreenChecks.CommentStripped(source);

        Assert.DoesNotContain("permission/hidden", stripped);
        Assert.Contains("permission/shown", stripped);
        Assert.Equal(source.Length, stripped.Length);
        Assert.Equal(source.Count(character => character == '\n'), stripped.Count(character => character == '\n'));
    }

    /// <summary>An unterminated block comment removes the rest of the source, and the code before it stays.</summary>
    /// <proves>litespec/core/access#state-every-permission-with-its-meaning</proves>
    [Fact]
    public void UnterminatedBlockCommentStripsToEndOfSource()
    {
        const string source = """var before = 1; /* permission/hidden""";

        var stripped = ScreenChecks.CommentStripped(source);

        Assert.Contains("var before = 1;", stripped);
        Assert.DoesNotContain("permission/hidden", stripped);
        Assert.Equal(source.Length, stripped.Length);
    }

    /// <summary>An unterminated quoted literal keeps the rest of its line, and a line break ends it so the next line comment is removed.</summary>
    /// <proves>litespec/core/access#state-every-permission-with-its-meaning</proves>
    [Fact]
    public void UnterminatedQuotedLiteralEndsAtLineBreak()
    {
        const string source = "'https://example.test/permission/foo\n// permission/hidden";

        var stripped = ScreenChecks.CommentStripped(source);

        Assert.Contains("permission/foo", stripped);
        Assert.DoesNotContain("permission/hidden", stripped);
    }

    /// <summary>A line comment ending in a carriage return and line feed pair is removed, and the next line stays named.</summary>
    /// <proves>litespec/core/access#state-every-permission-with-its-meaning</proves>
    [Fact]
    public void LineCommentWithCrLfIsStripped()
    {
        const string source = "// permission/hidden\r\n\"permission/shown\"";

        var stripped = ScreenChecks.CommentStripped(source);

        Assert.DoesNotContain("permission/hidden", stripped);
        Assert.Contains("permission/shown", stripped);
        Assert.Equal(source.Length, stripped.Length);
    }

    /// <summary>Empty source stays empty.</summary>
    /// <proves>litespec/core/access#state-every-permission-with-its-meaning</proves>
    [Fact]
    public void EmptySourceStaysEmpty()
    {
        Assert.Equal("", ScreenChecks.CommentStripped(""));
    }
}
