using System;
using System.Diagnostics;
using System.IO;

namespace SdCliAvaloniaAmd;

public static class DesktopService
{
    public static void OpenPath(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            return;
        }

        if (OperatingSystem.IsMacOS())
        {
            var open = new ProcessStartInfo("open") { UseShellExecute = false };
            open.ArgumentList.Add(path);
            Process.Start(open);
            return;
        }

        var xdg = new ProcessStartInfo("xdg-open")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        xdg.ArgumentList.Add(path);
        Process.Start(xdg);
    }
}
