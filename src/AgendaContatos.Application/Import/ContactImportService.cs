using AgendaContatos.Application.Contacts;

namespace AgendaContatos.Application.Import;

// Esqueleto: a implementacao vem no proximo commit (TDD).
public sealed class ContactImportService
{
    public const int MaxRows = 5000;

    public ContactImportService(IContactRepository contacts, ICountryRepository countries)
    {
    }

    public Task<ImportReport> ImportAsync(string csvText, CancellationToken ct = default)
        => throw new NotImplementedException();
}
