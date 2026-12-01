namespace AgendaContatos.Application.Purge;

/// <summary>
/// Calcula quando o expurgo diario roda. Funcao pura (recebe "agora"), para ser testada sem esperar relogio.
/// O horario e o do relogio de parede de um fuso (ex.: 00:00 em America/Sao_Paulo), nao de UTC.
/// </summary>
public static class PurgeSchedule
{
    /// <summary>Proximo instante ESTRITAMENTE depois de <paramref name="now"/> em que o relogio do fuso marca <paramref name="runAt"/>.</summary>
    public static DateTimeOffset NextRun(DateTimeOffset now, TimeZoneInfo zone, TimeOnly runAt)
    {
        var localNow = TimeZoneInfo.ConvertTime(now, zone).DateTime;
        var candidate = localNow.Date + runAt.ToTimeSpan();

        // Estritamente depois: se ja e (ou passou) o horario de hoje, vale o de amanha.
        // Comparar em UTC evita errar na hora repetida do fim do horario de verao.
        while (ToUtc(candidate, zone) <= now)
            candidate = candidate.AddDays(1);

        return ToUtc(candidate, zone);
    }

    private static DateTimeOffset ToUtc(DateTime local, TimeZoneInfo zone)
    {
        // Horario que nao existe (salto do horario de verao): usa o primeiro instante valido depois dele.
        while (zone.IsInvalidTime(local))
            local = local.AddMinutes(1);

        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), zone), TimeSpan.Zero);
    }
}
