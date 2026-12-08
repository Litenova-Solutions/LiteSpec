using System.Text.Json.Nodes;
using LiteSpec.Cli.Book.Details;
using LiteSpec.Model;
using Xunit;

namespace LiteSpec.Cli.Tests.Book;

/// <summary>Proves the book screen detail attaches the advisory archetype for screen records.</summary>
public sealed class BookScreenRegionsTests
{
    /// <summary>A screen record with an archetype carries that archetype on its book detail.</summary>
    [Fact]
    public void ScreenCarriesItsAdvisoryArchetype()
    {
        var detail = new JsonObject();
        var record = new JsonObject
        {
            ["fields"] = new JsonObject { ["archetype"] = "list" },
        };

        BookScreenDetail.AddRegions(detail, record, RecordTypes.Screen);

        Assert.Equal("list", detail["archetype"]?.GetValue<string>());
    }

    /// <summary>A non-screen record or a screen with no archetype carries no archetype entry.</summary>
    [Fact]
    public void NonScreenOrMissingArchetypeAddsNothing()
    {
        var detail = new JsonObject();
        var record = new JsonObject
        {
            ["fields"] = new JsonObject { ["archetype"] = "list" },
        };

        BookScreenDetail.AddRegions(detail, record, RecordTypes.UseCase);
        Assert.Null(detail["archetype"]);

        var bare = new JsonObject { ["fields"] = new JsonObject() };
        BookScreenDetail.AddRegions(detail, bare, RecordTypes.Screen);
        Assert.Null(detail["archetype"]);
    }
}
