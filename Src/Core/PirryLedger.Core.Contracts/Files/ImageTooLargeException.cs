namespace PirryLedger.Core.Contracts.Files;

// La imagen que se sube pasa del limite de bytes. Es un rechazo distinto del
// tipo no admitido: aqui el archivo es una imagen valida, solo que demasiado
// grande. El endpoint lo traduce a 413.
public sealed class ImageTooLargeException : Exception
{
    public ImageTooLargeException(long maxBytes)
        : base($"La imagen no puede pasar de {maxBytes} bytes.")
    {
        MaxBytes = maxBytes;
    }

    public long MaxBytes { get; }
}
