namespace Salryn.Tests;

/// <summary>
/// TRAD-M6 source/gate: installer demo integration. Physical install is NOT EXECUTED.
/// </summary>
public static class RmoBirTradM6InstallerDemoIntegrationChecks
{
    public static void Run()
    {
        string root = FindRoot();
        RequireTrue(
            File.Exists(Path.Combine(root, "00-HANDOFF", "RMO_BIR_TRAD_M6_RC1_INSTALLER_VALIDATION_STUDY.md"))
            || File.Exists(Path.Combine(root, "00-HANDOFF", "RMO_BIR_TRAD_M6_INSTALLER_DEMO_INTEGRATION_STUDY.md")),
            "M6 study required.");
        string coreSmoke = File.ReadAllText(Path.Combine(root, "tools", "Salryn.Tools.CoreSmoke", "Program.cs"));
        RequireContains(coreSmoke, "rmo-bir-trad-installer-demo", "CoreSmoke gate required.");
        RequireContains(coreSmoke, "RmoBirTradM6InstallerDemoIntegrationChecks.Run()", "CoreSmoke must run M6.");

        bool hasInstallerDir = Directory.Exists(Path.Combine(root, "installer"))
            || Directory.Exists(Path.Combine(root, "artifacts", "installer"));
        RequireTrue(hasInstallerDir, "Installer project or artifacts path should exist.");

        string activation = File.ReadAllText(Path.Combine(root, "src", "Salryn.Core", "Services", "ProductionOfficialPostingActivation.cs"));
        RequireContains(activation, "IsEnabled", "Activation switch must remain present.");
        RequireFalse(activation.Contains("IsEnabled = true", StringComparison.Ordinal), "Activation must not default true.");

        Console.WriteLine("[TRAD-M6] Installer demo integration checks passed (read-only; physical install NOT EXECUTED).");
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
