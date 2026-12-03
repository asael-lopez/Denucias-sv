namespace SistemasDenuncias.Helpers;

public static class FechaExtensions
{
    public static DateTime EnHoraElSalvador(this DateTime fecha)
    {
        var utc = fecha.Kind == DateTimeKind.Utc
            ? fecha
            : DateTime.SpecifyKind(fecha, DateTimeKind.Utc);

        try
        {
            var zona = TimeZoneInfo.FindSystemTimeZoneById("America/El_Salvador");
            return TimeZoneInfo.ConvertTimeFromUtc(utc, zona);
        }
        catch (TimeZoneNotFoundException)
        {
            var zona = TimeZoneInfo.FindSystemTimeZoneById("Central America Standard Time");
            return TimeZoneInfo.ConvertTimeFromUtc(utc, zona);
        }
    }

    /// <summary>Convierte una fecha/hora interpretada en hora de El Salvador a UTC.</summary>
    public static DateTime UtcDesdeHoraElSalvador(this DateTime fechaLocal)
    {
        var local = DateTime.SpecifyKind(fechaLocal, DateTimeKind.Unspecified);

        try
        {
            var zona = TimeZoneInfo.FindSystemTimeZoneById("America/El_Salvador");
            return TimeZoneInfo.ConvertTimeToUtc(local, zona);
        }
        catch (TimeZoneNotFoundException)
        {
            var zona = TimeZoneInfo.FindSystemTimeZoneById("Central America Standard Time");
            return TimeZoneInfo.ConvertTimeToUtc(local, zona);
        }
    }
}
