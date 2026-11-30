using AgendaContatos.Application.Contacts;
using AgendaContatos.Application.Exceptions;
using AgendaContatos.Domain.Entities;
using AgendaContatos.Domain.Exceptions;
using AgendaContatos.Domain.ValueObjects;

namespace AgendaContatos.Application.Import;

/// <summary>
/// Importa contatos de um CSV de forma resiliente: uma linha ruim nunca derruba as outras.
/// Todo erro de UMA linha vira um item do relatorio; so um arquivo inutilizavel (vazio, sem as colunas
/// obrigatorias, aspas abertas, acima do limite) lanca <see cref="CsvFormatException"/>.
/// A normalizacao e as regras de e-mail, nome e telefone sao as do dominio (as mesmas do formulario e da API).
/// </summary>
public sealed class ContactImportService(IContactRepository contacts, ICountryRepository countries)
{
    /// <summary>Limite de linhas por arquivo, para o upload nao virar vetor de abuso.</summary>
    public const int MaxRows = 5000;

    private static readonly string[] RequiredColumns = ["nome", "email", "ddi", "telefone"];

    public async Task<ImportResult> ImportAsync(string csvText, CancellationToken ct = default)
    {
        var table = CsvParser.Parse(csvText);
        var columns = MapColumns(table.Header);

        if (table.Rows.Count > MaxRows)
            throw new CsvFormatException($"O arquivo tem {table.Rows.Count} linhas; o máximo é {MaxRows}.");

        var issues = new List<ImportRowIssue>();
        var rawByLine = new Dictionary<int, ImportRowIssue>(); // valores originais, para a tela de correcao

        // 1) Valida cada linha isoladamente (formato). Nada e gravado ainda.
        var candidates = await BuildCandidatesAsync(table, columns, issues, rawByLine, ct);

        // 2) Uma unica consulta traz quem ja ocupa os telefones do arquivo.
        var existing = candidates.Count == 0
            ? new Dictionary<string, Contact>()
            : await contacts.GetActiveByPhonesAsync(
                candidates.Select(c => c.Contact.Phone).DistinctBy(p => p.Normalized).ToList(), ct);

        // 3) Classifica na ordem do arquivo: a primeira ocorrencia de um telefone vence.
        var toImport = ClassifyAgainstExisting(candidates, existing, issues);

        // 4) Grava.
        var imported = await SaveAsync(toImport, issues, ct);

        var ordered = issues.OrderBy(i => i.Line).Select(i => WithRawValues(i, rawByLine)).ToList();
        return new ImportResult(
            TotalRows: table.Rows.Count,
            Imported: imported,
            Ignored: ordered.Count(i => i.Status == ImportStatus.Ignored),
            Conflicts: ordered.Count(i => i.Status == ImportStatus.Conflict),
            Invalid: ordered.Count(i => i.Status == ImportStatus.Invalid),
            Issues: ordered);
    }

    /// <summary>Exige as 4 colunas, em qualquer ordem e sem diferenciar maiusculas; colunas extras sao ignoradas.</summary>
    private static Dictionary<string, int> MapColumns(IReadOnlyList<string> header)
    {
        var index = new Dictionary<string, int>();

        for (var i = 0; i < header.Count; i++)
        {
            var name = header[i].Trim().ToLowerInvariant();
            if (!index.TryAdd(name, i))
                throw new CsvFormatException($"Cabeçalho inválido: a coluna '{name}' aparece mais de uma vez.", 1);
        }

        var missing = RequiredColumns.Where(c => !index.ContainsKey(c)).ToList();
        if (missing.Count > 0)
            throw new CsvFormatException(
                $"Cabeçalho inválido: faltam as colunas {string.Join(", ", missing)}. " +
                $"Esperado: {string.Join(", ", RequiredColumns)}.", 1);

        return index;
    }

    private async Task<List<(int Line, Contact Contact)>> BuildCandidatesAsync(
        CsvTable table, Dictionary<string, int> columns, List<ImportRowIssue> issues,
        Dictionary<int, ImportRowIssue> rawByLine, CancellationToken ct)
    {
        var candidates = new List<(int Line, Contact Contact)>();
        var countryCache = new Dictionary<string, bool>(); // evita uma consulta por linha para o mesmo DDI

        foreach (var row in table.Rows)
        {
            ct.ThrowIfCancellationRequested();

            if (row.Fields.Count != table.Header.Count)
            {
                issues.Add(new ImportRowIssue(row.Line, ImportStatus.Invalid, null,
                    $"Esperadas {table.Header.Count} colunas, encontradas {row.Fields.Count}."));
                continue;
            }

            rawByLine[row.Line] = new ImportRowIssue(row.Line, ImportStatus.Invalid, null, string.Empty,
                row.Fields[columns["nome"]], row.Fields[columns["email"]],
                row.Fields[columns["ddi"]], row.Fields[columns["telefone"]]);

            try
            {
                var phone = Phone.Create(row.Fields[columns["ddi"]], row.Fields[columns["telefone"]]);

                if (!await CountryExistsAsync(phone.CountryCode, countryCache, ct))
                    throw new InvalidPhoneException($"Código de país '{phone.CountryCode}' não existe.");

                candidates.Add((row.Line, Contact.Create(row.Fields[columns["nome"]], row.Fields[columns["email"]], phone)));
            }
            catch (InvalidPhoneException ex)
            {
                issues.Add(new ImportRowIssue(row.Line, ImportStatus.Invalid, "phone", ex.Message));
            }
            catch (InvalidContactException ex)
            {
                issues.Add(new ImportRowIssue(row.Line, ImportStatus.Invalid, ex.Field, ex.Message));
            }
        }

        return candidates;
    }

    private static ImportRowIssue WithRawValues(ImportRowIssue issue, Dictionary<int, ImportRowIssue> rawByLine)
        => rawByLine.TryGetValue(issue.Line, out var raw)
            ? issue with { Name = raw.Name, Email = raw.Email, CountryCode = raw.CountryCode, PhoneNumber = raw.PhoneNumber }
            : issue;

    private async Task<bool> CountryExistsAsync(string countryCode, Dictionary<string, bool> cache, CancellationToken ct)
    {
        if (!cache.TryGetValue(countryCode, out var exists))
        {
            exists = await countries.CountryCodeExistsAsync(countryCode, ct);
            cache[countryCode] = exists;
        }

        return exists;
    }

    private static List<(int Line, Contact Contact)> ClassifyAgainstExisting(
        List<(int Line, Contact Contact)> candidates,
        IReadOnlyDictionary<string, Contact> existing,
        List<ImportRowIssue> issues)
    {
        var accepted = new Dictionary<string, Contact>(); // quem ja entrou ESTE arquivo
        var toImport = new List<(int Line, Contact Contact)>();

        foreach (var (line, contact) in candidates)
        {
            var key = contact.Phone.Normalized;

            if (existing.TryGetValue(key, out var owner) || accepted.TryGetValue(key, out owner))
            {
                issues.Add(IsSameContact(owner, contact)
                    ? new ImportRowIssue(line, ImportStatus.Ignored, null, "Contato idêntico já existe; linha ignorada.")
                    : new ImportRowIssue(line, ImportStatus.Conflict, "phone", "Telefone já cadastrado."));
                continue;
            }

            accepted[key] = contact;
            toImport.Add((line, contact));
        }

        return toImport;
    }

    /// <summary>Mesmo contato = mesmo nome (sem diferenciar maiusculas) e mesmo e-mail (ja normalizado).</summary>
    private static bool IsSameContact(Contact a, Contact b)
        => string.Equals(a.Name, b.Name, StringComparison.OrdinalIgnoreCase)
           && string.Equals(a.Email, b.Email, StringComparison.Ordinal);

    private async Task<int> SaveAsync(
        List<(int Line, Contact Contact)> toImport, List<ImportRowIssue> issues, CancellationToken ct)
    {
        if (toImport.Count == 0)
            return 0;

        // Caminho normal: tudo num lote so (uma transacao).
        foreach (var (_, contact) in toImport)
            await contacts.AddAsync(contact, ct);

        try
        {
            await contacts.SaveChangesAsync(ct);
            return toImport.Count;
        }
        catch (PhoneAlreadyRegisteredException)
        {
            // Corrida: outra requisicao ocupou um telefone depois da nossa verificacao e o indice unico
            // recusou o lote inteiro. Regrava uma a uma para que so a linha em conflito falhe.
            contacts.ResetTracking();
        }

        var saved = 0;
        foreach (var (line, contact) in toImport)
        {
            await contacts.AddAsync(contact, ct);
            try
            {
                await contacts.SaveChangesAsync(ct);
                saved++;
            }
            catch (PhoneAlreadyRegisteredException)
            {
                contacts.ResetTracking();
                issues.Add(new ImportRowIssue(line, ImportStatus.Conflict, "phone", "Telefone já cadastrado."));
            }
        }

        return saved;
    }
}
