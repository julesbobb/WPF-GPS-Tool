namespace GpsTool.Core;

/// <summary>The condition a run of the tool waits for before reporting success.</summary>
public enum GpsCheck
{
    /// <summary>Any valid NMEA traffic.</summary>
    DetectGps,

    /// <summary>A 3D fix.</summary>
    Fix3D,

    /// <summary>At least <see cref="GpsCheckEvaluator.RequiredStrongSatellites"/> satellites with adequate SNR.</summary>
    SignalStrength,
}

/// <summary>Exit codes compatible with the original tool.</summary>
public enum ExitCode
{
    UserEnded = 0,
    NoGps = 1,
    GpsDetected = 4,
    SignalStrengthOk = 5,
    FixOk = 8,
}

public static class GpsCheckEvaluator
{
    public const int RequiredStrongSatellites = 4;

    public static bool IsSatisfied(GpsCheck check, GpsSnapshot s) => check switch
    {
        GpsCheck.DetectGps => true,
        GpsCheck.Fix3D => s.FixMode == Nmea.FixMode.Fix3D,
        GpsCheck.SignalStrength => s.SatellitesWithRequiredStrength >= RequiredStrongSatellites,
        _ => false,
    };

    public static ExitCode SuccessCode(GpsCheck check) => check switch
    {
        GpsCheck.Fix3D => ExitCode.FixOk,
        GpsCheck.SignalStrength => ExitCode.SignalStrengthOk,
        _ => ExitCode.GpsDetected,
    };
}
