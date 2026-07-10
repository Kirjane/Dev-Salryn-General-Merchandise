namespace Salryn.Tests;

/// <summary>TRAD-M8 / M8-RC1 eAccReg package prep gate — not a submission.</summary>
public static class RmoBirTradM8EaccregPackagePrepChecks
{
    public static void Run()
    {
        string root = FindRoot();
        string package = Path.Combine(root, "00-HANDOFF", "RMO_BIR_TRAD_M8_RC1_EACCREG_APPLICATION_PACKAGE_PREP.md");
        if (!File.Exists(package))
        {
            package = Path.Combine(root, "00-HANDOFF", "RMO_BIR_TRAD_M8_EACCREG_APPLICATION_PACKAGE_PREP.md");
        }

        RequireTrue(File.Exists(package), "Package prep document required.");
        string text = File.ReadAllText(package);
        RequireContains(text, "NOT SUBMITTED", "Must state not submitted.");
        RequireContains(text, "Human Action Queue", "Human Action Queue required.");
        RequireContains(text, "explicit", "Explicit authorization language required.");
        RequireContains(text, "activation", "Activation OFF boundary required.");
        RequireContains(text, "BIR schema unconfirmed", "eSales schema boundary required.");

        string recovery = Path.Combine(root, "00-HANDOFF", "SALRYN_TRADITIONAL_CRM_POS_RECOVERY_FINAL_REPORT.md");
        RequireTrue(File.Exists(recovery), "Recovery final report required.");
        string recoveryText = File.ReadAllText(recovery);
        RequireContains(recoveryText, "Manually verified", "Recovery report must distinguish manual verification.");
        RequireContains(recoveryText, "Accredited/approved", "Recovery report must state accreditation status.");

        // Package must reference recovery runtime gates, not only scaffold inventory.
        RequireContains(text, "document-lifecycle-runtime", "Package must cite M4-RC1 runtime.");
        RequireContains(text, "xz-ej-esales-runtime", "Package must cite M5-RC1 runtime.");
        RequireContains(text, "installer-validation-runtime", "Package must cite M6-RC1 runtime.");

        string coreSmoke = File.ReadAllText(Path.Combine(root, "tools", "Salryn.Tools.CoreSmoke", "Program.cs"));
        RequireContains(coreSmoke, "rmo-bir-trad-eaccreg-package", "CoreSmoke gate required.");
        RequireContains(coreSmoke, "RmoBirTradM8EaccregPackagePrepChecks.Run()", "CoreSmoke must run M8.");

        Console.WriteLine("[TRAD-M8-RC1] eAccReg package prep checks passed (NOT SUBMITTED).");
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

    private static void RequireContains(string h, string n, string m)
    {
        if (!h.Contains(n, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(m + " Missing: " + n);
        }
    }
}
