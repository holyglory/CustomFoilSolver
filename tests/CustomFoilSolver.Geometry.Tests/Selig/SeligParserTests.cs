using CustomFoilSolver.Geometry.Selig;

namespace CustomFoilSolver.Geometry.Tests.Selig;

public sealed class SeligParserTests
{
    [Fact]
    public void Parse_accepts_standard_selig_with_header_comments_blank_lines_and_duplicate_te()
    {
        var parser = new SeligParser();
        var rawText = File.ReadAllText(Path.Combine(FixtureRoot(), "Geometry", "Valid", "naca0012-comments.dat"));

        var result = parser.Parse("main", rawText, "NACA0012 noisy");

        Assert.Equal("main", result.ElementId);
        Assert.Equal("NACA0012 with comments", result.Header);
        Assert.Equal("NACA0012 noisy", result.SourceName);
        Assert.Equal(5, result.Points.Count);
        Assert.Equal(1.0, result.Points[0].X, 6);
        Assert.Equal(0.0, result.Points[0].Y, 6);
        Assert.Equal(0.0, result.Points[2].X, 6);
        Assert.Contains(result.Diagnostics.Events, evt => evt.Code == "GEOM_NORMALIZE_DUPLICATE_TRAILING_EDGE");
        Assert.Empty(result.Diagnostics.Errors);
    }

    [Fact]
    public void Parse_normalizes_reverse_traversal_into_standard_selig_order()
    {
        var parser = new SeligParser();
        const string rawText = """
        Reversed example
        1.0 -0.010
        0.5 -0.050
        0.0 0.000
        0.5 0.080
        1.0 0.015
        """;

        var result = parser.Parse("main", rawText);

        Assert.Equal(1.0, result.Points[0].X, 6);
        Assert.True(result.Points[0].Y > result.Points[^1].Y);
        Assert.Contains(result.Diagnostics.Events, evt => evt.Code == "GEOM_NORMALIZE_REVERSED_TRAVERSAL");
        Assert.Empty(result.Diagnostics.Errors);
    }

    [Fact]
    public void Parse_rejects_unsupported_coordinate_layouts_instead_of_guessing()
    {
        var parser = new SeligParser();
        const string rawText = """
        Lednicer-ish example
        3 3
        1.0 0.000
        0.5 0.080
        0.0 0.000
        0.5 -0.050
        1.0 -0.010
        """;

        var exception = Assert.Throws<FormatException>(() => parser.Parse("main", rawText));

        Assert.Contains("unsupported", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    private static string FixtureRoot()
    {
        return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Fixtures"));
    }
}
