using System.Net;

namespace EngineeringInsights.Tests.Support;

/// <summary>Stands in for a platform that cannot be reached at all.</summary>
internal sealed class UnreachableHandler : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken) =>
        throw new HttpRequestException("The platform is unreachable.");
}

/// <summary>Stands in for a platform that answers, badly.</summary>
internal sealed class StatusHandler(HttpStatusCode status) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken) =>
        Task.FromResult(new HttpResponseMessage(status));
}
