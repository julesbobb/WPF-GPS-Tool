using GpsTool.Core;

namespace GpsTool.Tests;

public class SkyPlotTests
{
    [Theory]
    [InlineData(0, 0, 0, -1)]
    [InlineData(90, 0, 1, 0)]
    [InlineData(180, 0, 0, 1)]
    [InlineData(270, 0, -1, 0)]
    [InlineData(123, 90, 0, 0)]
    public void MapsCompassPointsToScreenOrientation(int az, int el, double x, double y)
    {
        var p = SkyPlot.ToUnitCircle(az, el);

        Assert.Equal(x, p.X, 6);
        Assert.Equal(y, p.Y, 6);
    }

    [Fact]
    public void ElevationHalfwayIsHalfRadius()
    {
        var p = SkyPlot.ToUnitCircle(90, 45);

        Assert.Equal(0.5, p.X, 6);
    }
}
