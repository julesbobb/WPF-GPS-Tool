# WPF-GPS-Tool
A WPF application to read a GPS USB dongle.

The solution contains the original VB.NET app plus a modern .NET 10 C# rewrite.

| Project | Description |
| --- | --- |
| `WPF GPS Tool` | Original VB.NET WPF application |
| `GpsTool.Core` | Cross-platform library: NMEA parser, state tracker, session checks, serial reader/scanner, GPS simulator |
| `GpsTool.Wpf` | .NET 10 WPF app (MVVM) |
| `GpsTool.Tests` | xunit tests for `GpsTool.Core` |

## Features (C# app)
- Connect to a serial port at a chosen baud rate, or **Scan** all ports and common baud rates for NMEA traffic.
- Live readings: latitude/longitude, local time, fix status and mode, satellites in view/in use/tracked, and satellites with required signal strength (SNR ≥ 30).
- **Satellite signal bars** and a **sky plot** (azimuth/elevation); satellites used in the fix are drawn solid.
- **Mock Test** button: plays a simulated signal that acquires a fix gradually, with moving satellites and fluctuating signal, to preview the display without hardware.
- **Dark mode** toggle (defaults to the Windows app theme).
- Raw NMEA log.

## Requirements
- .NET 10 SDK
- Windows to run `GpsTool.Wpf` (it can be built on other platforms via `EnableWindowsTargeting`). `GpsTool.Core` and the tests run anywhere.

## Build and test
```
dotnet build "WPF GPS Tool.sln"
dotnet test GpsTool.Tests
dotnet run --project GpsTool.Wpf
```
The original VB project requires Visual Studio on Windows.
