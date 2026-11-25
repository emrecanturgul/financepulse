using FinPulse.Domain.Enums;

namespace FinPulse.Domain.Entities;

public sealed class User
{
    public Guid Id { get; private set; }
    public Guid CompanyId { get; private set; }
    public string Email { get; private set; } = null!;

    // Hashing happens in Infrastructure (task 30); the domain only refuses to hold an empty value.
    public string PasswordHash { get; private set; } = null!;

    public string FullName { get; private set; } = null!;
    public UserRole Role { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    // For EF Core materialization only.
    private User() { }

    public User(
        Guid companyId,
        string email,
        string passwordHash,
        string fullName,
        UserRole role,
        DateTimeOffset createdAt)
    {
        if (companyId == Guid.Empty)
            throw new ArgumentException("CompanyId is required.", nameof(companyId));

        // Only a sanity check; full format validation belongs to the request validator (task 27).
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
            throw new ArgumentException("A valid email is required.", nameof(email));

        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new ArgumentException("Password hash is required.", nameof(passwordHash));

        if (string.IsNullOrWhiteSpace(fullName))
            throw new ArgumentException("Full name is required.", nameof(fullName));

        if (!Enum.IsDefined(role))
            throw new ArgumentOutOfRangeException(nameof(role), role, "Unknown role.");

        if (createdAt.Offset != TimeSpan.Zero)
            throw new ArgumentException("CreatedAt must be UTC.", nameof(createdAt));

        Id = Guid.CreateVersion7();
        CompanyId = companyId;
        Email = NormalizeEmail(email);
        PasswordHash = passwordHash;
        FullName = fullName.Trim();
        Role = role;
        CreatedAt = createdAt;
    }

    // Normalized so the unique index treats "Ali@X.com" and "ali@x.com" as the same user.
    // Public so lookups (login, duplicate check) normalize exactly the same way as storage.
    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    // Used for password changes and for upgrading old hashes after a successful login (SuccessRehashNeeded).
    public void ChangePasswordHash(string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new ArgumentException("Password hash is required.", nameof(passwordHash));

        PasswordHash = passwordHash;
    }
}
