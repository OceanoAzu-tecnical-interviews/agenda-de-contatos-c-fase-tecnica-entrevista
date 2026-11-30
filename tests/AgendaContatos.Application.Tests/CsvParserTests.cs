using AgendaContatos.Application.Import;

namespace AgendaContatos.Application.Tests;

public class CsvParserTests
{
    private const string Header = "nome,email,ddi,telefone";

    [Fact]
    public void Parse_CommaSeparated_ReturnsHeaderAndRowsWithPhysicalLineNumbers()
    {
        var table = CsvParser.Parse(
            "nome,email,ddi,telefone\nMaria,maria@x.com,55,11987654321\nJoao,joao@x.com,55,21999998888\n");

        Assert.Equal(',', table.Delimiter);
        Assert.Equal(new[] { "nome", "email", "ddi", "telefone" }, table.Header);
        Assert.Equal(2, table.Rows.Count);
        Assert.Equal(2, table.Rows[0].Line);
        Assert.Equal(3, table.Rows[1].Line);
        Assert.Equal(new[] { "Maria", "maria@x.com", "55", "11987654321" }, table.Rows[0].Fields);
    }

    [Fact]
    public void Parse_SemicolonInHeader_UsesSemicolonAndKeepsCommasInData()
    {
        var table = CsvParser.Parse("nome;email;ddi;telefone\nSilva, Maria;maria@x.com;55;11987654321");

        Assert.Equal(';', table.Delimiter);
        Assert.Equal("Silva, Maria", table.Rows[0].Fields[0]);
        Assert.Equal(4, table.Rows[0].Fields.Count);
    }

    [Fact]
    public void Parse_SingleColumnHeader_DefaultsToComma()
    {
        var table = CsvParser.Parse("nome\nMaria");

        Assert.Equal(',', table.Delimiter);
    }

    [Fact]
    public void Parse_DelimiterInsideQuotedHeader_IsIgnoredWhenDetecting()
    {
        var table = CsvParser.Parse("\"nome;x\",email\nMaria,maria@x.com");

        Assert.Equal(',', table.Delimiter);
        Assert.Equal(new[] { "nome;x", "email" }, table.Header);
    }

    [Fact]
    public void Parse_QuotedFieldWithDelimiter_KeepsItInOneField()
    {
        var table = CsvParser.Parse(Header + "\n\"Silva, Maria\",maria@x.com,55,11987654321");

        Assert.Equal("Silva, Maria", table.Rows[0].Fields[0]);
        Assert.Equal(4, table.Rows[0].Fields.Count);
    }

    [Fact]
    public void Parse_EscapedQuoteInsideQuotedField_BecomesSingleQuote()
    {
        var table = CsvParser.Parse(Header + "\n\"Maria \"\"Mimi\"\" Silva\",maria@x.com,55,11987654321");

        Assert.Equal("Maria \"Mimi\" Silva", table.Rows[0].Fields[0]);
    }

    [Fact]
    public void Parse_QuotedFieldWithNewline_StaysOneRecordAndShiftsNextLineNumber()
    {
        var table = CsvParser.Parse(Header + "\n\"Maria\nSilva\",maria@x.com,55,11987654321\nJoao,joao@x.com,55,21999998888");

        Assert.Equal(2, table.Rows.Count);
        Assert.Equal("Maria\nSilva", table.Rows[0].Fields[0]);
        Assert.Equal(2, table.Rows[0].Line);
        Assert.Equal(4, table.Rows[1].Line); // a linha 3 faz parte do registro anterior
    }

    [Fact]
    public void Parse_Utf8Bom_IsRemoved()
    {
        var table = CsvParser.Parse("﻿nome,email\nMaria,maria@x.com");

        Assert.Equal(new[] { "nome", "email" }, table.Header);
    }

    [Theory]
    [InlineData("\r\n")]
    [InlineData("\n")]
    [InlineData("\r")]
    public void Parse_AnyLineEnding_IsAccepted(string eol)
    {
        var table = CsvParser.Parse($"{Header}{eol}Maria,maria@x.com,55,11987654321{eol}Joao,joao@x.com,55,21999998888{eol}");

        Assert.Equal(2, table.Rows.Count);
        Assert.Equal(3, table.Rows[1].Line);
    }

    [Fact]
    public void Parse_BlankLines_AreSkippedButLineNumbersStayPhysical()
    {
        var table = CsvParser.Parse(Header + "\n\nMaria,maria@x.com,55,11987654321\n   \n\nJoao,joao@x.com,55,21999998888\n");

        Assert.Equal(2, table.Rows.Count);
        Assert.Equal(3, table.Rows[0].Line);
        Assert.Equal(6, table.Rows[1].Line);
    }

    [Fact]
    public void Parse_NoTrailingNewline_StillReadsLastRow()
    {
        var table = CsvParser.Parse(Header + "\nMaria,maria@x.com,55,11987654321");

        Assert.Single(table.Rows);
    }

    [Fact]
    public void Parse_EmptyFields_AreKeptAsEmptyStrings()
    {
        var table = CsvParser.Parse(Header + "\nMaria,,55,\n,,,");

        Assert.Equal(new[] { "Maria", "", "55", "" }, table.Rows[0].Fields);
        Assert.Equal(new[] { "", "", "", "" }, table.Rows[1].Fields);
    }

    [Fact]
    public void Parse_RowWithDifferentFieldCount_IsReturnedAsIs()
    {
        // Validar o numero de colunas e responsabilidade de quem interpreta o cabecalho, nao do parser.
        var table = CsvParser.Parse(Header + "\nMaria,maria@x.com\nJoao,joao@x.com,55,2199,extra");

        Assert.Equal(2, table.Rows[0].Fields.Count);
        Assert.Equal(5, table.Rows[1].Fields.Count);
    }

    [Fact]
    public void Parse_UnquotedFieldsAreTrimmed_QuotedFieldsArePreserved()
    {
        var table = CsvParser.Parse(Header + "\n  Maria  , maria@x.com ,55,11987654321\n\"  Joao  \",joao@x.com,55,21999998888");

        Assert.Equal("Maria", table.Rows[0].Fields[0]);
        Assert.Equal("maria@x.com", table.Rows[0].Fields[1]);
        Assert.Equal("  Joao  ", table.Rows[1].Fields[0]);
    }

    [Fact]
    public void Parse_HeaderOnly_ReturnsNoRows()
    {
        var table = CsvParser.Parse(Header + "\n");

        Assert.Empty(table.Rows);
        Assert.Equal(4, table.Header.Count);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   \n\n  ")]
    public void Parse_EmptyOrBlankFile_ThrowsFormatException(string text)
    {
        Assert.Throws<CsvFormatException>(() => CsvParser.Parse(text));
    }

    [Fact]
    public void Parse_UnterminatedQuote_ThrowsReportingTheLineWhereItOpened()
    {
        var ex = Assert.Throws<CsvFormatException>(
            () => CsvParser.Parse(Header + "\nMaria,maria@x.com,55,11987654321\n\"Joao,joao@x.com,55,21999998888"));

        Assert.Equal(3, ex.Line);
    }

    [Fact]
    public void Parse_TextAfterClosingQuote_ThrowsFormatException()
    {
        var ex = Assert.Throws<CsvFormatException>(
            () => CsvParser.Parse(Header + "\n\"Maria\"x,maria@x.com,55,11987654321"));

        Assert.Equal(2, ex.Line);
    }

    [Fact]
    public void Parse_QuoteInsideUnquotedField_IsTreatedAsLiteral()
    {
        var table = CsvParser.Parse(Header + "\nMaria 5\" Silva,maria@x.com,55,11987654321");

        Assert.Equal("Maria 5\" Silva", table.Rows[0].Fields[0]);
    }

    [Fact]
    public void Parse_RandomInput_OnlyEverThrowsCsvFormatException()
    {
        // Entradas aleatorias com semente fixa (reproduzivel) sobre os caracteres que mais atrapalham um parser.
        var alphabet = new[] { "a", "b", " ", ",", ";", "\"", "\"\"", "\n", "\r", "\r\n", "\t" };
        var random = new Random(42);

        for (var n = 0; n < 20_000; n++)
        {
            var text = string.Concat(Enumerable.Range(0, random.Next(0, 40)).Select(_ => alphabet[random.Next(alphabet.Length)]));

            try
            {
                var table = CsvParser.Parse(text);
                Assert.All(table.Rows, row => Assert.True(row.Line >= 1));
            }
            catch (CsvFormatException)
            {
                // Esperado para arquivo vazio ou aspas mal formadas.
            }
        }
    }
}
