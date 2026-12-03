namespace SistemasDenuncias.Services;

public interface IEmailSender
{
    Task EnviarAsync(string destino, string asunto, string cuerpo);
}
