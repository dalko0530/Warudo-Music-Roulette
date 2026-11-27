using System.IO;
namespace DonationRoulette;

public static class RuntimeChecks
{
 internal sealed class FakeAudio:IAudioOutput
 {
  public float Volume{get;set;}=1;
  public TimeSpan Position=>TimeSpan.Zero;
  public bool IsPlaying{get;private set;}
  public bool Fail;
  public bool DeferStart;
  public Action? PendingStart;
  public int Calls;
  public Candidate? Last;
  public string? Device;
  TaskCompletionSource? pending;
  public Task PlayAsync(Candidate song,string device,Action? started=null,Action<Action>? startGate=null){Calls++;Last=song;Device=device;if(Fail)throw new IOException("injected audio error");pending=new(TaskCreationOptions.RunContinuationsAsynchronously);void Start(){IsPlaying=true;started?.Invoke();}void Commit(){try{if(startGate==null)Start();else startGate(Start);}catch(OperationCanceledException){pending.TrySetCanceled();}}if(DeferStart)PendingStart=Commit;else Commit();return pending.Task;}
  public void Complete(){IsPlaying=false;pending?.TrySetResult();}
  public void Pause()=>IsPlaying=false;
  public void Resume()=>IsPlaying=pending?.Task.IsCompleted==false;
  public void Stop(){IsPlaying=false;pending?.TrySetCanceled();}
  public void Dispose()=>Stop();
 }
 internal sealed class Commands
 {
  public readonly List<string> Sent=[];
  public bool FailConnect,FailSend;
  public ICommandConnection Create()=>new Connection(this);
  sealed class Connection(Commands owner):ICommandConnection
  {
   public Task ConnectAsync(CancellationToken token)=>owner.FailConnect?Task.FromException(new IOException("injected connect error")):Task.CompletedTask;
   public Task SendAsync(string command,CancellationToken token){owner.Sent.Add(command);return owner.FailSend?Task.FromException(new IOException("injected send uncertainty")):Task.CompletedTask;}
   public void Dispose(){}
  }
 }
 sealed class Fixture:IDisposable
 {
  readonly string root=Path.Combine(Path.GetTempPath(),"roulette-runtime-"+Guid.NewGuid());
  public readonly Workflow Store;
  public readonly FakeAudio Music=new(),Effects=new();
  public readonly Commands Commands=new();
  public readonly Runtime Runtime;
  public DateTimeOffset Now=DateTimeOffset.UtcNow;
  public Fixture(params Rule[] rules){Directory.CreateDirectory(root);Store=new(Path.Combine(root,"events.db"));Runtime=new(Store,new(1,"p",[new("p","p",rules)],"music-device","effect-device"),Music,Effects,Commands.Create,()=>Now);}
  public void Dispose(){Runtime.Dispose();Store.Dispose();Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();Directory.Delete(root,true);}
 }
 static Candidate Song(string id)=>new(id,id,1,id+".wav",End:1);
 static Rule Rule(string kind,bool roulette=true)=>new("r",1,"통합 검사",true,"mock","test",100,100,1,kind,true,"group",[Song("a"),Song("b")],roulette);
 static Donation Donation()=>new("mock",Guid.NewGuid().ToString(),"<img onerror=alert(1)>",100,"test",true);
 static async Task Until(Func<bool> condition){var timeout=DateTime.UtcNow.AddSeconds(3);while(!condition()){if(DateTime.UtcNow>timeout)throw new Exception("Integration condition timed out");await Task.Delay(5);}}
 public static async Task Run()
 {
  var checks=0;void Check(bool condition,string name){if(!condition)throw new Exception(name);checks++;}
  var soop=TestDonations.Create("soop",33);var chzzk=TestDonations.Create("chzzk",1000);
  var plain=Rule("roulette") with{Candidates=[new("yes","성공",1,""),new("no","실패",1,"")]};
  using(var f=new Fixture(plain))
  {
   var parsed=ConfigurationFile.Parse(System.Text.Json.JsonSerializer.Serialize(f.Runtime.Config));
   Check(parsed.Profiles[0].Rules[0].Kind=="roulette","plain roulette survives settings export/import without audio reference");
   f.Runtime.Resume();f.Runtime.Heartbeat("screen");
   var first=f.Runtime.Receive(Donation())!;var second=f.Runtime.RunRoulette(plain);
   foreach(var id in new[]{first,second}){
    await f.Runtime.Step();var job=f.Store.FindJob(id);
    Check(job.State=="displaying","plain paid/manual roulette starts display");
    f.Runtime.Reveal("screen",id,job.Attempt!);Check(f.Store.FindJob(id).State=="displaying","plain roulette cannot complete before animation start");
    f.Runtime.DisplayStarted("screen",id,job.Attempt!);f.Runtime.Reveal("screen",id,job.Attempt!);f.Runtime.Reveal("screen",id,job.Attempt!);
    Check(f.Store.FindJob(id).State=="completed","plain roulette completes exactly on reveal");
   }
   Check(f.Music.Calls==0&&f.Effects.Calls==0&&f.Commands.Sent.Count==0&&f.Store.OutstandingCount==0,"plain roulette queue drains without music or outfit side effects");
  }
  using(var f=new Fixture(plain))
  {
   f.Runtime.Resume();f.Runtime.Heartbeat("screen");var id=f.Runtime.RunRoulette(plain);await f.Runtime.Step();var winner=f.Store.FindJob(id).Winner;
   f.Runtime.Emergency();f.Runtime.ResumeAll();var job=f.Store.FindJob(id);
   Check(job.State=="displaying"&&job.Winner==winner,"plain roulette recovery preserves winner");
   f.Runtime.DisplayStarted("screen",id,job.Attempt!);f.Runtime.Reveal("screen",id,job.Attempt!);
   Check(f.Store.FindJob(id).State=="completed","recovered plain roulette completes");
  }
  var portableRoot=Path.Combine(Path.GetTempPath(),"roulette-path-check-"+Guid.NewGuid());
  Directory.CreateDirectory(Path.Combine(portableRoot,"Music"));
  try{
   var bundled=Path.Combine(portableRoot,"Music","song.mp3");File.WriteAllText(bundled,"test");
   var old=Path.Combine(portableRoot,"song.mp3");File.WriteAllText(old,"old");
   Check(PortableMusic.Resolve(new("bikini22000:song","song",1,old),portableRoot).Reference==bundled,"updated bundled audio overrides old existing path");
   Check(PortableMusic.Resolve(new("custom","song",1,old),portableRoot).Reference==old,"custom existing audio preserved");
   Check(PortableMusic.Resolve(new("custom","song",1,Path.Combine(portableRoot,"missing","song.mp3")),portableRoot).Reference==bundled,"moved package repairs missing audio path");
  }finally{Directory.Delete(portableRoot,true);}
  using(var f=new Fixture(Rule("music") with{Candidates=[Song("legacy") with{Start=20,End=40,FadeIn=.7,FadeOut=.7}]}))
  {
   f.Runtime.Resume();f.Runtime.Heartbeat("screen");var id=f.Runtime.Receive(Donation())!;
   await f.Runtime.Step();var job=f.Store.FindJob(id);f.Runtime.DisplayStarted("screen",id,job.Attempt!);f.Runtime.Reveal("screen",id,job.Attempt!);await f.Runtime.Step();
   Check(f.Music.Last is {Start:0,End:null,FadeIn:0,FadeOut:0},"legacy queued highlight settings cannot truncate full song playback");
   Check(f.Store.FindJob(id).Rule.Candidates[0].Start==20,"old paid snapshot retained for audit while output plays full file");
   f.Music.Complete();await Until(()=>f.Runtime.ActiveMusic==null);
  }
  using(var f=new Fixture(Rule("music")))
  {
   f.Runtime.Resume();f.Runtime.Heartbeat("screen");
   var ids=Enumerable.Range(0,3).Select(_=>f.Runtime.Receive(Donation())!).ToArray();
   foreach(var id in ids)
   {
    await f.Runtime.Step();var job=f.Store.FindJob(id);Check(job.State=="displaying","burst donation reaches its own roulette in order");
    f.Runtime.DisplayStarted("screen",id,job.Attempt!);f.Runtime.Reveal("screen",id,job.Attempt!);
    await f.Runtime.Step();Check(f.Store.FindJob(id).State=="playing"&&f.Runtime.ActiveMusic==id,"every burst roulette plays its winner");
    for(var tick=0;tick<5;tick++)await f.Runtime.Step();
    Check(f.Store.Jobs().Count(j=>j.State=="displaying")==0,"next burst roulette waits for music completion");
    f.Music.Complete();await Until(()=>f.Runtime.ActiveMusic==null);
   }
   Check(f.Music.Calls==3&&ids.All(id=>f.Store.FindJob(id).State=="completed"),"burst completes three songs exactly once");
  }
  using(var f=new Fixture(Rule("music")))
  {
   f.Runtime.Resume();f.Runtime.Heartbeat("screen");f.Music.Fail=true;
   var first=f.Runtime.Receive(Donation())!;var second=f.Runtime.Receive(Donation())!;
   await f.Runtime.Step();var job=f.Store.FindJob(first);f.Runtime.DisplayStarted("screen",first,job.Attempt!);f.Runtime.Reveal("screen",first,job.Attempt!);
   await f.Runtime.Step();await f.Runtime.Step();await f.Runtime.Step();
   Check(f.Store.FindJob(first).State=="error"&&f.Store.FindJob(second).State=="pending","audio failure stops next paid roulette instead of consuming queue silently");
   f.Runtime.ResumeAll();await f.Runtime.Step();Check(f.Store.FindJob(second).State=="pending","resume cannot bypass unresolved audio failure");
  }
  {
   var rule=Rule("music");var profile=new Profile("p","p",[rule],[],[]);
   var songs=new[]{Song("new") with{End=null}};
   var changed=ProfileOperations.ReplaceMusicCandidates(profile,rule.Id,songs);
   Check(changed.Rules[0].Candidates.SequenceEqual(songs)&&changed.Rules[0].Version==rule.Version+1&&changed.Music!.Length==1,"folder replacement updates rule and library together");
   Check(changed.Rules[0].Minimum==rule.Minimum&&changed.Rules[0].Kind=="music"&&changed.Rules[0].Candidates[0].End==null,"replacement preserves amount and uses actual file end");
   Check(profile.Rules[0].Candidates.Length==2,"replacement leaves previous rule snapshot unchanged");
  }
  Check(soop.IsTest&&chzzk.IsTest&&soop.Unit=="별풍선"&&chzzk.Unit=="원"&&soop.Amount==33&&chzzk.Amount==1000,"test platforms preserve independent units");
  Check(soop.EventId!=TestDonations.Create("soop",33).EventId,"separate test donations have unique IDs");
  using(var f=new Fixture(Rule("music",false) with{Random=false,Platform="chzzk",Unit="원",Minimum=2000,Maximum=2000,Candidates=[Song("fixed")]}))
  {
   f.Runtime.Resume();f.Runtime.Heartbeat("screen");var id=f.Runtime.Receive(TestDonations.Create("chzzk",2000))!;await f.Runtime.Step();var job=f.Store.FindJob(id);
   Check(job.State=="displaying"&&job.Winner=="fixed"&&f.Music.Calls==0,"fixed paid donation requires slot reveal and preserves target");
   f.Runtime.DisplayStarted("screen",id,job.Attempt!);f.Runtime.Reveal("screen",id,job.Attempt!);await f.Runtime.Step();
   Check(f.Music.Last?.Id=="fixed"&&f.Music.Calls==1,"fixed donation plays only designated song after reveal");f.Music.Complete();await Until(()=>f.Runtime.ActiveMusic==null);
  }
  using(var f=new Fixture(Rule("music")))
  {
   f.Runtime.Resume();f.Runtime.Heartbeat("screen");var first=f.Runtime.Receive(Donation())!;await f.Runtime.Step();var draw=f.Store.FindJob(first);
   f.Runtime.DisplayStarted("screen",first,draw.Attempt!);f.Runtime.Reveal("screen",first,draw.Attempt!);await f.Runtime.Step();var second=f.Runtime.Receive(Donation())!;
   for(var i=0;i<5;i++)await f.Runtime.Step();
   Check(f.Store.FindJob(second).State=="pending"&&f.Music.Calls==1&&f.Music.IsPlaying,"playing song blocks next roulette without interruption");
   Check(f.Runtime.Presentation().Job?.Id==first&&f.Runtime.Presentation().Phase=="music","winning song stays visible during playback");
   f.Runtime.PauseDisplay();Check(f.Runtime.Presentation().Job?.Id==first&&f.Runtime.Presentation().Phase=="music-paused","paused song retains winner presentation");
   f.Runtime.ResumeAll();await f.Runtime.Step();Check(f.Store.FindJob(second).State=="pending"&&f.Music.IsPlaying,"resume keeps song ahead of next roulette");
   f.Music.Complete();await Until(()=>f.Runtime.ActiveMusic==null);await f.Runtime.Step();
   Check(f.Store.FindJob(second).State=="displaying"&&f.Music.Calls==1,"next roulette starts only after song completion");
  }
  using(var f=new Fixture(Rule("music")))
  {
   var id=f.Runtime.Receive(Donation())!;await f.Runtime.Step();Check(f.Store.FindJob(id).State=="pending"&&f.Music.Calls==0,"restart keeps received donation pending");
   f.Runtime.Resume();f.Runtime.Heartbeat("screen");await f.Runtime.Step();var job=f.Store.FindJob(id);
   Check(job.State=="displaying"&&f.Music.Calls==0,"no playback before reveal");
   var foreignBlocked=false;try{f.Runtime.Reveal("preview",id,job.Attempt!);}catch(InvalidOperationException){foreignBlocked=true;}
   Check(foreignBlocked,"nonowner preview cannot reveal");f.Runtime.Reveal("screen",id,"old attempt");await f.Runtime.Step();Check(f.Music.Calls==0,"late attempt cannot execute");
   f.Runtime.DisplayStarted("screen",id,job.Attempt!);f.Runtime.Reveal("screen",id,job.Attempt!);f.Runtime.DisplayStarted("screen",id,job.Attempt!);f.Runtime.Reveal("screen",id,job.Attempt!);await f.Runtime.Step();
   Check(f.Music.Calls==1&&f.Music.Last!.Id==job.Winner,"reveal winner equals actual audio target once");Check(f.Store.FindJob(id).State=="playing","start is not completion");
   Check(f.Music.Device=="music-device","selected music endpoint forwarded");f.Music.Complete();await Until(()=>f.Store.FindJob(id).State=="completed");await f.Runtime.Step();Check(f.Music.Calls==1,"completed playback does not repeat");
  }
  using(var f=new Fixture(Rule("music") with{Design=new(Sound:"tick.wav")}))
  {
   f.Effects.Fail=true;f.Runtime.Resume();f.Runtime.Heartbeat("screen");var id=f.Runtime.Receive(Donation())!;await f.Runtime.Step();var job=f.Store.FindJob(id);
   Check(f.Effects.Calls==0,"effect waits for actual HTML start signal");f.Runtime.DisplayStarted("screen",id,job.Attempt!);f.Runtime.DisplayStarted("screen",id,job.Attempt!);
   Check(f.Effects.Calls==1&&f.Effects.Device=="effect-device","effect endpoint independent and repeated start deduplicated");Check(job.State=="displaying"&&!f.Store.Stopped,"effect failure does not block roulette");
   Check(f.Store.Logs().Any(l=>l.Contains("effect-error")),"effect error recorded");f.Runtime.DisplayStarted("screen",id,job.Attempt!);f.Runtime.Reveal("screen",id,job.Attempt!);await f.Runtime.Step();Check(f.Music.Calls==1,"effect error does not block music execution");f.Music.Complete();await Until(()=>f.Store.FindJob(id).State=="completed");
  }
  using(var f=new Fixture())
  {
   f.Runtime.Resume();f.Music.Fail=true;var music=f.Runtime.Manual(Song("bad"),"music","g");await f.Runtime.Step();Check(f.Store.FindJob(music).State=="error"&&f.Store.LaneStopped("music"),"music errors pause music lane");
   var outfit=f.Runtime.Manual(new("o","outfit",1,"outfit_id"),"outfit","g");await f.Runtime.Step();Check(f.Store.FindJob(outfit).State=="completed"&&f.Commands.Sent.SequenceEqual(new[]{"outfit_id"}),"music error leaves outfit lane running");
   f.Music.Fail=false;f.Runtime.ResumeLane("music");f.Commands.FailConnect=true;var failed=f.Runtime.Manual(new("x","x",1,"x"),"outfit","g");await f.Runtime.Step();Check(f.Store.FindJob(failed).State=="error"&&f.Store.LaneStopped("outfit"),"connect error pauses outfit only");
   var good=f.Runtime.Manual(Song("good"),"music","g");await f.Runtime.Step();Check(f.Store.FindJob(good).State=="playing","outfit error leaves music running");f.Music.Complete();await Until(()=>f.Store.FindJob(good).State=="completed");
  }
  using(var f=new Fixture())
  {
   f.Runtime.Resume();f.Commands.FailSend=true;var uncertain=f.Runtime.Manual(new("u","u",1,"u"),"outfit","g");await f.Runtime.Step();Check(f.Store.FindJob(uncertain).State=="uncertain","send exception records uncertainty");
   f.Runtime.ResumeLane("outfit");await f.Runtime.Step();Check(f.Commands.Sent.Count==1,"uncertain send never automatically retransmitted");
  }
  using(var f=new Fixture(Rule("music")))
  {
   f.Runtime.Resume();f.Runtime.Heartbeat("screen");var id=f.Runtime.Receive(Donation())!;await f.Runtime.Step();var winner=f.Store.FindJob(id).Winner;
   f.Runtime.Emergency();Check(f.Store.FindJob(id).State=="display-held","emergency preserves and holds draw");
   f.Runtime.Heartbeat("screen");var next=f.Runtime.Receive(Donation())!;await f.Runtime.Step();Check(f.Store.FindJob(next).State=="pending"&&f.Store.Stopped,"emergency stores new donation without executing");
   var blocked=false;try{await f.Runtime.Preview(Song("preview"));}catch(InvalidOperationException){blocked=true;}Check(blocked&&f.Music.Calls==0,"preview cannot bypass emergency");
   f.Runtime.Resume();await f.Runtime.Step();Check(f.Store.FindJob(id).Winner==winner&&f.Store.FindJob(id).State=="display-held","resume does not replay held display automatically");
  }
  using(var f=new Fixture())
  {
   f.Runtime.Resume();var first=f.Runtime.Manual(Song("first"),"music","g");var second=f.Runtime.Manual(Song("second"),"music","g");await f.Runtime.Step();await f.Runtime.Step();Check(f.Music.Calls==1&&f.Store.FindJob(second).State=="ready","new donation cannot interrupt current music");
   var profileBlocked=false;var saved=false;try{f.Runtime.ApplyConfiguration(f.Runtime.Config with{ActiveProfile="new",Profiles=[..f.Runtime.Config.Profiles,new("new","new",[])]},_=>saved=true);}catch(InvalidOperationException){profileBlocked=true;}
   Check(profileBlocked&&!saved&&f.Runtime.Config.ActiveProfile=="p","profile switch with paid or manual outstanding jobs is rejected before settings write");
   f.Runtime.Skip();await Until(()=>f.Store.FindJob(first).State=="cancelled");await f.Runtime.Step();Check(f.Music.Calls==2&&f.Music.Last!.Id=="second","skip records cancellation then plays next");f.Music.Complete();await Until(()=>f.Store.FindJob(second).State=="completed");
  }
  using(var f=new Fixture(Rule("outfit")))
  {
   f.Runtime.Resume();f.Runtime.Heartbeat("original-screen");var first=f.Runtime.Receive(Donation())!;await f.Runtime.Step();var initial=f.Store.FindJob(first);
   f.Runtime.DisplayFailed("original-screen",first,"late-error");Check(f.Store.FindJob(first).State=="displaying","late animation error cannot hold newer attempt");
   f.Runtime.DisplayFailed("original-screen",first,initial.Attempt!);Check(f.Store.FindJob(first).State=="display-held"&&f.Store.LaneStopped("display"),"actual HTML failure pauses display without executing");
   f.Runtime.ReplayDisplay(first);Check(f.Store.FindJob(first).Winner==initial.Winner,"HTML failure recovery preserves confirmed result");initial=f.Store.FindJob(first);
   f.Now=f.Now.AddSeconds(5);await f.Runtime.Step();Check(f.Store.FindJob(first).State=="display-held"&&f.Store.LaneStopped("display"),"disconnect pauses entire display queue");
   var waiting=f.Runtime.Receive(Donation())!;f.Runtime.Heartbeat("replacement-screen");await f.Runtime.Step();Check(f.Store.FindJob(waiting).State=="pending"&&f.Store.FindJob(first).Winner==initial.Winner,"reconnection neither resumes pending display nor redraws winner");
   var bypass=f.Runtime.Manual(new("safe","safe",1,"safe"),"outfit","manual");await f.Runtime.Step();Check(f.Store.FindJob(bypass).State=="completed","screen failure does not block no-roulette command");
   f.Runtime.ReplayDisplay(first);var replay=f.Store.FindJob(first);Check(replay.Attempt!=initial.Attempt&&replay.Winner==initial.Winner,"manual replay keeps winner and creates new attempt");
   f.Runtime.Reveal("replacement-screen",first,initial.Attempt!);await f.Runtime.Step();Check(f.Commands.Sent.Count==1,"old display attempt cannot dispatch replayed command");
   f.Runtime.DisplayStarted("replacement-screen",first,replay.Attempt!);f.Runtime.Reveal("replacement-screen",first,replay.Attempt!);await f.Runtime.Step();Check(f.Store.FindJob(first).State=="completed"&&f.Commands.Sent.Last()==replay.Rule.Candidates.Single(c=>c.Id==replay.Winner).Reference,"same replay winner sent after new reveal only");
  }
  using(var f=new Fixture())
  {
   f.Runtime.Resume();f.Music.DeferStart=true;var id=f.Runtime.Manual(Song("slow-open"),"music","g");await f.Runtime.Step();var finishDecode=f.Music.PendingStart!;
   Check(f.Store.FindJob(id).State=="starting"&&!f.Music.IsPlaying,"slow decoder initialization does not count as playback start");
   f.Runtime.Emergency();finishDecode();await Until(()=>f.Store.FindJob(id).State=="interrupted");
   Check(!f.Music.IsPlaying&&f.Store.Stopped,"late decoder completion cannot start audio after emergency stop");
  }
  using(var f=new Fixture())
  {
   f.Runtime.ResumeAll();var first=f.Runtime.Manual(Song("first"),"music","g");var second=f.Runtime.Manual(Song("second"),"music","g");await f.Runtime.Step();
   f.Runtime.PauseDisplay();Check(!f.Music.IsPlaying,"ordinary pause holds current music");f.Runtime.ResumeAll();
   Check(f.Music.IsPlaying&&f.Music.Calls==1&&!f.Store.LaneStopped("music"),"one operator resume continues current playback without replay");
   f.Runtime.Emergency();f.Runtime.ResumeAll();await Until(()=>f.Store.FindJob(first).State=="interrupted");await f.Runtime.Step();
   Check(!f.Store.LaneStopped("music")&&f.Music.Calls==2&&f.Store.FindJob(second).State=="playing","rapid emergency then unified resume cannot leave a late music hold");
   Check(f.Store.FindJob(first).State=="interrupted","unified resume retains interrupted song for optional individual retry");
  }
  using(var f=new Fixture(Rule("outfit")))
  {
   f.Runtime.Heartbeat("screen");f.Runtime.ResumeAll();var id=f.Runtime.Receive(Donation())!;await f.Runtime.Step();var first=f.Store.FindJob(id);
   f.Runtime.PauseDisplay();f.Runtime.ResumeAll();var replay=f.Store.FindJob(id);
   Check(replay.State=="displaying"&&replay.Winner==first.Winner&&replay.Attempt!=first.Attempt,"one operator resume replays held slot with same saved winner");
   f.Runtime.DisplayStarted("screen",id,replay.Attempt!);f.Runtime.Reveal("screen",id,replay.Attempt!);await f.Runtime.Step();
   Check(f.Commands.Sent.Count==1,"unified slot resume sends command only once after reveal");
  }
  using(var f=new Fixture())
  {
   f.Runtime.ResumeAll();f.Music.Fail=true;var music=f.Runtime.Manual(Song("broken"),"music","g");f.Commands.FailSend=true;var outfit=f.Runtime.Manual(new("uncertain","uncertain",1,"uncertain"),"outfit","g");await f.Runtime.Step();
   await f.Runtime.Step();var report=f.Runtime.ResumeAll();await f.Runtime.Step();
   Check(f.Store.FindJob(music).State=="error"&&f.Store.LaneStopped("music"),"unified resume does not retry actual audio failure");
   Check(f.Store.FindJob(outfit).State=="uncertain"&&f.Commands.Sent.Count==1&&f.Store.LaneStopped("outfit"),"unified resume never retransmits uncertain command");
   Check(report.Contains("오류")&&report.Contains("불확실"),"unified resume names remaining individual recovery causes");
  }
  using(var f=new Fixture())
  {
   f.Runtime.ResumeAll();var first=f.Runtime.Manual(Song("stop"),"music","g");var next=f.Runtime.Manual(Song("next"),"music","g");await f.Runtime.Step();
   f.Runtime.StopCurrentMusic();f.Runtime.ResumeAll();await Until(()=>f.Store.FindJob(first).State=="interrupted");await f.Runtime.Step();
   Check(f.Store.FindJob(next).State=="playing"&&!f.Store.LaneStopped("music"),"single resume after explicit music stop starts next waiting song");
  }
  File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"runtime-test-result.txt"),$"PASS {checks} runtime checks; fake outputs only; no network or sound; {DateTimeOffset.UtcNow:O}");
 }
}
