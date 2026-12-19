using LiteBus.Messaging.Abstractions;
using System.Collections.Generic;
using __NAMESPACE__.Health.Application.UseCases.HealthChecks.RecordCheckIn.Inputs;
using __NAMESPACE__.Platform.Messaging;

namespace __NAMESPACE__.Health.Application.UseCases.HealthChecks.RecordCheckIn;

/// <summary>
/// Cross-field checks for recording a check-in: the note holds at most 500
/// characters. The required identifier and recorded moment stay in the
/// generated structural checks, and the unknown identifier stays in the
/// repository.
/// </summary>
/// <implements>use-case/health.record-check-in#validation</implements>
internal sealed partial class RecordCheckInCommandValidator
{
    /// <summary>The longest note the sample stores.</summary>
    private const int MaxNoteLength = 500;

    /// <summary>Appends the note length failure when the note is longer than the sample allows.</summary>
    /// <param name="command">The command under validation.</param>
    /// <param name="failures">The failure list to append to.</param>
    partial void ValidateCrossFieldRules(RecordCheckInCommand command, List<ValidationFailure> failures)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(failures);
        if (command.Note is { Length: > MaxNoteLength })
        {
            failures.Add(new ValidationFailure(
                "The note holds at most 500 characters.", nameof(command.Note), ValidationCodes.TooLong));
        }
    }
}
