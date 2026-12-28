using System.Globalization;
using System.Text;

namespace FinPulse.DemoData.Generation;

// Free-text descriptions for the category classifier of task 101a (task 46a). The label is the row's own category.
// Runs last and only touches the text, so dates, amounts and anomalies stay as they were.
public sealed partial class DemoDataGenerator
{
    // Shares of rows with the flaws of real bank and accounting text.
    private const double VagueShare = 0.06;
    private const double UpperCaseShare = 0.25;
    private const double AsciiShare = 0.20;
    private const double TypoShare = 0.08;

    private static readonly CultureInfo Turkish = new("tr-TR");

    // {taraf} customer or supplier, {ay} month name, {yil} year, {no} document number.
    private static readonly Dictionary<string, string[]> Templates = new()
    {
        [DemoCategories.Sales] =
        [
            "Satış faturası - {taraf}", "{taraf} fatura tahsilatı", "Gelen EFT {taraf} fatura no {no}", "{taraf} cari hesap tahsilatı",
            "Koli satışı {taraf}", "Ambalaj ürünleri satış bedeli {taraf}", "{taraf} sipariş {no} ödemesi", "Gelen havale {taraf} {ay} siparişi",
            "{taraf} çek tahsilatı", "Mal bedeli {taraf} irsaliye {no}",
        ],
        [DemoCategories.Payroll] =
        [
            "Maaş ödemesi {ay} {yil}", "{ay} {yil} personel maaşları", "Personel ücret ödemesi {ay}", "Toplu maaş ödemesi {ay} {yil}",
            "{ay} ayı ücret bordrosu", "Çalışan maaş transferi {ay}",
        ],
        [DemoCategories.Rent] =
        [
            "Kira ödemesi {ay} {yil}", "Fabrika kira bedeli {ay}", "{ay} {yil} işyeri kirası", "Depo ve üretim alanı kirası {ay}",
            "Kira bedeli {ay} ayı",
        ],
        [DemoCategories.RawMaterial] =
        [
            "Hammadde alımı - {taraf}", "{taraf} kraft kağıt alımı", "Oluklu mukavva levha {taraf}", "{taraf} mal alım faturası {no}",
            "Karton bobin alımı {taraf}", "Tutkal ve mürekkep alımı {taraf}", "Giden EFT {taraf} fatura no {no}", "{taraf} cari hesap ödemesi",
            "Polietilen film {taraf} irsaliye {no}", "{taraf} çek ödemesi",
        ],
        [DemoCategories.Energy] =
        [
            "Elektrik faturası {ay} {yil}", "Doğalgaz faturası {ay}", "{ay} elektrik ve doğalgaz bedeli", "Enerji tüketim bedeli {ay} {yil}",
            "Otomatik ödeme elektrik abone {no}",
        ],
        [DemoCategories.Tax] =
        [
            "KDV ödemesi {ay} {yil}", "SGK prim ödemesi {ay}", "Vergi dairesi tahsilatı {ay} {yil}", "Muhtasar beyanname ödemesi {ay}",
            "KDV ve SGK ödemesi {ay} {yil}", "Vergi tahakkuk no {no}",
        ],
        [DemoCategories.Import] =
        [
            "Yurt dışı tedarikçi ödemesi", "İthalat bedeli proforma {no}", "SWIFT transferi fatura {no}", "Yurt dışı mal alımı USD transfer",
            "İthal selüloz bedeli {no}", "Akreditif ödemesi {no}", "Dış ticaret ödemesi invoice {no}",
        ],
        [DemoCategories.General] =
        [
            "Ofis kırtasiye alımı", "Nakliye bedeli {no}", "Kargo gideri {ay}", "Temizlik malzemesi alımı", "Muhasebe hizmet bedeli {ay}",
            "Yemek kartı yüklemesi {ay}", "Araç yakıt gideri", "İnternet ve telefon faturası {ay}", "Bakım onarım faturası {no}",
            "Yazılım lisans ödemesi", "Seyahat ve konaklama gideri",
        ],
    };

    // Texts that say nothing about the category; even a person could not label them. They cap the reachable accuracy.
    private static readonly string[] VagueIncome = ["Gelen EFT", "Gelen havale {no}", "Hesaba para girişi"];
    private static readonly string[] VagueExpense = ["Giden EFT {no}", "Fatura ödemesi {no}", "Havale", "Ödeme {ay}", "Tedarikçi ödemesi"];

    private List<PlannedTransaction> WriteDescriptions(List<PlannedTransaction> sortedRows)
    {
        var s = Stream(12);
        var result = new List<PlannedTransaction>(sortedRows.Count);

        for (var i = 0; i < sortedRows.Count; i++)
        {
            var row = sortedRows[i];
            // The duplicate-payment anomaly is two identical rows, so the second one must repeat the text as well.
            var text = i > 0 && row == sortedRows[i - 1] ? result[i - 1].Description : Describe(s, row);
            result.Add(row with { Description = text });
        }

        return result;
    }

    private static string Describe(Sampler s, PlannedTransaction row)
    {
        var vague = row.CategoryName == DemoCategories.Sales ? VagueIncome : VagueExpense;
        var pool = s.NextDouble() < VagueShare ? vague : Templates[row.CategoryName];

        var text = pool[s.NextInt(0, pool.Length)]
            .Replace("{taraf}", row.Party)
            .Replace("{ay}", Turkish.DateTimeFormat.GetMonthName(row.Date.Month))
            .Replace("{yil}", row.Date.Year.ToString(CultureInfo.InvariantCulture))
            .Replace("{no}", s.NextInt(10_000, 100_000).ToString(CultureInfo.InvariantCulture));

        if (s.NextDouble() < TypoShare)
            text = DropOneLetter(s, text);
        // Turkish casing on purpose: "i" must become "İ", as bank systems print it.
        if (s.NextDouble() < UpperCaseShare)
            text = text.ToUpper(Turkish);
        if (s.NextDouble() < AsciiShare)
            text = ToAscii(text);

        return text;
    }

    private static string DropOneLetter(Sampler s, string text)
    {
        // Digits stay intact: a wrong customer or document number would be a data error, not a typo.
        var letters = Enumerable.Range(1, text.Length - 1).Where(i => char.IsLetter(text[i])).ToList();
        return text.Remove(letters[s.NextInt(0, letters.Count)], 1);
    }

    // Many bank exports cannot carry Turkish letters.
    private static string ToAscii(string text)
    {
        const string from = "çğıöşüÇĞİÖŞÜ";
        const string to = "cgiosuCGIOSU";
        var result = new StringBuilder(text);
        for (var i = 0; i < from.Length; i++)
            result.Replace(from[i], to[i]);
        return result.ToString();
    }
}
