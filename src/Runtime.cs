using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace DonationRoulette;

public record ScreenPresentation(Job? Job,string Phase);

public sealed class Runtime(Workflow workflow, Configuration configuration, IAudioOutput? music=null, IAudioOutput? effects=null, Func<ICommandConnection>? commandFactory=null, Func<DateTimeOffset>? clock=null):IDisposable
{
    private Configuration config=configuration;
    public Configuration Config {get=>Volatile.Read(ref config);set=>ApplyConfiguration(value);}
    public void ApplyConfiguration(Configuration value,Action<Configuration>? save=null)
    {
        lock(this)
        {
            if(value.ActiveProfile!=config.ActiveProfile&&workflow.OutstandingCount>0)throw new InvalidOperationException("접수된 미처리 작업이 있어 프로필을 바꿀 수 없습니다");
            save?.Invoke(value);Volatile.Write(ref config,value);
        }
    }
    public int ServerPort {get;}=configuration.Port;
    public IAudioOutput Music {get;}=music??new AudioEngine();
    public IAudioOutput Effects {get;}=effects??new AudioEngine();
    private readonly Func<ICommandConnection> createCommand=commandFactory??(()=>new WarudoCommandConnection());
    private readonly Func<DateTimeOffset> now=clock??(()=>DateTimeOffset.UtcNow);
    public DateTimeOffset ScreenSeen {get;private set;}=DateTimeOffset.MinValue;
    public bool ScreenConnected=>now()-ScreenSeen<TimeSpan.FromSeconds(4);
    public string? ScreenOwner {get;private set;}
    public string LastCommand {get;private set;}=workflow.LastOutfitReport();
    public string CommandPathReport {get;private set;}="아직 검사하지 않음";
    public async Task<string> CheckCommandPath()
    {
        using var socket=createCommand();using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(3));
        try{await socket.ConnectAsync(timeout.Token);CommandPathReport="접속 가능 (명령 미전송, 연결 유지 아님) / "+DateTimeOffset.Now.ToString("HH:mm:ss");}
        catch(Exception e){CommandPathReport="연결 확인 실패: "+e.Message+" / "+DateTimeOffset.Now.ToString("HH:mm:ss");}
        return CommandPathReport;
    }
    public string? ActiveMusic {get;private set;}
    public DateTimeOffset BridgeSeen {get;private set;}=DateTimeOffset.MinValue;
    public bool BridgeConnected=>now()-BridgeSeen<TimeSpan.FromSeconds(4);
    public void BridgeHeartbeat()=>BridgeSeen=now();
    private readonly SemaphoreSlim pump=new(1);
    private CancellationTokenSource shutdown=new();
    private Task? loop;
    private bool disconnected;
    private readonly object taskGate=new();
    private readonly HashSet<Task> tasks=[];
    private bool preview;
    private string? pendingDisplayReplay;
    // A stopped music lane must not consume the next paid roulette without its song.
    private bool MusicOwnsPresentation=>workflow.LaneStopped("music")||ActiveMusic!=null||preview||Music.IsPlaying||workflow.HasState("starting","music")||workflow.HasState("playing","music")||workflow.HasState("ready","music");
    public ScreenPresentation Presentation()
    {
        lock(this)
        {
            if(workflow.NextJob("displaying") is Job display)return new(display,"roulette");
            var music=ActiveMusic is string id?workflow.FindJob(id):workflow.NextJob("ready","music");
            return music is {Rule.Roulette:true}&&music.State is "ready" or "starting" or "playing"?new(music,music.State=="ready"?"music-waiting":music.State=="starting"?"music-preparing":Music.IsPlaying?"music":"music-paused"):new(null,"idle");
        }
    }
    private string? skip;
    private readonly HashSet<string> operatorStoppedMusic=[];
    private HashSet<string>? drain;
    public bool Draining=>drain!=null;
    public bool DrainComplete=>drain!=null&&workflow.AllTerminal(drain);
    public void BeginDrain(){lock(this){if(workflow.Stopped)throw new InvalidOperationException("먼저 정지 원인과 대기열을 확인하고 수동 재개하세요");drain=workflow.OutstandingIds().ToHashSet();workflow.Note("","shutdown-drain",string.Join(",",drain));}}
    public void CancelDrain(){lock(this){drain=null;workflow.SetFlag("manual",true);workflow.Note("","shutdown-cancel","종료 취소: 확인 후 수동 재개");}}
    private void Track(Task task){lock(taskGate)tasks.Add(task);_=task.ContinueWith(t=>{lock(taskGate)tasks.Remove(t);if(t.IsFaulted)workflow.Note("","task-error",t.Exception!.GetBaseException().Message);},TaskScheduler.Default);}
    public void Start()=>loop=Loop();
    internal Task Step()=>Tick();
    private async Task Loop()
    {
        using var timer=new PeriodicTimer(TimeSpan.FromMilliseconds(200));
        try{while(await timer.WaitForNextTickAsync(shutdown.Token))await Tick();}catch(OperationCanceledException){}
    }
    public string? Receive(Donation donation)
    {
        lock(this){var snapshot=config;return workflow.Receive(snapshot.ActiveProfile,donation,snapshot.Profiles.Single(p=>p.Id==snapshot.ActiveProfile).Rules);}
    }
    public string RunRoulette(Rule rule)
    {
        lock(this){if(workflow.Stopped)throw new InvalidOperationException("먼저 재개하세요");
            if(rule.Kind!="roulette")throw new InvalidOperationException("일반 룰렛 규칙을 선택하세요");
            var manual=rule with{Enabled=true,Platform="manual",Unit="manual",Minimum=0,Maximum=0};
            return workflow.Receive(Config.ActiveProfile,new("manual",Guid.NewGuid().ToString(),"운영자 수동 룰렛",0,"manual",true,EventIdSource:"manual-generated"),[manual])!;
        }
    }
    public bool Heartbeat(string owner)
    {
        lock(this)
        {
            if(ScreenOwner!=null&&ScreenOwner!=owner&&ScreenConnected)return false;
            if(ScreenOwner!=null&&ScreenOwner!=owner)workflow.HoldDisplays();
            ScreenOwner=owner;ScreenSeen=now();return true;
        }
    }
    public void Reveal(string owner,string id,string attempt)
    {
        lock(this){if(owner!=ScreenOwner||!ScreenConnected)throw new InvalidOperationException("방송용 화면 소유권 없음");workflow.Reveal(id,attempt);}
    }
    public void DisplayStarted(string owner,string id,string attempt)
    {
        lock(this){if(owner!=ScreenOwner||!ScreenConnected)throw new InvalidOperationException("방송용 화면 소유권 없음");
            if(workflow.MarkDisplayStarted(id,attempt)&&workflow.FindJob(id).Rule.Design?.Sound is string sound&&!string.IsNullOrWhiteSpace(sound))Track(PlayEffect(id,sound));}
    }
    public void DisplayFailed(string owner,string id,string attempt)
    {
        lock(this){if(owner!=ScreenOwner||!ScreenConnected)throw new InvalidOperationException("방송용 화면 소유권 없음");var job=workflow.FindJob(id);
            if(job.State!="displaying"||job.Attempt!=attempt)return;
            workflow.HoldDisplays("HTML 연출 또는 완료 신호 실패: 같은 결과 수동 재개 필요");workflow.Note(id,"display-error",attempt);Effects.Stop();}
    }
    private async Task Tick()
    {
        if(!await pump.WaitAsync(0))return;
        try
        {
            lock(this)
            {
            if(!ScreenConnected&&!disconnected){if(ScreenOwner!=null)workflow.HoldDisplays();Effects.Stop();disconnected=true;}
            if(ScreenConnected)disconnected=false;
            if(workflow.Stopped)return;
            // Draw immediately before display; hidden draws can proceed independently.
            var canDisplay=ScreenConnected&&!workflow.LaneStopped("display")&&!workflow.HasState("displaying")&&!MusicOwnsPresentation;
            var pending=workflow.NextJob("pending",roulette:canDisplay?null:false,eligible:drain);
            if(pending!=null)
            {
                try{workflow.ConfirmResult(pending.Id);}catch(Exception e){workflow.Transition(pending.Id,"pending","held",e.Message);}
            }
            if(ScreenConnected&&!workflow.LaneStopped("display")&&!workflow.HasState("displaying")&&!MusicOwnsPresentation)
            {
                var display=pendingDisplayReplay is string replay?workflow.FindJob(replay):workflow.NextJob("display-pending",eligible:drain);
                if(display!=null)
                {
                    if(display.State is "display-held" or "display-pending")workflow.BeginDisplay(display.Id);pendingDisplayReplay=null;
                }
            }
            if(ActiveMusic==null&&!preview&&!workflow.LaneStopped("music")&&!workflow.HasState("displaying"))
            {
                var next=workflow.NextJob("ready","music",eligible:drain);
                if(next!=null){workflow.Transition(next.Id,"ready","starting");ActiveMusic=next.Id;Track(PlayMusic(next));}
            }
            if(!workflow.LaneStopped("outfit"))
            {
                var next=workflow.NextJob("ready","outfit",eligible:drain);
                if(next!=null&&!workflow.HasState("sending")){workflow.Transition(next.Id,"ready","sending");Track(SendOutfit(next));}
            }
            }
        }
        catch(Exception e){workflow.Note("","runtime-error",e.Message);workflow.SetFlag("manual",true);}
        finally{pump.Release();}
    }
    private async Task PlayEffect(string id,string sound)
    {
        try{Task play;lock(this){if(workflow.Stopped)return;Effects.Volume=Config.EffectVolume;play=Effects.PlayAsync(new("effect","룰렛 효과음",1,sound),Config.EffectDevice??"",startGate:StartEffect);}await play;}
        catch(Exception e){workflow.Note(id,"effect-error",e.Message);}
    }
    private async Task PlayMusic(Job job)
    {
        try
        {
            Task play;
            lock(this){if(workflow.LaneStopped("music"))throw new OperationCanceledException();Music.Volume=Config.MusicVolume;play=Music.PlayAsync(PortableMusic.Resolve(job.Rule.Candidates.Single(c=>c.Id==job.Winner),PortableMusic.DirectoryPath).FullSong(),Config.MusicDevice??"",()=>workflow.Transition(job.Id,"starting","playing"),StartMusic);}
            await play;
            workflow.Transition(job.Id,"playing","completed","전체 곡 재생 완료");
        }
        catch(OperationCanceledException){lock(this){var state=workflow.FindJob(job.Id).State;var skipped=skip==job.Id;var operatorStop=operatorStoppedMusic.Remove(job.Id);workflow.Transition(job.Id,state,skipped?"cancelled":"interrupted",skipped?"운영자 건너뛰기":"음악 중단: 개별 재시도 가능");if(!skipped&&!operatorStop)workflow.SetFlag("music",true);skip=null;}}
        catch(Exception e){var state=workflow.FindJob(job.Id).State;workflow.Transition(job.Id,state,"error",e.Message);workflow.SetFlag("music",true);}
        finally{lock(this){operatorStoppedMusic.Remove(job.Id);ActiveMusic=null;}}
    }
    private async Task SendOutfit(Job job)
    {
        using var socket=createCommand();
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var transmitting=false;
        try
        {
            await socket.ConnectAsync(timeout.Token);
            CommandPathReport="마지막 송신 연결 성공 / "+DateTimeOffset.Now.ToString("HH:mm:ss");
            var command=job.Rule.Candidates.Single(c=>c.Id==job.Winner);
            Task send;
            lock(this){if(workflow.LaneStopped("outfit"))throw new InvalidOperationException("전송 직전 실행 차단 상태");transmitting=true;send=socket.SendAsync(command.Reference,timeout.Token);}
            await send;
            workflow.Transition(job.Id,"sending","completed","명령 전송 완료 — 수신·의상 적용 미확인");
            LastCommand=command.Name+": 명령 전송 완료 (의상 적용 미확인)";
        }
        catch(Exception e)
        {
            workflow.Transition(job.Id,"sending",transmitting?"uncertain":"error",transmitting?"전송 여부 불확실 — 수동 확인 필요":e.Message);
            workflow.SetFlag("outfit",true);LastCommand=transmitting?"전송 여부 불확실":"전송 실패";
        }
    }
    public void Emergency()
    {
        lock(this){workflow.SetFlag("emergency",true);if(ActiveMusic!=null)operatorStoppedMusic.Add(ActiveMusic);Music.Stop();Effects.Stop();workflow.HoldDisplays();}
    }
    public void Resume()
    {
        lock(this){workflow.SetFlag("emergency",false);workflow.SetFlag("restart",false);workflow.SetFlag("manual",false);workflow.SetFlag("shutdown",false);}
    }
    public string ResumeAll()
    {
        lock(this)
        {
            Resume();var waiting=new List<string>();
            if(workflow.HasState("error","music")){workflow.SetFlag("music",true);waiting.Add("음악 오류 항목은 개별 재시도");}
            else{workflow.SetFlag("music",false);if(ActiveMusic is string active&&!operatorStoppedMusic.Contains(active))Music.Resume();}
            if(workflow.HasState("error","outfit")||workflow.HasState("uncertain","outfit")){workflow.SetFlag("outfit",true);waiting.Add("의상 오류·전송 불확실 항목 확인");}
            else workflow.SetFlag("outfit",false);
            if(ScreenConnected)
            {
                workflow.SetFlag("display",false);
                if(!workflow.HasState("displaying")&&workflow.NextJob("display-held") is Job held){if(MusicOwnsPresentation)pendingDisplayReplay=held.Id;else workflow.BeginDisplay(held.Id);}
            }
            else{workflow.SetFlag("display",true);waiting.Add("슬롯 화면 연결 후 재개");}
            workflow.Note("","operator-resume-all",string.Join(" / ",waiting));
            return waiting.Count==0?"정상 대기열을 재개했습니다.":"정상 대기열 재개 · "+string.Join(" / ",waiting);
        }
    }
    public void StopCurrentMusic()
    {
        lock(this){workflow.SetFlag("music",true);if(ActiveMusic!=null)operatorStoppedMusic.Add(ActiveMusic);Music.Stop();}
    }
    public void Skip(){lock(this){if(workflow.Stopped)throw new InvalidOperationException("실행 정지 상태");if(ActiveMusic!=null){skip=ActiveMusic;Music.Stop();}}}
    public string Manual(Candidate candidate,string kind,string group,bool roulette=false)
    {
        lock(this)
        {
            if(workflow.Stopped)throw new InvalidOperationException("실행 정지 중 수동 실행 차단");
            var id=Guid.NewGuid().ToString();var rule=new Rule("manual:"+id,1,"수동 "+candidate.Name,true,"manual","manual",0,0,1,kind,false,group,[candidate],roulette);
            return workflow.Receive(Config.ActiveProfile,new("manual",id,"운영자 수동 테스트",0,"manual",true,EventIdSource:"manual-generated"),[rule])!;
        }
    }
    public async Task Preview(Candidate candidate,bool effect=false)
    {
        Task task;
        lock(this)
        {
            if(workflow.Stopped)throw new InvalidOperationException("실행 정지 중 출력 테스트 차단");
            if(!effect&&(ActiveMusic!=null||preview))throw new InvalidOperationException("현재 음악이 끝난 뒤 미리듣기하세요");
            if(!effect&&workflow.HasState("displaying"))throw new InvalidOperationException("룰렛 결과 공개가 끝난 뒤 미리듣기하세요");
            var engine=effect?Effects:Music;engine.Volume=effect?Config.EffectVolume:Config.MusicVolume;
            task=engine.PlayAsync(effect?candidate:PortableMusic.Resolve(candidate,PortableMusic.DirectoryPath).FullSong(),(effect?Config.EffectDevice:Config.MusicDevice)??"",startGate:StartEffect);if(!effect)preview=true;
            Track(task);workflow.Note("","preview-start",candidate.Id);
        }
        try{await task;}finally{if(!effect)preview=false;}
    }
    public void PauseDisplay(){lock(this){workflow.SetFlag("manual",true);workflow.HoldDisplays();Effects.Stop();Music.Pause();}}
    private void StartMusic(Action start){lock(this){if(workflow.LaneStopped("music")){if(workflow.Stopped&&ActiveMusic!=null)operatorStoppedMusic.Add(ActiveMusic);throw new OperationCanceledException();}start();}}
    private void StartEffect(Action start){lock(this){if(workflow.Stopped)throw new OperationCanceledException();start();}}
    public void PauseLane(string lane)
    {
        lock(this){workflow.SetFlag(lane,true);if(lane=="display"){workflow.HoldDisplays();Effects.Stop();}if(lane=="music")Music.Pause();}
    }
    public void ResumeLane(string lane)
    {
        lock(this){if(workflow.Stopped)throw new InvalidOperationException("전체 정지 상태를 먼저 확인하고 수동 재개하세요");
            if(lane=="display"&&workflow.NextJob("display-held") is Job held){ReplayDisplay(held.Id);return;}
            workflow.SetFlag(lane,false);if(lane=="music")Music.Resume();}
    }
    public void ReplayDisplay(string id)
    {
        lock(this){if(workflow.Stopped||!ScreenConnected)throw new InvalidOperationException("전체 정지 해제와 룰렛 화면 연결을 먼저 확인하세요");
            var job=workflow.FindJob(id);if(job.State!="display-held")throw new InvalidOperationException("표시 보류 작업이 아닙니다");
            workflow.SetFlag("display",false);if(MusicOwnsPresentation){pendingDisplayReplay=id;workflow.Note(id,"display-replay-queued","현재 음악 종료 후 같은 결과로 재개");}else workflow.BeginDisplay(id);}
    }
    public void Dispose()
    {
        shutdown.Cancel();loop?.GetAwaiter().GetResult();workflow.SetFlag("shutdown",true);Music.Stop();Effects.Stop();
        Task[] pending;lock(taskGate)pending=tasks.ToArray();try{Task.WhenAll(pending).GetAwaiter().GetResult();}catch(OperationCanceledException){}
        Music.Dispose();Effects.Dispose();shutdown.Dispose();pump.Dispose();
    }
}
