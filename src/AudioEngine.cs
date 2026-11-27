using System.IO;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace DonationRoulette;

public record AudioDevice(string Id, string Name);

// One instance per output lane: music and effects never share device fallback logic.
public sealed class AudioEngine : IAudioOutput
{
    private readonly object gate = new();
    private WasapiOut? output;
    private AudioFileReader? reader;
    private MMDevice? device;
    private SegmentProvider? segment;
    private TaskCompletionSource? completion;
    private CancellationTokenSource? initialization;
    private float volume = 1;
    public static AudioDevice[] Devices()
    {
        using var enumerator = new MMDeviceEnumerator();
        return enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active)
            .Select(d => { using(d) return new AudioDevice(d.ID, d.FriendlyName); }).ToArray();
    }
    public static string DefaultDevice()
    {
        using var enumerator=new MMDeviceEnumerator();
        using var device=enumerator.GetDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia);
        return device.ID;
    }
    public float Volume { get { lock(gate) return volume; } set { lock(gate) { if(!float.IsFinite(value)||value<0||value>1)throw new ArgumentOutOfRangeException(nameof(value));volume=value;if(segment!=null)segment.Master=value; } } }
    public TimeSpan Position { get {lock(gate)return reader?.CurrentTime ?? TimeSpan.Zero;} }
    public bool IsPlaying { get {lock(gate)return output?.PlaybackState==PlaybackState.Playing;} }
    public Task PlayAsync(Candidate song,string deviceId,Action? started=null,Action<Action>? startGate=null)
    {
        lock(gate)
        {
            if(output!=null||initialization!=null)throw new InvalidOperationException("오디오 출력 사용 중");
            if(string.IsNullOrWhiteSpace(deviceId))throw new InvalidOperationException("출력 장치를 선택하세요");
            var token=new CancellationTokenSource();initialization=token;return PrepareAndPlay(song,deviceId,started,startGate,token);
        }
    }
    private async Task PrepareAndPlay(Candidate song,string deviceId,Action? started,Action<Action>? startGate,CancellationTokenSource token)
    {
        AudioFileReader? preparedReader=null;MMDevice? preparedDevice=null;WasapiOut? preparedOutput=null;SegmentProvider? preparedSegment=null;var adopted=false;
        try
        {
            await Task.Run(()=>
            {
                token.Token.ThrowIfCancellationRequested();
                if(!File.Exists(song.Reference))throw new FileNotFoundException("음원 파일이 없습니다",song.Reference);
                using var enumerator=new MMDeviceEnumerator();preparedDevice=enumerator.GetDevice(deviceId);
                if(preparedDevice.State!=DeviceState.Active)throw new InvalidOperationException("선택 출력 장치가 비활성 상태입니다");
                preparedReader=new AudioFileReader(song.Reference);ValidateSegment(song,preparedReader.TotalTime.TotalSeconds);
                var end=song.End??preparedReader.TotalTime.TotalSeconds;preparedReader.CurrentTime=TimeSpan.FromSeconds(song.Start);
                preparedSegment=new SegmentProvider(preparedReader,song.End.HasValue?end-song.Start:null,song.FadeIn,song.FadeOut,(float)song.Volume);
                token.Token.ThrowIfCancellationRequested();preparedOutput=new WasapiOut(preparedDevice,AudioClientShareMode.Shared,true,100);preparedOutput.Init(preparedSegment);
            },token.Token).ConfigureAwait(false);
            var done=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            void Start()
            {
                lock(gate){token.Token.ThrowIfCancellationRequested();device=preparedDevice;reader=preparedReader;segment=preparedSegment;output=preparedOutput;completion=done;segment!.Master=volume;adopted=true;initialization=null;output!.PlaybackStopped+=Stopped;output.Play();started?.Invoke();}
            }
            if(startGate==null)Start();else startGate(Start);
            await done.Task.ConfigureAwait(false);
        }
        catch
        {
            lock(gate){if(adopted&&ReferenceEquals(output,preparedOutput))Release();}
            throw;
        }
        finally
        {
            lock(gate){if(ReferenceEquals(initialization,token))initialization=null;}
            if(!adopted){preparedOutput?.Dispose();preparedReader?.Dispose();preparedDevice?.Dispose();}
            token.Dispose();
        }
    }
    public static void ValidateSegment(Candidate song,double duration)
    {
        var end=song.End ?? duration;
        if(!double.IsFinite(duration)||duration<=0||!double.IsFinite(song.Start)||!double.IsFinite(end)||!double.IsFinite(song.FadeIn)||!double.IsFinite(song.FadeOut)||!double.IsFinite(song.Volume)||song.Start<0||end<=song.Start||end>duration+.001||song.FadeIn<0||song.FadeOut<0||song.FadeIn+song.FadeOut>end-song.Start||song.Volume<0||song.Volume>1)
            throw new ArgumentException("파일 길이·재생 구간·페이드·볼륨 설정이 잘못되었습니다");
    }
    internal static ISampleProvider TestSegment(ISampleProvider source,double? seconds,double fadeIn,double fadeOut,float gain,float master)=>new SegmentProvider(source,seconds,fadeIn,fadeOut,gain){Master=master};
    private void Stopped(object? sender,StoppedEventArgs args)
    {
        lock(gate)
        {
            if(!ReferenceEquals(sender,output))return;
            var done=completion;var natural=segment?.Finished==true;
            Release();
            if(args.Exception!=null)done?.TrySetException(args.Exception);
            else if(natural)done?.TrySetResult();
            else done?.TrySetCanceled();
        }
    }
    public void Pause(){lock(gate)output?.Pause();}
    public void Resume(){lock(gate)output?.Play();}
    public void Stop(){lock(gate){initialization?.Cancel();initialization=null;var done=completion;Release();done?.TrySetCanceled();}}
    private void Release()
    {
        if(output!=null){output.PlaybackStopped-=Stopped;output.Dispose();output=null;}
        reader?.Dispose();reader=null;device?.Dispose();device=null;segment=null;completion=null;
    }
    public void Dispose()=>Stop();
    private sealed class SegmentProvider(ISampleProvider source,double? seconds,double fadeIn,double fadeOut,float gain):ISampleProvider
    {
        public WaveFormat WaveFormat=>source.WaveFormat;
        private long read;
        private readonly long total=seconds is double length?(long)(length*source.WaveFormat.SampleRate)*source.WaveFormat.Channels:long.MaxValue;
        private bool ended;
        public volatile float Master=1;
        public bool Finished=>ended||read>=total;
        public int Read(float[] buffer,int offset,int count)
        {
            count=(int)Math.Min(count,total-read);
            var n=source.Read(buffer,offset,count);
            for(var i=0;i<n;i++)
            {
                var t=((read+i)/WaveFormat.Channels)/(double)WaveFormat.SampleRate;
                var envelope=Math.Min(fadeIn>0?Math.Min(1,t/fadeIn):1,fadeOut>0&&seconds.HasValue?Math.Clamp((seconds.Value-t)/fadeOut,0,1):1);
                buffer[offset+i]*=gain*Master*(float)envelope;
            }
            read+=n;
            // MP3 duration headers may differ from decoded length. Full songs finish at actual EOF.
            if(n==0&&seconds==null)ended=true;
            else if(n==0&&read<total)throw new EndOfStreamException("구간 종료 전에 디코더가 종료되었습니다");
            return n;
        }
    }
}
