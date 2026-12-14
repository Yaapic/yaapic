using System.Text;
using System.Text.RegularExpressions;
using VYaml.Parser;
using VYaml.Serialization;
using Yaapic.Core.Storage;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;

namespace Yaapic.Infrastructure.Storage;

/// <summary>Reads and writes request files in the format described in <c>docs/file-format.md</c>.</summary>
public static partial class RequestYamlSerializer
{
    private const int CurrentVersion = 1;

    /// <summary>Serializes a request to YAML with <c>\n</c> line endings and a single trailing newline.</summary>
    /// <param name="request">The request to serialize.</param>
    /// <returns>The YAML document.</returns>
    public static string Serialize(HttpRequestDefinition request)
    {
        ArgumentNullException.ThrowIfNull(request);
        request = request.Normalized();
        var http = request.Protocol == RequestProtocol.Http;
        var dto = new RequestFileDto
        {
            Version = CurrentVersion,
            Id = request.Id.ToString("D"),
            Name = request.Name,
            Protocol = ProtocolMapper.ProtocolText(request.Protocol),
            Method = http ? request.Method.ToText() : null,
            Url = request.Url,
            Params = [.. request.QueryParams.Select(e => KeyValueMapper.ToDto(e, false))],
            Headers = [.. request.Headers.Select(e => KeyValueMapper.ToDto(e, false))],
            Body = !http ? null : new BodyDto
            {
                Type = BodyTypeText(request.Body.Kind),
                ContentType = ContentTypeText(request.Body.ContentType),
                Text = request.Body.Text,
                Fields = [.. request.Body.Fields.Select(f => new FormFieldDto
                {
                    Key = f.Key,
                    Value = f.Value,
                    Enabled = f.Enabled,
                    Kind = f.Kind == FormFieldKind.File ? "file" : "text",
                })],
                File = request.Body.FilePath,
                Variables = request.Body.GraphQlVariables is { Length: > 0 } v ? v : null,
                OperationName = request.Body.GraphQlOperationName is { Length: > 0 } o ? o : null,
            },
            Auth = new AuthDto
            {
                Type = AuthTypeText(request.Auth.Kind),
                Username = request.Auth.Username,
                Password = request.Auth.Password,
                Token = request.Auth.Token,
                Key = request.Auth.Key,
                Value = request.Auth.Value,
                Location = request.Auth.Location == ApiKeyLocation.Query ? "query" : "header",
                Oauth2 = request.Auth.Kind == AuthKind.OAuth2 ? OAuth2Mapper.ToDto(request.Auth.OAuth2 ?? OAuth2Settings.Default) : null,
                Jwt = request.Auth.Kind == AuthKind.Jwt ? JwtAwsMapper.ToDto(request.Auth.Jwt ?? JwtSettings.Default) : null,
                Awsv4 = request.Auth.Kind == AuthKind.AwsV4 ? JwtAwsMapper.ToDto(request.Auth.AwsV4 ?? AwsV4Settings.Default) : null,
                Plugin = request.Auth.Kind == AuthKind.Plugin ? PluginAuthMapper.ToDto(request.Auth.Plugin) : null,
            },
            Settings = new SettingsDto
            {
                FollowRedirects = http ? request.Settings.FollowRedirects : null,
                TimeoutSeconds = request.Settings.TimeoutSeconds,
                HttpVersion = !http ? null : request.Settings.HttpVersion switch
                {
                    HttpVersionPreference.Http1 => "http1",
                    HttpVersionPreference.Http2 => "http2",
                    HttpVersionPreference.Http3 => "http3",
                    _ => null,
                },
            },
            Scripts = ScriptsMapper.ToDto(request.Scripts),
            Websocket = ProtocolMapper.ToDto(request.WebSocket),
            Socketio = ProtocolMapper.ToDto(request.SocketIo),
            Mqtt = ProtocolMapper.ToDto(request.Mqtt),
            Grpc = ProtocolMapper.ToDto(request.Grpc),
        };
        var yaml = YamlSerializer.SerializeToString(dto, ScriptSourceFormatter.Options).Replace("\r\n", "\n");
        yaml = NullOptionLine().Replace(yaml, "");
        return KeyValueMapper.StripNullSecret(yaml).Replace("\n  oauth2: null", "").Replace("\n  jwt: null", "").Replace("\n  awsv4: null", "").Replace("\n  plugin: null", "").Replace("\n  httpVersion: null", "").TrimEnd('\n') + "\n";
    }

    /// <summary>Parses a request file.</summary>
    /// <param name="yaml">The YAML document.</param>
    /// <returns>The request.</returns>
    /// <exception cref="StorageException">The document is malformed, has an unsupported version or invalid values.</exception>
    public static HttpRequestDefinition Deserialize(string yaml)
    {
        ArgumentNullException.ThrowIfNull(yaml);
        RequestFileDto? dto;
        try
        {
            dto = YamlSerializer.Deserialize<RequestFileDto>(Encoding.UTF8.GetBytes(yaml), ScriptSourceFormatter.Options);
        }
        catch (Exception ex) when (ex is YamlSerializerException or YamlParserException or YamlTokenizerException)
        {
            throw new StorageException($"Invalid request file: {ex.Message}", ex);
        }

        if (dto is null)
        {
            throw new StorageException("Invalid request file: empty document");
        }

        if (dto.Version != CurrentVersion)
        {
            throw new StorageException($"Unsupported request file version: {dto.Version}");
        }

        if (!Guid.TryParseExact(dto.Id, "D", out var id))
        {
            throw new StorageException($"Invalid request id: '{dto.Id}'");
        }

        var protocol = ProtocolMapper.ReadProtocol(dto.Protocol);
        var method = HttpMethodKind.Get;
        if (protocol == RequestProtocol.Http && !HttpMethodKindExtensions.TryParse(dto.Method, out method))
        {
            throw new StorageException($"Unknown method: '{dto.Method}'");
        }

        var http = protocol == RequestProtocol.Http;
        return new HttpRequestDefinition(
            id,
            string.IsNullOrWhiteSpace(dto.Name) ? "Untitled" : dto.Name,
            method,
            dto.Url ?? "",
            [.. (dto.Params ?? []).Select(d => KeyValueMapper.FromDto(d, false))],
            [.. (dto.Headers ?? []).Select(d => KeyValueMapper.FromDto(d, false))],
            http ? ReadBody(dto.Body) : RequestBody.None,
            ReadAuth(dto.Auth),
            ReadSettings(dto.Settings, http),
            ScriptsMapper.FromDto(dto.Scripts))
        {
            Protocol = protocol,
            WebSocket = protocol == RequestProtocol.WebSocket ? ProtocolMapper.FromDto(dto.Websocket) : null,
            SocketIo = protocol == RequestProtocol.SocketIo ? ProtocolMapper.FromDto(dto.Socketio) : null,
            Mqtt = protocol == RequestProtocol.Mqtt ? ProtocolMapper.FromDto(dto.Mqtt) : null,
            Grpc = protocol == RequestProtocol.Grpc ? ProtocolMapper.FromDto(dto.Grpc) : null,
        };
    }

    // Drops the null keys VYaml writes for omitted protocol keys: top-level ones and those one level down.
    [GeneratedRegex(@"^(?:  )?(?:protocol|method|body|websocket|socketio|mqtt|grpc|followRedirects|subprotocols|message|messageFormat|path|namespace|auth|event|args|ack|clientId|username|password|version|keepAliveSeconds|cleanSession|subscriptions|topic|payload|payloadFormat|qos|retain|source|protoFiles|importPaths|variables|operationName): null$
?", RegexOptions.Multiline)]
    private static partial Regex NullOptionLine();

    private static string BodyTypeText(BodyKind kind) => kind switch
    {
        BodyKind.Raw => "raw",
        BodyKind.UrlEncoded => "urlencoded",
        BodyKind.FormData => "form-data",
        BodyKind.Binary => "binary",
        BodyKind.GraphQl => "graphql",
        _ => "none",
    };

    private static string ContentTypeText(RawContentType type) => type switch
    {
        RawContentType.Json => "json",
        RawContentType.Xml => "xml",
        RawContentType.Html => "html",
        RawContentType.JavaScript => "javascript",
        _ => "text",
    };

    private static string AuthTypeText(AuthKind kind) => kind switch
    {
        AuthKind.Basic => "basic",
        AuthKind.Bearer => "bearer",
        AuthKind.ApiKey => "apikey",
        AuthKind.OAuth2 => "oauth2",
        AuthKind.Jwt => "jwt",
        AuthKind.Digest => "digest",
        AuthKind.AwsV4 => "awsv4",
        AuthKind.Plugin => "plugin",
        _ => "none",
    };

    private static RequestBody ReadBody(BodyDto? dto)
    {
        if (dto is null)
        {
            return RequestBody.None;
        }

        var kind = dto.Type switch
        {
            null or "none" => BodyKind.None,
            "raw" => BodyKind.Raw,
            "urlencoded" => BodyKind.UrlEncoded,
            "form-data" => BodyKind.FormData,
            "binary" => BodyKind.Binary,
            "graphql" => BodyKind.GraphQl,
            _ => throw new StorageException($"Unknown body type: '{dto.Type}'"),
        };
        var contentType = dto.ContentType switch
        {
            null or "text" => RawContentType.Text,
            "json" => RawContentType.Json,
            "xml" => RawContentType.Xml,
            "html" => RawContentType.Html,
            "javascript" => RawContentType.JavaScript,
            _ => throw new StorageException($"Unknown body content type: '{dto.ContentType}'"),
        };
        var fields = (dto.Fields ?? []).Select(f => new FormField(
            f.Key ?? "",
            f.Value ?? "",
            f.Enabled ?? true,
            f.Kind switch
            {
                null or "text" => FormFieldKind.Text,
                "file" => FormFieldKind.File,
                _ => throw new StorageException($"Unknown field kind: '{f.Kind}'"),
            }));
        if (kind == BodyKind.GraphQl)
        {
            return RequestBody.GraphQl(dto.Text ?? "", dto.Variables ?? "", dto.OperationName ?? "");
        }

        return new RequestBody(kind, contentType, dto.Text ?? "", [.. fields], dto.File ?? "");
    }

    private static RequestAuth ReadAuth(AuthDto? dto)
    {
        if (dto is null)
        {
            return RequestAuth.None;
        }

        var kind = dto.Type switch
        {
            null or "none" => AuthKind.None,
            "basic" => AuthKind.Basic,
            "bearer" => AuthKind.Bearer,
            "apikey" => AuthKind.ApiKey,
            "oauth2" => AuthKind.OAuth2,
            "jwt" => AuthKind.Jwt,
            "digest" => AuthKind.Digest,
            "awsv4" => AuthKind.AwsV4,
            "plugin" => AuthKind.Plugin,
            _ => throw new StorageException($"Unknown auth type: '{dto.Type}'"),
        };
        var location = dto.Location switch
        {
            null or "header" => ApiKeyLocation.Header,
            "query" => ApiKeyLocation.Query,
            _ => throw new StorageException($"Unknown auth location: '{dto.Location}'"),
        };
        var plugin = kind == AuthKind.Plugin ? PluginAuthMapper.FromDto(dto.Plugin) : null;
        if (kind == AuthKind.Plugin && plugin is null)
        {
            return RequestAuth.None;
        }

        return new RequestAuth(
            kind, dto.Username ?? "", dto.Password ?? "", dto.Token ?? "", dto.Key ?? "", dto.Value ?? "", location)
        {
            OAuth2 = kind == AuthKind.OAuth2 ? OAuth2Mapper.FromDto(dto.Oauth2) : null,
            Jwt = kind == AuthKind.Jwt ? JwtAwsMapper.FromDto(dto.Jwt) : null,
            AwsV4 = kind == AuthKind.AwsV4 ? JwtAwsMapper.FromDto(dto.Awsv4) : null,
            Plugin = plugin,
        };
    }

    private static RequestSettings ReadSettings(SettingsDto? dto, bool http)
    {
        var timeout = dto?.TimeoutSeconds ?? 0;
        if (timeout < 0)
        {
            throw new StorageException($"Invalid timeoutSeconds: {timeout}");
        }

        var version = !http ? HttpVersionPreference.Default : dto?.HttpVersion switch
        {
            "http1" => HttpVersionPreference.Http1,
            "http2" => HttpVersionPreference.Http2,
            "http3" => HttpVersionPreference.Http3,
            _ => HttpVersionPreference.Default,
        };
        return new RequestSettings(!http || (dto?.FollowRedirects ?? true), timeout, version);
    }
}
