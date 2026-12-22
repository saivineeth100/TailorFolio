using TailorFolio.Public.Controllers;

namespace TailorFolio.Public.UnitTests.Controllers;

public sealed class HealthControllerTests
{
    [Fact]
    public void LivenessReturnsNoContentStatus() => Assert.Equal(204, new HealthController().Live().StatusCode);
}
