using System.Diagnostics;
using System.IO;

namespace DonationRoulette;

public static class CrashChecks
{
    public static void Worker(string directory,string stage)
    {
        directory=Path.GetFullPath(directory);
        if(!directory.StartsWith(Path.GetTempPath(),StringComparison.OrdinalIgnoreCase)||!Path.GetFileName(directory).StartsWith("roulette-crashcheck-"))throw new ArgumentException("Dedicated temporary directory required");
        Directory.CreateDirectory(directory);
        var store=new Workflow(Path.Combine(directory,"events.db"));
        var rule=new Rule("crash",1,"중단 검사",true,"mock","test",100,100,1,stage=="playing"?"music":"outfit",true,"g",[new("a","A",1,"a"),new("b","B",1,"b")],true);
        var id=store.Receive("p",new("mock","crash-event","테스트",100,"test",true),[rule])!;
        if(stage!="received")store.ConfirmResult(id);
        if(stage is "revealed" or "sending" or "playing" or "completed")
        {
            store.SetFlag("restart",false);var attempt=store.BeginDisplay(id);store.MarkDisplayStarted(id,attempt);store.Reveal(id,attempt);
            if(stage is "sending" or "completed")store.Transition(id,"ready","sending");
            if(stage=="completed")store.Transition(id,"sending","completed","simulated boundary before abrupt exit");
            if(stage=="playing"){store.Transition(id,"ready","starting");store.Transition(id,"starting","playing");}
        }
        // Intentionally bypass Dispose and normal shutdown, after durable transition returns.
        Environment.Exit(87);
    }
    public static void Run()
    {
        var count=0;
        foreach(var (stage,expected) in new[]{("received","pending"),("drawn","display-pending"),("revealed","ready"),("sending","uncertain"),("playing","interrupted"),("completed","completed")})
        {
            var directory=Path.Combine(Path.GetTempPath(),"roulette-crashcheck-"+Guid.NewGuid());Directory.CreateDirectory(directory);
            try
            {
                var host=Environment.ProcessPath!;var info=new ProcessStartInfo(host){UseShellExecute=false,CreateNoWindow=true};
                if(Path.GetFileNameWithoutExtension(host).Equals("dotnet",StringComparison.OrdinalIgnoreCase))info.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory,"DonationRoulette.dll"));
                info.ArgumentList.Add("--crash-worker");info.ArgumentList.Add(directory);info.ArgumentList.Add(stage);
                using var process=Process.Start(info)??throw new Exception("Worker did not start");
                if(!process.WaitForExit(10000))throw new Exception("Crash worker timed out");
                if(process.ExitCode!=87)throw new Exception("Crash worker did not reach committed boundary");count++;
                using var recovered=new Workflow(Path.Combine(directory,"events.db"));var job=recovered.Jobs().Single();
                if(job.State!=expected||!recovered.Stopped)throw new Exception("Recovery mismatch for "+stage);count++;
                if(stage!="received"&&job.Winner==null)throw new Exception("Durable result missing");
                if(job.Donation.ReceivedAt==null)throw new Exception("Durable donation metadata missing");count++;
            }
            finally{Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();Directory.Delete(directory,true);}
        }
        File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"crash-test-result.txt"),$"PASS {count} checks across 6 abrupt child process exits; simulated external boundaries, no command or sound; {DateTimeOffset.UtcNow:O}");
    }
}
