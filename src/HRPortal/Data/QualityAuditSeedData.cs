using HRPortal.Models;
using Microsoft.EntityFrameworkCore;

namespace HRPortal.Data;

public static class QualityAuditSeedData
{
    private static readonly (string Code, string Title, int Sort)[] AuditTypes =
    [
        ("Internal", "ممیزی داخلی", 10),
        ("Process", "ممیزی فرایند", 20),
        ("Product", "ممیزی محصول", 30),
        ("System", "ممیزی سیستم مدیریت کیفیت", 40),
        ("Customer", "ممیزی مشتری", 50),
        ("Supplier", "ممیزی تأمین‌کننده", 60)
    ];

    private static readonly (string Code, string Title, int Sort)[] References =
    [
        ("IATF16949", "IATF 16949:2016", 10),
        ("ISO9001", "ISO 9001:2015", 20),
        ("SSQR2", "SSQR 2", 30),
        ("NATIONAL", "استاندارد ملی", 40)
    ];

    private static readonly string[] Iso9001Clauses =
    [
        "4.1","4.2","4.3","4.4",
        "5.1","5.1.1","5.1.2","5.2","5.3",
        "6.1","6.1.1","6.1.2","6.2","6.2.1","6.2.2","6.3",
        "7.1","7.1.1","7.1.2","7.1.3","7.1.4","7.1.5","7.1.5.1","7.1.5.2","7.1.6",
        "7.2","7.3","7.4","7.5","7.5.1","7.5.2","7.5.3",
        "8.1","8.2","8.2.1","8.2.2","8.2.3","8.2.4",
        "8.3","8.3.1","8.3.2","8.3.3","8.3.4","8.3.5","8.3.6",
        "8.4","8.4.1","8.4.2","8.4.3",
        "8.5","8.5.1","8.5.2","8.5.3","8.5.4","8.5.5","8.5.6",
        "8.6","8.7","8.7.1","8.7.2",
        "9.1","9.1.1","9.1.2","9.1.3","9.2","9.2.1","9.2.2","9.3","9.3.1","9.3.2","9.3.3",
        "10.1","10.2","10.2.1","10.2.2","10.3"
    ];

    private static readonly string[] IatfClauses =
    [
        "4.3.1","4.3.2","4.4.1.1","4.4.1.2",
        "5.1.1.1","5.1.1.2","5.1.1.3","5.1.2.1","5.3.1","5.3.2",
        "6.1.2.1","6.1.2.2","6.1.2.3","6.2.2.1",
        "7.1.4.1","7.1.5.1.1","7.1.5.2.1","7.2.1","7.2.2","7.2.3","7.3.1","7.3.2","7.3.2.1","7.5.1.1",
        "8.2.1.1","8.2.2.1","8.2.3.1","8.3.1.1","8.3.2.1","8.3.2.2","8.3.2.3",
        "8.3.3.1","8.3.3.2","8.3.3.3","8.3.4.1","8.3.4.2","8.3.4.3","8.3.4.4","8.3.5.1","8.3.5.2","8.3.6.1",
        "8.4.1.1","8.4.2.1","8.4.2.2","8.4.2.3","8.4.2.4","8.4.3.1","8.4.3.2",
        "8.5.1.1","8.5.1.2","8.5.1.3","8.5.1.4","8.5.1.5","8.5.1.6","8.5.2.1","8.5.4.1","8.5.5.1","8.5.6.1",
        "8.6.1","8.7.1.1","8.7.1.2","9.1.1.1","9.1.1.2","9.1.2.1","9.2.2.1","9.2.2.2","9.2.2.3","9.2.2.4",
        "9.3.1.1","9.3.2.1","9.3.2.2","9.3.3.1","10.2.3","10.2.4","10.3.1"
    ];

    public static async Task SeedAsync(HRPortalDbContext db)
    {
        foreach (var row in AuditTypes)
        {
            if (await db.QualityAuditTypes.AnyAsync(x => x.Code == row.Code)) continue;
            db.QualityAuditTypes.Add(new QualityAuditType { Code = row.Code, Title = row.Title, SortOrder = row.Sort });
        }

        foreach (var row in References)
        {
            if (await db.QualityAuditReferences.AnyAsync(x => x.Code == row.Code)) continue;
            db.QualityAuditReferences.Add(new QualityAuditReference { Code = row.Code, Title = row.Title, SortOrder = row.Sort });
        }
        await db.SaveChangesAsync();

        await SeedClausesAsync(db, "ISO9001", Iso9001Clauses);
        await SeedClausesAsync(db, "IATF16949", IatfClauses);
    }

    private static async Task SeedClausesAsync(HRPortalDbContext db, string referenceCode, IEnumerable<string> clauseCodes)
    {
        var referenceId = await db.QualityAuditReferences
            .Where(x => x.Code == referenceCode).Select(x => (int?)x.Id).FirstOrDefaultAsync();
        if (!referenceId.HasValue) return;

        var existing = await db.QualityAuditClauses.AsNoTracking()
            .Where(x => x.ReferenceId == referenceId.Value)
            .Select(x => x.ClauseCode).ToListAsync();
        var known = existing.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var order = 10;
        foreach (var code in clauseCodes)
        {
            if (known.Contains(code)) continue;
            db.QualityAuditClauses.Add(new QualityAuditClause
            {
                ReferenceId = referenceId.Value,
                ClauseCode = code,
                Title = "بند " + code,
                SortOrder = order,
                IsActive = true
            });
            order += 10;
        }
        await db.SaveChangesAsync();
    }
}
