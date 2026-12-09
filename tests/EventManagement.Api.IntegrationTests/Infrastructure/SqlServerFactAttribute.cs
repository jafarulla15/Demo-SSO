namespace EventManagement.Api.IntegrationTests.Infrastructure;

/// <summary>
/// A [Fact] that runs only when <c>EVENTMGMT_TEST_SQL</c> is set to a SQL Server connection string
/// (without Database=). Otherwise the test is reported as skipped, not passed.
/// </summary>
public sealed class SqlServerFactAttribute : FactAttribute
{
    public const string EnvironmentVariable = "EVENTMGMT_TEST_SQL";

    public SqlServerFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(EnvironmentVariable)))
        {
            Skip = $"Set {EnvironmentVariable} to a SQL Server connection string to run integration tests.";
        }
    }
}
