using GpsTool.Core.Nmea;

namespace GpsTool.Tests;

internal static class NmeaTestData
{
    public static string WithChecksum(string body) => $"${body}*{NmeaSentence.ComputeChecksum(body):X2}";

    public static readonly string Rmc = WithChecksum("GPRMC,123519.50,A,4807.038,N,01131.000,E,022.4,084.4,230394,003.1,W");
    public static readonly string Gga = WithChecksum("GPGGA,123519,4807.038,N,01131.000,E,1,08,0.9,545.4,M,46.9,M,,");
    public static readonly string Gsa = WithChecksum("GPGSA,A,3,04,05,,09,12,,,24,,,,,2.5,1.3,2.1");
    public static readonly string Gsv1 = WithChecksum("GPGSV,2,1,08,01,40,083,46,02,17,308,41,12,07,344,39,14,22,228,45");
    public static readonly string Gsv2 = WithChecksum("GPGSV,2,2,08,15,12,044,20,20,50,100,,22,30,200,31,24,60,300,10");
}
