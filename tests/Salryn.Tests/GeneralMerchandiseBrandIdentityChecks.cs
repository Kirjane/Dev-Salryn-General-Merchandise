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
        Require(installer.Contains("WizardImageFile=..\\assets\\branding\\salryn-wizard-large.bmp", StringComparison.Ordinal), "Installer must use the supplied GM lockup in its wizard.");
        Require(installer.Contains("WizardSmallImageFile=..\\assets\\branding\\salryn-wizard-small.bmp", StringComparison.Ordinal), "Installer must use the GM icon in its wizard header.");

        string sourceIcon = Path.Combine(root, "assets/branding/general-merchandise/source/salryn-gm-app-icon.png");
        string canonicalIcon = Path.Combine(root, "assets/branding/salryn-icon.png");
        Require(File.Exists(sourceIcon) && File.Exists(canonicalIcon), "Approved and canonical GM icons must exist.");
        Require(SHA256.HashData(File.ReadAllBytes(sourceIcon)).SequenceEqual(SHA256.HashData(File.ReadAllBytes(canonicalIcon))), "Canonical icon must exactly match the approved GM source icon.");
        string iconPath = Path.Combine(root, "assets/branding/salryn-icon.ico");
        string faviconPath = Path.Combine(root, "src/Salryn.App.Web/public/favicon.ico");
        Require(ReadIcoSizes(iconPath).SequenceEqual(new[] { 16, 24, 32, 48, 64, 128, 256 }), "ICO must decode to the complete 16/24/32/48/64/128/256 frame set.");
        Require(SHA256.HashData(File.ReadAllBytes(iconPath)).SequenceEqual(SHA256.HashData(File.ReadAllBytes(faviconPath))), "Favicon ICO must be byte-identical to the approved desktop ICO.");
        Require(ReadBitmapDimensions(Path.Combine(root, "assets/branding/salryn-wizard-large.bmp")) == (164, 314), "Installer wizard image must use the undistorted 164x314 resource canvas.");
        Require(ReadBitmapDimensions(Path.Combine(root, "assets/branding/salryn-wizard-small.bmp")) == (55, 55), "Installer wizard header image must use the 55x55 resource canvas.");
        Require(File.Exists(Path.Combine(root, "assets/branding/salryn-icon-24x24.png")), "Explicit 24px small-size legibility resource must exist.");
        Require(!File.Exists(Path.Combine(root, "assets/branding/general-merchandise/salryn-gm-identity.svg")), "An unapproved substitute vector master must not be distributed.");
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

    private static int[] ReadIcoSizes(string path)
    {
        using BinaryReader reader = new(File.OpenRead(path));
        Require(reader.ReadUInt16() == 0 && reader.ReadUInt16() == 1, "ICO header must identify an icon resource.");
        int count = reader.ReadUInt16();
        int[] sizes = new int[count];
        for (int i = 0; i < count; i++)
        {
            int width = reader.ReadByte();
            int height = reader.ReadByte();
            sizes[i] = width == 0 ? 256 : width;
            Require(sizes[i] == (height == 0 ? 256 : height), "Every ICO frame must be square.");
            reader.ReadBytes(14);
        }
        return sizes;
    }

    private static (int Width, int Height) ReadBitmapDimensions(string path)
    {
        using BinaryReader reader = new(File.OpenRead(path));
        Require(reader.ReadUInt16() == 0x4D42, "Wizard resource must be a Windows bitmap.");
        reader.BaseStream.Position = 18;
        return (reader.ReadInt32(), reader.ReadInt32());
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
