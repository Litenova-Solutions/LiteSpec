using LiteSpec.Cli.Model.Code;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;

namespace LiteSpec.Cli.Model.Readers.Dotnet.Backend;

/// <summary>Reads every event type one file produces into the model: one row per producing call or construction.</summary>
/// <follows>litespec/core/outbox#decide-every-domain-event-outcome</follows>
static class EventProducerReader
{
    /// <summary>Reads the produced event types of one file into the model.</summary>
    /// <param name="file">The file.</param>
    /// <param name="tree">The parsed syntax tree.</param>
    /// <param name="model">The code model the producers add to.</param>
    /// <param name="semantics">The optional backend semantics for symbol resolution.</param>
    public static void ReadEventProducers(string file, SyntaxTree tree, CodeFacts model, BackendSemantics? semantics = null)
    {
        foreach (var producer in EventProducers.Of(tree, semantics?.ModelFor(tree)))
        {
            model.EventProducers.Add(new CodeEventProducer(
                producer.EventType,
                producer.QualifiedEventType,
                file,
                producer.Line,
                producer.Kind));
        }
    }
}
