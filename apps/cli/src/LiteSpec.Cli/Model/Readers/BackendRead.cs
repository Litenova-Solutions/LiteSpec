using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.Readers.Dotnet.Backend;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;

namespace LiteSpec.Cli.Model.Readers;

/// <summary>What the backend read found: the code model and the files it could not read.</summary>
/// <param name="Code">What the backend source says.</param>
/// <param name="Problems">One <c>reader-missing</c> finding per file the reader could not read or parse.</param>
/// <param name="Semantics">The compilation the read was built from, or null when the syntax-only path ran.</param>
/// <param name="SemanticUnavailableReason">Why semantic mode was unavailable, or null when syntax was not a fallback.</param>
/// <param name="Trees">The parsed syntax trees by absolute file path, or null when none were parsed.</param>
sealed record BackendRead(
    CodeFacts Code,
    IReadOnlyList<Finding> Problems,
    BackendSemantics? Semantics = null,
    string? SemanticUnavailableReason = null,
    IReadOnlyDictionary<string, SyntaxTree>? Trees = null);
