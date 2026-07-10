using Salryn.Core.Services;

namespace Salryn.Tests;

/// <summary>TRAD-M5 source/gate checks (scaffold + M5-RC1 contracts).</summary>
public static class RmoBirTradM5XzEjEsalesChecks
{
    public static void Run()
    {
        string root = FindRoot();
        string host = File.ReadAllText(Path.Combine(root, "src", "Salryn.Core", "Services", "HostTraditionalReportingService.cs"));
        string source = File.ReadAllText(Path.Combine(root, "src", "Salryn.Infrastructure", "Data", "Services", "SqliteTraditionalESalesDraftSource.cs"));
        string endpoints = File.ReadAllText(Path.Combine(root, "src", "Salryn.Api.Local", "LocalOfficialTraditionalReportingEndpoints.cs"));
        string factory = File.ReadAllText(Path.Combine(root, "src", "Salryn.Api.Local", "LocalApiApplicationFactory.cs"));
        string coreSmoke = File.ReadAllText(Path.Combine(root, "tools", "Salryn.Tools.CoreSmoke", "Program.cs"));
        RequireTrue(File.Exists(Path.Combine(root, "00-HANDOFF", "RMO_BIR_TRAD_M5_XZ_EJ_ESALES_STUDY.md")), "M5 study required.");
        RequireContains(host, "SALRYN_TRAD_ESALES_DRAFT_V1", "Draft schema code required.");
        RequireContains(host, "BirAuthoritativeSchemaConfirmed: false", "Must not claim BIR eSales schema confirmed.");
        RequireContains(host, "ResetCounterImplemented: false", "Reset counter must remain unimplemented.");
        RequireContains(source, "bir_electronic_journal_entries", "Source must read EJ.");
        RequireContains(endpoints, "/api/official/traditional-reporting/esales-draft", "eSales draft endpoint required.");
        RequireContains(endpoints, "/api/official/traditional-reporting/grand-total", "Grand total endpoint required.");
        RequireContains(endpoints, "/api/official/traditional-reporting/ej-plaintext", "EJ plain-text endpoint required.");
        RequireContains(factory, "MapLocalOfficialTraditionalReportingEndpoints", "Factory must map reporting.");
        RequireContains(coreSmoke, "rmo-bir-trad-xz-ej-esales", "CoreSmoke gate required.");
        RequireContains(coreSmoke, "RmoBirTradM5XzEjEsalesChecks.Run()", "CoreSmoke must run M5.");
        RequireContains(coreSmoke, "rmo-bir-trad-xz-ej-esales-runtime", "Runtime gate required.");

        HostTraditionalReportingService uncomposed = new();
        var status = uncomposed.GetStatus();
        RequireTrue(status.IsSuccess, "Status ok.");
        RequireFalse(status.Value.BirESalesSchemaConfirmed, "BIR schema unconfirmed.");
        RequireFalse(status.Value.GrandTotalResetImplemented, "No grand total reset.");
        RequireFalse(status.Value.LiveOfficialPostingAllowed, "Live posting false.");

        Console.WriteLine("[TRAD-M5] X/Z EJ eSales checks passed.");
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
