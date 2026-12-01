using AgendaContatos.Application.Exceptions;
using AgendaContatos.Application.Import;
using AgendaContatos.Domain.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace AgendaContatos.Api.ErrorHandling;

/// <summary>
/// Traduz excecoes de dominio/aplicacao em respostas ProblemDetails (RFC 7807).
/// A extensao "field" diz ao formulario qual campo marcar. Excecoes desconhecidas
/// nao sao tratadas aqui e viram 500 genericos, sem vazar detalhes.
/// </summary>
internal sealed class DomainExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        var (status, title, field) = exception switch
        {
            InvalidPhoneException => (StatusCodes.Status400BadRequest, "Telefone inválido", "phone"),
            InvalidContactException e => (StatusCodes.Status400BadRequest, "Dados inválidos", e.Field),
            PhoneAlreadyRegisteredException => (StatusCodes.Status409Conflict, "Telefone já cadastrado", "phone"),
            ContactNotFoundException => (StatusCodes.Status404NotFound, "Contato não encontrado", null),
            InvalidContactOperationException => (StatusCodes.Status422UnprocessableEntity, "Operação não permitida", null),
            InvalidUserException e => (StatusCodes.Status400BadRequest, "Dados inválidos", e.Field),
            UserAlreadyExistsException e => (StatusCodes.Status409Conflict, "Usuário já cadastrado", e.Field),
            AccountPendingException => (StatusCodes.Status403Forbidden, "Conta aguardando aprovação", null),
            InvalidCredentialsException => (StatusCodes.Status401Unauthorized, "Credenciais inválidas", null),
            ImportReportNotFoundException => (StatusCodes.Status404NotFound, "Relatório de importação não encontrado", null),
            InvalidImportOperationException => (StatusCodes.Status422UnprocessableEntity, "Operação não permitida", null),
            InvalidPurgeRequestException => (StatusCodes.Status400BadRequest, "Pedido inválido", null),
            CsvFormatException => (StatusCodes.Status400BadRequest, "Arquivo CSV inválido", null),
            _ => (0, null, null)
        };

        if (status == 0)
            return false;

        context.Response.StatusCode = status;

        var problem = new ProblemDetails { Status = status, Title = title, Detail = exception.Message };
        if (field is not null)
            problem.Extensions["field"] = field;
        if (exception is CsvFormatException { Line: { } line })
            problem.Extensions["line"] = line;

        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = problem,
            Exception = exception
        });
    }
}
