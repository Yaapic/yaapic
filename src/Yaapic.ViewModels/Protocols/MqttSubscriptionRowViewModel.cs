using CommunityToolkit.Mvvm.ComponentModel;
using Yaapic.Domain.Http;

namespace Yaapic.ViewModels.Protocols;

/// <summary>One editable MQTT subscription of the session.</summary>
public sealed partial class MqttSubscriptionRowViewModel : ObservableObject
{
    [ObservableProperty]
    private string _topic = "";

    [ObservableProperty]
    private int _qos;

    [ObservableProperty]
    private bool _enabled = true;

    /// <summary>Gets or sets the resolved subscription the broker currently has, or <see langword="null"/>.</summary>
    internal MqttSubscription? Applied { get; set; }

    /// <summary>Builds the domain subscription of the row.</summary>
    /// <returns>The subscription; the QoS is clamped to 0 to 2.</returns>
    public MqttSubscription ToSubscription() => new(Topic, Math.Clamp(Qos, 0, 2), Enabled);
}
