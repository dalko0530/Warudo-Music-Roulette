using System.IO;

namespace DonationRoulette;

public static class SelfTest
{
    public static void Run()
    {
        var count=0;
        void Check(bool condition,string name) {if(!condition)throw new Exception(name);count++;}
        var candidates=new[]{new Candidate("a","A",1,"outfit_a"),new Candidate("b","B",3,"outfit_b"),new Candidate("zero","Zero",0,"zero")};
        var rule=new Rule("r",1,"테스트",true,"mock","test",100,100,10,"outfit",true,"group",candidates,true);
        var donation=new Donation("mock","event","테스트",100,"test",true);
        Check(Rules.Match([rule],donation)==rule,"exact");
        Check(Rules.Match([rule],donation with{Amount=101})==null,"exact miss");
        Check(Rules.Match([rule with{Maximum=200}],donation with{Amount=200})!=null,"inclusive range");
        Check(Rules.Match([rule with{Priority=1,Id="low"},rule],donation)==rule,"priority");
        Check(Rules.Draw(rule,null,[],()=>0).Winner.Id=="a","lower boundary");
        Check(Rules.Draw(rule,null,[],()=>.999999).Winner.Id=="b","zero excluded");
        Check(Rules.Draw(rule with{ExcludePrevious=true},"b",[],()=>.99).Winner.Id=="a","previous excluded");
        Check(Rules.Draw(rule with{Kind="music",RecentMusic=1},null,["b"],()=>.99).Winner.Id=="a","recent excluded");
        void Reject(Action action,string name){try{action();}catch(ArgumentException){count++;return;}throw new Exception(name);}
        Reject(()=>AudioEngine.ValidateSegment(new("s","s",1,"file",10,5),20),"reverse segment");
        Reject(()=>AudioEngine.ValidateSegment(new("s","s",1,"file",0,21),20),"beyond file");
        Reject(()=>AudioEngine.ValidateSegment(new("s","s",1,"file",0,10,6,6),20),"overlapping fades");
        AudioEngine.ValidateSegment(new("s","s",1,"file",2,10,2,2),20);count++;
        Reject(()=>ConfigurationFile.Parse("{\"FormatVersion\":99}"),"backup version");
        Reject(()=>ConfigurationFile.Parse("{\"FormatVersion\":1,\"ActiveProfile\":\"x\",\"Profiles\":[null]}"),"null profile in backup");
        Reject(()=>Rules.Validate(rule with{Candidates=null!}),"null candidate list");
        Reject(()=>Rules.Validate(rule with{Platform="soop",Unit="원"}),"platform unit mismatch");
        var bridge=DonationBridge.Parse("DRT1|soop|33|4|test닉|네임\"<script>","event");
        Check(bridge.DonorId=="test"&&bridge.Nickname=="닉|네임\"<script>"&&bridge.IsTest&&bridge.Unit=="별풍선","framed bridge input preserves delimiter and HTML text");
        Check(!DonationBridge.Parse("DR1|chzzk|1000|0|익명","event").IsTest,"real bridge event separate");
        Reject(()=>DonationBridge.Parse("DR1|soop|-1|0|test","event"),"negative donation");
        Reject(()=>DonationBridge.Parse("DR1|soop|1|99|short","event"),"bad frame length");
        Reject(()=>DonationBridge.Parse("DR1|other|1|0|test","event"),"unknown platform");
        var random=new Random(42);var b=0;for(var i=0;i<20000;i++)if(Rules.Draw(rule,null,[],random.NextDouble).Winner.Id=="b")b++;
        Check(b>14500&&b<15500,"distribution 1:3, 20000 samples");
        var file=Path.Combine(Path.GetTempPath(),"roulette-check-"+Guid.NewGuid()+".db");
        try {
            string id;
            using(var workflow=new Workflow(file)) {
                Check(workflow.Stopped,"restart pause");
                id=workflow.Receive("profile",donation,[rule])!;
                Check(id!=null,"accepted");
                Check(workflow.Receive("profile",donation,[rule])==null,"dedup");
                Check(workflow.Jobs().Count==1,"one job");
                workflow.Receive("before-profile",donation with{EventId="unmatched-event",Amount=1},[rule]);
                Check(workflow.Jobs().Count==1&&workflow.History(0,"test","unmatched-event").Rows.Any(r=>r.Kind=="unmatched"&&r.Profile=="before-profile"),"unmatched donation retains receipt profile without creating or reinterpreting work");
                candidates[0]=candidates[0] with{Weight=999};
                Check(workflow.Jobs()[0].Rule.Candidates[0].Weight==1,"snapshot immutable");
                workflow.ConfirmResult(id!);var winner=workflow.Jobs()[0].Winner;
                workflow.ConfirmResult(id!);Check(workflow.Jobs()[0].Winner==winner,"result stable");
                workflow.SetFlag("restart",false);var attempt=workflow.BeginDisplay(id!);
                workflow.Reveal(id!,"stale");Check(workflow.Jobs()[0].State=="displaying","stale reveal ignored");
                workflow.HoldDisplays();Check(workflow.Jobs()[0].State=="display-held","disconnect hold");
                workflow.SetFlag("display",false);attempt=workflow.BeginDisplay(id!);workflow.MarkDisplayStarted(id!,attempt);workflow.Reveal(id!,attempt);workflow.Reveal(id!,attempt);
                Check(workflow.Jobs()[0].State=="ready","reveal once");
                workflow.Transition(id!,"ready","sending");
            }
            using(var recovered=new Workflow(file)) {
                Check(recovered.Jobs()[0].State=="uncertain","send crash uncertain");
                Check(recovered.Stopped,"recovery remains paused");
                recovered.SetFlag("restart",false);recovered.SetFlag("music",true);
                Check(!recovered.Stopped&&recovered.LaneStopped("music")&&!recovered.LaneStopped("outfit"),"lane independence");
                recovered.SetFlag("emergency",true);recovered.SetFlag("outfit",false);
                Check(recovered.Stopped,"connection recovery cannot release emergency");
                recovered.SetFlag("emergency",false);recovered.SetFlag("music",false);
                var musicA=new Candidate("ma","Music A",1,"a.wav");var musicB=new Candidate("mb","Music B",1,"b.wav");
                var fixedMusic=rule with{Id="music",Kind="music",Random=false,Group="music-history",Candidates=[musicA],Roulette=false};
                string Admit(Rule r,string eventId){var j=recovered.Receive("profile",donation with{EventId=eventId},[r])!;recovered.ConfirmResult(j);return j;}
                void SimulateStart(string j){recovered.Transition(j,"ready","starting");recovered.Transition(j,"starting","playing");recovered.Transition(j,"playing","completed");}
                var a=Admit(fixedMusic,"music-a");var bb=Admit(fixedMusic with{Candidates=[musicB]},"music-b");
                SimulateStart(bb);SimulateStart(a);
                var randomMusic=fixedMusic with{Random=true,Candidates=[musicA,musicB],RecentMusic=1};
                var drawn=Admit(randomMusic,"recent-draw");
                Check(recovered.Jobs().Single(j=>j.Id==drawn).Winner==musicB.Id,"recent exclusion follows actual start order, not draw order");
                var randomOutfit=rule with{Group="random-only-history",Candidates=[musicA],Roulette=false};
                Admit(randomOutfit,"random-a");Admit(randomOutfit with{Random=false,Candidates=[musicB]},"fixed-b");
                var next=Admit(randomOutfit with{Candidates=[musicA,musicB],ExcludePrevious=true},"next-random");
                Check(recovered.Jobs().Single(j=>j.Id==next).Winner==musicB.Id,"fixed results do not overwrite last random");
                var realRule=randomOutfit with{Candidates=[musicA,musicB],ExcludePrevious=true};
                var real=recovered.Receive("profile",donation with{EventId="isolated-real-fixture",IsTest=false},[realRule])!;recovered.ConfirmResult(real);
                Check(recovered.FindJob(real).EffectiveWeights!.Count==2,"test draw history cannot exclude real donation candidates");
                var relative=new Configuration(1,"p",[new("p","p",[fixedMusic,randomOutfit])]);var resolved=ConfigurationFile.ResolvePaths(relative,Path.GetTempPath());
                Check(Path.IsPathFullyQualified(resolved.Profiles[0].Rules[0].Candidates[0].Reference)&&resolved.Profiles[0].Rules[1].Candidates[0].Reference==musicA.Reference,"portable music paths resolve without rewriting outfit command identifiers");
                var profile=new Profile("profile","profile",[fixedMusic]);
                var changed=ProfileOperations.SaveItem(profile,"music",new(musicA with{Reference="new.wav"},"new group"));
                Check(changed.Rules[0].Version==fixedMusic.Version+1&&changed.Rules[0].Candidates[0].Reference=="new.wav","library updates future rule version");
                Check(recovered.Jobs().Single(j=>j.Id==a).Rule.Candidates[0].Reference=="a.wav","library edit preserves admitted file reference");
                var cannotRevive=false;try{recovered.Transition(a,"completed","ready");}catch(InvalidOperationException){cannotRevive=true;}
                Check(cannotRevive,"completed jobs cannot be revived");
                var shortage=false;try{Rules.Draw(rule with{Candidates=[musicA],ExcludePrevious=true},musicA.Id,[]);}catch(InvalidOperationException){shortage=true;}
                Check(shortage,"candidate shortage holds rather than relaxing exclusions");
            }
            using(var drainWorkflow=new Workflow(file+".drain"))
            {
                var config=new Configuration(1,"p",[new("p","p",[])]);
                using var runtime=new Runtime(drainWorkflow,config);
                var manualBlocked=false;try{runtime.Manual(candidates[0],"outfit","g");}catch(InvalidOperationException){manualBlocked=true;}
                Check(manualBlocked&&drainWorkflow.Jobs().Count==0,"manual execution blocked during global stop");
                runtime.Resume();var first=runtime.Manual(candidates[0],"outfit","g");runtime.BeginDrain();
                var later=runtime.Manual(candidates[1],"outfit","g");
                Check(!runtime.DrainComplete,"drain waits for captured outstanding jobs");
                drainWorkflow.ConfirmResult(first);drainWorkflow.Transition(first,"ready","sending");drainWorkflow.Transition(first,"sending","completed","simulated send for shutdown test");
                Check(runtime.DrainComplete&&drainWorkflow.Jobs().Single(j=>j.Id==later).State=="pending","post-cutoff donation preserved without blocking drain completion");
                runtime.CancelDrain();Check(!runtime.Draining&&drainWorkflow.Stopped,"cancel shutdown requires explicit resume");
            }
            using(var restoredDrain=new Workflow(file+".drain"))Check(restoredDrain.Stopped&&restoredDrain.Jobs().Count==2,"archive restart preserves terminal and outstanding jobs paused");
            var lockDirectory=Path.Combine(Path.GetTempPath(),"roulette-lock-"+Guid.NewGuid());Directory.CreateDirectory(lockDirectory);
            try{
                using(var firstLock=DataDirectoryLock.Acquire(lockDirectory)){var blocked=false;try{using var secondLock=DataDirectoryLock.Acquire(lockDirectory);}catch(IOException){blocked=true;}Check(blocked,"same data directory cannot be opened by another instance");}
                using(var reopenedLock=DataDirectoryLock.Acquire(lockDirectory))Check(reopenedLock.CanWrite,"data lock released on handle close");
            }finally{Directory.Delete(lockDirectory,true);}
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"self-test-result.txt"),$"PASS {count} checks; distribution b={b}/20000; {DateTimeOffset.UtcNow:O}");
        } finally { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();foreach(var stem in new[]{file,file+".drain"})foreach(var suffix in new[]{"","-wal","-shm"})if(File.Exists(stem+suffix))File.Delete(stem+suffix); }
    }
}
