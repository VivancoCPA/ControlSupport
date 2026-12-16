using System.Collections.Concurrent;
using ControlSupport.Api.Common.Correo;

namespace ControlSupport.IntegrationTests.Infraestructura;

/// <summary>Reemplaza al SMTP en las pruebas: guarda los correos enviados por la cola.</summary>
public sealed class CorreosEnMemoria : IEnviadorCorreo
{
    private readonly ConcurrentQueue<CorreoPendiente> _enviados = new();

    public IReadOnlyList<CorreoPendiente> Enviados => [.. _enviados];

    public Task EnviarAsync(CorreoPendiente correo, CancellationToken cancellationToken)
    {
        _enviados.Enqueue(correo);
        return Task.CompletedTask;
    }

    /// <summary>Espera (la cola es asíncrona) hasta que llegue un correo para el destinatario.</summary>
    public async Task<CorreoPendiente> EsperarAsync(string destinatario, int cantidad = 1)
    {
        var limite = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < limite)
        {
            var paraDestinatario = Enviados.Where(correo => correo.Destinatario == destinatario).ToList();
            if (paraDestinatario.Count >= cantidad)
            {
                return paraDestinatario[cantidad - 1];
            }

            await Task.Delay(50, TestContext.Current.CancellationToken);
        }

        throw new TimeoutException($"No llegó el correo número {cantidad} para {destinatario}.");
    }
}
