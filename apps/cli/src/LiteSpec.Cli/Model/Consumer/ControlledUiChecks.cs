using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Ui;
using LiteSpec.Model;

namespace LiteSpec.Cli.Model.Consumer;

/// <summary>
///     The controlled UI delegation of the consumer validator: the UI validator's
///     findings carried into this run's own list.
/// </summary>
/// <follows>litespec/packs/svelte/ui-package#compose-each-route-from-the-frame-and-named-ui-registry-items</follows>
/// <follows>litespec/packs/svelte/ui-package#install-upstream-primitives-inline-from-the-registry</follows>
static class ControlledUiChecks
{
    /// <summary>
    ///     Carries the controlled UI validator's findings into this run's own list, so a caller
    ///     reading the structured output has no separate block to look at.
    /// </summary>
    /// <param name="run">The state of the run.</param>
    public static void CheckControlledUi(ConsumerRun run) => Finish(run, Start(run));

    /// <summary>
    ///     Starts the controlled UI validation when the project declares a controlled frontend
    ///     or a shared UI package, and returns its findings to be merged by <see cref="Finish"/>.
    ///     The validation reads only the consumer root, so it runs beside the page checks; the
    ///     caller merges the findings afterwards, keeping their place at the end of the list.
    /// </summary>
    /// <param name="run">The state of the run.</param>
    /// <returns>The running validation, or an already completed empty result when neither applies.</returns>
    public static Task<List<Finding>> Start(ConsumerRun run)
    {
        // A controlled-web consumer opts into the deterministic UI validator through its
        // frontend platform declaration or UI block.
        if (run.ControlledFrontends.Count == 0 && !JsonValues.IsTruthy(run.UiPackage))
        {
            return Task.FromResult(new List<Finding>());
        }

        var root = run.Root;
        return Task.Run(() => Validate(root));
    }

    /// <summary>
    ///     Waits for a validation started by <see cref="Start"/> and records its findings in
    ///     validation order. A failure of the validation itself rethrows unchanged.
    /// </summary>
    /// <param name="run">The state of the run.</param>
    /// <param name="controlledUi">The running validation.</param>
    public static void Finish(ConsumerRun run, Task<List<Finding>> controlledUi)
    {
        foreach (var finding in controlledUi.GetAwaiter().GetResult())
        {
            run.Err(finding);
        }
    }

    /// <summary>
    ///     Runs the UI validator at one consumer root and prefixes each problem it reports.
    /// </summary>
    /// <param name="root">The consumer root to validate.</param>
    /// <returns>The findings, in the order the validator reported them.</returns>
    static List<Finding> Validate(string root)
    {
        var report = UiValidator.Validate(root);
        var findings = new List<Finding>(report.Problems.Count + 1);

        foreach (var problem in report.Problems)
        {
            findings.Add(problem with { Message = $"controlled UI: {problem.Message}" });
        }

        if (report.ExitCode != 0 && report.Problems.Count == 0)
        {
            findings.Add(new Finding(
                "frontend-invalid",
                $"controlled UI validation failed with exit code {report.ExitCode}",
                ConsumerRoot.ProjectFile(root),
                1,
                null));
        }

        return findings;
    }
}
