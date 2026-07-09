using System.Diagnostics;
using System.Net.Http;
using System.Runtime.InteropServices;

namespace Salryn.Launcher;

/// <summary>
/// Product entry for Start Menu: ensure local host is up, open browser to loopback shell.
/// Production launch only (no development flag). Does not open Remote POS. Does not bind LAN or change firewall.
/// </summary>
internal static class Program
{
    private const string HostUrl = "http://127.0.0.1:5299/";
    private const string HealthUrl = "http://127.0.0.1:5299/health";
    private const string ApiExeName = "Salryn.Api.Local.exe";
    private const int WaitTimeoutMs = 25_000;
    private const int PollIntervalMs = 400;

    private const uint MbOk = 0x00000000;
    private const uint MbIconError = 0x00000010;

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);

    [STAThread]
    private static int Main()
    {
        try
        {
            string installDir = AppContext.BaseDirectory.TrimEnd(
                Path.DirectorySeparatorChar,
                Path.AltDirectorySeparatorChar);
            string apiExePath = Path.Combine(installDir, ApiExeName);

            if (!File.Exists(apiExePath))
            {
                ShowError(
                    "Salryn could not start because required files are missing.\n\n" +
                    $"Expected:\n{apiExePath}\n\n" +
                    "Reinstall Salryn from the official GitHub Release MSI.");
                return 1;
            }

            if (!IsHostHealthy())
            {
                if (!StartApiHost(apiExePath, installDir, out string? startError))
                {
                    ShowError(
                        "Salryn could not start the local host.\n\n" +
                        (startError ?? "Unknown start error.") +
                        "\n\nLikely causes:\n" +
                        "• .NET 10 runtime is not installed\n" +
                        "• Antivirus blocked Salryn.Api.Local.exe\n" +
                        "• Install files are incomplete\n\n" +
                        "Install the .NET 10 Desktop/ASP.NET runtime if needed, then try again.");
                    return 2;
                }

                if (!WaitForHostHealthy())
                {
                    ShowError(
                        "Salryn started the local host process, but it did not become ready in time.\n\n" +
                        $"Waiting for: {HealthUrl}\n\n" +
                        "Likely causes:\n" +
                        "• Port 5299 is already in use by another app\n" +
                        "• .NET 10 runtime is missing or incomplete\n" +
                        "• ProgramData\\Salryn is not writable (run once as admin only if folder ACLs are wrong)\n" +
                        "• Antivirus blocked startup\n" +
                        "• App files or web dist are missing\n\n" +
                        "Close other apps using port 5299, confirm .NET 10 is installed, then try again.");
                    return 3;
                }
            }

            if (!OpenBrowser(HostUrl))
            {
                ShowError(
                    "Salryn is running, but the browser could not be opened automatically.\n\n" +
                    $"Open this address manually:\n{HostUrl}");
                return 4;
            }

            return 0;
        }
        catch (Exception ex)
        {
            ShowError(
                "Salryn launcher failed unexpectedly.\n\n" +
                ex.Message +
                "\n\nLikely causes:\n" +
                "• .NET 10 runtime missing\n" +
                "• Port already in use\n" +
                "• Files missing or blocked\n" +
                "• Antivirus interference");
            return 10;
        }
    }

    private static bool IsHostHealthy()
    {
        try
        {
            using var client = CreateHttpClient();
            using HttpResponseMessage response = client.GetAsync(HealthUrl).GetAwaiter().GetResult();
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    private static bool WaitForHostHealthy()
    {
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < WaitTimeoutMs)
        {
            if (IsHostHealthy())
            {
                return true;
            }

            Thread.Sleep(PollIntervalMs);
        }

        return IsHostHealthy();
    }

    private static bool StartApiHost(string apiExePath, string workingDirectory, out string? error)
    {
        error = null;
        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = apiExePath,
                WorkingDirectory = workingDirectory,
                UseShellExecute = false,
                CreateNoWindow = true,
                // Production only — never pass development flag.
                Arguments = string.Empty
            };

            Process? process = Process.Start(startInfo);
            if (process is null)
            {
                error = "Process.Start returned null.";
                return false;
            }

            // Leave any already-running host alone; if this process exits immediately, health wait surfaces it.
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private static bool OpenBrowser(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true
            });
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static HttpClient CreateHttpClient()
    {
        return new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(2)
        };
    }

    private static void ShowError(string message)
    {
        MessageBoxW(IntPtr.Zero, message, "Salryn", MbOk | MbIconError);
    }
}
