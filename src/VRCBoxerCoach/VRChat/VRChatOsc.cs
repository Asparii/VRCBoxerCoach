using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using LucHeart.CoreOSC;
using Microsoft.Extensions.Logging.Abstractions;
using VRC.OSCQuery;
using VRCBoxerCoach.Core.VRChat;

namespace VRCBoxerCoach.VRChat;

/// <summary>A value VRChat sent, with the Stopwatch time it arrived.</summary>
public readonly record struct ReceivedValue(string Address, object? Value, long Timestamp);

/// <summary>
/// Receives VRChat's OSC values (DESIGN.md §7.2). VRChat finds the app through OSCQuery,
/// so it works alongside other OSC apps. Nothing is sent to VRChat.
/// </summary>
public sealed class VRChatOsc
{
    private const string ServiceName = "VRCBoxerCoach";
    private const string VRChatServicePrefix = "VRChat-Client-";

    private readonly ConcurrentQueue<ReceivedValue> _received = new();
    private volatile OSCQueryService? _service;
    private volatile string? _error;

    /// <summary>Set if OSC couldn't start.</summary>
    public string? Error => _error;

    /// <summary>Listens on a background thread until cancelled.</summary>
    public Task RunAsync(CancellationToken cancel) => Task.Run(async () =>
    {
        try
        {
            await ListenAsync(cancel);
        }
        catch (Exception ex) when (!cancel.IsCancellationRequested)
        {
            _error = ex.Message;
        }
    }, cancel);

    /// <summary>Takes the next value VRChat sent, oldest first.</summary>
    public bool TryTake(out ReceivedValue value) => _received.TryDequeue(out value);

    /// <summary>
    /// Looks for VRChat and reads its current values through OSCQuery,
    /// because OSC only sends values when they change.
    /// </summary>
    public void ReadCurrentValues()
    {
        if (_service is not { } service) return;

        _ = Task.Run(async () =>
        {
            try
            {
                service.RefreshServices();
                foreach (OSCQueryServiceProfile profile in service.GetOSCQueryServices().ToArray())
                {
                    if (!profile.name.StartsWith(VRChatServicePrefix, StringComparison.Ordinal)) continue;

                    OSCQueryRootNode? tree = await Extensions.GetOSCTree(profile.address, profile.port);
                    long now = Stopwatch.GetTimestamp();
                    foreach (string address in VRChatOscState.Addresses)
                    {
                        if (tree?.GetNodeWithPath(address)?.Value is [var value, ..])
                            _received.Enqueue(new ReceivedValue(address, value, now));
                    }
                }
            }
            catch (Exception)
            {
                // VRChat closed, or has OSC turned off. The window asks again later.
            }
        });
    }

    private async Task ListenAsync(CancellationToken cancel)
    {
        int oscPort = Extensions.GetAvailableUdpPort();
        int httpPort = Extensions.GetAvailableTcpPort();

        using var listener = new OscListener(new IPEndPoint(IPAddress.Loopback, oscPort))
        {
            EnableTransparentBundleToMessageConversion = true,
        };
        var logger = NullLogger<OSCQueryService>.Instance;
        using OSCQueryService service = new OSCQueryServiceBuilder()
            .WithServiceName(ServiceName)
            .WithTcpPort(httpPort)
            .WithUdpPort(oscPort)
            .WithLogger(logger)
            .WithDiscovery(new MeaModDiscovery(logger))
            .StartHttpServer()
            .Build();

        // VRChat sends every /avatar message to apps that list an /avatar address. List it before advertising.
        service.AddEndpoint<string>(VRChatOscState.AvatarChange, Attributes.AccessValues.WriteOnly);
        service.OnOscQueryServiceAdded += profile =>
        {
            if (profile.name.StartsWith(VRChatServicePrefix, StringComparison.Ordinal)) ReadCurrentValues();
        };
        service.AdvertiseOSCQueryService(ServiceName, httpPort);
        service.AdvertiseOSCService(ServiceName, oscPort);
        _service = service;

        try
        {
            while (true)
            {
                OscMessage message;
                try
                {
                    message = await listener.ReceiveMessageAsync(cancel);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (Exception ex) when (ex is not ObjectDisposedException)
                {
                    continue; // a damaged message
                }

                if (VRChatOscState.IsFollowed(message.Address) && message.Arguments is [var value, ..])
                    _received.Enqueue(new ReceivedValue(message.Address, value, Stopwatch.GetTimestamp()));
            }
        }
        finally
        {
            _service = null;
        }
    }
}
