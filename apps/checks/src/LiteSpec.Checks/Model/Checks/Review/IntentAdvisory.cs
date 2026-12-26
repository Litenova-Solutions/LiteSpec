namespace LiteSpec.Cli.Model.Checks.Review;

/// <summary>One advisory from the intent provenance review: the record it names, its file, and why.</summary>
/// <param name="Id">The record identifier.</param>
/// <param name="File">The absolute record file path.</param>
/// <param name="Reason">Why the advisory was raised.</param>
internal sealed record IntentAdvisory(string Id, string File, string Reason);
