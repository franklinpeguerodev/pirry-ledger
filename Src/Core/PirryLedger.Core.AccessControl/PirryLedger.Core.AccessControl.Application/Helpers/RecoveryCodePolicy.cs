namespace PirryLedger.Core.AccessControl.Application;

// El correo describe la misma vigencia que se aplica al emitir el código (ADR 014).
public static class RecoveryCodePolicy
{
    // Lo que el usuario lee en el correo. Se deriva de la duracion que se usa de
    // verdad, para que un cambio no deje el mensaje mintiendo.
    public static string Describe(TimeSpan validity)
    {
        if (validity.TotalHours >= 1)
        {
            var hours = (int)validity.TotalHours;

            return hours == 1 ? "1 hora" : $"{hours} horas";
        }

        var minutes = (int)validity.TotalMinutes;

        return minutes == 1 ? "1 minuto" : $"{minutes} minutos";
    }
}
