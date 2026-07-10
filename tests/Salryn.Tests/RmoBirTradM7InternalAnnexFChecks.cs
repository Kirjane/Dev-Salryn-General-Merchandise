namespace Salryn.Tests;

public static class RmoBirTradM7InternalAnnexFChecks
{
    public static void Run()
    {
        string root = FindRoot();
        string matrix = Path.Combine(root, "00-HANDOFF", "RMO_BIR_TRAD_M7_INTERNAL_ANNEX_F_DEMONSTRATION.md");
        RequireTrue(File.Exists(matrix), "Annex F matrix document required.");
        string text = File.ReadAllText(matrix);
        RequireContains(text, "NOT a BIR/TWG pass", "Must not claim TWG pass.");
        RequireContains(text, "NOT EXECUTED", "Must record unexecuted manual rows.");
        RequireContains(text, "Human Action Queue", "Human queue required.");
        RequireFalse(text.Contains("BIR accredited", StringComparison.OrdinalIgnoreCase), "No accreditation claim.");
        string coreSmoke = File.ReadAllText(Path.Combine(root, "tools", "Salryn.Tools.CoreSmoke", "Program.cs"));
        RequireContains(coreSmoke, "rmo-bir-trad-annex-f", "CoreSmoke gate required.");
        RequireContains(coreSmoke, "RmoBirTradM7InternalAnnexFChecks.Run()", "CoreSmoke must run M7.");
        Console.WriteLine("[TRAD-M7] Internal Annex F matrix checks passed (manual rows remain NOT EXECUTED).");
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
