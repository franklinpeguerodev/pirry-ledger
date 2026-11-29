using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using PirryLedger.Core.Contracts.Auth;

namespace PirryLedger.Core.AccessControl.Api;

// RF-CA-09: limite de solicitudes por IP para los dos flujos publicos que
// mandan correo. Sin el, cualquiera puede pedir recuperaciones o reenvios en
// bucle: cada uno encola un correo y, en el caso de la recuperacion de un
// Standard, crea una solicitud de permiso.
//
// La ventana es fija, no deslizante: el contador arranca con la primera
// solicitud y se reinicia entero al cumplirse el plazo. Es lo mas simple que
// cumple el requisito y lo que se puede explicar sin ambiguedad. Una ventana
// deslizante castigaria menos a quien se equivoca al escribir su correo, pero
// guarda una marca de tiempo por solicitud y no aporta nada con este volumen
// (dos sucursales, dos o tres empleados cada una).
public static class RequestRateLimit
{
    // Los dos flujos que mandan correo a una direccion que el cliente elige.
    // Cinco en diez minutos: alcanza para que alguien se equivoque al escribir
    // su correo un par de veces y no alcanza para usarlo como ariete.
    public static RequestRateLimitMetadata PasswordRecovery { get; } =
        new(5, TimeSpan.FromMinutes(10));

    public static RequestRateLimitMetadata ActivationResend { get; } =
        new(5, TimeSpan.FromMinutes(10));
}

public static class RequestRateLimitExtensions
{
    // La ruta declara qué operación es y,
    // si manda correo, cuanto se puede pedir. El middleware no conoce ninguna
    // ruta por su nombre.
    public static RouteHandlerBuilder RequireRequestRateLimit(
        this RouteHandlerBuilder builder,
        RequestRateLimitMetadata limit)
    {
        builder.WithMetadata(limit);

        return builder;
    }
}
