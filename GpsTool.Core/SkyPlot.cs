namespace GpsTool.Core;

public static class SkyPlot
{
    /// <summary>
    /// Maps azimuth (0° = north, clockwise) and elevation (90° = overhead) to a point in the unit
    /// circle with +X east and +Y south (screen orientation), so the zenith is the origin and the horizon the rim.
    /// </summary>
    public static (double X, double Y) ToUnitCircle(int azimuthDegrees, int elevationDegrees)
    {
        var radius = (90 - Math.Clamp(elevationDegrees, 0, 90)) / 90.0;
        var az = azimuthDegrees * Math.PI / 180.0;
        return (radius * Math.Sin(az), -radius * Math.Cos(az));
    }
}
