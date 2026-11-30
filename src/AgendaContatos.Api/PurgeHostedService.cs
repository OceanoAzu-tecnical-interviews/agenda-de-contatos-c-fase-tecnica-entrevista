using AgendaContatos.Application.Purge;

namespace AgendaContatos.Api;

/// <summary>
/// Dispara o expurgo ao subir e depois a cada <c>Purge:IntervalHours</c> (padrao 24 h). Uma falha so e registrada
/// e tentada de novo no proximo ciclo: o expurgo nunca derruba a API. Os logs trazem apenas CONTAGENS, nunca dados pessoais.
/// </summary>
internal sealed class PurgeHostedService(
    IServiceScopeFactory scopes, IConfiguration configuration, ILogger<PurgeHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var hours = Math.Max(1, configuration.GetValue("Purge:IntervalHours", 24));
        using var timer = new PeriodicTimer(TimeSpan.FromHours(hours));

        do
        {
            await RunOnceAsync(stoppingToken);
        }
        while (await WaitNextAsync(timer, stoppingToken));
    }

    private static async Task<bool> WaitNextAsync(PeriodicTimer timer, CancellationToken ct)
    {
        try
        {
            return await timer.WaitForNextTickAsync(ct);
        }
        catch (OperationCanceledException)
        {
            return false;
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
