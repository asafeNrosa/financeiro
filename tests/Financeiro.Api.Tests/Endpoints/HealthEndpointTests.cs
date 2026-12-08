using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Financeiro.Api.Tests.Endpoints;

public class HealthEndpointTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task T03_GetSaude_Devolve200()
    {
        var response = await factory.CreateClient().GetAsync("/api/saude");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
