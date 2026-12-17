namespace LiteSpec.Cli.Book.Live;

/// <summary>One change notification for the open page: the event name and its one-line data.</summary>
/// <param name="Name">The event name: <c>building</c>, <c>freshness</c>, <c>built</c>, or <c>failed</c>.</param>
/// <param name="Data">The data line: the build time for <c>built</c>, JSON freshness deltas for <c>freshness</c>, the error for <c>failed</c>, or empty for <c>building</c>.</param>
sealed record BookLiveEvent(string Name, string Data);
