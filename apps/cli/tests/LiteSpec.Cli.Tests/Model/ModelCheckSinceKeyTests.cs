using System.Diagnostics;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model;

/// <summary>Proves the since key of a finding depends on its code, message, and subject.</summary>
public sealed class ModelCheckSinceKeyTests
{
    /// <summary>Findings that differ only by path and line share one since key.</summary>
    /// <proves>litespec/core/release#check-intent-and-behavior-changes-with-the-book</proves>
    [Fact]
    public void SinceKeyIgnoresPathAndLine()
    {
        var before = new Finding("write-undeclared", "Use case 'use-case/lending.borrow-copy' takes repository 'ILoanStore', whose aggregate is outside its changes and reads.", "/base/file.cs", 12, "use-case/lending.borrow-copy");
        var after = new Finding("write-undeclared", "Use case 'use-case/lending.borrow-copy' takes repository 'ILoanStore', whose aggregate is outside its changes and reads.", "/head/file.cs", 40, "use-case/lending.borrow-copy");

        Assert.Equal(ModelCommand.SinceKey(before), ModelCommand.SinceKey(after));
    }

    /// <summary>Findings with different messages hold different since keys.</summary>
    /// <proves>litespec/core/release#check-intent-and-behavior-changes-with-the-book</proves>
    [Fact]
    public void SinceKeyDiffersByMessage()
    {
        var one = new Finding("write-undeclared", "Use case 'use-case/lending.borrow-copy' takes repository 'ILoanStore', whose aggregate is outside its changes and reads.", "/head/file.cs", 12, "use-case/lending.borrow-copy");
        var other = new Finding("write-undeclared", "Use case 'use-case/lending.borrow-copy' takes repository 'ICopyStore', whose aggregate is outside its changes and reads.", "/head/file.cs", 12, "use-case/lending.borrow-copy");

        Assert.NotEqual(ModelCommand.SinceKey(one), ModelCommand.SinceKey(other));
    }

    /// <summary>Findings with no subject share one since key when their code and message match.</summary>
    /// <proves>litespec/core/release#check-intent-and-behavior-changes-with-the-book</proves>
    [Fact]
    public void SinceKeyMatchesNullSubjects()
    {
        var before = new Finding("reader-missing", "Stack root 'modules' resolves nowhere.", "/base/project.yaml", 1, null);
        var after = new Finding("reader-missing", "Stack root 'modules' resolves nowhere.", "/head/project.yaml", 1, null);

        Assert.Equal(ModelCommand.SinceKey(before), ModelCommand.SinceKey(after));
    }
}
