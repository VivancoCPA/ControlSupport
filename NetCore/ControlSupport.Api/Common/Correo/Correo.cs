using System.Threading.Channels;
using ControlSupport.Api.Common.Configuracion;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace ControlSupport.Api.Common.Correo;

public sealed record CorreoPendiente(string Destinatario, string Asunto, string CuerpoTexto);

/// <summary>Envío de un correo. En las pruebas se reemplaza por uno en memoria.</summary>
public interface IEnviadorCorreo
{
    Task EnviarAsync(CorreoPendiente correo, CancellationToken cancellationToken);
}

/// <summary>Envío SMTP simple con MailKit (sin plantillas hasta F1-6). Sin Smtp:Host no envía y lo advierte.</summary>
public sealed partial class EnviadorCorreoSmtp(IOptions<OpcionesSmtp> opciones, ILogger<EnviadorCorreoSmtp> logger) : IEnviadorCorreo
{
    public async Task EnviarAsync(CorreoPendiente correo, CancellationToken cancellationToken)
    {
        var smtp = opciones.Value;
        if (string.IsNullOrWhiteSpace(smtp.Host))
        {
            // TODO(D-04): SMTP interno por definir.
            SinServidor(logger, correo.Asunto);
            return;
        }

        using var mensaje = new MimeMessage();
        mensaje.From.Add(MailboxAddress.Parse(smtp.Remitente));
        mensaje.To.Add(MailboxAddress.Parse(correo.Destinatario));
        mensaje.Subject = correo.Asunto;
        mensaje.Body = new TextPart("plain") { Text = correo.CuerpoTexto };

        using var cliente = new SmtpClient();
        var seguridad = smtp.Seguridad switch
        {
            "SslTls" => SecureSocketOptions.SslOnConnect,
            "StartTls" => SecureSocketOptions.StartTls,
            _ => SecureSocketOptions.None,
        };
        await cliente.ConnectAsync(smtp.Host, smtp.Puerto, seguridad, cancellationToken);
        if (!string.IsNullOrWhiteSpace(smtp.Usuario))
        {
            await cliente.AuthenticateAsync(smtp.Usuario, smtp.Contrasena, cancellationToken);
        }

        await cliente.SendAsync(mensaje, cancellationToken);
        await cliente.DisconnectAsync(quit: true, cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "No se envió el correo '{Asunto}': falta configurar Smtp:Host.")]
    private static partial void SinServidor(ILogger logger, string asunto);
}

/// <summary>
/// Cola en memoria (design D9): la petición no espera al SMTP, así su tiempo de respuesta no revela si se
/// envió un correo. Si la API se reinicia antes de enviarlo, el correo se pierde (el outbox llega en F1-6).
/// </summary>
public sealed class ColaCorreo
{
    private readonly Channel<CorreoPendiente> _canal = Channel.CreateUnbounded<CorreoPendiente>();

    public void Encolar(CorreoPendiente correo) => _canal.Writer.TryWrite(correo);

    internal ChannelReader<CorreoPendiente> Lector => _canal.Reader;
}

internal sealed partial class ProcesadorColaCorreo(ColaCorreo cola, IEnviadorCorreo enviador, ILogger<ProcesadorColaCorreo> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var correo in cola.Lector.ReadAllAsync(stoppingToken))
        {
            try
            {
                await enviador.EnviarAsync(correo, stoppingToken);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                FalloEnvio(logger, error, correo.Asunto);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Falló el envío del correo '{Asunto}'.")]
    private static partial void FalloEnvio(ILogger logger, Exception error, string asunto);
}

public static class RegistroCorreo
{
    public static IServiceCollection AddCorreo(this IServiceCollection services) =>
        services
            .AddSingleton<ColaCorreo>()
            .AddSingleton<IEnviadorCorreo, EnviadorCorreoSmtp>()
            .AddHostedService<ProcesadorColaCorreo>();
}
