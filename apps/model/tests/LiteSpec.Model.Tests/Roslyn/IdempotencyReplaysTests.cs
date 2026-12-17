using System;
using LiteSpec.Model.Roslyn;

namespace LiteSpec.Model.Tests.Roslyn;

/// <summary>Tests for the shared replay extraction the replay check calls.</summary>
public sealed class IdempotencyReplaysTests
{
    /// <summary>A KeyedBy with-expression stating ReplayResult true returns true.</summary>
    /// <proves>litespec/core/use-cases#state-what-a-replay-does</proves>
    [Fact(DisplayName = "A KeyedBy with-expression stating ReplayResult true returns true")]
    public void KeyedByReplayTrueReturnsTrue() =>
        Assert.True(ReplayOf("""
            internal sealed class BorrowCopyCommandIdempotencyDefinition : IIdempotencyDefinition<BorrowCopyCommand>
            {
                public IdempotencyDeclaration Idempotency => IdempotencyDeclaration.KeyedBy<BorrowCopyCommand>(static message => "copy-id") with { ReplayResult = true };
            }
            """));

    /// <summary>A KeyedBy with-expression stating ReplayResult false returns false.</summary>
    /// <proves>litespec/core/use-cases#state-what-a-replay-does</proves>
    [Fact(DisplayName = "A KeyedBy with-expression stating ReplayResult false returns false")]
    public void KeyedByReplayFalseReturnsFalse() =>
        Assert.False(ReplayOf("""
            internal sealed class BorrowCopyCommandIdempotencyDefinition : IIdempotencyDefinition<BorrowCopyCommand>
            {
                public IdempotencyDeclaration Idempotency => IdempotencyDeclaration.KeyedBy<BorrowCopyCommand>(static message => "copy-id") with { ReplayResult = false };
            }
            """));

    /// <summary>A keyed declaration without ReplayResult replays nothing, the pipeline default.</summary>
    /// <proves>litespec/core/use-cases#state-what-a-replay-does</proves>
    [Fact(DisplayName = "A keyed declaration without ReplayResult replays nothing")]
    public void KeyedByWithoutReplayReturnsFalse() =>
        Assert.False(ReplayOf("""
            internal sealed class BorrowCopyCommandIdempotencyDefinition : IIdempotencyDefinition<BorrowCopyCommand>
            {
                public IdempotencyDeclaration Idempotency => IdempotencyDeclaration.KeyedBy<BorrowCopyCommand>(static message => "copy-id");
            }
            """));

    /// <summary>A fully qualified KeyedBy stating ReplayResult true returns true.</summary>
    /// <proves>litespec/core/use-cases#state-what-a-replay-does</proves>
    [Fact(DisplayName = "A fully qualified KeyedBy stating ReplayResult true returns true")]
    public void FullyQualifiedKeyedByReplayTrueReturnsTrue() =>
        Assert.True(ReplayOf("""
            internal sealed class BorrowCopyCommandIdempotencyDefinition : IIdempotencyDefinition<BorrowCopyCommand>
            {
                public IdempotencyDeclaration Idempotency => LiteBus.Messaging.Abstractions.IdempotencyDeclaration.KeyedBy<BorrowCopyCommand>(static message => "copy-id") with { ReplayResult = true };
            }
            """));

    /// <summary>A KeyedByContext stating ReplayResult true returns true.</summary>
    /// <proves>litespec/core/use-cases#state-what-a-replay-does</proves>
    [Fact(DisplayName = "A KeyedByContext stating ReplayResult true returns true")]
    public void KeyedByContextReplayTrueReturnsTrue() =>
        Assert.True(ReplayOf("""
            internal sealed class BorrowCopyCommandIdempotencyDefinition : IIdempotencyDefinition<BorrowCopyCommand>
            {
                public IdempotencyDeclaration Idempotency => IdempotencyDeclaration.KeyedByContext() with { ReplayResult = true };
            }
            """));

    /// <summary>A KeyedByContext without ReplayResult replays nothing.</summary>
    /// <proves>litespec/core/use-cases#state-what-a-replay-does</proves>
    [Fact(DisplayName = "A KeyedByContext without ReplayResult replays nothing")]
    public void KeyedByContextWithoutReplayReturnsFalse() =>
        Assert.False(ReplayOf("""
            internal sealed class BorrowCopyCommandIdempotencyDefinition : IIdempotencyDefinition<BorrowCopyCommand>
            {
                public IdempotencyDeclaration Idempotency => IdempotencyDeclaration.KeyedByContext();
            }
            """));

    /// <summary>A ForSuppliedKey stating ReplayResult true returns true.</summary>
    /// <proves>litespec/core/use-cases#state-what-a-replay-does</proves>
    [Fact(DisplayName = "A ForSuppliedKey stating ReplayResult true returns true")]
    public void ForSuppliedKeyReplayTrueReturnsTrue() =>
        Assert.True(ReplayOf("""
            internal sealed class BorrowCopyCommandIdempotencyDefinition : IIdempotencyDefinition<BorrowCopyCommand>
            {
                public IdempotencyDeclaration Idempotency => KeyedIdempotencyDeclaration.ForSuppliedKey("copy-id") with { ReplayResult = true };
            }
            """));

    /// <summary>A ForSuppliedKey without ReplayResult replays nothing.</summary>
    /// <proves>litespec/core/use-cases#state-what-a-replay-does</proves>
    [Fact(DisplayName = "A ForSuppliedKey without ReplayResult replays nothing")]
    public void ForSuppliedKeyWithoutReplayReturnsFalse() =>
        Assert.False(ReplayOf("""
            internal sealed class BorrowCopyCommandIdempotencyDefinition : IIdempotencyDefinition<BorrowCopyCommand>
            {
                public IdempotencyDeclaration Idempotency => KeyedIdempotencyDeclaration.ForSuppliedKey("copy-id");
            }
            """));

    /// <summary>A keyed declaration creation stating ReplayResult true in its initializer returns true.</summary>
    /// <proves>litespec/core/use-cases#state-what-a-replay-does</proves>
    [Fact(DisplayName = "A keyed declaration creation stating ReplayResult true in its initializer returns true")]
    public void NewKeyedInitializerTrueReturnsTrue() =>
        Assert.True(ReplayOf("""
            internal sealed class BorrowCopyCommandIdempotencyDefinition : IIdempotencyDefinition<BorrowCopyCommand>
            {
                public IdempotencyDeclaration Idempotency { get; } = new KeyedIdempotencyDeclaration(static message => "copy-id") { ReplayResult = true };
            }
            """));

    /// <summary>A keyed declaration creation stating ReplayResult false in a with-expression returns false.</summary>
    /// <proves>litespec/core/use-cases#state-what-a-replay-does</proves>
    [Fact(DisplayName = "A keyed declaration creation stating ReplayResult false in a with-expression returns false")]
    public void NewKeyedWithFalseReturnsFalse() =>
        Assert.False(ReplayOf("""
            internal sealed class BorrowCopyCommandIdempotencyDefinition : IIdempotencyDefinition<BorrowCopyCommand>
            {
                public IdempotencyDeclaration Idempotency => new KeyedIdempotencyDeclaration(static message => "copy-id") with { ReplayResult = false };
            }
            """));

    /// <summary>A keyed declaration creation without ReplayResult replays nothing.</summary>
    /// <proves>litespec/core/use-cases#state-what-a-replay-does</proves>
    [Fact(DisplayName = "A keyed declaration creation without ReplayResult replays nothing")]
    public void NewKeyedWithoutReplayReturnsFalse() =>
        Assert.False(ReplayOf("""
            internal sealed class BorrowCopyCommandIdempotencyDefinition : IIdempotencyDefinition<BorrowCopyCommand>
            {
                public IdempotencyDeclaration Idempotency { get; } = new KeyedIdempotencyDeclaration(static message => "copy-id");
            }
            """));

    /// <summary>A with-expression inside a fluent ReleaseClaimWhen call reads its scoped ReplayResult.</summary>
    /// <proves>litespec/core/use-cases#state-what-a-replay-does</proves>
    [Fact(DisplayName = "A with-expression inside a fluent ReleaseClaimWhen call reads its scoped ReplayResult")]
    public void InnerWithInsideFluentCallReturnsTrue() =>
        Assert.True(ReplayOf("""
            internal sealed class BorrowCopyCommandIdempotencyDefinition : IIdempotencyDefinition<BorrowCopyCommand>
            {
                public IdempotencyDeclaration Idempotency => (IdempotencyDeclaration.KeyedBy<BorrowCopyCommand>(static message => "copy-id") with { ReplayResult = true }).ReleaseClaimWhen<BorrowCopyResult>(static result => true);
            }
            """));

    /// <summary>A with-expression enclosing a fluent WithFingerprint call reads its scoped ReplayResult.</summary>
    /// <proves>litespec/core/use-cases#state-what-a-replay-does</proves>
    [Fact(DisplayName = "A with-expression enclosing a fluent WithFingerprint call reads its scoped ReplayResult")]
    public void EnclosingWithOutsideFluentCallReturnsTrue() =>
        Assert.True(ReplayOf("""
            internal sealed class BorrowCopyCommandIdempotencyDefinition : IIdempotencyDefinition<BorrowCopyCommand>
            {
                public IdempotencyDeclaration Idempotency => IdempotencyDeclaration.KeyedBy<BorrowCopyCommand>(static message => "copy-id").WithFingerprint<BorrowCopyResult>(static result => "copy-id") with { ReplayResult = true };
            }
            """));

    /// <summary>A fluent chain without ReplayResult replays nothing.</summary>
    /// <proves>litespec/core/use-cases#state-what-a-replay-does</proves>
    [Fact(DisplayName = "A fluent chain without ReplayResult replays nothing")]
    public void FluentChainWithoutReplayReturnsFalse() =>
        Assert.False(ReplayOf("""
            internal sealed class BorrowCopyCommandIdempotencyDefinition : IIdempotencyDefinition<BorrowCopyCommand>
            {
                public IdempotencyDeclaration Idempotency => IdempotencyDeclaration.KeyedBy<BorrowCopyCommand>(static message => "copy-id").WithFingerprint<BorrowCopyResult>(static result => "copy-id").ReleaseClaimWhen<BorrowCopyResult>(static result => true);
            }
            """));

    /// <summary>An exemption returns null.</summary>
    /// <proves>litespec/core/use-cases#state-what-a-replay-does</proves>
    [Fact(DisplayName = "An exemption returns null")]
    public void ExemptionReturnsNull() =>
        Assert.Null(ReplayOf("""
            internal sealed class BorrowCopyCommandIdempotencyDefinition : IIdempotencyDefinition<BorrowCopyCommand>
            {
                public IdempotencyDeclaration Idempotency => IdempotencyDeclaration.Exempt("recognized by state");
            }
            """));

    /// <summary>A NotIdempotent declaration returns null.</summary>
    /// <proves>litespec/core/use-cases#state-what-a-replay-does</proves>
    [Fact(DisplayName = "A NotIdempotent declaration returns null")]
    public void NotIdempotentReturnsNull() =>
        Assert.Null(ReplayOf("""
            internal sealed class BorrowCopyCommandIdempotencyDefinition : IIdempotencyDefinition<BorrowCopyCommand>
            {
                public IdempotencyDeclaration Idempotency { get; } = IdempotencyDeclaration.NotIdempotent();
            }
            """));

    /// <summary>A non-literal ReplayResult returns null.</summary>
    /// <proves>litespec/core/use-cases#state-what-a-replay-does</proves>
    [Fact(DisplayName = "A non-literal ReplayResult returns null")]
    public void NonLiteralReplayReturnsNull() =>
        Assert.Null(ReplayOf("""
            internal sealed class BorrowCopyCommandIdempotencyDefinition : IIdempotencyDefinition<BorrowCopyCommand>
            {
                public IdempotencyDeclaration Idempotency => IdempotencyDeclaration.KeyedBy<BorrowCopyCommand>(static message => "copy-id") with { ReplayResult = ShouldReplay };
            }
            """));

    /// <summary>An unqualified KeyedBy call returns null.</summary>
    /// <proves>litespec/core/use-cases#state-what-a-replay-does</proves>
    [Fact(DisplayName = "An unqualified KeyedBy call returns null")]
    public void BareKeyedByReturnsNull() =>
        Assert.Null(ReplayOf("""
            internal sealed class BorrowCopyCommandIdempotencyDefinition : IIdempotencyDefinition<BorrowCopyCommand>
            {
                public IdempotencyDeclaration Idempotency => KeyedBy<BorrowCopyCommand>(static message => "copy-id") with { ReplayResult = true };
            }
            """));

    /// <summary>The dead pre-v8 Idempotent factory call returns null.</summary>
    /// <proves>litespec/packs/dotnet/application#bind-the-pipeline-to-the-pinned-litebus-apis</proves>
    [Fact(DisplayName = "The dead pre-v8 Idempotent factory call returns null")]
    public void DeadIdempotentCallReturnsNull() =>
        Assert.Null(ReplayOf("""
            internal sealed class BorrowCopyCommandIdempotencyDefinition : IIdempotencyDefinition<BorrowCopyCommand>
            {
                public IdempotencyDeclaration Idempotency => IdempotencyDeclaration.Idempotent(static message => "copy-id", replayResult: true);
            }
            """));

    /// <summary>A creation of the base declaration type returns null.</summary>
    /// <proves>litespec/packs/dotnet/application#bind-the-pipeline-to-the-pinned-litebus-apis</proves>
    [Fact(DisplayName = "A creation of the base declaration type returns null")]
    public void NewBaseDeclarationReturnsNull() =>
        Assert.Null(ReplayOf("""
            internal sealed class BorrowCopyCommandIdempotencyDefinition : IIdempotencyDefinition<BorrowCopyCommand>
            {
                public IdempotencyDeclaration Idempotency { get; } = new IdempotencyDeclaration(static message => "copy-id") { ReplayResult = true };
            }
            """));

    /// <summary>A ReplayResult on an unrelated declaration does not decide the keyed root.</summary>
    /// <proves>litespec/core/use-cases#state-what-a-replay-does</proves>
    [Fact(DisplayName = "A ReplayResult on an unrelated declaration does not decide the keyed root")]
    public void UnscopedReplayIsIgnored() =>
        Assert.False(ReplayOf("""
            internal sealed class BorrowCopyCommandIdempotencyDefinition : IIdempotencyDefinition<BorrowCopyCommand>
            {
                public object Other => new object() with { ReplayResult = true };
                public IdempotencyDeclaration Idempotency => IdempotencyDeclaration.KeyedBy<BorrowCopyCommand>(static message => "copy-id");
            }
            """));

    /// <summary>The first keyed declaration in source order decides.</summary>
    /// <proves>litespec/core/use-cases#state-what-a-replay-does</proves>
    [Fact(DisplayName = "The first keyed declaration in source order decides")]
    public void FirstKeyedDeclarationWins() =>
        Assert.False(ReplayOf("""
            internal sealed class BorrowCopyCommandIdempotencyDefinition : IIdempotencyDefinition<BorrowCopyCommand>
            {
                public IdempotencyDeclaration First => IdempotencyDeclaration.KeyedBy<BorrowCopyCommand>(static message => "copy-id") with { ReplayResult = false };
                public IdempotencyDeclaration Second => IdempotencyDeclaration.KeyedBy<BorrowCopyCommand>(static message => "copy-id") with { ReplayResult = true };
            }
            """));

    /// <summary>Of rejects a null root.</summary>
    /// <proves>litespec/core/use-cases#state-what-a-replay-does</proves>
    [Fact(DisplayName = "Of rejects a null root")]
    public void OfRejectsNullRoot() =>
        Assert.Throws<ArgumentNullException>(() => IdempotencyReplays.Of(null!));

    /// <summary>Reads the replay position of one definition source text.</summary>
    /// <param name="code">The definition file source text.</param>
    /// <returns>The replay position the declaration states.</returns>
    private static bool? ReplayOf(string code) =>
        IdempotencyReplays.Of(TestTrees.Parse(code).GetRoot(TestContext.Current.CancellationToken));
}
