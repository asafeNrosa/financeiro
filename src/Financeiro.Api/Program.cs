using Financeiro.Api.Endpoints;
using Financeiro.Api.Errors;
using Financeiro.Application.Cartoes;
using Financeiro.Application.Categorias;
using Financeiro.Application.Cofrinhos;
using Financeiro.Application.Configuracoes;
using Financeiro.Application.Depositos;
using Financeiro.Application.Entradas;
using Financeiro.Application.Saidas;
using Financeiro.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddInfrastructure(builder.Configuration);

// Serviços de aplicação: o Program.cs é a raiz de composição (D-25).
builder.Services.AddScoped<CategoriaService>();
builder.Services.AddScoped<ConfiguracaoService>();
builder.Services.AddScoped<CofrinhoService>();
builder.Services.AddScoped<CartaoService>();
builder.Services.AddScoped<EntradaService>();
builder.Services.AddScoped<SaidaService>();
builder.Services.AddScoped<DepositoService>();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

var api = app.MapGroup("/api");
api.MapHealthEndpoints();
api.MapCategoriaEndpoints();
api.MapConfiguracaoEndpoints();
api.MapCofrinhoEndpoints();
api.MapCartaoEndpoints();
api.MapEntradaEndpoints();
api.MapSaidaEndpoints();
api.MapDepositoEndpoints();

app.Run();
