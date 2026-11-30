using System.Text;

namespace AgendaContatos.Application.Import;

/// <summary>
/// Parser CSV proprio (sem biblioteca): le o texto inteiro e devolve cabecalho e linhas.
/// Regras: separador "," ou ";" detectado pelo cabecalho; aspas no padrao RFC 4180 (inclui "" e quebra
/// de linha dentro de campo); remove BOM; ignora linhas em branco mantendo a numeracao fisica.
/// Nao valida o numero de colunas nem o conteudo: isso e responsabilidade de quem interpreta o arquivo.
/// </summary>
public static class CsvParser
{
    private const char Quote = '"';
    private const char Bom = '﻿';

    public static CsvTable Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (text.Length > 0 && text[0] == Bom)
            text = text[1..];

        var delimiter = DetectDelimiter(text);
        var records = ReadRecords(text, delimiter);

        if (records.Count == 0)
            throw new CsvFormatException("O arquivo está vazio.");

        return new CsvTable(delimiter, records[0].Fields, records.Skip(1).ToList());
    }

    /// <summary>Olha so a primeira linha com conteudo e conta ";" e "," fora de aspas. Empate ou nenhum: ",".</summary>
    private static char DetectDelimiter(string text)
    {
        var i = 0;
        while (i < text.Length && text[i] is '\r' or '\n')
            i++;

        int commas = 0, semicolons = 0;
        var inQuotes = false;

        for (; i < text.Length; i++)
        {
            var c = text[i];

            if (c == Quote)
                inQuotes = !inQuotes; // "" dentro de aspas alterna duas vezes e se anula
            else if (!inQuotes && c is '\r' or '\n')
                break;
            else if (!inQuotes && c == ',')
                commas++;
            else if (!inQuotes && c == ';')
                semicolons++;
        }

        return semicolons > commas ? ';' : ',';
    }

    private static List<CsvRow> ReadRecords(string text, char delimiter)
    {
        var rows = new List<CsvRow>();
        var fields = new List<string>();
        var field = new StringBuilder();

        var line = 1;          // linha fisica atual
        var recordLine = 1;    // linha onde o registro atual comecou
        var quoteOpenedAt = 0; // linha onde a aspas atual abriu (para a mensagem de erro)
        var inQuotes = false;
        var wasQuoted = false;       // o campo atual veio entre aspas (nao sofre trim)
        var recordHasContent = false; // distingue linha em branco de linha com campos vazios

        void EndField()
        {
            var value = field.ToString();
            fields.Add(wasQuoted ? value : value.Trim());
            field.Clear();
            wasQuoted = false;
        }

        void EndRecord()
        {
            if (recordHasContent)
            {
                EndField();
                rows.Add(new CsvRow(recordLine, fields.ToList()));
            }

            fields.Clear();
            field.Clear();
            wasQuoted = false;
            recordHasContent = false;
        }

        var i = 0;
        while (i < text.Length)
        {
            var c = text[i];

            if (inQuotes)
            {
                if (c == Quote)
                {
                    if (i + 1 < text.Length && text[i + 1] == Quote)
                    {
                        field.Append(Quote); // "" vira uma aspas literal
                        i += 2;
                        continue;
                    }

                    inQuotes = false;
                    i++;

                    // Depois de fechar as aspas so pode vir espaco e entao separador, fim de linha ou fim do arquivo.
                    var j = i;
                    while (j < text.Length && text[j] is ' ' or '\t')
                        j++;

                    if (j < text.Length && text[j] != delimiter && text[j] is not ('\r' or '\n'))
                        throw new CsvFormatException("Texto inesperado depois do fechamento das aspas.", line);

                    i = j;
                    continue;
                }

                if (c == '\r')
                {
                    // CRLF dentro de aspas: o '\n' seguinte e quem conta a linha.
                    if (i + 1 < text.Length && text[i + 1] == '\n')
                    {
                        i++;
                        continue;
                    }

                    field.Append('\n');
                    line++;
                    i++;
                    continue;
                }

                if (c == '\n')
                    line++;

                field.Append(c);
                i++;
                continue;
            }

            if (c == Quote && !wasQuoted && string.IsNullOrWhiteSpace(field.ToString()))
            {
                // Abre aspas so no inicio do campo; uma aspas no meio de um texto sem aspas e literal.
                field.Clear();
                inQuotes = true;
                wasQuoted = true;
                recordHasContent = true;
                quoteOpenedAt = line;
                i++;
                continue;
            }

            if (c == delimiter)
            {
                recordHasContent = true;
                EndField();
                i++;
                continue;
            }

            if (c is '\r' or '\n')
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                    i++; // CRLF conta como uma quebra so

                EndRecord();
                line++;
                recordLine = line;
                i++;
                continue;
            }

            field.Append(c);
            if (!char.IsWhiteSpace(c))
                recordHasContent = true;
            i++;
        }

        if (inQuotes)
            throw new CsvFormatException("Aspas abertas e nunca fechadas.", quoteOpenedAt);

        EndRecord();
        return rows;
    }
}
