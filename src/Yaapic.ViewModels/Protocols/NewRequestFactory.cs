using Yaapic.Core.Soap;
using Yaapic.Domain.Http;
using Yaapic.Localization;

namespace Yaapic.ViewModels.Protocols;

/// <summary>Builds the empty request created by each <see cref="NewRequestChoice"/>.</summary>
public static class NewRequestFactory
{
    /// <summary>Creates a new request.</summary>
    /// <param name="choice">The kind of request.</param>
    /// <param name="name">The display name.</param>
    /// <returns>The new request with a fresh identifier.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="choice"/> is not a defined value.</exception>
    public static HttpRequestDefinition Create(NewRequestChoice choice, string name) => choice switch
    {
        NewRequestChoice.Http => HttpRequestDefinition.Create(name),
        NewRequestChoice.GraphQl => HttpRequestDefinition.Create(name) with { Method = HttpMethodKind.Post, Body = RequestBody.GraphQl("") },
        NewRequestChoice.Soap => SoapTemplate.Create(name),
        NewRequestChoice.WebSocket => HttpRequestDefinition.Create(name, RequestProtocol.WebSocket),
        NewRequestChoice.SocketIo => HttpRequestDefinition.Create(name, RequestProtocol.SocketIo),
        NewRequestChoice.Sse => HttpRequestDefinition.Create(name, RequestProtocol.Sse),
        NewRequestChoice.Mqtt => HttpRequestDefinition.Create(name, RequestProtocol.Mqtt),
        NewRequestChoice.Grpc => HttpRequestDefinition.Create(name, RequestProtocol.Grpc),
        _ => throw new ArgumentOutOfRangeException(nameof(choice)),
    };

    /// <summary>Gets the localized menu text of a choice.</summary>
    /// <param name="choice">The kind of request.</param>
    /// <returns>For example "New GraphQL request".</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="choice"/> is not a defined value.</exception>
    public static string Title(NewRequestChoice choice) => choice switch
    {
        NewRequestChoice.Http => Strings.PaletteNewRequest,
        NewRequestChoice.GraphQl => Strings.RequestNewGraphQl,
        NewRequestChoice.Soap => Strings.RequestNewSoap,
        NewRequestChoice.WebSocket => Strings.RequestNewWebSocket,
        NewRequestChoice.SocketIo => Strings.RequestNewSocketIo,
        NewRequestChoice.Sse => Strings.RequestNewSse,
        NewRequestChoice.Mqtt => Strings.RequestNewMqtt,
        NewRequestChoice.Grpc => Strings.RequestNewGrpc,
        _ => throw new ArgumentOutOfRangeException(nameof(choice)),
    };
}
