namespace Salryn.Tests;

/// <summary>TRAD-M7 / M7-RC1 Annex F matrix gate (honest execution markers).</summary>
public static class RmoBirTradM7InternalAnnexFChecks
{
    public static void Run()
    {
        string root = FindRoot();
        string matrixPath = Path.Combine(root, "00-HANDOFF", "RMO_BIR_TRAD_M7_RC1_INTERNAL_ANNEX_F_EXECUTION.md");
        if (!File.Exists(matrixPath))
        {
            matrixPath = Path.Combine(root, "00-HANDOFF", "RMO_BIR_TRAD_M7_INTERNAL_ANNEX_F_DEMONSTRATION.md");
        }

        RequireTrue(File.Exists(matrixPath), "Annex F matrix required.");
        string matrix = File.ReadAllText(matrixPath);
        RequireContains(matrix, "NOT EXECUTED", "Matrix must keep honest manual NOT EXECUTED rows.");
        RequireContains(matrix, "NOT a BIR", "Must deny BIR/TWG pass claim.");
        RequireContains(matrix, "activation OFF", "Activation OFF required in matrix scope.");
        RequireContains(matrix, "BIR schema unconfirmed", "eSales schema boundary required.");

        string coreSmoke = File.ReadAllText(Path.Combine(root, "tools", "Salryn.Tools.CoreSmoke", "Program.cs"));
        RequireContains(coreSmoke, "rmo-bir-trad-annex-f", "CoreSmoke gate required.");
        RequireContains(coreSmoke, "RmoBirTradM7InternalAnnexFChecks.Run()", "CoreSmoke must run M7.");
        // Recovery runtime gates that the matrix cites as EXECUTED.
        RequireContains(coreSmoke, "rmo-bir-trad-document-lifecycle-runtime", "M4-RC1 runtime cited by matrix.");
        RequireContains(coreSmoke, "rmo-bir-trad-xz-ej-esales-runtime", "M5-RC1 runtime cited by matrix.");
        RequireContains(coreSmoke, "rmo-bir-trad-installer-validation-runtime", "M6-RC1 runtime cited by matrix.");

        Console.WriteLine("[TRAD-M7-RC1] Annex F matrix checks passed (manual rows remain NOT EXECUTED).");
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
        if (!h.Contains(n, StringComparison.OrdinalIgnoreCase) && !h.Contains(n, StringComparison.Ordinal))
        {
            // activation OFF may be "activation remains OFF" etc.
            if (!h.Contains(n, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(m + " Missing: " + n);
            }
        }
    }
}
