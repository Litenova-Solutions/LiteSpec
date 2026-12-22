using System.Text.Json.Nodes;
using static LiteSpec.Cli.Tests.Model.Checks.RecordSchemaParityTests;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves that a record one rule away from valid fails the record schema and the model check together.</summary>
public sealed class RecordSchemaParityInvalidTests
{
    /// <summary>Every rule case: a baseline with one field removed, or one value changed, which both validators must reject.</summary>
    /// <returns>The label, type, identifier and fields of each invalid record.</returns>
    public static TheoryData<string, string, string, string> InvalidRecords() =>
        RecordSchemaParityTests.InvalidRecords();

    /// <summary>A record one rule away from valid must fail the schema and the model check together.</summary>
    /// <param name="label">The case label.</param>
    /// <param name="type">The record type.</param>
    /// <param name="id">The record identifier.</param>
    /// <param name="json">The record fields as JSON.</param>
    [Theory]
    [MemberData(nameof(InvalidRecords))]
    public void SchemaAndModelCheckRejectInvalidRecord(string label, string type, string id, string json)
    {
        Assert.True(SchemaProblems(type, id, json).Count > 0, $"The schema accepts {label}.");
        Assert.True(ModelShapeMessages(type, id, json).Count > 0, $"The model check accepts {label}.");
    }
}
