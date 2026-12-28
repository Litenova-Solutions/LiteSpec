namespace LiteSpec.Cli.Model.Readers;

/// <summary>One TanStack Query invalidation block discovered in a frontend command slice.</summary>
/// <param name="File">The source file path.</param>
/// <param name="Line">The one-based line number.</param>
/// <param name="Command">The command operation or slice identifier.</param>
/// <param name="Invalidates">The query keys invalidated after command success.</param>
sealed record InvalidationFact(string File, int Line, string Command, IReadOnlyList<string> Invalidates);
