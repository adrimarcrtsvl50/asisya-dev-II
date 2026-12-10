namespace Asisya.Application.Common;

/// <summary>El recurso pedido no existe (HTTP 404).</summary>
public sealed class NotFoundException : Exception
{
    public NotFoundException()
    {
    }

    public NotFoundException(string message)
        : base(message)
    {
    }

    public NotFoundException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>La operación choca con el estado actual de los datos (HTTP 409).</summary>
public sealed class ConflictException : Exception
{
    public ConflictException()
    {
    }

    public ConflictException(string message)
        : base(message)
    {
    }

    public ConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>El recurso cambió desde que el cliente lo leyó (HTTP 412).</summary>
public sealed class PreconditionFailedException : Exception
{
    public PreconditionFailedException()
    {
    }

    public PreconditionFailedException(string message)
        : base(message)
    {
    }

    public PreconditionFailedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>Las credenciales no son válidas (HTTP 401).</summary>
public sealed class UnauthorizedAppException : Exception
{
    public UnauthorizedAppException()
    {
    }

    public UnauthorizedAppException(string message)
        : base(message)
    {
    }

    public UnauthorizedAppException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
