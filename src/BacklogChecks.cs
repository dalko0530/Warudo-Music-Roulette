using System.Diagnostics;
using System.IO;

namespace DonationRoulette;

public static class BacklogChecks
{
    public static void Run()
    {
        var directory=Path.Combine(Path.GetTempPath(),"roulette-backlog-"+Guid.NewGuid());Directory.CreateDirectory(directory);
        var count=0;void Check(bool ok,string name){if(!ok)throw new Exception(name);count++;}
        try
        {
            using var store=new Workflow(Path.Combine(directory,"events.db"));
            var music=new Rule("music",1,"음악 대기",true,"mock","test",100,100,1,"music",false,"m",[new("song","곡",1,"example.wav",End:1)],false);
            var outfit=music with{Id="outfit",Name="의상 대기",Kind="outfit",Minimum=200,Maximum=200,Priority=2};
            var first="";var second="";
            for(var i=0;i<1000;i++){
                var id=store.Receive("p",new("mock","backlog-"+i,"테스트",i%2==0?100:200,"test",true),[music,outfit])!;
                if(i==0)first=id;if(i==2)second=id;
            }
            var totals=store.Totals();Check(totals.Music==500&&totals.Outfit==500&&totals.Outstanding==1000,"warning-sized backlog preserved by lane");
            var page=store.Page("music",0);var next=store.Page("music",1);
            Check(page.Rows.Count==100&&page.Total==500&&next.Rows.Count==100&&!page.Rows.Select(j=>j.Id).Intersect(next.Rows.Select(j=>j.Id)).Any(),"bounded nonoverlapping queue pages");
            Check(store.Page("music",999).Index==4&&store.Page("all",0).Total==1000,"out-of-range pages clamp without hiding total count");
            var timer=Stopwatch.StartNew();for(var i=0;i<100;i++)if(store.NextJob("pending","music")?.Id!=first)throw new Exception("FIFO query changed");timer.Stop();
            store.Reorder(first,1,"music");Check(store.NextJob("pending","music")?.Id==second,"queue reorder remains FIFO and is persistent");
            Check(store.Logs().Any(l=>l.Contains("reorder")),"actual reorder audit retained");
            store.ConfirmResult(first);totals=store.Totals();Check(totals.KnownMusicCount==1&&totals.KnownMusicSeconds==1&&totals.Outstanding==1000,"estimated duration only uses known confirmed segments");
            Check(store.Jobs().Count==1000,"queue warning and paging do not discard jobs");
            var history=store.History(0,"test");var historyNext=store.History(1,"test");
            Check(history.Total>=2000&&history.Rows.Count==100&&!history.Rows.Select(r=>r.Id).Intersect(historyNext.Rows.Select(r=>r.Id)).Any(),"all older donation and execution records remain pageable");
            Check(store.History(0,"actual").Total==0&&store.History(0,"operation").Total>0,"test and operational histories separate from actual donations");
            Check(store.History(0,"test","backlog-0").Rows.Any(r=>r.EventId=="backlog-0"),"donation event identifiers searchable across admission and action logs");
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"backlog-test-result.txt"),$"PASS {count} checks; 1000 persisted jobs; 100 indexed next-job reads in {timer.ElapsedMilliseconds}ms; no output/network; {DateTimeOffset.UtcNow:O}");
        }
        finally{Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();Directory.Delete(directory,true);}
    }
}
