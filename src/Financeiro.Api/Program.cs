using Financeiro.Api.Endpoints;
using Financeiro.Api.Errors;
using Financeiro.Application.Alertas;
using Financeiro.Application.Anos;
using Financeiro.Application.Cartoes;
using Financeiro.Application.Categorias;
using Financeiro.Application.Cofrinhos;
using Financeiro.Application.Configuracoes;
using Financeiro.Application.Depositos;
using Financeiro.Application.Entradas;
using Financeiro.Application.Faturas;
using Financeiro.Application.Importacoes;
using Financeiro.Application.Paineis;
using Financeiro.Application.Saidas;
using Financeiro.Application.Transferencias;
using Financeiro.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
// D-66: requisição que não dá para ler passa pelo tratamento global em todos os ambientes, e não só em Development.
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);
builder.Services.AddInfrastructure(builder.Configuration);

// Serviços de aplicação: o Program.cs é a raiz de composição (D-25).
builder.Services.AddScoped<CategoriaService>();
builder.Services.AddScoped<ConfiguracaoService>();
builder.Services.AddScoped<CofrinhoService>();
builder.Services.AddScoped<CartaoService>();
builder.Services.AddScoped<EntradaService>();
builder.Services.AddScoped<SaidaService>();
builder.Services.AddScoped<DepositoService>();
builder.Services.AddScoped<TransferenciaService>();
builder.Services.AddScoped<FaturaService>();
builder.Services.AddScoped<PainelService>();
builder.Services.AddScoped<AlertaService>();
builder.Services.AddScoped<ViradaDeAnoService>();
builder.Services.AddScoped<ImportacaoService>();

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
api.MapTransferenciaEndpoints();
api.MapFaturaEndpoints();
api.MapPainelEndpoints();
api.MapAlertaEndpoints();
api.MapAnoEndpoints();
api.MapImportacaoEndpoints();

app.Run();
