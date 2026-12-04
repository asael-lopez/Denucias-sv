namespace SistemasDenuncias.Models;

public static class EstadosDenuncia
{
    public const string Recibido = "Recibido";
    public const string EnProceso = "En proceso";
    public const string EnviadoAlcaldia = "Enviado a Alcaldía";
    public const string Finalizado = "Finalizado";
    public const string Negada = "Negada";
    public const string Duplicada = "Duplicada";

    public static readonly IReadOnlyList<string> Todos =
        new[] { Recibido, EnProceso, EnviadoAlcaldia, Finalizado, Negada, Duplicada };

    public static string ClaseBadge(string estado) => estado switch
    {
        Finalizado => "badge-green",
        EnProceso => "badge-orange",
        Negada => "badge-red",
        Duplicada => "badge-gray",
        _ => "badge-blue"
    };

    public static string ClaseTimeline(string estado) => estado switch
    {
        Finalizado => "timeline-event--green",
        EnProceso => "timeline-event--orange",
        Negada => "timeline-event--red",
        Duplicada => "timeline-event--gray",
        _ => "timeline-event--blue"
    };
}

public static class PrioridadesDenuncia
{
    public const string Comun = "Común";
    public const string Urgente = "Urgente";
    public const string SuperUrgente = "Súper urgente";

    public static readonly IReadOnlyList<string> Todas =
        new[] { Comun, Urgente, SuperUrgente };

    public static string ClaseBadge(string prioridad) => prioridad switch
    {
        SuperUrgente => "badge-red",
        Urgente => "badge-orange",
        _ => "badge-blue"
    };
}
