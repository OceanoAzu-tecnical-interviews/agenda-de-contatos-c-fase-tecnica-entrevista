using AgendaContatos.Domain.Exceptions;
using AgendaContatos.Domain.ValueObjects;

namespace AgendaContatos.Domain.Tests;

public class PhoneTests
{
    [Theory]
    [InlineData("(11) 98765-4321")]
    [InlineData("11987654321")]
    [InlineData("11 98765 4321")]
    [InlineData("+11 98765-4321")]
    public void Create_BrazilianMobile_NormalizesRegardlessOfFormatting(string input)
    {
        var phone = Phone.Create("55", input);

        Assert.Equal("5511987654321", phone.Normalized);
        Assert.Equal("55", phone.CountryCode);
        Assert.Equal("11987654321", phone.NationalNumber);
    }

    [Fact]
    public void Create_BrazilianLandline_IsAccepted()
    {
        var phone = Phone.Create("55", "(11) 3456-7890");

        Assert.Equal("551134567890", phone.Normalized);
    }

    [Theory]
    [InlineData("00 98765-4321")]
    [InlineData("20 98765-4321")]
    public void Create_NonexistentAreaCode_IsRejected(string input)
    {
        Assert.Throws<InvalidPhoneException>(() => Phone.Create("55", input));
    }

    [Fact]
    public void Create_MobileWithoutNinthDigit_IsRejected()
    {
        // 11 digitos, mas o terceiro nao e 9
        Assert.Throws<InvalidPhoneException>(() => Phone.Create("55", "11 88765-4321"));
    }

    [Theory]
    [InlineData("11 9876-43")]
    [InlineData("11 98765-43210")]
    [InlineData("")]
    [InlineData("abc")]
    public void Create_WrongLengthOrNoDigits_IsRejected(string input)
    {
        Assert.Throws<InvalidPhoneException>(() => Phone.Create("55", input));
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("1234")]
    public void Create_MalformedCountryCode_IsRejected(string countryCode)
    {
        Assert.Throws<InvalidPhoneException>(() => Phone.Create(countryCode, "11987654321"));
    }

    [Fact]
    public void Create_CountryCodeRepeatedInNumber_IsRejected()
    {
        // O usuario digitou o DDI no campo do numero: 55 + 55 11 98765-4321
        Assert.Throws<InvalidPhoneException>(() => Phone.Create("55", "55 11 98765-4321"));
    }

    [Fact]
    public void Create_SameNumberDifferentFormatting_AreEqual()
    {
        var a = Phone.Create("55", "(11) 98765-4321");
        var b = Phone.Create("55", "11987654321");

        Assert.Equal(a, b);
    }

    [Fact]
    public void Create_SameNationalNumberDifferentCountry_AreNotEqual()
    {
        var brazil = Phone.Create("55", "11987654321");
        var other = Phone.Create("351", "11987654321");

        Assert.NotEqual(brazil, other);
        Assert.NotEqual(brazil.Normalized, other.Normalized);
    }

    [Fact]
    public void Create_ForeignNumber_ValidatesOnlyDigitsAndTotalLength()
    {
        var phone = Phone.Create("351", "912 345 678");

        Assert.Equal("351912345678", phone.Normalized);
    }

    [Fact]
    public void Create_AnyWellFormedCountryCode_IsAccepted()
    {
        // A existencia do DDI na tabela de paises e verificada na Application, nao no dominio.
        var phone = Phone.Create("49", "1512 3456789");

        Assert.Equal("4915123456789", phone.Normalized);
    }
}
