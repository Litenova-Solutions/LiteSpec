namespace LiteBus.Commands.Recurring;

/// <summary>
/// Marks a recurring registration whose passes run as one instance: a pass that
/// finds the work already done applies nothing again, so the job outcome is the
/// same whether the marking pass ran once or twice. The generated registration
/// carries the mark beside its schedule; the attribute itself carries no timing.
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class SingleInstancePassAttribute : Attribute;
