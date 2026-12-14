using Financeiro.Application.Errors;
using Financeiro.Domain.Errors;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Financeiro.Api.Errors;

/// <summary>
/// Converte exceções em respostas ProblemDetails com título e detalhe em português (C-15, D-19).
/// </summary>
public sealed class ApiExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public const string ValidationTitle = "Dados inválidos";
    public const string NotFoundTitle = "Recurso não encontrado";
    public const string BusinessRuleTitle = "Regra de negócio violada";
    public const string UnreadableRequestDetail =
        "Não foi possível ler os dados enviados. Confira o formato e os tipos dos campos.";
    public const string UnexpectedTitle = "Erro inesperado";
    public const string UnexpectedDetail = "Ocorreu um erro inesperado. Tente novamente mais tarde.";

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var problem = exception switch
        {
            ValidationException validation => new HttpValidationProblemDetails(
                validation.Errors.ToDictionary(e => e.Key, e => e.Value))
            {
                Status = StatusCodes.Status400BadRequest,
                Title = ValidationTitle,
                Detail = validation.Message,
            },
            DomainException domain => new HttpValidationProblemDetails(
                new Dictionary<string, string[]> { [domain.Campo] = [domain.Message] })
            {
                Status = StatusCodes.Status400BadRequest,
                Title = ValidationTitle,
                Detail = domain.Message,
            },
            // D-66: JSON quebrado ou com tipo errado é 400; o ASP.NET usa 413 se o corpo for grande demais.
            BadHttpRequestException unreadable => new ProblemDetails
            {
                Status = unreadable.StatusCode,
                Title = ValidationTitle,
                Detail = UnreadableRequestDetail,
            },
            NotFoundException notFound => new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = NotFoundTitle,
                Detail = notFound.Message,
            },
            BusinessRuleException businessRule => new ProblemDetails
            {
                Status = StatusCodes.Status422UnprocessableEntity,
                Title = BusinessRuleTitle,
                Detail = businessRule.Message,
            },
            RegraDeNegocioException regraDeNegocio => new ProblemDetails
            {
                Status = StatusCodes.Status422UnprocessableEntity,
                Title = BusinessRuleTitle,
                Detail = regraDeNegocio.Message,
            },
            _ => new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = UnexpectedTitle,
                Detail = UnexpectedDetail,
            },
        };

        if (problem.Status == StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "Erro inesperado ao processar {Method} {Path}",
                httpContext.Request.Method, httpContext.Request.Path);
        }

        httpContext.Response.StatusCode = problem.Status!.Value;

        // A exceção não é repassada ao writer para que nenhum detalhe interno vá para a resposta.
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
        });
    }
}
