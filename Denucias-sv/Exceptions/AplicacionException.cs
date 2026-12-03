namespace SistemasDenuncias.Exceptions;

public abstract class AplicacionException : Exception
{
    protected AplicacionException(string mensaje) : base(mensaje) { }
}

public sealed class NotFoundException : AplicacionException
{
    public NotFoundException(string mensaje = "Recurso no encontrado.") : base(mensaje) { }
}

public sealed class ForbiddenException : AplicacionException
{
    public ForbiddenException(string mensaje = "Acceso denegado.") : base(mensaje) { }
}

public sealed class ValidationException : AplicacionException
{
    public ValidationException(string mensaje = "Los datos enviados no son válidos.") : base(mensaje) { }
}

public sealed class ConflictException : AplicacionException
{
    public ConflictException(string mensaje = "El recurso fue modificado.") : base(mensaje) { }
}
