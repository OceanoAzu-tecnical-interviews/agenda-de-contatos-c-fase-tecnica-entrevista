using AgendaContatos.Api.Endpoints;
using AgendaContatos.Api.ErrorHandling;
using AgendaContatos.Application.Contacts;
using AgendaContatos.Application.Import;
using AgendaContatos.Application.Purge;
using AgendaContatos.Infrastructure;
using AgendaContatos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("ConnectionStrings:Default nao configurada.");

builder.Services.AddInfrastructure(connectionString);
builder.Services.AddScoped<ContactService>();
builder.Services.AddScoped<ContactImportService>();
builder.Services.AddScoped<ImportReportService>();
builder.Services.AddScoped<PurgeService>();

// Expurgo periodico. Desligavel (os testes de integracao desligam para nao apagar dados no meio de um teste).
if (builder.Configuration.GetValue("Purge:Enabled", true))
    builder.Services.AddHostedService<AgendaContatos.Api.PurgeHostedService>();
builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// Aplica as migrations no start (pratico para o Docker Compose). Em producao real
// o ideal seria um passo de deploy separado; fica desligado por padrao.
if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
}

app.UseExceptionHandler();

// Swagger em Development ou quando ligado por configuracao (usado no Docker Compose de demonstracao).
if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Swagger:Enabled"))
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapContactEndpoints();
app.MapCountryEndpoints();
app.MapImportEndpoints();

app.Run();

// Necessario para o WebApplicationFactory nos testes de integracao.
public partial class Program;
