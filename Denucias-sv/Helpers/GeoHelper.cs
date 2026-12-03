namespace SistemasDenuncias.Helpers;

public static class GeoHelper
{
    public static double DistanciaMetros(double latitudA, double longitudA, double latitudB, double longitudB)
    {
        const double radioTierraMetros = 6371000d;
        var latA = GradosARadianes(latitudA);
        var latB = GradosARadianes(latitudB);
        var diferenciaLat = GradosARadianes(latitudB - latitudA);
        var diferenciaLon = GradosARadianes(longitudB - longitudA);

        var a = Math.Sin(diferenciaLat / 2d) * Math.Sin(diferenciaLat / 2d) +
                Math.Cos(latA) * Math.Cos(latB) *
                Math.Sin(diferenciaLon / 2d) * Math.Sin(diferenciaLon / 2d);

        var c = 2d * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1d - a));
        return radioTierraMetros * c;
    }

    private static double GradosARadianes(double grados) => grados * Math.PI / 180d;
}
