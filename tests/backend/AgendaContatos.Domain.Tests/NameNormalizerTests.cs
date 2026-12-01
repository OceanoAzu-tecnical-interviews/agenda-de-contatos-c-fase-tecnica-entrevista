using AgendaContatos.Domain.Exceptions;
using AgendaContatos.Domain.Normalization;

namespace AgendaContatos.Domain.Tests;

public class NameNormalizerTests
{
    [Theory]
    [InlineData("Maria Silva", "Maria Silva")]
    [InlineData("  Maria   da   Silva  ", "Maria da Silva")]
    [InlineData("Maria\tSilva\n", "Maria Silva")]
    [InlineData("Maria Silva", "Maria Silva")] // espaco nao separavel
    public void Normalize_TrimsAndCollapsesWhitespace(string input, string expected)
    {
        Assert.Equal(expected, NameNormalizer.Normalize(input));
    }

    [Theory]
    [InlineData("McDonald DA Silva")]
    [InlineData("José d'Ávila")]
    public void Normalize_KeepsLettersAsTyped(string input)
    {
        Assert.Equal(input, NameNormalizer.Normalize(input));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   \t\n ")]
    public void Normalize_EmptyName_IsRejectedOnNameField(string? input)
    {
        var ex = Assert.Throws<InvalidContactException>(() => NameNormalizer.Normalize(input));

        Assert.Equal("name", ex.Field);
    }

    [Fact]
    public void Normalize_NameLimit_Is200Characters()
    {
        var ok = new string('a', NameNormalizer.MaxLength);
        var tooLong = new string('a', NameNormalizer.MaxLength + 1);

        Assert.Equal(ok, NameNormalizer.Normalize(ok));
        Assert.Throws<InvalidContactException>(() => NameNormalizer.Normalize(tooLong));
    }
}
