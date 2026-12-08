using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Financeiro.Api.Errors;

namespace Financeiro.Api.Tests.Errors;

public class ErrorHandlingTests(ThrowingApiFactory factory) : IClassFixture<ThrowingApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task T03_ValidationException_Devolve400ComProblemDetailsECampos()
    {
        var response = await _client.GetAsync("/teste/validacao");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await ReadProblemAsync(response);
        Assert.Equal(400, problem.GetProperty("status").GetInt32());
        Assert.Equal(ApiExceptionHandler.ValidationTitle, problem.GetProperty("title").GetString());
        Assert.Equal("Um ou mais campos têm erro.", problem.GetProperty("detail").GetString());
        var errors = problem.GetProperty("errors");
        Assert.Equal("O valor deve ser maior que zero.", errors.GetProperty("valor")[0].GetString());
        Assert.Equal("A descrição é obrigatória.", errors.GetProperty("descricao")[0].GetString());
    }

    [Fact]
    public async Task T04_DomainException_Devolve400ComProblemDetailsECampo()
    {
        var response = await _client.GetAsync("/teste/dominio");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await ReadProblemAsync(response);
        Assert.Equal(400, problem.GetProperty("status").GetInt32());
        Assert.Equal(ApiExceptionHandler.ValidationTitle, problem.GetProperty("title").GetString());
        Assert.Equal("O valor deve ser maior que zero.", problem.GetProperty("detail").GetString());
        Assert.Equal("O valor deve ser maior que zero.", problem.GetProperty("errors").GetProperty("valor")[0].GetString());
    }

    [Fact]
    public async Task T03_NotFoundException_Devolve404ComProblemDetails()
    {
        var response = await _client.GetAsync("/teste/nao-encontrado");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await ReadProblemAsync(response);
        Assert.Equal(404, problem.GetProperty("status").GetInt32());
        Assert.Equal(ApiExceptionHandler.NotFoundTitle, problem.GetProperty("title").GetString());
        Assert.Equal("Conta não encontrada.", problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task T03_BusinessRuleException_Devolve422ComProblemDetails()
    {
        var response = await _client.GetAsync("/teste/regra");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var problem = await ReadProblemAsync(response);
        Assert.Equal(422, problem.GetProperty("status").GetInt32());
        Assert.Equal(ApiExceptionHandler.BusinessRuleTitle, problem.GetProperty("title").GetString());
        Assert.Equal("O saldo da conta ficaria negativo.", problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task T12_RegraDeNegocioException_Devolve422ComProblemDetails()
    {
        var response = await _client.GetAsync("/teste/regra-dominio");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var problem = await ReadProblemAsync(response);
        Assert.Equal(422, problem.GetProperty("status").GetInt32());
        Assert.Equal(ApiExceptionHandler.BusinessRuleTitle, problem.GetProperty("title").GetString());
        Assert.Equal(
            "Lançamento recusado: o saldo da conta de Asafe ficaria negativo.",
            problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task T03_ErroInesperado_Devolve500SemExporDetalhesInternos()
    {
        var response = await _client.GetAsync("/teste/inesperado");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(ThrowingApiFactory.SecretMessage, body);
        Assert.DoesNotContain(nameof(InvalidOperationException), body);
        var problem = await ReadProblemAsync(response);
        Assert.Equal(500, problem.GetProperty("status").GetInt32());
        Assert.Equal(ApiExceptionHandler.UnexpectedTitle, problem.GetProperty("title").GetString());
        Assert.Equal(ApiExceptionHandler.UnexpectedDetail, problem.GetProperty("detail").GetString());
    }

    private static async Task<JsonElement> ReadProblemAsync(HttpResponseMessage response)
    {
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }
}
