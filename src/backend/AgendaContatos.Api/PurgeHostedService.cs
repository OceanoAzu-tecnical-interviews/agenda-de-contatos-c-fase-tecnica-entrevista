using AgendaContatos.Application.Purge;

namespace AgendaContatos.Api;

/// <summary>
/// Expurgo diario: roda ao subir (cobre o caso de a aplicacao ter ficado fora do ar no horario; e seguro porque o
/// expurgo e idempotente) e depois todo dia em <c>Purge:RunAtLocalTime</c> (padrao 00:00) no fuso <c>Purge:TimeZone</c>
/// (padrao America/Sao_Paulo). Uma falha so e registrada e tentada de novo no proximo ciclo: o expurgo nunca derruba a API.
/// Os logs trazem apenas CONTAGENS, nunca dados pessoais.
/// </summary>
internal sealed class PurgeHostedService(
    IServiceScopeFactory scopes, IConfiguration configuration, TimeProvider clock, ILogger<PurgeHostedService> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Configuracao errada derruba a subida com mensagem clara, em vez de o expurgo nunca rodar em silencio.
        var zone = TimeZoneInfo.FindSystemTimeZoneById(configuration.GetValue("Purge:TimeZone", "America/Sao_Paulo")!);
        var runAt = TimeOnly.ParseExact(configuration.GetValue("Purge:RunAtLocalTime", "00:00")!, "HH:mm");

        while (!stoppingToken.IsCancellationRequested)
        {
            await RunOnceAsync(stoppingToken);

            var next = PurgeSchedule.NextRun(clock.GetUtcNow(), zone, runAt);
            logger.LogInformation("Proximo expurgo em {Next:u} (UTC).", next);

            try
            {
                await Task.Delay(next - clock.GetUtcNow(), clock, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return; // desligando a aplicacao
            }
        }
    }

    private async Task RunOnceAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var result = await scope.ServiceProvider.GetRequiredService<PurgeService>().RunAsync(ct);

            logger.LogInformation("Expurgo concluido: {Contacts} contato(s) e {Reports} relatorio(s) de importacao removidos.",
                result.Contacts, result.ImportReports);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // desligando a aplicacao
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Falha no expurgo; nova tentativa no proximo ciclo.");
        }
    }
}
