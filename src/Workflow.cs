using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace DonationRoulette;

public sealed record Job(string Id, string Profile, Rule Rule, Donation Donation, string State, string? Winner, string? Attempt, string? Error, IReadOnlyDictionary<string,decimal>? EffectiveWeights = null);
public sealed record JobPage(int Index,int Total,IReadOnlyList<Job> Rows);
public sealed record QueueTotals(int Display,int Music,int Outfit,int Outstanding,double KnownMusicSeconds,int KnownMusicCount);
public sealed record HistoryEntry(long Id,string Time,string JobId,string Kind,string Detail,bool? IsTest,string? EventId,string? Profile);
public sealed record HistoryPage(int Index,int Total,IReadOnlyList<HistoryEntry> Rows);

// All transitions and their audit entries share a database transaction.
public sealed class Workflow : IDisposable
{
    private readonly SqliteConnection db;
    private readonly object gate = new();
    public Workflow(string path)
    {
        db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path }.ToString()); db.Open();
        Execute("PRAGMA journal_mode=WAL; PRAGMA synchronous=FULL; CREATE TABLE IF NOT EXISTS events(platform TEXT,event_id TEXT,payload TEXT,PRIMARY KEY(platform,event_id)); CREATE TABLE IF NOT EXISTS jobs(id TEXT PRIMARY KEY,profile TEXT,snapshot TEXT,donation TEXT,state TEXT,winner TEXT,attempt TEXT,error TEXT,position INTEGER); CREATE TABLE IF NOT EXISTS log(id INTEGER PRIMARY KEY,job TEXT,kind TEXT,detail TEXT,time TEXT); CREATE TABLE IF NOT EXISTS flags(name TEXT PRIMARY KEY,value TEXT); CREATE TABLE IF NOT EXISTS results(job TEXT PRIMARY KEY,profile TEXT,grp TEXT,kind TEXT,candidate TEXT,weights TEXT,started INTEGER DEFAULT 0,seq INTEGER); INSERT OR IGNORE INTO flags VALUES('emergency','false');");
        Execute("CREATE TABLE IF NOT EXISTS music_history(id INTEGER PRIMARY KEY,job TEXT,profile TEXT,grp TEXT,candidate TEXT,is_test INTEGER,started_at TEXT)");
        Execute("CREATE INDEX IF NOT EXISTS jobs_state_position ON jobs(state,position); CREATE INDEX IF NOT EXISTS results_history ON results(profile,grp,kind,seq); CREATE INDEX IF NOT EXISTS music_history_group ON music_history(profile,grp,is_test,id)");
        Execute("CREATE INDEX IF NOT EXISTS jobs_position ON jobs(position)");
        Execute("CREATE TABLE IF NOT EXISTS display_attempts(attempt TEXT PRIMARY KEY,job TEXT NOT NULL,state TEXT NOT NULL,requested_at TEXT NOT NULL,started_at TEXT,revealed_at TEXT)");
        Change(() => { Execute("INSERT OR REPLACE INTO flags VALUES('restart','true')"); Execute("UPDATE jobs SET state=CASE WHEN state='sending' THEN 'uncertain' WHEN state IN ('starting','playing') THEN 'interrupted' ELSE 'display-held' END,error='프로그램 재시작: 운영자 확인 필요' WHERE state IN ('sending','starting','playing','displaying')"); Audit("", "restart", "자동 실행 정지"); });
    }
    private void Execute(string sql, params (string, object?)[] values)
    {
        using var command = db.CreateCommand(); command.Transaction = transaction; command.CommandText = sql;
        foreach (var (key,value) in values) command.Parameters.AddWithValue(key,value ?? DBNull.Value);
        command.ExecuteNonQuery();
    }
    private SqliteTransaction? transaction;
    private void Change(Action action)
    {
        lock(gate) { using var tx = db.BeginTransaction(); transaction=tx; try { action(); tx.Commit(); } finally { transaction=null; } }
    }
    private void Audit(string job,string kind,string detail) => Execute("INSERT INTO log(job,kind,detail,time) VALUES($j,$k,$d,$t)",("$j",job),("$k",kind),("$d",detail),("$t",DateTimeOffset.UtcNow.ToString("O")));
    private List<T> Query<T>(string sql, Func<SqliteDataReader,T> read, params (string,object?)[] values)
    {
        using var command=db.CreateCommand(); command.Transaction=transaction; command.CommandText=sql;
        foreach(var (key,value) in values) command.Parameters.AddWithValue(key,value ?? DBNull.Value);
        using var reader=command.ExecuteReader(); var list=new List<T>(); while(reader.Read()) list.Add(read(reader)); return list;
    }
    private const string JobSelect="SELECT id,profile,snapshot,donation,state,winner,attempt,error,(SELECT weights FROM results WHERE job=jobs.id) FROM jobs";
    private static Job ReadJob(SqliteDataReader r)=>new(r.GetString(0),r.GetString(1),JsonSerializer.Deserialize<Rule>(r.GetString(2))!,JsonSerializer.Deserialize<Donation>(r.GetString(3))!,r.GetString(4),r.IsDBNull(5)?null:r.GetString(5),r.IsDBNull(6)?null:r.GetString(6),r.IsDBNull(7)?null:r.GetString(7),r.IsDBNull(8)?null:JsonSerializer.Deserialize<Dictionary<string,decimal>>(r.GetString(8)));
    public IReadOnlyList<Job> Jobs(bool includeTerminal=true) {lock(gate)return Query(JobSelect+(includeTerminal?"":" WHERE state NOT IN ('completed','cancelled')")+" ORDER BY position",ReadJob);}
    public IReadOnlyList<Job> RecentJobs(int limit=200){lock(gate)return Query(JobSelect+" ORDER BY position DESC LIMIT $n",ReadJob,("$n",limit));}
    public Job FindJob(string id){lock(gate)return Query(JobSelect+" WHERE id=$j",ReadJob,("$j",id)).Single();}
    public Job? NextJob(string state,string? kind=null,bool? roulette=null,IReadOnlyCollection<string>? eligible=null)
    {
        lock(gate)return Query(JobSelect+" WHERE state=$s AND ($k IS NULL OR json_extract(snapshot,'$.Kind')=$k) AND ($r IS NULL OR json_extract(snapshot,'$.Roulette')=$r) AND ($e IS NULL OR id IN (SELECT value FROM json_each($e))) ORDER BY position LIMIT 1",ReadJob,("$s",state),("$k",kind),("$r",roulette.HasValue?roulette.Value?1:0:null),("$e",eligible==null?null:JsonSerializer.Serialize(eligible))).FirstOrDefault();
    }
    public bool HasState(string state,string? kind=null,string? exceptId=null)
    {
        lock(gate)return Query("SELECT 1 FROM jobs WHERE state=$s AND ($k IS NULL OR json_extract(snapshot,'$.Kind')=$k) AND ($j IS NULL OR id<>$j) LIMIT 1",r=>r.GetInt32(0),("$s",state),("$k",kind),("$j",exceptId)).Count>0;
    }
    public int OutstandingCount {get{lock(gate)return Query("SELECT COUNT(*) FROM jobs WHERE state NOT IN ('completed','cancelled')",r=>r.GetInt32(0))[0];}}
    public string[] OutstandingIds(){lock(gate)return Query("SELECT id FROM jobs WHERE state NOT IN ('completed','cancelled')",r=>r.GetString(0)).ToArray();}
    public bool AllTerminal(IReadOnlyCollection<string> ids)
    {
        lock(gate)return Query("SELECT 1 FROM jobs WHERE id IN (SELECT value FROM json_each($ids)) AND state NOT IN ('completed','cancelled') LIMIT 1",r=>r.GetInt32(0),("$ids",JsonSerializer.Serialize(ids))).Count==0;
    }
    private const string DisplayFilter="json_extract(snapshot,'$.Roulette')=1 AND state IN ('pending','held','display-pending','display-held','displaying')";
    private static string QueueFilter(string lane)=>lane switch{
        "all"=>"1=1",
        "display"=>"("+DisplayFilter+")",
        "music"=>"state NOT IN ('completed','cancelled') AND json_extract(snapshot,'$.Kind')='music' AND NOT ("+DisplayFilter+")",
        "outfit"=>"state NOT IN ('completed','cancelled') AND json_extract(snapshot,'$.Kind')='outfit' AND NOT ("+DisplayFilter+")",
        _=>throw new ArgumentException("Unknown queue")
    };
    public JobPage Page(string lane,int page,int size=100)
    {
        if(size<1||size>200||page<0)throw new ArgumentOutOfRangeException(nameof(size));
        lock(gate){var filter=QueueFilter(lane);var count=Query("SELECT COUNT(*) FROM jobs WHERE "+filter,r=>r.GetInt32(0))[0];page=Math.Min(page,Math.Max(0,(count-1)/size));
            return new(page,count,Query(JobSelect+" WHERE "+filter+" ORDER BY position "+(lane=="all"?"DESC":"ASC")+" LIMIT $n OFFSET $offset",ReadJob,("$n",size),("$offset",(long)page*size)));}
    }
    public QueueTotals Totals()
    {
        lock(gate)
        {
            int Count(string lane)=>Query("SELECT COUNT(*) FROM jobs WHERE "+QueueFilter(lane),r=>r.GetInt32(0))[0];
            var duration=Query("SELECT COALESCE(SUM(json_extract(c.value,'$.End')-json_extract(c.value,'$.Start')),0),COUNT(*) FROM jobs,json_each(jobs.snapshot,'$.Candidates') c WHERE "+QueueFilter("music")+" AND json_extract(c.value,'$.Id')=jobs.winner AND json_extract(c.value,'$.End') IS NOT NULL",r=>(Seconds:r.GetDouble(0),Count:r.GetInt32(1)))[0];
            return new(Count("display"),Count("music"),Count("outfit"),OutstandingCount,duration.Seconds,duration.Count);
        }
    }

    public string? Receive(string profile, Donation donation, IEnumerable<Rule> rules)
    {
        if (string.IsNullOrWhiteSpace(donation.EventId) || donation.Amount<0) throw new ArgumentException("후원 식별자·수량 오류");
        donation=donation with{ReceivedAt=donation.ReceivedAt??DateTimeOffset.UtcNow,ProfileAtReceipt=profile};
        var rule=Rules.Match(rules,donation); if(rule!=null) Rules.Validate(rule);
        // Fixed paid song requests use a slot reveal too; preserve the designated target.
        if(rule is {Kind:"music",Random:false}&&donation.Platform is "soop" or "chzzk")rule=rule with{Roulette=true};
        string? job=null;
        Change(()=> {
            if(Query("SELECT 1 FROM events WHERE platform=$p AND event_id=$e",r=>r.GetInt32(0),("$p",donation.Platform),("$e",donation.EventId)).Count>0) return;
            Execute("INSERT INTO events VALUES($p,$e,$d)",("$p",donation.Platform),("$e",donation.EventId),("$d",JsonSerializer.Serialize(donation)));
            Audit("","donation",JsonSerializer.Serialize(donation)); if(rule==null){Audit("","unmatched",JsonSerializer.Serialize(donation));return;}
            job=Guid.NewGuid().ToString();
            Execute("INSERT INTO jobs(id,profile,snapshot,donation,state,position) VALUES($id,$p,$s,$d,'pending',(SELECT COALESCE(MAX(position),0)+1 FROM jobs))",("$id",job),("$p",profile),("$s",JsonSerializer.Serialize(rule)),("$d",JsonSerializer.Serialize(donation)));
            Audit(job,"accepted",rule.Id+":"+rule.Version);
        }); return job;
    }
    public void ConfirmResult(string id)
    {
        Change(()=> {
            var job=FindJob(id); if(job.Winner!=null)return;
            var history=Query("SELECT candidate FROM results JOIN jobs ON jobs.id=results.job WHERE results.profile=$p AND grp=$g AND kind=$k AND json_extract(jobs.snapshot,'$.Random')=1 AND json_extract(jobs.donation,'$.IsTest')=$t ORDER BY seq DESC LIMIT 1",r=>r.GetString(0),("$p",job.Profile),("$g",job.Rule.Group),("$k",job.Rule.Kind),("$t",job.Donation.IsTest?1:0));
            var recent=Query("SELECT candidate FROM music_history WHERE profile=$p AND grp=$g AND is_test=$t ORDER BY id DESC LIMIT $n",r=>r.GetString(0),("$p",job.Profile),("$g",job.Rule.Group),("$t",job.Donation.IsTest?1:0),("$n",job.Rule.RecentMusic));
            var result=job.Rule.Random ? Rules.Draw(job.Rule,history.FirstOrDefault(),recent) : new DrawResult(job.Rule.Candidates.Single(),new Dictionary<string,decimal>());
            Execute("INSERT INTO results(job,profile,grp,kind,candidate,weights,seq) VALUES($j,$p,$g,$k,$c,$w,(SELECT COALESCE(MAX(seq),0)+1 FROM results))",("$j",id),("$p",job.Profile),("$g",job.Rule.Group),("$k",job.Rule.Kind),("$c",result.Winner.Id),("$w",JsonSerializer.Serialize(result.EffectiveWeights)));
            Execute("UPDATE jobs SET winner=$w,state=$s,error=NULL WHERE id=$j",("$w",result.Winner.Id),("$s",job.Rule.Roulette?"display-pending":"ready"),("$j",id)); Audit(id,"result",JsonSerializer.Serialize(result));
        });
    }
    public string BeginDisplay(string id)
    {
        var attempt=Guid.NewGuid().ToString(); Change(()=> {
            EnsureRunning(); var job=FindJob(id);
            if(LaneStopped("display"))throw new InvalidOperationException("룰렛 표시 대기열 정지 상태");
            if(job.State is not ("display-pending" or "display-held"))throw new InvalidOperationException("표시 가능한 상태가 아닙니다");
            if(HasState("displaying"))throw new InvalidOperationException("다른 룰렛 표시 중");
            Execute("UPDATE jobs SET state='displaying',attempt=$a,error=NULL WHERE id=$j",("$a",attempt),("$j",id));Audit(id,"display-start",attempt);
            Execute("INSERT INTO display_attempts(attempt,job,state,requested_at) VALUES($a,$j,'requested',$t)",("$a",attempt),("$j",id),("$t",DateTimeOffset.UtcNow.ToString("O")));
        });return attempt;
    }
    public bool MarkDisplayStarted(string id,string attempt)
    {
        var started=false;Change(()=>{
            var job=FindJob(id);if(job.State!="displaying"||job.Attempt!=attempt)return;EnsureRunning();if(LaneStopped("display"))return;
            if(Query("SELECT 1 FROM display_attempts WHERE attempt=$a AND state='requested'",r=>r.GetInt32(0),("$a",attempt)).Count==0)return;
            Execute("UPDATE display_attempts SET state='started',started_at=$t WHERE attempt=$a",("$a",attempt),("$t",DateTimeOffset.UtcNow.ToString("O")));Audit(id,"display-animation-start",attempt);started=true;
        });return started;
    }
    public void Reveal(string id,string attempt) => Change(()=> {
        var job=FindJob(id); if(job.State!="displaying" || job.Attempt!=attempt)return;
        if(Query("SELECT 1 FROM display_attempts WHERE attempt=$a AND state='started'",r=>r.GetInt32(0),("$a",attempt)).Count==0)return;
        Execute("UPDATE display_attempts SET state='revealed',revealed_at=$t WHERE attempt=$a",("$a",attempt),("$t",DateTimeOffset.UtcNow.ToString("O")));
        EnsureRunning(); Execute("UPDATE jobs SET state=$s WHERE id=$j",("$s",job.Rule.Kind=="roulette"?"completed":"ready"),("$j",id));Audit(id,"revealed",attempt);
        if(job.Rule.Kind=="roulette")Audit(id,"completed","일반 룰렛 결과 공개 완료");
    });
    public void HoldDisplays(string reason="화면 보류: 같은 결과 수동 재개 필요") => Change(()=> { Execute("UPDATE display_attempts SET state='held' WHERE attempt IN (SELECT attempt FROM jobs WHERE state='displaying')");Execute("UPDATE jobs SET state='display-held',error=$e WHERE state='displaying'",("$e",reason));Execute("INSERT OR REPLACE INTO flags VALUES('display','true')");Audit("","display-held",reason); });
    public void SetFlag(string name,bool enabled) => Change(()=> {Execute("INSERT OR REPLACE INTO flags VALUES($n,$v)",("$n",name),("$v",enabled?"true":"false"));Audit("","flag",name+":"+enabled);});
    public IReadOnlyList<string> Flags {get{lock(gate)return Query("SELECT name FROM flags WHERE value='true'",r=>r.GetString(0));}}
    public bool Stopped => Flags.Any(f=>f is "emergency" or "restart" or "manual" or "shutdown");
    public bool LaneStopped(string lane)=>Stopped||Flags.Contains(lane);
    private void EnsureRunning() {if(Stopped)throw new InvalidOperationException("실행 일시정지 상태");}
    public void Transition(string id,string expected,string next,string detail="") => Change(()=> {
        var job=FindJob(id); if(job.State!=expected)throw new InvalidOperationException("작업 상태가 변경되었습니다");
        var allowed=expected switch {
            "pending"=>new[]{"held","cancelled"},
            "held"=>new[]{"pending","cancelled"},
            "display-pending" or "display-held"=>new[]{"cancelled"},
            "ready"=>new[]{"starting","sending","cancelled"},
            "starting"=>new[]{"playing","error","interrupted"},
            "playing"=>new[]{"completed","error","interrupted","cancelled"},
            "sending"=>new[]{"completed","error","uncertain"},
            "error"=>new[]{"pending","ready","cancelled"},
            "interrupted"=>new[]{"ready","cancelled"},
            "uncertain"=>new[]{"ready","completed"},
            _=>Array.Empty<string>()
        };
        if(!allowed.Contains(next))throw new InvalidOperationException("허용되지 않는 상태 전환입니다");
        if(next=="starting"&&job.Rule.Kind!="music"||next=="sending"&&job.Rule.Kind!="outfit")throw new InvalidOperationException("대기열 종류가 다릅니다");
        if(next is "sending" or "starting" or "playing") {
            EnsureRunning();
            if(LaneStopped(job.Rule.Kind))throw new InvalidOperationException("해당 대기열 정지 상태");
            if(HasState("sending",job.Rule.Kind,id)||HasState("playing",job.Rule.Kind,id)||HasState("starting",job.Rule.Kind,id))throw new InvalidOperationException("실행 대기열 사용 중");
        }
        Execute("UPDATE jobs SET state=$s,error=$e WHERE id=$j",("$s",next),("$e",detail.Length==0?null:detail),("$j",id));
        if(next=="playing") {
            Execute("UPDATE results SET started=1 WHERE job=$j",("$j",id));
            Execute("INSERT INTO music_history(job,profile,grp,candidate,is_test,started_at) VALUES($j,$p,$g,$c,$t,$at)",("$j",id),("$p",job.Profile),("$g",job.Rule.Group),("$c",job.Winner),("$t",job.Donation.IsTest?1:0),("$at",DateTimeOffset.UtcNow.ToString("O")));
        }
        Audit(id,next,detail);
    });
    public void Reorder(string id,int offset,string? lane=null)=>Change(()=> {
        if(offset is not (-1 or 1))throw new ArgumentOutOfRangeException(nameof(offset));
        var job=FindJob(id);
        if(job.State is "starting" or "playing" or "sending" or "displaying" or "completed" or "cancelled")throw new InvalidOperationException("진행 중 또는 완료 작업은 순서를 바꿀 수 없습니다");
        var filter=QueueFilter(lane=="display"?"display":job.Rule.Kind)+" AND state NOT IN ('starting','playing','sending','displaying')";
        var positions=Query("SELECT position FROM jobs WHERE id=$j AND "+filter,r=>r.GetInt64(0),("$j",id));
        if(positions.Count==0)throw new InvalidOperationException("작업이 다른 대기열로 이동했습니다");var old=positions[0];
        var neighbor=Query("SELECT id,position FROM jobs WHERE "+filter+" AND position "+(offset<0?"<":">")+" $p ORDER BY position "+(offset<0?"DESC":"ASC")+" LIMIT 1",r=>(Id:r.GetString(0),Position:r.GetInt64(1)),("$p",old));
        if(neighbor.Count==0)return;var target=neighbor[0];
        Execute("UPDATE jobs SET position=$p WHERE id=$j",("$p",target.Position),("$j",id));
        Execute("UPDATE jobs SET position=$p WHERE id=$j",("$p",old),("$j",target.Id));Audit(id,"reorder",old+" -> "+target.Position);
    });
    public IReadOnlyList<string> Logs(){lock(gate)return Query("SELECT time,job,kind,detail FROM log ORDER BY id DESC LIMIT 500",r=>$"{r.GetString(0)} {r.GetString(1)} {r.GetString(2)} {r.GetString(3)}");}
    public HistoryPage History(int page,string filter="all",string search="",int size=100)
    {
        if(page<0||size<1||size>200)throw new ArgumentOutOfRangeException(nameof(page));
        const string test="CASE WHEN jobs.id IS NOT NULL THEN json_extract(jobs.donation,'$.IsTest') WHEN log.kind IN ('donation','unmatched') THEN json_extract(log.detail,'$.IsTest') ELSE NULL END";
        const string eventId="CASE WHEN jobs.id IS NOT NULL THEN json_extract(jobs.donation,'$.EventId') WHEN log.kind IN ('donation','unmatched') THEN json_extract(log.detail,'$.EventId') ELSE NULL END";
        var condition=filter switch{"all"=>"1=1","test"=>test+"=1","actual"=>test+"=0","operation"=>test+" IS NULL",_=>throw new ArgumentException("Unknown record filter")};
        var from=" FROM log LEFT JOIN jobs ON jobs.id=log.job WHERE ("+condition+") AND ($q='' OR instr(log.detail,$q)>0 OR instr(log.job,$q)>0 OR instr(COALESCE("+eventId+",''),$q)>0)";
        lock(gate){var total=Query("SELECT COUNT(*)"+from,r=>r.GetInt32(0),("$q",search))[0];page=Math.Min(page,Math.Max(0,(total-1)/size));
            var rows=Query("SELECT log.id,log.time,log.job,log.kind,log.detail,"+test+","+eventId+",COALESCE(jobs.profile,CASE WHEN log.kind IN ('donation','unmatched') THEN json_extract(log.detail,'$.ProfileAtReceipt') ELSE NULL END)"+from+" ORDER BY log.id DESC LIMIT $n OFFSET $o",r=>new HistoryEntry(r.GetInt64(0),r.GetString(1),r.GetString(2),r.GetString(3),r.GetString(4),r.IsDBNull(5)?null:r.GetInt64(5)==1,r.IsDBNull(6)?null:r.GetString(6),r.IsDBNull(7)?null:r.GetString(7)),("$q",search),("$n",size),("$o",(long)page*size));
            return new(page,total,rows);}
    }
    public void Note(string id,string kind,string detail)=>Change(()=>Audit(id,kind,detail));
    public string LastOutfitReport()
    {
        lock(gate)return Query("SELECT jobs.snapshot,jobs.winner,log.detail FROM log JOIN jobs ON jobs.id=log.job WHERE json_extract(jobs.snapshot,'$.Kind')='outfit' AND log.kind IN ('completed','error','uncertain') ORDER BY log.id DESC LIMIT 1",r=>{
            var rule=JsonSerializer.Deserialize<Rule>(r.GetString(0))!;var winner=r.IsDBNull(1)?null:r.GetString(1);
            return (rule.Candidates.FirstOrDefault(c=>c.Id==winner)?.Name??rule.Name)+": "+r.GetString(2);
        }).FirstOrDefault()??"전송 기록 없음";
    }
    public void Dispose()=>db.Dispose();
}
