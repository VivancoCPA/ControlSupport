using ControlSupport.Api.Common.Configuracion;
using ControlSupport.Api.Common.Plataforma;

var builder = WebApplication.CreateBuilder(args);

RegistroConfiguracion.AgregarArchivoLocal(builder.Configuration, builder.Environment);
PlataformaApi.ConfigurarLogs(builder);

builder.Services
    .AddConfiguracionValidada(builder.Environment)
    .AddPersistencia()
    .AddPlataformaApi(builder.Environment);

var app = builder.Build();

app.UsePlataformaApi();
app.MapearEndpoints();

app.Run();

/// <summary>Expuesto para WebApplicationFactory en las pruebas de integración.</summary>
public partial class Program;
