using System.Security.Cryptography;

namespace Salryn.Tests;

public static class GeneralMerchandiseBrandIdentityChecks
{
    public static void Run()
    {
        string root = FindRepoRoot();
        string Read(string relative) => File.ReadAllText(Path.Combine(root, relative));

        Require(Read("src/Salryn.App.Web/index.html").Contains("Salryn General Merchandise", StringComparison.Ordinal), "Web title must use the GM product identity.");
        Require(Read("src/Salryn.App.Web/src/pages/LoginPage.tsx").Contains("A flavor of the Salryn Kernel", StringComparison.Ordinal), "Login must expose the approved flavor line.");
        string installer = Read("installer/SalrynSetup.iss");
        Require(installer.Contains("#define MyAppName      \"Salryn General Merchandise\"", StringComparison.Ordinal), "Installer display name must use the GM identity.");
        Require(installer.Contains("A4E2B8C1-7D3F-4A91-9C2E-5F6A8B1C0D3E", StringComparison.Ordinal), "Stable upgrade AppId must be retained.");

        string sourceIcon = Path.Combine(root, "assets/branding/general-merchandise/source/salryn-gm-app-icon.png");
        string canonicalIcon = Path.Combine(root, "assets/branding/salryn-icon.png");
        Require(File.Exists(sourceIcon) && File.Exists(canonicalIcon), "Approved and canonical GM icons must exist.");
        Require(SHA256.HashData(File.ReadAllBytes(sourceIcon)).SequenceEqual(SHA256.HashData(File.ReadAllBytes(canonicalIcon))), "Canonical icon must exactly match the approved GM source icon.");
        Require(new FileInfo(Path.Combine(root, "assets/branding/salryn-icon.ico")).Length > 0, "Desktop and installer multi-resolution ICO must exist.");
        Require(new FileInfo(Path.Combine(root, "src/Salryn.App.Web/public/favicon.ico")).Length > 0, "Web favicon must exist.");
    }

    private static string FindRepoRoot()
    {
        DirectoryInfo? current = new(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "Salryn.sln"))) return current.FullName;
            current = current.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate Salryn.sln.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
