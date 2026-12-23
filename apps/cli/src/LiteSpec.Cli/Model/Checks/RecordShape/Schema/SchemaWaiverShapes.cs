using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using static LiteSpec.Cli.Model.Checks.FindingText;
using static LiteSpec.Cli.Model.Checks.ProseText;

namespace LiteSpec.Cli.Model.Checks.RecordShape.Schema;

/// <summary>The schema waiver shapes: every waiver states its kind and the records or paths it covers, a gap waiver states its created and expiry dates, exit and closing records while a lasting waiver holds its consequences and no gap field.</summary>
/// <follows>litespec/core/waivers#record-accepted-gaps-as-waivers</follows>
/// <follows>litespec/core/waivers#state-the-kind-of-every-waiver</follows>
/// <follows>litespec/core/waivers#name-the-records-that-close-a-gap</follows>
internal static class SchemaWaiverShapes
{
    /// <summary>The waiver field naming the records whose change closes the gap.</summary>
    const string WaiverClosedBy = "closedBy";

    /// <summary>Reports a waiver naming neither the records nor the paths it covers.</summary>
    /// <param name="record">The waiver record whose appliesTo and paths fields are judged.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void CheckWaiverScope(Record record, List<Finding> findings)
    {
        if (record.Ids(RecordFields.AppliesTo).Count == 0 && record.Ids(RecordFields.Paths).Count == 0)
        {
            findings.Add(new Finding("record-invalid", $"Waiver '{record.Id}' names neither appliesTo nor paths.", record.File, record.Line, SubjectOf(record)));
        }
    }

    /// <summary>
    ///     Reports a waiver stating a kind other than gap or lasting; a stated
    ///     <c>created</c> date that is no ISO date (<c>YYYY-MM-DD</c>); a gap waiver stating no
    ///     created date, expiry date, exit or closing records; and a lasting waiver missing its
    ///     consequences or holding a gap field. A created date is accepted on every waiver.
    /// </summary>
    /// <param name="record">The waiver record whose kind fields are judged.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void CheckWaiverKind(Record record, List<Finding> findings)
    {
        if (record.Field(RecordFields.Created) is { } created && !IsoDate(created, out _))
        {
            findings.Add(new Finding("record-invalid", $"Waiver '{record.Id}' states created '{created}', which is not an ISO date (YYYY-MM-DD).", record.File, record.Line, SubjectOf(record)));
        }

        var kind = record.Field(RecordFields.Kind)?.Trim();

        if (kind == "gap")
        {
            SchemaFieldRules.RequireDate(record, RecordFields.ExpiresOn, findings);
            SchemaFieldRules.RequireString(record, RecordFields.ExitWhen, findings);
            SchemaFieldRules.RequireIds(record, WaiverClosedBy, 1, findings);

            if (record.Field(RecordFields.Created) is null)
            {
                findings.Add(new Finding("record-invalid", $"Waiver '{record.Id}' is a gap waiver and has no created; state the created date (YYYY-MM-DD).", record.File, record.Line, SubjectOf(record)));
            }
        }
        else if (kind == "lasting")
        {
            SchemaFieldRules.RequireString(record, RecordFields.Consequences, findings);

            foreach (var field in new[] { RecordFields.ExpiresOn, RecordFields.ExitWhen, WaiverClosedBy })
            {
                if (record.Has(field))
                {
                    findings.Add(new Finding("record-invalid", $"Waiver '{record.Id}' is lasting and holds {field}.", record.File, record.Line, SubjectOf(record)));
                }
            }
        }
        else if (kind is not null)
        {
            // A missing kind is no duplicate report here: the shared required-field rules
            // already report a waiver with no kind. A stated kind outside the closed pair
            // passes that presence check, so it is refused here.
            findings.Add(new Finding("record-invalid", $"Waiver '{record.Id}' states kind '{kind}', which is no kind a waiver states; state kind gap or lasting.", record.File, record.Line, SubjectOf(record)));
        }
    }
}
