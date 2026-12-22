namespace LiteSpec.Cli.Model.Readers;

/// <summary>One Vitest unit or component test discovered by the frontend reader.</summary>
/// <param name="File">The test file path.</param>
/// <param name="Line">The one-based line number.</param>
/// <param name="Title">The test title.</param>
/// <param name="Proves">The record identifiers the test marks with proves.</param>
/// <param name="Expectations">The number of expect calls found inside the test body.</param>
/// <follows>litespec/core/principles#close-the-proof-loop-across-every-stack-and-boundary</follows>
sealed record VitestTestFact(string File, int Line, string Title, IReadOnlyList<string> Proves, int Expectations);
