using FinPulse.Application.Features.Auth.Login;
using FinPulse.Application.Features.Auth.Register;
using FinPulse.Application.Features.Users.CreateUser;
using FinPulse.Domain.Enums;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace FinPulse.UnitTests.Application;

public sealed class ValidatorTests : IDisposable
{
    private readonly ServiceProvider _provider = TestServices.Build();
    private readonly IServiceScope _scope;

    public ValidatorTests() => _scope = _provider.CreateScope();

    public void Dispose()
    {
        _scope.Dispose();
        _provider.Dispose();
    }

    private string[] InvalidFields<T>(T request) =>
        _scope.ServiceProvider.GetRequiredService<IValidator<T>>().Validate(request)
            .Errors.Select(e => e.PropertyName).Distinct().Order().ToArray();

    private static RegisterCommand ValidRegister() =>
        new("Örnek Tekstil A.Ş.", "Ayşe Yılmaz", "ayse@finpulse.local", "uzun-bir-parola");

    [Fact]
    public void Valid_registration_passes()
    {
        Assert.Empty(InvalidFields(ValidRegister()));
    }

    [Fact]
    public void Registration_reports_every_invalid_field_at_once()
    {
        var fields = InvalidFields(new RegisterCommand("", " ", "not-an-email", "short"));

        Assert.Equal(["CompanyName", "Email", "FullName", "Password"], fields);
    }

    [Theory]
    [InlineData(7, false)]
    [InlineData(8, true)]
    [InlineData(128, true)]
    [InlineData(129, false)]
    public void Registration_password_must_be_8_to_128_characters(int length, bool valid)
    {
        var fields = InvalidFields(ValidRegister() with { Password = new string('p', length) });

        Assert.Equal(valid, !fields.Contains("Password"));
    }

    [Fact]
    public void Registration_names_longer_than_the_columns_are_rejected()
    {
        var fields = InvalidFields(ValidRegister() with
        {
            CompanyName = new string('c', 201),
            FullName = new string('n', 201),
        });

        Assert.Equal(["CompanyName", "FullName"], fields);
    }

    [Fact]
    public void Registration_email_longer_than_254_is_rejected()
    {
        var email = new string('a', 250) + "@x.co";

        Assert.Equal(["Email"], InvalidFields(ValidRegister() with { Email = email }));
    }

    [Fact]
    public void Validation_messages_are_turkish_with_field_display_names()
    {
        var errors = _scope.ServiceProvider.GetRequiredService<IValidator<RegisterCommand>>()
            .Validate(ValidRegister() with { CompanyName = "" }).Errors;

        var message = Assert.Single(errors).ErrorMessage;
        Assert.Contains("Şirket adı", message);
        Assert.Contains("boş olmamalı", message);
    }

    [Fact]
    public void Login_accepts_short_legacy_passwords()
    {
        Assert.Empty(InvalidFields(new LoginCommand("a@finpulse.local", "x")));
    }

    [Fact]
    public void Login_rejects_passwords_over_128_characters()
    {
        // Upper bound keeps attackers from feeding PBKDF2 huge inputs.
        Assert.Equal(["Password"], InvalidFields(new LoginCommand("a@finpulse.local", new string('p', 129))));
    }

    [Fact]
    public void Login_requires_email_and_password()
    {
        Assert.Equal(["Email", "Password"], InvalidFields(new LoginCommand(" ", "")));
    }

    [Fact]
    public void Valid_create_user_passes()
    {
        Assert.Empty(InvalidFields(new CreateUserCommand("Veli", "veli@finpulse.local", "uzun-bir-parola", UserRole.Viewer)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(9)]
    public void Create_user_rejects_undefined_roles(int role)
    {
        var fields = InvalidFields(new CreateUserCommand("Veli", "veli@finpulse.local", "uzun-bir-parola", (UserRole)role));

        Assert.Equal(["Role"], fields);
    }

    [Fact]
    public void Create_user_uses_the_registration_password_rule()
    {
        var fields = InvalidFields(new CreateUserCommand("Veli", "veli@finpulse.local", "1234567", UserRole.Viewer));

        Assert.Equal(["Password"], fields);
    }
}
