namespace Salryn.Tests;

public static class RmoBirTradM8EaccregPackagePrepChecks
{
    public static void Run()
    {
        string root = FindRoot();
        string package = Path.Combine(root, "00-HANDOFF", "RMO_BIR_TRAD_M8_EACCREG_APPLICATION_PACKAGE_PREP.md");
        string finalReport = Path.Combine(root, "00-HANDOFF", "SALRYN_TRADITIONAL_CRM_POS_PROGRAM_FINAL_REPORT.md");
        RequireTrue(File.Exists(package), "M8 package prep document required.");
        RequireTrue(File.Exists(finalReport), "Program final report required.");
        string text = File.ReadAllText(package);
        RequireContains(text, "NOT SUBMITTED", "Must state not submitted.");
        RequireContains(text, "Human Action Queue", "Human queue required.");
        RequireContains(text, "explicit written authorization", "Kirch authorization boundary required.");
        RequireFalse(text.Contains("application has been submitted", StringComparison.OrdinalIgnoreCase), "Must not claim submitted.");
        string finalText = File.ReadAllText(finalReport);
        RequireContains(finalText, "Accredited/approved", "Must distinguish accreditation state.");
        RequireContains(finalText, "No", "Must show not accredited.");
        string coreSmoke = File.ReadAllText(Path.Combine(root, "tools", "Salryn.Tools.CoreSmoke", "Program.cs"));
        RequireContains(coreSmoke, "rmo-bir-trad-eaccreg-package", "CoreSmoke gate required.");
        RequireContains(coreSmoke, "RmoBirTradM8EaccregPackagePrepChecks.Run()", "CoreSmoke must run M8.");
        Console.WriteLine("[TRAD-M8] eAccReg package prep checks passed (not submitted).");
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
