namespace Salryn.Tests;

/// <summary>
/// INSTALLER-M1: source guards for installer study/scaffold only.
/// Does not assert MSI generation (WiX may be absent).
/// </summary>
public static class V2InstallerScaffoldChecks
{
    public static void Run()
    {
        string root = FindProjectRoot(Directory.GetCurrentDirectory());

        string study = Read(Path.Combine(root, "00-HANDOFF", "INSTALLER_M1_STUDY.md"));
        string checklist = Read(Path.Combine(root, "00-HANDOFF", "INSTALLER_M1_RELEASE_CHECKLIST.md"));
        string installerReadme = Read(Path.Combine(root, "tools", "installer", "README.md"));
        string script = Read(Path.Combine(root, "tools", "installer", "Build-SalrynMsi.ps1"));
        string package = Read(Path.Combine(root, "installer", "Package.wxs"));
        string dbPaths = Read(Path.Combine(root, "src", "Salryn.Infrastructure", "Paths", "DbPaths.cs"));
        string launch = Read(Path.Combine(root, "src", "Salryn.Composition.Local", "SalrynLocalLaunchModeResolver.cs"));

        AssertContains(study, "Salryn.Api.Local", "Study must identify Api.Local as package entry.");
        AssertContains(study, "ProgramData", "Study must document production ProgramData path.");
        AssertContains(study, "GitHub Releases", "Study must target GitHub Releases.");
        AssertContains(study, "zero-cost", "Study must address zero-cost feasibility.");
        AssertContains(study, "No auto-update", "Study must forbid auto-update for M1.");
        AssertContains(study, "No enforcement", "Study must keep licensing unenforced in M1.");
        AssertContains(study, "offline", "Study must require offline-capable daily POS.");

        AssertContains(checklist, "Full CoreSmoke", "Checklist must require full CoreSmoke.");
        AssertContains(checklist, "SHA-256", "Checklist must require SHA-256.");
        AssertContains(checklist, "preserve", "Checklist must require DB preservation on upgrade.");
        AssertContains(checklist, "does not remove", "Checklist must keep ProgramData on uninstall.");

        AssertContains(installerReadme, "GitHub Releases", "Installer README must mention GitHub Releases.");
        AssertContains(installerReadme, "No auto-update", "Installer README must forbid auto-update.");

        AssertContains(script, "DryRun", "Build script must support DryRun.");
        AssertContains(script, "Help", "Build script must support Help.");
        AssertContains(script, "dotnet", "Build script must publish with dotnet.");
        AssertContains(script, "npm run build", "Build script must build web dist.");
        AssertContains(script, "ProgramData", "Build script must not claim to wipe ProgramData.");
        AssertNotContains(script, "New-NetFirewallRule", "Build script must not add firewall rules.");
        AssertNotContains(script, "Start-Process", "Build script must not launch installer.");

        AssertContains(package, "UpgradeCode", "WiX skeleton must define UpgradeCode.");
        AssertContains(package, "SalrynAppComponents", "WiX skeleton must reserve app component group.");

        AssertContains(dbPaths, "CommonApplicationData", "Production DB must use ProgramData.");
        AssertContains(dbPaths, ".salryn-dev", "Dev DB must stay under .salryn-dev.");
        AssertContains(launch, "--dev", "Launch mode must keep --dev for development only.");
    }

    private static string FindProjectRoot(string startPath)
    {
        DirectoryInfo? current = new(startPath);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "Salryn.sln")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new InvalidOperationException("Could not find Salryn.sln from " + startPath);
    }

    private static string Read(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("Required installer scaffold file missing: " + path);
        }

        return File.ReadAllText(path);
    }

    private static void AssertContains(string haystack, string needle, string message)
    {
        if (!haystack.Contains(needle, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(message);
        }
    }

    private static void AssertNotContains(string haystack, string needle, string message)
    {
        if (haystack.Contains(needle, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(message);
        }
    }
}
