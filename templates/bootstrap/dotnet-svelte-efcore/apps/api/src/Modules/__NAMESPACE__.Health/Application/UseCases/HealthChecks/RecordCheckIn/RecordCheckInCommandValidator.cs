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
internal sealed partial class RecordCheckInCommandValidator
{
    /// <summary>The longest note the sample stores.</summary>
    private const int MaxNoteLength = 500;

    /// <summary>Appends the note length failure when the note is longer than the sample allows.</summary>
    /// <param name="message">The command under validation.</param>
    /// <param name="failures">The failure list to append to.</param>
    partial void ValidateCrossFieldRules(RecordCheckInCommand message, List<ValidationFailure> failures)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(failures);
        if (message.Note is { Length: > MaxNoteLength })
        {
            failures.Add(new ValidationFailure(
                "The note holds at most 500 characters.", nameof(message.Note), ValidationCodes.TooLong));
        }
    }
}
