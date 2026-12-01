using AgendaContatos.Domain.Entities;
using AgendaContatos.Domain.Exceptions;
using AgendaContatos.Domain.ValueObjects;

namespace AgendaContatos.Domain.Tests;

public class ContactTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly Phone DefaultPhone = Phone.Create("55", "(11) 98765-4321");

    private static Contact NewContact() => Contact.Create("Maria Silva", "maria@email.com", DefaultPhone);

    [Fact]
    public void Create_WithValidData_StartsActive()
    {
        var contact = NewContact();

        Assert.NotEqual(Guid.Empty, contact.Id);
        Assert.Equal("Maria Silva", contact.Name);
        Assert.Equal("maria@email.com", contact.Email);
        Assert.Equal(DefaultPhone, contact.Phone);
        Assert.False(contact.IsDeleted);
        Assert.Null(contact.DeletedAt);
    }

    [Theory]
    [InlineData("", "maria@email.com")]
    [InlineData("   ", "maria@email.com")]
    [InlineData("Maria", "")]
    [InlineData("Maria", "sem-arroba")]
    [InlineData("Maria", "maria@")]
    [InlineData("Maria", "@email.com")]
    [InlineData("Maria", "maria@email")]
    [InlineData("Maria", "ma ria@email.com")]
    public void Create_WithInvalidNameOrEmail_IsRejected(string name, string email)
    {
        Assert.Throws<InvalidContactException>(() => Contact.Create(name, email, DefaultPhone));
    }

    [Fact]
    public void Delete_MarksDeletedAt()
    {
        var contact = NewContact();

        contact.Delete(Now);

        Assert.True(contact.IsDeleted);
        Assert.Equal(Now, contact.DeletedAt);
    }

    [Fact]
    public void Delete_AlreadyDeleted_IsRejected()
    {
        var contact = NewContact();
        contact.Delete(Now);

        Assert.Throws<InvalidContactOperationException>(() => contact.Delete(Now.AddDays(1)));
    }

    [Fact]
    public void Restore_WithinWindow_ReactivatesContact()
    {
        var contact = NewContact();
        contact.Delete(Now);

        contact.Restore(Now.AddDays(10));

        Assert.False(contact.IsDeleted);
        Assert.Null(contact.DeletedAt);
    }

    [Fact]
    public void Restore_OnExactly30thDay_IsAllowed()
    {
        var contact = NewContact();
        contact.Delete(Now);

        contact.Restore(Now.AddDays(30));

        Assert.False(contact.IsDeleted);
    }

    [Fact]
    public void Restore_AfterWindow_IsRejected()
    {
        var contact = NewContact();
        contact.Delete(Now);

        Assert.Throws<InvalidContactOperationException>(
            () => contact.Restore(Now.AddDays(30).AddSeconds(1)));
        Assert.True(contact.IsDeleted);
    }

    [Fact]
    public void Restore_ActiveContact_IsRejected()
    {
        var contact = NewContact();

        Assert.Throws<InvalidContactOperationException>(() => contact.Restore(Now));
    }

    [Fact]
    public void Restore_WithNewPhone_ReplacesPhone()
    {
        var contact = NewContact();
        contact.Delete(Now);
        var newPhone = Phone.Create("55", "21 99999-8888");

        contact.Restore(Now.AddDays(1), newPhone);

        Assert.Equal(newPhone, contact.Phone);
        Assert.False(contact.IsDeleted);
    }

    [Fact]
    public void IsPurgeable_FalseWhileActiveOrInsideWindow_TrueAfter()
    {
        var contact = NewContact();
        Assert.False(contact.IsPurgeable(Now.AddDays(100)));

        contact.Delete(Now);

        Assert.False(contact.IsPurgeable(Now.AddDays(30)));
        Assert.True(contact.IsPurgeable(Now.AddDays(30).AddSeconds(1)));
    }

    [Fact]
    public void IsRestorable_IsOppositeOfPurgeableForDeletedContact()
    {
        var contact = NewContact();
        Assert.False(contact.IsRestorable(Now)); // ativo: nada a restaurar

        contact.Delete(Now);

        Assert.True(contact.IsRestorable(Now.AddDays(30)));
        Assert.False(contact.IsRestorable(Now.AddDays(30).AddSeconds(1)));
    }

    [Theory]
    [InlineData("", "maria@email.com", "name")]
    [InlineData("Maria", "sem-arroba", "email")]
    public void Create_InvalidData_ReportsWhichFieldFailed(string name, string email, string expectedField)
    {
        var ex = Assert.Throws<InvalidContactException>(() => Contact.Create(name, email, DefaultPhone));

        Assert.Equal(expectedField, ex.Field);
    }

    [Fact]
    public void Create_NormalizesNameAndEmail()
    {
        var contact = Contact.Create("  Maria   da  Silva ", "  MARIA@Email.COM ", DefaultPhone);

        Assert.Equal("Maria da Silva", contact.Name);
        Assert.Equal("maria@email.com", contact.Email);
    }

    // ---------- Update ----------

    [Fact]
    public void Update_ChangesNameEmailAndPhone_WithTheSameNormalizationAsCreate()
    {
        var contact = NewContact();
        var newPhone = Phone.Create("351", "912 345 678");

        contact.Update("  Maria   Souza ", "MARIA.SOUZA@Email.com", newPhone);

        Assert.Equal("Maria Souza", contact.Name);
        Assert.Equal("maria.souza@email.com", contact.Email);
        Assert.Equal(newPhone, contact.Phone);
    }

    [Theory]
    [InlineData("", "maria@email.com")]
    [InlineData("Maria", "sem-arroba")]
    public void Update_WithInvalidNameOrEmail_IsRejectedAndKeepsTheOldData(string name, string email)
    {
        var contact = NewContact();

        Assert.Throws<InvalidContactException>(() => contact.Update(name, email, Phone.Create("351", "912345678")));

        Assert.Equal("Maria Silva", contact.Name);
        Assert.Equal("maria@email.com", contact.Email);
        Assert.Equal(DefaultPhone, contact.Phone);
    }

    [Fact]
    public void Update_OfDeletedContact_IsRejected()
    {
        var contact = NewContact();
        contact.Delete(Now);

        Assert.Throws<InvalidContactOperationException>(() => contact.Update("Outro", "outro@email.com", DefaultPhone));
        Assert.Equal("Maria Silva", contact.Name);
    }
}
