using AgendaContatos.Api;
using AgendaContatos.Api.Endpoints;
using AgendaContatos.Api.ErrorHandling;
using AgendaContatos.Application.Auth;
using AgendaContatos.Application.Contacts;
using AgendaContatos.Application.Import;
using AgendaContatos.Application.Purge;
using AgendaContatos.Infrastructure;
using AgendaContatos.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("ConnectionStrings:Default nao configurada.");

builder.Services.AddInfrastructure(connectionString);
builder.Services.AddScoped<ContactService>();
builder.Services.AddScoped<ContactImportService>();
builder.Services.AddScoped<ImportReportService>();
builder.Services.AddScoped<PurgeService>();
builder.Services.AddScoped<SelectedPurgeService>();

// Expurgo periodico. Desligavel (os testes de integracao desligam para nao apagar dados no meio de um teste).
if (builder.Configuration.GetValue("Purge:Enabled", true))
    builder.Services.AddHostedService<PurgeHostedService>();
builder.Services.AddSingleton(TimeProvider.System);

// Autenticacao: JWT assinado com chave de configuracao. A validade do token e conferida contra o MESMO relogio
// (TimeProvider) que o emitiu, o que torna o vencimento testavel.
var jwt = JwtSettings.From(builder.Configuration);
builder.Services.AddSingleton(jwt);
builder.Services.AddSingleton<ITokenIssuer, JwtTokenIssuer>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<AdminSeeder>();
builder.Services.AddAuthorization();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    o.MapInboundClaims = false; // mantem "sub" e "login" com o nome original
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidIssuer = jwt.Issuer,
        ValidAudience = jwt.Audience,
        IssuerSigningKey = jwt.SecurityKey,
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        ClockSkew = TimeSpan.Zero
    };
});
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme).Configure<TimeProvider>((o, clock) =>
    o.TokenValidationParameters.LifetimeValidator = (notBefore, expires, _, _) =>
        expires is not null && expires > clock.GetUtcNow().UtcDateTime
        && (notBefore is null || notBefore <= clock.GetUtcNow().UtcDateTime));

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Faca login em POST /api/auth/login e cole o token aqui."
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        [new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } }] = []
    });
});

var app = builder.Build();

// Aplica as migrations no start (pratico para o Docker Compose). Em producao real
// o ideal seria um passo de deploy separado; fica desligado por padrao.
if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
}

// Administrador inicial. Sem cadastro aberto, e a unica forma de existir um usuario.
var adminLogin = app.Configuration["Auth:AdminLogin"];
var adminPassword = app.Configuration["Auth:AdminPassword"];
if (!string.IsNullOrWhiteSpace(adminLogin) && !string.IsNullOrWhiteSpace(adminPassword))
{
    using var scope = app.Services.CreateScope();
    var created = await scope.ServiceProvider.GetRequiredService<AdminSeeder>().EnsureAdminAsync(adminLogin, adminPassword);
    app.Logger.LogInformation(created ? "Usuario administrador criado." : "Usuario administrador ja existia; nada alterado.");
}
else
{
    app.Logger.LogWarning("Auth:AdminLogin/Auth:AdminPassword nao configurados: nenhum administrador sera criado.");
}

app.UseExceptionHandler();
app.UseAuthentication();
app.UseAuthorization();

// Swagger em Development ou quando ligado por configuracao (usado no Docker Compose de demonstracao).
if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Swagger:Enabled"))
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapContactEndpoints();
app.MapCountryEndpoints();
app.MapImportEndpoints();
app.MapAuthEndpoints();
app.MapPurgeEndpoints();

app.Run();

// Necessario para o WebApplicationFactory nos testes de integracao.
public partial class Program;
