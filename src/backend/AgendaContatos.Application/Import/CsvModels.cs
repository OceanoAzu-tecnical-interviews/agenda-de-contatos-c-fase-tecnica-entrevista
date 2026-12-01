namespace AgendaContatos.Application.Import;

/// <summary>Uma linha de dados. <see cref="Line"/> e a linha fisica do arquivo onde o registro comeca (cabecalho = 1).</summary>
public sealed record CsvRow(int Line, IReadOnlyList<string> Fields);

public sealed record CsvTable(char Delimiter, IReadOnlyList<string> Header, IReadOnlyList<CsvRow> Rows);

/// <summary>O arquivo inteiro nao pode ser interpretado (vazio, aspas sem fechar...). Diferente de uma linha invalida.</summary>
public sealed class CsvFormatException : Exception
{
    public CsvFormatException(string message, int? line = null) : base(message)
    {
        Line = line;
    }

    public int? Line { get; }
}
