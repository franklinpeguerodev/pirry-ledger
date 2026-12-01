namespace PirryLedger.Core.Contracts.Files;

// El archivo recibido no es una imagen admitida, o esta roto de una forma que
// no se puede leer. El endpoint lo traduce a 415.
public sealed class InvalidImageContentException : Exception
{
    public InvalidImageContentException()
        : base("El archivo no es una imagen JPEG, PNG ni WebP valida.")
    {
    }

    public InvalidImageContentException(string message)
        : base(message)
    {
    }
}
