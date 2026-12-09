using System.Text.Json.Nodes;
using LiteSpec.Cli.Book.Output;
using LiteSpec.Model;

namespace LiteSpec.Cli.Book.Details;

/// <summary>
///     The behavioral summary of one screen in the book: its advisory archetype,
///     declared modes, and declared states. The page-type catalog and slot layout
///     tables are gone; the book client reads behavioral IA fields directly.
/// </summary>
/// <follows>litespec/core/model#show-only-computed-judgments-in-the-book</follows>
static class BookScreenDetail
{
    /// <summary>Adds behavioral screen metadata (archetype and regions from modes/states) to the book detail.</summary>
    /// <param name="detail">The detail being built.</param>
    /// <param name="record">The screen record.</param>
    /// <param name="type">The record type.</param>
    public static void AddRegions(JsonObject detail, JsonObject record, string type)
    {
        if (!string.Equals(type, RecordTypes.Screen, StringComparison.Ordinal))
        {
            return;
        }

        if (BookRender.Fields(record) is not JsonObject fields)
        {
            return;
        }

        if (BookRender.StrProp(fields, "archetype") is { Length: > 0 } archetype)
        {
            detail["archetype"] = archetype;
        }
    }
}
