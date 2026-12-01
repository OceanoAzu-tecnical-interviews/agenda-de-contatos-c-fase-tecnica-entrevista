namespace AgendaContatos.Application.Tests.Fakes;

/// <summary>Relogio controlavel pelo teste. Evita adicionar uma biblioteca so para isso.</summary>
public sealed class FakeTimeProvider(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan time) => _now += time;
}
