using AgendaContatos.Api;
using AgendaContatos.Api.Endpoints;
using AgendaContatos.Api.ErrorHandling;
using AgendaContatos.Application.Auth;
using AgendaContatos.Domain.Entities;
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
builder.Services.AddScoped<UserSeeder>();
builder.Services.AddScoped<RegistrationService>();

// Politica da exclusao antecipada e da aprovacao de contas: so o papel Admin.
builder.Services.AddAuthorizationBuilder().AddPolicy(AuthPolicies.Admin, p => p.RequireRole(nameof(UserRole.Admin)));
builder.Services.AddAuthorization();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    o.MapInboundClaims = false; // mantem "sub", "login" e "role" com o nome original
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidIssuer = jwt.Issuer,
        ValidAudience = jwt.Audience,
        IssuerSigningKey = jwt.SecurityKey,
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        RoleClaimType = "role", // sem isso o RequireRole nao enxerga o papel (MapInboundClaims desligado)
        NameClaimType = "name",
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

// Usuarios iniciais: o admin (obrigatorio para operar) e um cliente de demonstracao (opcional). Cadastro aberto
// cria so contas CLIENTE e PENDENTES; estes dois nascem ativos. Se o login ja existe, nada e alterado.
using (var scope = app.Services.CreateScope())
{
    var seeder = scope.ServiceProvider.GetRequiredService<UserSeeder>();

    async Task SeedAsync(string section, UserRole role, string defaultName, string defaultEmail)
    {
        var login = app.Configuration[$"{section}Login"];
        var password = app.Configuration[$"{section}Password"];
        if (string.IsNullOrWhiteSpace(login) || string.IsNullOrWhiteSpace(password))
        {
            app.Logger.LogWarning("{Section}Login/{Section}Password nao configurados: usuario {Role} nao sera criado.", section, section, role);
            return;
        }

        var created = await seeder.EnsureAsync(new SeedUser(
            login, password,
            app.Configuration[$"{section}Name"] ?? defaultName,
            app.Configuration[$"{section}Email"] ?? defaultEmail,
            role));
        app.Logger.LogInformation(created ? "Usuario {Role} criado." : "Usuario {Role} ja existia; nada alterado.", role);
    }

    await SeedAsync("Auth:Admin", UserRole.Admin, "Administrador", "admin@agenda.local");
    await SeedAsync("Auth:Client", UserRole.Client, "Cliente", "cliente@agenda.local");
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
