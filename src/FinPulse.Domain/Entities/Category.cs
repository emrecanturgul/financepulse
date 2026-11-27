using FinPulse.Domain.Enums;

namespace FinPulse.Domain.Entities;

public sealed class Category
{
    public Guid Id { get; private set; }
    public Guid CompanyId { get; private set; }
    public string Name { get; private set; } = null!;
    public CategoryType Type { get; private set; }

    // For EF Core materialization only.
    private Category() { }

    public Category(Guid companyId, string name, CategoryType type)
    {
        // Tenant isolation (task 117) depends on every row pointing at a real company.
        if (companyId == Guid.Empty)
            throw new ArgumentException("CompanyId is required.", nameof(companyId));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Category name is required.", nameof(name));

        if (!Enum.IsDefined(type))
            throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown category type.");

        Id = Guid.CreateVersion7();
        CompanyId = companyId;
        Name = name.Trim();
        Type = type;
    }

    // Only the name can change: switching income/expense would silently flip the sign of every past transaction.
    public void Rename(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Category name is required.", nameof(name));

        Name = name.Trim();
    }
}
