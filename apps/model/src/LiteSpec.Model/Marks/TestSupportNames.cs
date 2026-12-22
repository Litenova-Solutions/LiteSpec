using System;

namespace LiteSpec.Model;

/// <summary>
///     The names that mark test support plumbing: a type in a <c>Support/</c> folder or named
///     with a test-support suffix is test infrastructure, never a production kind. The kind
///     reader, the mark checks, and the test analyzers share this one reading so they agree
///     on which types are exempt.
/// </summary>
/// <follows>litespec/core/system#point-code-and-tests-up-to-records</follows>
public static class TestSupportNames
{
    /// <summary>The type-name suffixes of test support plumbing.</summary>
    private static readonly string[] ExemptSuffixes =
    [
        "Steps",
        "Fixture",
        "Harness",
        "WorldBuilder",
        "Factory",
        "PlumbingTests",
        "ParityTests",
        "ConcurrencyTests",
        "AuditAppendOnlyTriggerTests",
    ];

    /// <summary>Whether the file path holds a <c>Support</c> folder segment.</summary>
    /// <param name="filePath">The file path to read, or null when the tree has none.</param>
    /// <returns>True when a whole path segment is <c>Support</c>, compared case-insensitively.</returns>
    public static bool IsSupportPath(string? filePath)
    {
        if (string.IsNullOrEmpty(filePath))
        {
            return false;
        }

        foreach (var segment in filePath!.Replace('\\', '/').Split('/'))
        {
            if (string.Equals(segment, "Support", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the type name ends in a test-support suffix.</summary>
    /// <param name="typeName">The simple type name.</param>
    /// <returns>True when the name ends in one of the test-support suffixes.</returns>
    public static bool IsExemptTestTypeName(string typeName)
    {
        if (string.IsNullOrEmpty(typeName))
        {
            return false;
        }

        foreach (var suffix in ExemptSuffixes)
        {
            if (typeName.EndsWith(suffix, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the type is test support plumbing, by its path or its name.</summary>
    /// <param name="filePath">The file path holding the type, or null when unknown.</param>
    /// <param name="typeName">The simple type name.</param>
    /// <returns>True when either reading marks the type as test support.</returns>
    public static bool IsExemptTestSupport(string? filePath, string typeName) =>
        IsSupportPath(filePath) || IsExemptTestTypeName(typeName);
}
