using AgendaContatos.Application.Purge;

namespace AgendaContatos.Application.Tests;

public class PurgeScheduleTests
{
    private static readonly TimeZoneInfo Brasilia = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo"); // UTC-3, sem horario de verao
    private static readonly TimeOnly Midnight = new(0, 0);

    private static DateTimeOffset Utc(int month, int day, int hour, int minute = 0, int second = 0)
        => new(2026, month, day, hour, minute, second, TimeSpan.Zero);

    [Fact]
    public void NextRun_DuringTheDay_IsTheComingMidnightInTheLocalZone()
    {
        // 12:00 UTC = 09:00 em Brasilia -> proxima meia-noite local e 00:00 de 2/mar = 03:00 UTC
        var next = PurgeSchedule.NextRun(Utc(3, 1, 12), Brasilia, Midnight);

        Assert.Equal(Utc(3, 2, 3), next);
    }

    [Fact]
    public void NextRun_OneMinuteBeforeTheRunTime_IsOneMinuteAway()
    {
        var now = Utc(3, 2, 2, 59); // 23:59 de 1/mar em Brasilia

        Assert.Equal(TimeSpan.FromMinutes(1), PurgeSchedule.NextRun(now, Brasilia, Midnight) - now);
    }

    [Fact]
    public void NextRun_ExactlyAtTheRunTime_IsTomorrow_NotNow()
    {
        var now = Utc(3, 2, 3); // 00:00 em Brasilia

        Assert.Equal(Utc(3, 3, 3), PurgeSchedule.NextRun(now, Brasilia, Midnight));
    }

    [Fact]
    public void NextRun_JustAfterTheRunTime_WaitsAlmostADay()
    {
        var now = Utc(3, 2, 3, 0, 1);

        Assert.Equal(Utc(3, 3, 3), PurgeSchedule.NextRun(now, Brasilia, Midnight));
    }

    [Fact]
    public void NextRun_AcrossMonthAndYearEnd_Works()
    {
        var next = PurgeSchedule.NextRun(Utc(12, 31, 12), Brasilia, Midnight);

        Assert.Equal(new DateTimeOffset(2027, 1, 1, 3, 0, 0, TimeSpan.Zero), next);
    }

    [Fact]
    public void NextRun_UsesTheGivenTimeOfDay_InUtc()
    {
        var noon = new TimeOnly(12, 0);

        Assert.Equal(Utc(3, 1, 12), PurgeSchedule.NextRun(Utc(3, 1, 8), TimeZoneInfo.Utc, noon));
        Assert.Equal(Utc(3, 2, 12), PurgeSchedule.NextRun(Utc(3, 1, 13), TimeZoneInfo.Utc, noon));
    }

    [Fact]
    public void NextRun_WhenLocalTimeDoesNotExistThatDay_DoesNotThrowAndStaysInTheFuture()
    {
        // Nova York pula de 02:00 para 03:00 em 8/mar/2026: 02:30 nao existe nesse dia.
        var newYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
        var now = Utc(3, 8, 5); // 00:00 em Nova York (UTC-5)

        var next = PurgeSchedule.NextRun(now, newYork, new TimeOnly(2, 30));

        Assert.True(next > now);
        Assert.True(next - now < TimeSpan.FromHours(4));
    }
}
