namespace EngineeringInsights.Application.Interfaces.Proxy;

/// <summary>
/// The platform could not be reached or did not answer in time.
/// </summary>
/// <remarks>
/// <para>
/// The port's own failure, so that the application can contain a platform outage without knowing
/// that the platform speaks HTTP. Catching <c>HttpRequestException</c> above this line would have
/// been a transport detail leaking into the one place that is supposed to be free of them — and
/// it would have silently stopped working the day an adapter talked to something else.
/// </para>
/// <para>
/// Deliberately narrow. A malformed response or a contract change is a bug and throws on past
/// this exception, because retrying next sweep will not fix it and swallowing it would turn a
/// broken integration into an estate of quiet Unknowns.
/// </para>
/// </remarks>
public sealed class PlatformUnavailableException : Exception
{
    public PlatformUnavailableException()
        : base("The platform could not be reached.")
    {
    }

    public PlatformUnavailableException(string message)
        : base(message)
    {
    }

    public PlatformUnavailableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
