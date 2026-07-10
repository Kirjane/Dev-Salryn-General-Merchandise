using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

namespace Salryn.Tests;

/// <summary>
/// M6-RC1: filesystem-level installer artifact validation.
/// Does not run MSI install, does not write Program Files, does not touch user production DB.
/// </summary>
public static class RmoBirTradM6Rc1InstallerValidationRuntimeChecks
{
    public const string InstallerReferenceSha = "6b9c46676390b8a86a989eca600cb02e406ce865";

    public static void Run()
    {
        string root = FindRoot();
        RequireTrue(
            File.Exists(Path.Combine(root, "00-HANDOFF", "RMO_BIR_TRAD_M6_RC1_INSTALLER_VALIDATION_STUDY.md")),
            "M6-RC1 study required.");
        string coreSmoke = File.ReadAllText(Path.Combine(root, "tools", "Salryn.Tools.CoreSmoke", "Program.cs"));
        RequireContains(coreSmoke, "rmo-bir-trad-installer-validation-runtime", "Runtime gate required.");
        RequireContains(coreSmoke, "RmoBirTradM6Rc1InstallerValidationRuntimeChecks.Run()", "Runtime checks wired.");

        // Protected installer ref must still resolve in this clone.
        RequireTrue(GitRefResolves(root, InstallerReferenceSha), "Installer reference SHA must resolve.");

        string msiDir = Path.Combine(root, "artifacts", "installer", "msi");
        string launcherDir = Path.Combine(root, "artifacts", "installer", "launcher-publish");
        RequireTrue(Directory.Exists(Path.Combine(root, "artifacts", "installer")), "artifacts/installer required.");

        string? msi = Directory.Exists(msiDir)
            ? Directory.GetFiles(msiDir, "*.msi").OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault()
            : null;
        RequireTrue(msi is not null && File.Exists(msi), "MSI artifact required under artifacts/installer/msi.");
        long msiSize = new FileInfo(msi!).Length;
        RequireTrue(msiSize > 1_000_000, "MSI size must be substantial (not a stub).");

        string? hashFile = Directory.GetFiles(msiDir!, "*.sha256.txt").FirstOrDefault()
            ?? (File.Exists(msi + ".sha256.txt") ? msi + ".sha256.txt" : null);
        RequireTrue(hashFile is not null && File.Exists(hashFile), "MSI SHA256 sidecar required.");
        string expected = ParseSha256(File.ReadAllText(hashFile!));
        string actual = ComputeSha256Hex(msi!);
        RequireTrue(string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase),
            "MSI SHA256 mismatch. expected=" + expected + " actual=" + actual);

        RequireTrue(Directory.Exists(launcherDir), "launcher-publish directory required.");
        string launcherExe = Path.Combine(launcherDir, "Salryn.Launcher.exe");
        RequireTrue(File.Exists(launcherExe), "Salryn.Launcher.exe required in launcher-publish.");
        RequireTrue(new FileInfo(launcherExe).Length > 10_000, "Launcher exe size check.");

        // Activation still OFF.
        string activation = File.ReadAllText(Path.Combine(root, "src", "Salryn.Core", "Services", "ProductionOfficialPostingActivation.cs"));
        RequireFalse(activation.Contains("IsEnabled = true", StringComparison.Ordinal), "Activation must remain off by default.");

        // Explicit honesty markers for the report contract.
        Console.WriteLine("[TRAD-M6-RC1] MSI=" + Path.GetFileName(msi) + " size=" + msiSize + " sha256=ok");
        Console.WriteLine("[TRAD-M6-RC1] InstallerRef=" + InstallerReferenceSha + " resolvable=true");
        Console.WriteLine("[TRAD-M6-RC1] PhysicalInstall=NOT_EXECUTED");
        Console.WriteLine("[TRAD-M6-RC1] ProgramFilesWrite=NOT_EXECUTED");
        Console.WriteLine("[TRAD-M6-RC1] UserProductionDbTouch=NOT_EXECUTED");
        Console.WriteLine("[TRAD-M6-RC1] UpgradeUninstall=NOT_EXECUTED");
        Console.WriteLine("[TRAD-M6-RC1] Installer branch edits=NONE");
        Console.WriteLine("[TRAD-M6-RC1] Installer validation runtime checks passed (artifact integrity only).");
    }

    private static string ParseSha256(string text)
    {
        foreach (string line in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            if (line.StartsWith("SHA256=", StringComparison.OrdinalIgnoreCase))
            {
                return line["SHA256=".Length..].Trim();
            }
        }

        // bare hash
        string trimmed = text.Trim();
        if (trimmed.Length == 64)
        {
            return trimmed;
        }

        throw new InvalidOperationException("Could not parse SHA256 from sidecar.");
    }

    private static string ComputeSha256Hex(string path)
    {
        using FileStream stream = File.OpenRead(path);
        byte[] hash = SHA256.HashData(stream);
        return Convert.ToHexString(hash);
    }

    private static bool GitRefResolves(string root, string sha)
    {
        ProcessStartInfo psi = new()
        {
            FileName = "git",
            Arguments = "rev-parse --verify " + sha,
            WorkingDirectory = root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        using Process p = Process.Start(psi) ?? throw new InvalidOperationException("git failed to start");
        string output = p.StandardOutput.ReadToEnd().Trim();
        p.WaitForExit(30_000);
        return p.ExitCode == 0 && output.StartsWith(sha, StringComparison.OrdinalIgnoreCase);
    }

    private static string FindRoot()
    {
        DirectoryInfo? d = new(Directory.GetCurrentDirectory());
        while (d is not null)
        {
            if (File.Exists(Path.Combine(d.FullName, "Salryn.sln")))
            {
                return d.FullName;
            }

            d = d.Parent;
        }

        throw new InvalidOperationException("sln missing");
    }

    private static void RequireTrue(bool c, string m)
    {
        if (!c)
        {
            throw new InvalidOperationException(m);
        }
    }

    private static void RequireFalse(bool c, string m) => RequireTrue(!c, m);

    private static void RequireContains(string h, string n, string m)
    {
        if (!h.Contains(n, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(m + " Missing: " + n);
        }
    }
}
