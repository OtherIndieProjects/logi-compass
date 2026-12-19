namespace AAALogistics.Integration.Tests;

internal static class DatabaseAvailability
{
    public static bool RequireOrUnavailable(Exception exception)
    {
        if (string.Equals(
                Environment.GetEnvironmentVariable("AAA_REQUIRE_DB"),
                "1",
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "AAA_REQUIRE_DB=1 y PostgreSQL no está disponible.",
                exception);
        }

        return false;
    }

    public static void SkipIfUnavailable(bool databaseAvailable)
    {
        if (!databaseAvailable)
        {
            // xUnit 2.9 has no Assert.Skip. SkippableFact records this as skipped.
            Skip.If(true, "Postgres unavailable");
        }
    }
}
