using Shouldly;
using Xunit;

namespace Maakom.UnitTests;

/// <summary>Deployment switches of <see cref="MaakomOptions"/> used by an internet-facing evaluation (docs/evaluation/PUBLIC_DEPLOYMENT.md).</summary>
public class DeploymentOptionsTests
{
    [Theory]
    [InlineData(true, true, "shown")]
    [InlineData(true, false, null)]
    [InlineData(false, true, null)]
    [InlineData(false, false, null)]
    public void Public_pages_show_the_demo_credential_only_in_demo_mode_and_only_when_allowed(bool demoMode, bool show, string? expected)
    {
        var options = new MaakomOptions { DemoMode = demoMode, ShowDemoPassword = show };
        options.VisibleDemoCredential("shown").ShouldBe(expected);
    }

    [Fact]
    public void The_local_demonstration_shows_the_demo_credential_by_default()
    {
        new MaakomOptions { DemoMode = true }.VisibleDemoCredential("shown").ShouldBe("shown");
    }
}
