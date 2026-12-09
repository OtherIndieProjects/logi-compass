namespace AAALogistics.E2E.Tests;

/// <summary>
/// Smoke de presencia documental de producto (guías públicas / plan).
/// NO valida comportamiento runtime: eso vive en Domain/Integration.
/// </summary>
public sealed class FullAbcSmokeTests
{
    [Fact]
    public void Product_Core_Docs_Present()
    {
        Assert.True(File.Exists(RepoPath("docs", "es", "PLAN.md")));
        Assert.True(File.Exists(RepoPath("docs", "es", "arquitectura.md")));
        Assert.True(File.Exists(RepoPath("docs", "es", "requisitos.md")));
        Assert.True(File.Exists(RepoPath("docs", "es", "Guia-Logi-Compass.md")));
        Assert.True(File.Exists(RepoPath("docs", "es", "api-guia.md")));
    }

    [Fact]
    public void Product_Ops_Guides_Present()
    {
        Assert.True(File.Exists(RepoPath("docs", "es", "runbooks", "ha-postgres.md")));
        Assert.True(File.Exists(RepoPath("docs", "es", "guias", "31-wcag-portal.md")));
        Assert.True(File.Exists(RepoPath("docs", "es", "guias", "12-integraciones-sap.md")));
        var ha = File.ReadAllText(RepoPath("docs", "es", "runbooks", "ha-postgres.md"));
        Assert.Contains("AAA_DISABLE_INSTANCE_LOCK", ha, StringComparison.Ordinal);
        Assert.DoesNotContain("AAA_DISABLE_SINGLE_INSTANCE_LOCK", ha, StringComparison.Ordinal);
    }

    [Fact]
    public void Requirements_Catalog_Markers_Present()
    {
        var catalog = File.ReadAllText(RepoPath("docs", "es", "requisitos.md"));
        Assert.Contains("RF-FAC-010", catalog, StringComparison.Ordinal);
        Assert.Contains("| Parcial |", catalog, StringComparison.Ordinal);
        Assert.Contains("RF-OPS-002", catalog, StringComparison.Ordinal);
        Assert.Contains("RF-REG-010", catalog, StringComparison.Ordinal);
    }

    private static string RepoPath(params string[] segments)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null
            && !File.Exists(Path.Combine(dir.FullName, "AAALogistics.slnx"))
            && !File.Exists(Path.Combine(dir.FullName, "AAALogistics.sln")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return Path.Combine([dir!.FullName, .. segments]);
    }
}
