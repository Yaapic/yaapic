using System.Security.Cryptography.X509Certificates;
using MQTTnet;
using MQTTnet.Exceptions;
using MQTTnet.Formatter;
using MQTTnet.Protocol;
using Yaapic.Core.Certificates;
using Yaapic.Core.Realtime;
using Yaapic.Core.Realtime.Mqtt;
using Yaapic.Domain.Http;
using Yaapic.Localization;

namespace Yaapic.Infrastructure.Realtime;

/// <summary>Connects to MQTT brokers with MQTTnet, without automatic reconnection (ADR 0026).</summary>
public sealed class MqttNetConnector : IMqttConnector
{
    private readonly IClientCertificateProvider _certificates;

    /// <summary>Initializes a new instance of the <see cref="MqttNetConnector"/> class.</summary>
    /// <param name="certificates">Finds the client certificate to present.</param>
    public MqttNetConnector(IClientCertificateProvider certificates) => _certificates = certificates;

    /// <inheritdoc/>
    public async Task<IMqttConnection> ConnectAsync(MqttConnectRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        X509Certificate2? certificate = null;
        if (request.UseTls)
        {
            var lookup = await _certificates.FindAsync(request.DisplayUrl, ct).ConfigureAwait(false);
            if (lookup.Error is not null || (lookup.CacheKey is not null && lookup.Certificate is null))
            {
                throw new RealtimeConnectException(lookup.Error ?? "The client certificate could not be loaded");
            }

            certificate = lookup.Certificate;
        }

        var builder = new MqttClientOptionsBuilder()
            .WithTcpServer(request.Host, request.Port)
            .WithClientId(request.ClientId)
            .WithProtocolVersion(request.Version == MqttVersion.V500 ? MqttProtocolVersion.V500 : MqttProtocolVersion.V311)
            .WithKeepAlivePeriod(TimeSpan.FromSeconds(request.KeepAliveSeconds))
            .WithCleanSession(request.CleanSession)
            .WithTimeout(request.ConnectTimeout);
        if (!string.IsNullOrEmpty(request.Username))
        {
            builder.WithCredentials(request.Username, request.Password);
        }

        if (request.UseTls)
        {
            builder.WithTlsOptions(tls =>
            {
                tls.UseTls();
                if (certificate is not null)
                {
                    tls.WithClientCertificates([certificate]);
                }
            });
        }

        var client = new MqttClientFactory().CreateMqttClient();
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(request.ConnectTimeout);
            MqttClientConnectResult result;
            try
            {
                result = await client.ConnectAsync(builder.Build(), timeout.Token).ConfigureAwait(false);
            }
            catch (Exception e) when ((e is OperationCanceledException && !ct.IsCancellationRequested) || e is MqttCommunicationTimedOutException)
            {
                throw new RealtimeConnectException(Strings.RealtimeTimedOut((int)request.ConnectTimeout.TotalSeconds));
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                throw new RealtimeConnectException(e.Message);
            }

            if (result.ResultCode != MqttClientConnectResultCode.Success)
            {
                throw new RealtimeConnectException(Strings.MqttConnectRefused(result.ResultCode, result.ReasonString));
            }

            return new Connection(client);
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    private sealed class Connection : IMqttConnection
    {
        private readonly IMqttClient _client;
        private volatile bool _closing;

        public Connection(IMqttClient client)
        {
            _client = client;
            client.ApplicationMessageReceivedAsync += e =>
            {
                var message = e.ApplicationMessage;
                MessageReceived?.Invoke(this, new MqttIncoming(message.Topic, System.Buffers.BuffersExtensions.ToArray(message.Payload), (int)message.QualityOfServiceLevel, message.Retain));
                return Task.CompletedTask;
            };
            client.DisconnectedAsync += e =>
            {
                if (!_closing)
                {
                    Disconnected?.Invoke(this, e.ReasonString ?? e.Exception?.Message ?? e.Reason.ToString());
                }

                return Task.CompletedTask;
            };
        }

        public event EventHandler<MqttIncoming>? MessageReceived;

        public event EventHandler<string>? Disconnected;

        public async Task<int> SubscribeAsync(string topic, int qos, CancellationToken ct)
        {
            var options = new MqttClientSubscribeOptionsBuilder().WithTopicFilter(topic, (MqttQualityOfServiceLevel)qos).Build();
            var result = await _client.SubscribeAsync(options, ct).ConfigureAwait(false);
            var code = result.Items.Count == 0 ? MqttClientSubscribeResultCode.UnspecifiedError : result.Items.First().ResultCode;
            return code <= MqttClientSubscribeResultCode.GrantedQoS2 ? (int)code : -1;
        }

        public async Task UnsubscribeAsync(string topic, CancellationToken ct)
        {
            var options = new MqttClientUnsubscribeOptionsBuilder().WithTopicFilter(topic).Build();
            await _client.UnsubscribeAsync(options, ct).ConfigureAwait(false);
        }

        public async Task PublishAsync(string topic, byte[] payload, int qos, bool retain, CancellationToken ct)
        {
            var message = new MqttApplicationMessageBuilder()
                .WithTopic(topic)
                .WithPayload(payload)
                .WithQualityOfServiceLevel((MqttQualityOfServiceLevel)qos)
                .WithRetainFlag(retain)
                .Build();
            await _client.PublishAsync(message, ct).ConfigureAwait(false);
        }

        public async Task DisconnectAsync(CancellationToken ct)
        {
            _closing = true;
            if (_client.IsConnected)
            {
                await _client.DisconnectAsync(new MqttClientDisconnectOptions(), ct).ConfigureAwait(false);
            }
        }

        public async ValueTask DisposeAsync()
        {
            _closing = true;
            if (_client.IsConnected)
            {
                try
                {
                    await _client.DisconnectAsync().ConfigureAwait(false);
                }
                catch (Exception e) when (e is MqttCommunicationException or ObjectDisposedException or OperationCanceledException)
                {
                    // Already gone: nothing left to close.
                }
            }

            _client.Dispose();
        }
    }
}
