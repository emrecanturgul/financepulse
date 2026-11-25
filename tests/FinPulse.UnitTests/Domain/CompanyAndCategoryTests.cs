using FinPulse.Domain.Entities;
using FinPulse.Domain.Enums;
using FinPulse.Domain.ValueObjects;

namespace FinPulse.UnitTests.Domain;

public sealed class CompanyAndCategoryTests
{
    private static readonly DateTimeOffset UtcNow = new(2026, 11, 25, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Company_reports_in_try_and_trims_its_fields()
    {
        var company = new Company("  Örnek Tekstil A.Ş. ", "  1234567890 ", UtcNow);

        Assert.Equal("Örnek Tekstil A.Ş.", company.Name);
        Assert.Equal("1234567890", company.TaxNumber);
        Assert.Equal(CurrencyCode.TRY, company.BaseCurrency);
    }

    [Fact]
    public void Blank_tax_number_becomes_null()
    {
        Assert.Null(new Company("A", "  ", UtcNow).TaxNumber);
    }

    [Fact]
    public void Company_without_name_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => new Company(" ", null, UtcNow));
    }

    [Fact]
    public void Company_with_local_time_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => new Company("A", null, UtcNow.ToOffset(TimeSpan.FromHours(3))));
    }

    [Fact]
    public void Category_without_company_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => new Category(Guid.Empty, "Kira", CategoryType.Expense));
    }

    [Fact]
    public void Category_without_name_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => new Category(Guid.NewGuid(), "  ", CategoryType.Expense));
    }

    [Fact]
    public void Category_with_undefined_type_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Category(Guid.NewGuid(), "Kira", (CategoryType)0));
    }
}
