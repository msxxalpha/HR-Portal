using HRPortal.Models;
using Microsoft.EntityFrameworkCore;

namespace HRPortal.Data;

/// <summary>
/// Seeds the initial product list and the four source coding groups supplied
/// for the product QR format. Existing records are deliberately not overwritten:
/// administrators may maintain titles and coding rows after initial deployment.
/// </summary>
public static class ProductWarrantySeedData
{
    private sealed record ProductSeed(string Code, string Title, string NoFani,
        string NoFaniSamt, string DuplicateLabel, string QtyPacking, string QtyPallet);

    private static readonly ProductSeed[] Products =
    [
        new("11", "کمک فنر تیباعقب CNG", "6020022320058", "2903041300024", "2", "1", "1"),
        new("12", "کمک فنر تیبا جلو راست", "6010021120004", "2903041300031", "2", "1", "1"),
        new("13", "کمک فنر تیبا جلو چپ", "6010021220002", "2903041300048", "2", "1", "1"),
        new("14", "کمک فنر پرایدجلو چپ", "6010011220006", "2903041300055", "2", "1", "1"),
        new("15", "کمک فنر پراید جلو راست", "6010011120008", "2903041300062", "2", "1", "1"),
        new("16", "کمک فنر پراید عقب CNG", "6020012320022", "2903041300079", "2", "1", "1"),
        new("17", "کمک فنر تیبا عقب", "6020022320016", "2903041300086", "2", "1", "1"),
        new("18", "کمک فنر نیسان جلو", "6020031320040", "2903041300093", "2", "1", "1"),
        new("19", "کمک فنر عقب ریچ", "6030072320003", "2903041300161", "2", "1", "1"),
        new("20", "کمک فنر جلو ریچ", "6030071320004", "2903041300178", "2", "1", "1"),
        new("21", "کمک فنر نیسان عقب", "6020032320041", "2903041300185", "2", "1", "1"),
        new("22", "کمک فنر پرایدعقب151", "6020092320055", "2903041300192", "2", "1", "1"),
        new("23", "کمک فنر پیکان جلو", "6010041320001", "2903041300208", "2", "1", "1"),
        new("24", "کمک فنر پیکان عقب", "6050042320015", "2903041300215", "2", "1", "1"),
        new("25", "کمک فنر پیکان وانت عقب", "6020152320057", "2903041300222", "2", "1", "1"),
        new("26", "کمک فنر عقب برلیانس H200", "6020062320012", "2903041300239", "2", "1", "1"),
        new("27", "کمک فنر پژو جلو 405", "6040051320050", "2903041300246", "2", "1", "1"),
        new("28", "کمک فنر پژو عقب 405", "6030052320056", "2903041300253", "2", "1", "1"),
        new("29", "کمک فنر پژو 206 جلو راست", "6030051120003", "2903041300260", "2", "1", "1"),
        new("30", "کمک فنر پژو 206 جلو چپ", "6030051220002", "2903041300277", "2", "1", "1"),
        new("31", "کمک فنر پژو عقب 206", "6030052320001", "2903041300284", "2", "1", "1"),
        new("32", "کمک فنر سمند عقب", "6030112320062", "2903041300291", "2", "1", "1"),
        new("33", "کمک فنر سمندجلو", "6040111320052", "2903041300307", "2", "1", "1"),
        new("34", "کمک فنر آریو عقب", "6020192320002", "2903041300314", "2", "1", "1"),
        new("35", "کمک فنر عقب برلیانس H300", "6020062320002", "2903041300321", "2", "1", "1"),
        new("36", "کمک فنر آریو جلو چپ", "6030181220004", "2903041300338", "2", "1", "1"),
        new("37", "کمک فنر آریو جلو راست", "6030181120003", "2903041300345", "2", "1", "1"),
        new("38", "کمک فنر عقب برلیانس کراس", "6020062320014", "2903041300352", "2", "1", "1"),
        new("39", "کمک فنر پراید عقب", "6020012320024", "2903041300017", "2", "1", "1"),
        new("40", "کمک فنر کوئیک جلو راست", "6010021120009", "2903041300369", "2", "1", "1"),
        new("41", "کمک فنر کوئیک جلو چپ", "6010021220010", "2903041300383", "2", "1", "1"),
        new("42", "کمک فنر کوئیک عقب", "6020022320013", "2903041300376", "2", "1", "1"),
        new("43", "کمک فنر پراید عقب گازی", "6020012320063", "2903041300406", "2", "1", "1"),
        new("44", "کمک فنر L90 جلو", "6020221320002", "2903041300826", "2", "1", "1"),
        new("45", "کمک فنر عقب L90", "6020222320001", "2903041300840", "2", "1", "1"),
        new("46", "کمک فنر جلو شاهین راست", "6010011120005", "2903041300154", "2", "1", "1"),
        new("47", "کمک فنر جلو شاهین چپ", "6010011220004", "2903041300147", "2", "1", "1"),
        new("48", "کمک فنر عقب شاهین", "6010012320003", "2903041300130", "2", "1", "1")
    ];

    private sealed record MapSeed(string Type, string EncodedCode, int DecodedValue, string Title);

    private static readonly MapSeed[] Mappings =
    [
        // Group 1: the source workbook stores Jalali year in CodeKey and QR character in ValueKey.
        new("Year", "1", 1400, "گروه ۱؛ سال ۱۴۰۰"),
        new("Year", "2", 1401, "گروه ۱؛ سال ۱۴۰۱"),
        new("Year", "3", 1402, "گروه ۱؛ سال ۱۴۰۲"),
        new("Year", "4", 1403, "گروه ۱؛ سال ۱۴۰۳"),
        new("Year", "5", 1404, "گروه ۱؛ سال ۱۴۰۴"),
        new("Year", "6", 1405, "گروه ۱؛ سال ۱۴۰۵"),
        new("Year", "7", 1406, "گروه ۱؛ سال ۱۴۰۶"),
        new("Year", "8", 1407, "گروه ۱؛ سال ۱۴۰۷"),
        new("Year", "9", 1408, "گروه ۱؛ سال ۱۴۰۸"),
        new("Year", "A", 1409, "گروه ۱؛ سال ۱۴۰۹"),
        new("Year", "B", 1410, "گروه ۱؛ سال ۱۴۱۰"),
        new("Year", "C", 1411, "گروه ۱؛ سال ۱۴۱۱"),
        new("Year", "D", 1412, "گروه ۱؛ سال ۱۴۱۲"),
        new("Year", "E", 1413, "گروه ۱؛ سال ۱۴۱۳"),
        new("Year", "F", 1414, "گروه ۱؛ سال ۱۴۱۴"),
        new("Year", "G", 1415, "گروه ۱؛ سال ۱۴۱۵"),
        new("Year", "H", 1416, "گروه ۱؛ سال ۱۴۱۶"),
        new("Year", "J", 1417, "گروه ۱؛ سال ۱۴۱۷"),
        new("Year", "K", 1418, "گروه ۱؛ سال ۱۴۱۸"),
        new("Year", "L", 1419, "گروه ۱؛ سال ۱۴۱۹"),
        new("Year", "M", 1420, "گروه ۱؛ سال ۱۴۲۰"),
        new("Year", "N", 1421, "گروه ۱؛ سال ۱۴۲۱"),
        new("Year", "P", 1422, "گروه ۱؛ سال ۱۴۲۲"),
        new("Year", "Q", 1423, "گروه ۱؛ سال ۱۴۲۳"),
        new("Year", "R", 1424, "گروه ۱؛ سال ۱۴۲۴"),
        new("Year", "S", 1425, "گروه ۱؛ سال ۱۴۲۵"),

        // Group 2: Jalali month in CodeKey and QR character in ValueKey.
        new("Month", "F", 1, "گروه ۲؛ ماه ۱"),
        new("Month", "U", 2, "گروه ۲؛ ماه ۲"),
        new("Month", "K", 3, "گروه ۲؛ ماه ۳"),
        new("Month", "T", 4, "گروه ۲؛ ماه ۴"),
        new("Month", "M", 5, "گروه ۲؛ ماه ۵"),
        new("Month", "S", 6, "گروه ۲؛ ماه ۶"),
        new("Month", "R", 7, "گروه ۲؛ ماه ۷"),
        new("Month", "A", 8, "گروه ۲؛ ماه ۸"),
        new("Month", "Z", 9, "گروه ۲؛ ماه ۹"),
        new("Month", "D", 10, "گروه ۲؛ ماه ۱۰"),
        new("Month", "B", 11, "گروه ۲؛ ماه ۱۱"),
        new("Month", "E", 12, "گروه ۲؛ ماه ۱۲"),

        // Group 3: preserve the supplied character-to-digit substitutions as a distinct map.
        new("DayCharacter", "F", 5, "گروه ۳؛ تبدیل کاراکتر F"),
        new("DayCharacter", "U", 6, "گروه ۳؛ تبدیل کاراکتر U"),
        new("DayCharacter", "K", 4, "گروه ۳؛ تبدیل کاراکتر K"),
        new("DayCharacter", "T", 9, "گروه ۳؛ تبدیل کاراکتر T"),
        new("DayCharacter", "M", 7, "گروه ۳؛ تبدیل کاراکتر M"),
        new("DayCharacter", "S", 5, "گروه ۳؛ تبدیل کاراکتر S"),
        new("DayCharacter", "R", 6, "گروه ۳؛ تبدیل کاراکتر R"),
        new("DayCharacter", "A", 3, "گروه ۳؛ تبدیل کاراکتر A"),
        new("DayCharacter", "Z", 4, "گروه ۳؛ تبدیل کاراکتر Z"),
        new("DayCharacter", "D", 2, "گروه ۳؛ تبدیل کاراکتر D"),
        new("DayCharacter", "B", 8, "گروه ۳؛ تبدیل کاراکتر B"),
        new("DayCharacter", "E", 1, "گروه ۳؛ تبدیل کاراکتر E"),
        new("DayCharacter", "0", 6, "گروه ۳؛ تبدیل رقم ۰"),
        new("DayCharacter", "1", 7, "گروه ۳؛ تبدیل رقم ۱"),
        new("DayCharacter", "2", 5, "گروه ۳؛ تبدیل رقم ۲"),
        new("DayCharacter", "3", 4, "گروه ۳؛ تبدیل رقم ۳"),
        new("DayCharacter", "4", 2, "گروه ۳؛ تبدیل رقم ۴"),
        new("DayCharacter", "5", 3, "گروه ۳؛ تبدیل رقم ۵"),
        new("DayCharacter", "6", 1, "گروه ۳؛ تبدیل رقم ۶"),
        new("DayCharacter", "7", 8, "گروه ۳؛ تبدیل رقم ۷"),
        new("DayCharacter", "8", 9, "گروه ۳؛ تبدیل رقم ۸"),
        new("DayCharacter", "9", 7, "گروه ۳؛ تبدیل رقم ۹"),

        // Group 4 is stored exactly as a day-key auxiliary table; its purpose is not inferred here.
        new("DayKey", "01", 1, "گروه ۴؛ کلید روز ۱"),
        new("DayKey", "02", 4, "گروه ۴؛ کلید روز ۲"),
        new("DayKey", "03", 9, "گروه ۴؛ کلید روز ۳"),
        new("DayKey", "04", 7, "گروه ۴؛ کلید روز ۴"),
        new("DayKey", "05", 1, "گروه ۴؛ کلید روز ۵"),
        new("DayKey", "06", 4, "گروه ۴؛ کلید روز ۶"),
        new("DayKey", "07", 3, "گروه ۴؛ کلید روز ۷"),
        new("DayKey", "08", 1, "گروه ۴؛ کلید روز ۸"),
        new("DayKey", "09", 9, "گروه ۴؛ کلید روز ۹"),
        new("DayKey", "10", 2, "گروه ۴؛ کلید روز ۱۰"),
        new("DayKey", "11", 2, "گروه ۴؛ کلید روز ۱۱"),
        new("DayKey", "12", 5, "گروه ۴؛ کلید روز ۱۲"),
        new("DayKey", "13", 8, "گروه ۴؛ کلید روز ۱۳"),
        new("DayKey", "14", 7, "گروه ۴؛ کلید روز ۱۴"),
        new("DayKey", "15", 6, "گروه ۴؛ کلید روز ۱۵"),
        new("DayKey", "16", 2, "گروه ۴؛ کلید روز ۱۶"),
        new("DayKey", "17", 5, "گروه ۴؛ کلید روز ۱۷"),
        new("DayKey", "18", 7, "گروه ۴؛ کلید روز ۱۸"),
        new("DayKey", "19", 9, "گروه ۴؛ کلید روز ۱۹"),
        new("DayKey", "20", 1, "گروه ۴؛ کلید روز ۲۰"),
        new("DayKey", "21", 3, "گروه ۴؛ کلید روز ۲۱"),
        new("DayKey", "22", 5, "گروه ۴؛ کلید روز ۲۲"),
        new("DayKey", "23", 6, "گروه ۴؛ کلید روز ۲۳"),
        new("DayKey", "24", 8, "گروه ۴؛ کلید روز ۲۴"),
        new("DayKey", "25", 4, "گروه ۴؛ کلید روز ۲۵"),
        new("DayKey", "26", 1, "گروه ۴؛ کلید روز ۲۶"),
        new("DayKey", "27", 9, "گروه ۴؛ کلید روز ۲۷"),
        new("DayKey", "28", 2, "گروه ۴؛ کلید روز ۲۸"),
        new("DayKey", "29", 5, "گروه ۴؛ کلید روز ۲۹"),
        new("DayKey", "30", 8, "گروه ۴؛ کلید روز ۳۰")
    ];

    public static async Task SeedAsync(HRPortalDbContext db)
    {
        var existingProducts = await db.ProductWarrantyProducts
            .Select(x => x.Code).ToListAsync();
        var productCodes = existingProducts.ToHashSet(StringComparer.Ordinal);
        foreach (var row in Products)
        {
            if (!productCodes.Add(row.Code)) continue;

            db.ProductWarrantyProducts.Add(new WarrantyProduct
            {
                Code = row.Code,
                Title = row.Title,
                Description = $"شماره فنی: {row.NoFani} | شماره فنی سامت: {row.NoFaniSamt} | برچسب تکراری: {row.DuplicateLabel} | تعداد بسته‌بندی: {row.QtyPacking} | تعداد پالت: {row.QtyPallet}",
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow,
                UpdatedAtUtc = DateTime.UtcNow
            });
        }

        var existingMappings = await db.ProductWarrantyDateCodeMappings
            .Select(x => new { x.CodeType, x.EncodedCode }).ToListAsync();
        var mappingKeys = existingMappings
            .Select(x => x.CodeType + "\u001f" + x.EncodedCode)
            .ToHashSet(StringComparer.Ordinal);

        foreach (var row in Mappings)
        {
            if (!mappingKeys.Add(row.Type + "\u001f" + row.EncodedCode)) continue;

            db.ProductWarrantyDateCodeMappings.Add(new WarrantyDateCodeMapping
            {
                CodeType = row.Type,
                EncodedCode = row.EncodedCode,
                DecodedValue = row.DecodedValue,
                Title = row.Title,
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow
            });
        }

        await db.SaveChangesAsync();
    }
}
