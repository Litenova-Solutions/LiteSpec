using LiteSpec.Cli.Skill;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Skill;

/// <summary>Tests for the skill file generator.</summary>
public sealed class SkillFilesTests
{
    /// <summary>Render returns every file of the copy with its forward-slash path and text.</summary>
    /// <proves>litespec/core/agent#keep-the-agent-protocol-current</proves>
    [Fact(DisplayName = "render returns every file of the copy with its forward-slash path and text")]
    public void RenderListsEveryFileWithItsText()
    {
        using var home = TestCli.Temp("skill-render");
        SkillFixture.FixtureTemplates(Path.Combine(home.Path, "templates"));

        var files = SkillFiles.Render(Path.Combine(home.Path, "templates"), "9.9.9");

        Assert.Equal(3, files.Count);
        Assert.Equal("SKILL.md", files[0].RelativePath);
        Assert.Equal("references/commands.md", files[1].RelativePath);
        Assert.Equal("references/report.md", files[2].RelativePath);
        Assert.Equal("# Fixture Commands\n", files[1].Text);
        Assert.Equal("# Fixture Report\n", files[2].Text);
    }

    /// <summary>Render stamps the project copy with the carried release.</summary>
    /// <proves>litespec/core/agent#keep-the-agent-protocol-current</proves>
    [Fact(DisplayName = "render stamps the project copy with the carried release")]
    public void RenderStampsTheProjectCopyWithTheRelease()
    {
        using var home = TestCli.Temp("skill-stamp");
        SkillFixture.FixtureTemplates(Path.Combine(home.Path, "templates"));

        var files = SkillFiles.Render(Path.Combine(home.Path, "templates"), "9.9.9");

        Assert.Equal(
            """
            ---
            name: litespec
            description: Fixture skill for the skill tests.
            metadata:
              generated-by: litespec
              litespec-release: 9.9.9
            ---

            # Fixture Skill
            """ + "\n",
            files[0].Text);
    }

    /// <summary>Render with no release removes the placeholder line, so the entry names no release.</summary>
    /// <proves>litespec/core/agent#keep-the-agent-protocol-current</proves>
    [Fact(DisplayName = "render with no release removes the placeholder line")]
    public void RenderWithNoReleaseRemovesThePlaceholderLine()
    {
        using var home = TestCli.Temp("skill-global");
        SkillFixture.FixtureTemplates(Path.Combine(home.Path, "templates"));

        var files = SkillFiles.Render(Path.Combine(home.Path, "templates"), release: null);

        Assert.Equal(
            """
            ---
            name: litespec
            description: Fixture skill for the skill tests.
            metadata:
              generated-by: litespec
            ---

            # Fixture Skill
            """ + "\n",
            files[0].Text);
    }

    /// <summary>Render refuses a release that holds no readable skill template.</summary>
    /// <proves>litespec/core/agent#keep-the-agent-protocol-current</proves>
    [Fact(DisplayName = "render refuses a release that holds no readable skill template")]
    public void RenderRefusesAMissingTemplate()
    {
        using var home = TestCli.Temp("skill-missing");
        SkillFixture.FixtureTemplates(Path.Combine(home.Path, "templates"));
        File.Delete(SkillFixture.Join(home.Path, "templates/skill/litespec/references/report.md"));

        var exception = Assert.Throws<IOException>(() => SkillFiles.Render(Path.Combine(home.Path, "templates"), "9.9.9"));

        Assert.Equal("The LiteSpec release holds no readable templates/skill/litespec/references/report.md.", exception.Message);
    }

    /// <summary>Render refuses an entry template with no placeholder line.</summary>
    /// <proves>litespec/core/agent#keep-the-agent-protocol-current</proves>
    [Fact(DisplayName = "render refuses an entry template with no placeholder line")]
    public void RenderRefusesAnEntryWithoutThePlaceholder()
    {
        using var home = TestCli.Temp("skill-placeholder");
        SkillFixture.FixtureTemplates(Path.Combine(home.Path, "templates"));
        File.WriteAllText(
            SkillFixture.Join(home.Path, "templates/skill/litespec/SKILL.md"),
            "---\nname: litespec\nmetadata:\n  generated-by: litespec\n---\n\n# Fixture Skill\n");

        var exception = Assert.Throws<IOException>(() => SkillFiles.Render(Path.Combine(home.Path, "templates"), "9.9.9"));

        Assert.Equal("The LiteSpec release holds no __LITESPEC_RELEASE_METADATA__ line in templates/skill/litespec/SKILL.md.", exception.Message);
    }

    /// <summary>The project folder is the one skill folder under the consumer root.</summary>
    /// <proves>litespec/core/agent#keep-the-agent-protocol-current</proves>
    [Fact(DisplayName = "the project folder is the skill folder under the consumer root")]
    public void ProjectFolderIsTheAgentsSkillFolder()
    {
        using var consumer = TestCli.Temp("skill-project");

        Assert.Equal(SkillFixture.Join(consumer.Path, ".agents/skills/litespec"), SkillFiles.ProjectFolder(consumer.Path));
    }

    /// <summary>A rendered copy carries the marker.</summary>
    /// <proves>litespec/core/agent#keep-the-agent-protocol-current</proves>
    [Fact(DisplayName = "a rendered copy carries the marker")]
    public void RenderedCopyCarriesTheMarker()
    {
        using var home = TestCli.Temp("skill-marker");
        using var consumer = TestCli.Temp("skill-marked");
        SkillFixture.FixtureTemplates(Path.Combine(home.Path, "templates"));
        var stamped = SkillFiles.Render(Path.Combine(home.Path, "templates"), "9.9.9");
        var unstamped = SkillFiles.Render(Path.Combine(home.Path, "templates"), release: null);
        var skill = Path.Combine(consumer.Path, "skill");
        Directory.CreateDirectory(skill);

        File.WriteAllText(Path.Combine(skill, "SKILL.md"), stamped[0].Text);
        Assert.True(SkillFiles.CarriesMarker(skill));

        File.WriteAllText(Path.Combine(skill, "SKILL.md"), unstamped[0].Text);
        Assert.True(SkillFiles.CarriesMarker(skill));
    }

    /// <summary>A skill this tool did not write carries no marker.</summary>
    /// <proves>litespec/core/agent#keep-the-agent-protocol-current</proves>
    [Fact(DisplayName = "a skill this tool did not write carries no marker")]
    public void ForeignSkillCarriesNoMarker()
    {
        using var consumer = TestCli.Temp("skill-foreign");
        var skill = Path.Combine(consumer.Path, "skill");
        Directory.CreateDirectory(skill);
        File.WriteAllText(Path.Combine(skill, "SKILL.md"), "---\nname: litespec\ndescription: Mine.\n---\n\n# Mine\n");

        Assert.False(SkillFiles.CarriesMarker(skill));
    }

    /// <summary>A folder with no entry file carries no marker.</summary>
    /// <proves>litespec/core/agent#keep-the-agent-protocol-current</proves>
    [Fact(DisplayName = "a folder with no entry file carries no marker")]
    public void MissingEntryCarriesNoMarker()
    {
        using var consumer = TestCli.Temp("skill-noentry");
        var skill = Path.Combine(consumer.Path, "skill");
        Directory.CreateDirectory(skill);

        Assert.False(SkillFiles.CarriesMarker(skill));
        Assert.False(SkillFiles.CarriesMarker(Path.Combine(consumer.Path, "absent")));
    }

    /// <summary>An entry file with no readable frontmatter carries no marker.</summary>
    /// <proves>litespec/core/agent#keep-the-agent-protocol-current</proves>
    [Fact(DisplayName = "an entry file with no readable frontmatter carries no marker")]
    public void UnreadableFrontmatterCarriesNoMarker()
    {
        using var consumer = TestCli.Temp("skill-frontmatter");
        var skill = Path.Combine(consumer.Path, "skill");
        Directory.CreateDirectory(skill);

        File.WriteAllText(Path.Combine(skill, "SKILL.md"), "# No Frontmatter\n");
        Assert.False(SkillFiles.CarriesMarker(skill));

        File.WriteAllText(Path.Combine(skill, "SKILL.md"), "---\nname: litespec\n");
        Assert.False(SkillFiles.CarriesMarker(skill));

        File.WriteAllText(Path.Combine(skill, "SKILL.md"), "---\nmetadata: [unclosed\n---\n\n# Broken\n");
        Assert.False(SkillFiles.CarriesMarker(skill));
    }

}
