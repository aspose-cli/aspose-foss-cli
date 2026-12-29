namespace Aspose.Foss.Cli.Core.Tests;

public class PositionsTests
{
    [Fact]
    public void VersionOf_isolates_orthogonal_lines()
    {
        object owner = new();
        Positions positions = Positions.Of(owner);

        int rowBefore = positions.VersionOf("row");
        Assert.Equal(0, rowBefore);
        Assert.Equal(0, positions.VersionOf("text 0 0"));

        positions.Changed("text 0 0", 0, "replaces text in");

        Assert.Equal(rowBefore, positions.VersionOf("row"));
        Assert.True(positions.VersionOf("text 0 0") > 0);
        positions.Check(rowBefore, "row", 0, "row");
    }

    [Fact]
    public void Changed_on_the_same_line_invalidates_indices_at_or_after_it_and_preserves_earlier_indices()
    {
        object owner = new();
        Positions positions = Positions.Of(owner);
        int version = positions.VersionOf("row");

        positions.Changed("row", 2, "deletes a row at or ahead of");

        positions.Check(version, "row", 0, "row");
        positions.Check(version, "row", 1, "row");

        Assert.Equal(ErrorCode.OPS_INVALID, Assert.Throws<CliError>(() => positions.Check(version, "row", 2, "row")).Code);
        Assert.Equal(ErrorCode.OPS_INVALID, Assert.Throws<CliError>(() => positions.Check(version, "row", 5, "row")).Code);
    }

    [Fact]
    public void VersionOf_after_a_change_skips_prior_same_line_changes_and_stays_unaffected_by_other_lines()
    {
        object owner = new();
        Positions positions = Positions.Of(owner);

        positions.Changed("row", 0, "deletes a row at or ahead of");
        int afterFirst = positions.VersionOf("row");

        positions.Changed("text 0 0", 0, "replaces text in");
        Assert.Equal(afterFirst, positions.VersionOf("row"));
        positions.Check(afterFirst, "row", 0, "row");

        positions.Changed("row", 1, "inserts a row at or ahead of");
        positions.Check(afterFirst, "row", 0, "row");
        Assert.Equal(ErrorCode.OPS_INVALID, Assert.Throws<CliError>(() => positions.Check(afterFirst, "row", 1, "row")).Code);
    }
}
