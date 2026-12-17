using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;

namespace Scribe.Server.Tests;

public sealed class LocalSessionGateTests
{
    [Fact]
    public void Claim_Heartbeat_Shutdown_RoundTrip()
    {
        var lifetime = new FakeLifetime();
        var gate = new LocalSessionGate(lifetime);
        var owner = "owner-1";

        Assert.False(gate.Claim("wrong", owner));
        Assert.True(gate.Claim(gate.SessionToken, owner));
        Assert.True(gate.Heartbeat(gate.SessionToken, owner));
        Assert.False(gate.Heartbeat(gate.SessionToken, "other"));
        Assert.True(gate.TryShutdown(gate.SessionToken, owner));
        Assert.True(lifetime.StoppingRequested);
        Assert.False(gate.Claim(gate.SessionToken, owner));
        Assert.True(gate.TryShutdown(gate.SessionToken, owner)); // already stopping
    }

    [Fact]
    public void IsLoopback_DetectsLoopbackAddresses()
    {
        var ctx = new DefaultHttpContext();
        ctx.Connection.RemoteIpAddress = IPAddress.Loopback;
        Assert.True(LocalSessionGate.IsLoopback(ctx));

        ctx.Connection.RemoteIpAddress = IPAddress.Parse("8.8.8.8");
        Assert.False(LocalSessionGate.IsLoopback(ctx));

        ctx.Connection.RemoteIpAddress = null;
        Assert.False(LocalSessionGate.IsLoopback(ctx));
    }

    private sealed class FakeLifetime : IHostApplicationLifetime
    {
        private readonly CancellationTokenSource _started = new();
        private readonly CancellationTokenSource _stopping = new();
        private readonly CancellationTokenSource _stopped = new();

        public CancellationToken ApplicationStarted => _started.Token;
        public CancellationToken ApplicationStopping => _stopping.Token;
        public CancellationToken ApplicationStopped => _stopped.Token;
        public bool StoppingRequested { get; private set; }

        public void StopApplication()
        {
            StoppingRequested = true;
            _stopping.Cancel();
        }
    }
}
