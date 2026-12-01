using AgendaContatos.Domain.Exceptions;
using AgendaContatos.Domain.Normalization;

namespace AgendaContatos.Domain.Tests;

public class EmailNormalizerTests
{
    [Theory]
    [InlineData("maria@email.com", "maria@email.com")]
    [InlineData("Maria@Email.COM", "maria@email.com")]
    [InlineData("  maria@email.com  ", "maria@email.com")]
    [InlineData("ana.souza+agenda@vendas.empresa.com.br", "ana.souza+agenda@vendas.empresa.com.br")]
    [InlineData("a_b-c@x-y.io", "a_b-c@x-y.io")]
    [InlineData("a@b.co", "a@b.co")]
    [InlineData("user123@sub1.dominio2.org", "user123@sub1.dominio2.org")]
    public void Normalize_ValidEmail_ReturnsTrimmedLowercase(string input, string expected)
    {
        Assert.Equal(expected, EmailNormalizer.Normalize(input));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("sem-arroba")]
    [InlineData("a@@b.com")]
    [InlineData("a@b@c.com")]
    [InlineData("@b.com")]
    [InlineData("a@")]
    [InlineData("a@b")]                 // dominio sem ponto
    [InlineData("a@b.c")]               // extensao com 1 letra
    [InlineData("a@b.c0m")]             // extensao com digito
    [InlineData("a@b.123")]
    [InlineData("a b@c.com")]           // espaco
    [InlineData("a\tb@c.com")]
    [InlineData(".a@b.com")]            // ponto no inicio da parte local
    [InlineData("a.@b.com")]            // ponto no fim da parte local
    [InlineData("a..b@c.com")]          // pontos seguidos
    [InlineData("a@.b.com")]            // rotulo vazio no dominio
    [InlineData("a@b..com")]
    [InlineData("a@b.com.")]
    [InlineData("a@-b.com")]            // hifen no inicio do rotulo
    [InlineData("a@b-.com")]            // hifen no fim do rotulo
    [InlineData("a!b@c.com")]           // caractere nao permitido
    [InlineData("a,b@c.com")]
    [InlineData("a(b)@c.com")]
    [InlineData("ação@email.com")]      // nao-ASCII
    [InlineData("a@émail.com")]
    public void Normalize_InvalidEmail_IsRejected(string? input)
    {
        Assert.Throws<InvalidContactException>(() => EmailNormalizer.Normalize(input));
    }

    [Fact]
    public void Normalize_InvalidEmail_ReportsEmailField()
    {
        var ex = Assert.Throws<InvalidContactException>(() => EmailNormalizer.Normalize("sem-arroba"));

        Assert.Equal("email", ex.Field);
    }

    [Fact]
    public void Normalize_LocalPartLimit_Is64Characters()
    {
        var ok = new string('a', 64) + "@email.com";
        var tooLong = new string('a', 65) + "@email.com";

        Assert.Equal(ok, EmailNormalizer.Normalize(ok));
        Assert.Throws<InvalidContactException>(() => EmailNormalizer.Normalize(tooLong));
    }

    [Fact]
    public void Normalize_DomainLabelLimit_Is63Characters()
    {
        var ok = "a@" + new string('b', 63) + ".com";
        var tooLong = "a@" + new string('b', 64) + ".com";

        Assert.Equal(ok, EmailNormalizer.Normalize(ok));
        Assert.Throws<InvalidContactException>(() => EmailNormalizer.Normalize(tooLong));
    }

    [Fact]
    public void Normalize_TotalLengthLimit_Is254Characters()
    {
        // 64 + "@" + labels de 63 separados por ponto, ajustado ao limite exato.
        var domainOk = string.Join('.', new string('b', 63), new string('c', 63), new string('d', 57), "com");
        var ok = new string('a', 64) + "@" + domainOk;
        Assert.Equal(254, ok.Length);

        Assert.Equal(ok, EmailNormalizer.Normalize(ok));
        Assert.Throws<InvalidContactException>(() => EmailNormalizer.Normalize("a" + ok));
    }
}
