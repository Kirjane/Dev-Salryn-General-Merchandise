namespace Salryn.Tests;

/// <summary>
/// INSTALLER-M1 / M1B / M1C2: source guards for MSI candidate + launcher UX.
/// Does not require WiX to be installed or an MSI file to exist on disk.
/// </summary>
public static class V2InstallerScaffoldChecks
{
    public static void Run()
    {
        string root = FindProjectRoot(Directory.GetCurrentDirectory());

        string study = Read(Path.Combine(root, "00-HANDOFF", "INSTALLER_M1_STUDY.md"));
        string studyM1b = Read(Path.Combine(root, "00-HANDOFF", "INSTALLER_M1B_IMPLEMENTATION_STUDY.md"));
        string studyM1c2 = Read(Path.Combine(root, "00-HANDOFF", "INSTALLER_M1C2_LAUNCHER_SIMPLIFICATION_STUDY.md"));
        string checklist = Read(Path.Combine(root, "00-HANDOFF", "INSTALLER_M1_RELEASE_CHECKLIST.md"));
        string installerReadme = Read(Path.Combine(root, "tools", "installer", "README.md"));
        string installerFolderReadme = Read(Path.Combine(root, "installer", "README.md"));
        string rootReadme = Read(Path.Combine(root, "README.md"));
        string script = Read(Path.Combine(root, "tools", "installer", "Build-SalrynMsi.ps1"));
        string package = Read(Path.Combine(root, "installer", "Package.wxs"));
        string wixproj = Read(Path.Combine(root, "installer", "Salryn.Installer.wixproj"));
        string dbPaths = Read(Path.Combine(root, "src", "Salryn.Infrastructure", "Paths", "DbPaths.cs"));
        string launch = Read(Path.Combine(root, "src", "Salryn.Composition.Local", "SalrynLocalLaunchModeResolver.cs"));
        string factory = Read(Path.Combine(root, "src", "Salryn.Api.Local", "LocalApiApplicationFactory.cs"));
        string launcherCsproj = Read(Path.Combine(root, "src", "Salryn.Launcher", "Salryn.Launcher.csproj"));
        string launcherProgram = Read(Path.Combine(root, "src", "Salryn.Launcher", "Program.cs"));

        // --- M1 study / MSI target / GitHub Release ---
        AssertContains(study, "Salryn.Api.Local", "Study must identify Api.Local as package entry.");
        AssertContains(study, "ProgramData", "Study must document production ProgramData path.");
        AssertContains(study, "GitHub Releases", "Study must target GitHub Releases.");
        AssertContains(study, "zero-cost", "Study must address zero-cost feasibility.");
        AssertContains(study, "No auto-update", "Study must forbid auto-update for M1.");
        AssertContains(study, "No enforcement", "Study must keep licensing unenforced in M1.");
        AssertContains(study, "offline", "Study must require offline-capable daily POS.");
        AssertContains(study, "MSI", "Study must target MSI.");

        AssertContains(studyM1b, "GO IMPLEMENT", "M1B study must record GO/STOP decision.");
        AssertContains(studyM1b, "ProgramData", "M1B study must document ProgramData policy.");
        AssertContains(studyM1b, "preserve", "M1B study must document DB preservation.");
        AssertContains(studyM1b, "GitHub Release", "M1B study must document GitHub Release asset path.");
        AssertContains(studyM1b, "No auto-update", "M1B study must forbid auto-update.");
        AssertContains(studyM1b, "Not implemented", "M1B study must keep licensing unenforced.");
        AssertContains(studyM1b, "Vercel", "M1B study must forbid Vercel/cloud.");

        AssertContains(studyM1c2, "GO IMPLEMENT", "M1C2 study must record GO IMPLEMENT.");
        AssertContains(studyM1c2, "Salryn.Launcher", "M1C2 study must choose Salryn.Launcher.");
        AssertContains(studyM1c2, "127.0.0.1:5299", "M1C2 study must document loopback host URL.");

        AssertContains(checklist, "Full CoreSmoke", "Checklist must require full CoreSmoke.");
        AssertContains(checklist, "SHA-256", "Checklist must require SHA-256.");
        AssertContains(checklist, "preserve", "Checklist must require DB preservation on upgrade.");
        AssertContains(checklist, "does not remove", "Checklist must keep ProgramData on uninstall.");
        AssertContains(checklist, "GitHub Release", "Checklist must document GitHub Release asset flow.");

        AssertContains(installerReadme, "GitHub Releases", "Installer README must mention GitHub Releases.");
        AssertContains(installerReadme, "No auto-update", "Installer README must forbid auto-update.");
        AssertContains(installerReadme, "MSI", "Installer README must document MSI target.");
        AssertContains(installerReadme, "ProgramData", "Installer README must document ProgramData DB preservation.");
        AssertContains(installerReadme, "Salryn.Launcher", "Installer README must document launcher.");
        AssertNotContains(installerReadme, "vercel.app", "Installer README must not require Vercel.");

        AssertContains(installerFolderReadme, "ProgramData", "WiX README must document ProgramData policy.");
        AssertContains(installerFolderReadme, "Start Menu", "WiX README must document Start Menu shortcut.");
        AssertContains(installerFolderReadme, "GitHub Release", "WiX README must document GitHub Release asset.");
        AssertContains(installerFolderReadme, "Salryn.Launcher", "WiX README must document launcher Start Menu target.");

        // --- Root README install path ---
        AssertContains(rootReadme, "Install Salryn", "Root README must have Install Salryn section.");
        AssertContains(rootReadme, "github.com/Kirch-Nairu/Salryn/releases/latest", "Root README must point to GitHub Releases latest.");
        AssertContains(rootReadme, "unsigned", "Root README must mention unsigned warning expected.");
        AssertContains(rootReadme, "Internet is not required for daily POS", "Root README must say daily POS does not need internet.");
        AssertNotContains(rootReadme, "commit the MSI", "Root README must not suggest committing MSI.");
        AssertContains(rootReadme, "not** committed", "Root README must say MSI is not committed to git.");

        // --- Build script ---
        AssertContains(script, "DryRun", "Build script must support DryRun.");
        AssertContains(script, "Help", "Build script must support Help.");
        AssertContains(script, "Configuration", "Build script must support Configuration.");
        AssertContains(script, "OutputDir", "Build script must support OutputDir.");
        AssertContains(script, "dotnet", "Build script must publish with dotnet.");
        AssertContains(script, "npm run build", "Build script must build web dist.");
        AssertContains(script, "staging", "Build script must stage under staging folder.");
        AssertContains(script, "dist", "Build script must stage React dist.");
        AssertContains(script, "Salryn.Launcher", "Build script must stage launcher.");
        AssertContains(script, "SHA256", "Build script must compute SHA-256 if MSI exists.");
        AssertContains(script, "ProgramData", "Build script must document ProgramData policy.");
        AssertNotContains(script, "New-NetFirewallRule", "Build script must not add firewall rules.");
        AssertNotContains(script, "Start-Process", "Build script must not launch installer.");
        AssertNotContains(script, "msiexec", "Build script must not run msiexec.");

        // --- Package.wxs ---
        AssertContains(package, "UpgradeCode", "Package.wxs must define UpgradeCode.");
        AssertContains(package, "SalrynAppComponents", "Package.wxs must define app component group.");
        AssertContains(package, "StartMenuShortcut", "Package.wxs must create Start Menu shortcut.");
        AssertContains(package, "Salryn.Launcher.exe", "Package.wxs shortcut must target launcher.");
        AssertContains(package, "Permanent", "Package.wxs must mark ProgramData component permanent.");
        AssertContains(package, "ProgramFiles64Folder", "Package.wxs must install under Program Files.");
        AssertContains(package, "MajorUpgrade", "Package.wxs must support major upgrade.");
        AssertNotContains(package, ".salryn-dev", "Package.wxs must not reference .salryn-dev.");
        AssertNotContains(package, "RemoveFolder Id=\"RemoveSalrynData", "Package.wxs must not remove ProgramData data folder.");
        AssertNotContains(package, "salryn.db", "Package.wxs must not package salryn.db.");
        AssertNotContains(package, "--dev", "Package.wxs shortcut must not pass --dev.");

        AssertContains(wixproj, "WixToolset.Sdk", "wixproj must use WixToolset.Sdk.");
        AssertContains(wixproj, "BindPath", "wixproj must bind staged publish path.");
        AssertContains(wixproj, "SalrynVersion", "wixproj must accept SalrynVersion.");

        // --- Launcher ---
        AssertContains(launcherCsproj, "WinExe", "Launcher must be WinExe (no console flash).");
        AssertContains(launcherProgram, "http://127.0.0.1:5299/", "Launcher must open loopback host URL.");
        AssertContains(launcherProgram, "Salryn.Api.Local.exe", "Launcher must start Api.Local when needed.");
        AssertContains(launcherProgram, "/health", "Launcher must probe health endpoint.");
        AssertNotContains(launcherProgram, "--dev", "Launcher must not use --dev.");
        AssertNotContains(launcherProgram, "0.0.0.0", "Launcher must not bind wildcard.");
        AssertNotContains(launcherProgram, "New-NetFirewallRule", "Launcher must not touch firewall.");
        AssertNotContains(launcherProgram, "vercel", "Launcher must not reference Vercel.");
        AssertNotContains(launcherProgram, "license", "Launcher must not implement licensing.");
        AssertNotContains(launcherProgram, "/remote-client", "Launcher must not open Remote POS as default.");
        AssertNotContains(launcherProgram, "Kill", "Launcher must not kill existing processes.");

        // --- Runtime paths ---
        AssertContains(dbPaths, "CommonApplicationData", "Production DB must use ProgramData.");
        AssertContains(dbPaths, ".salryn-dev", "Dev DB must stay under .salryn-dev.");
        AssertContains(launch, "--dev", "Launch mode must keep --dev for development only.");
        AssertContains(factory, "dist", "Factory must resolve production dist next to exe.");
        AssertContains(factory, "wwwroot", "Factory must accept wwwroot production layout.");
        AssertContains(factory, "Salryn.App.Web", "Factory must keep repo-shaped dist for dev.");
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
