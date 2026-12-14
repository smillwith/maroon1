namespace Maroon1.Persistence.Tests;

public class SqlScriptBatchSplitterTests
{
    [Fact]
    public void Split_without_go_returns_single_batch()
    {
        const string script = """
            CREATE TABLE dbo.Example (Id int NOT NULL);
            """;

        var batches = SqlScriptBatchSplitter.Split(script);

        Assert.Single(batches);
        Assert.Contains("CREATE TABLE dbo.Example", batches[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Split_on_go_lines_returns_multiple_batches()
    {
        const string script = """
            CREATE TABLE dbo.A (Id int NOT NULL);
            GO
            CREATE TABLE dbo.B (Id int NOT NULL);
            GO
            """;

        var batches = SqlScriptBatchSplitter.Split(script);

        Assert.Equal(2, batches.Count);
        Assert.Contains("dbo.A", batches[0], StringComparison.Ordinal);
        Assert.Contains("dbo.B", batches[1], StringComparison.Ordinal);
    }

    [Fact]
    public void Split_ignores_go_case_and_trailing_comment()
    {
        const string script = """
            SELECT 1;
            go -- next batch
            SELECT 2;
            """;

        var batches = SqlScriptBatchSplitter.Split(script);

        Assert.Equal(2, batches.Count);
        Assert.Equal("SELECT 1;", batches[0]);
        Assert.Equal("SELECT 2;", batches[1]);
    }

    [Fact]
    public void Split_does_not_treat_go_inside_a_line_as_separator()
    {
        const string script = "SELECT 'GO' AS Token;";

        var batches = SqlScriptBatchSplitter.Split(script);

        Assert.Single(batches);
        Assert.Equal(script, batches[0]);
    }
}
