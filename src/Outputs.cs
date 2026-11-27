using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace DonationRoulette;

public interface IAudioOutput:IDisposable
{
    float Volume {get;set;}
    TimeSpan Position {get;}
    bool IsPlaying {get;}
    Task PlayAsync(Candidate song,string deviceId,Action? started=null,Action<Action>? startGate=null);
    void Pause();
    void Resume();
    void Stop();
}

public interface ICommandConnection:IDisposable
{
    Task ConnectAsync(CancellationToken token);
    Task SendAsync(string command,CancellationToken token);
}

public sealed class WarudoCommandConnection:ICommandConnection
{
    private readonly ClientWebSocket socket=new();
    public Task ConnectAsync(CancellationToken token)=>socket.ConnectAsync(new Uri("ws://127.0.0.1:19190"),token);
    public Task SendAsync(string command,CancellationToken token)=>socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new{action=command}))),WebSocketMessageType.Text,true,token);
    public void Dispose()=>socket.Dispose();
}
