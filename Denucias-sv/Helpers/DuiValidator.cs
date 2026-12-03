namespace SistemasDenuncias.Helpers;

public static class DuiValidator
{
    private static readonly int[] Pesos = { 9, 8, 7, 6, 5, 4, 3, 2 };

    public static bool EsValido(string? dui)
    {
        if (string.IsNullOrWhiteSpace(dui)) return false;
        dui = dui.Trim();
        if (dui.Length != 10 || dui[8] != '-') return false;

        var suma = 0;
        for (var i = 0; i < 8; i++)
        {
            if (!char.IsDigit(dui[i])) return false;
            suma += (dui[i] - '0') * Pesos[i];
        }

        var verificador = suma % 10 == 0 ? 0 : 10 - suma % 10;
        return char.IsDigit(dui[9]) && dui[9] - '0' == verificador;
    }
}
