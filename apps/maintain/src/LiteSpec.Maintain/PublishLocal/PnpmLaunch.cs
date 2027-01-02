namespace LiteSpec.Maintain.PublishLocal;

/// <summary>The program that runs pnpm, and the arguments that stand before the pnpm arguments.</summary>
/// <param name="File">The program to start: <c>pnpm</c>, or <c>corepack</c> when pnpm runs through corepack.</param>
/// <param name="Prefix">The arguments that stand before the pnpm arguments: <c>pnpm</c> through corepack, or none.</param>
internal sealed record PnpmLaunch(string File, IReadOnlyList<string> Prefix);
