using AgendaContatos.Api.Endpoints;
using AgendaContatos.Api.ErrorHandling;
using AgendaContatos.Application.Contacts;
using AgendaContatos.Infrastructure;
using AgendaContatos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("ConnectionStrings:Default nao configurada.");

builder.Services.AddInfrastructure(connectionString);
builder.Services.AddScoped<ContactService>();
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

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapContactEndpoints();
app.MapCountryEndpoints();

app.Run();

// Necessario para o WebApplicationFactory nos testes de integracao.
public partial class Program;
