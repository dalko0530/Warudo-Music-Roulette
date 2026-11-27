using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace DonationRoulette;

// Isolated developer harness. Never registered in the production server.
public static class BrowserHarness
{
    public static async Task Run(string directory)
    {
        directory=Path.GetFullPath(directory);
        if(!directory.StartsWith(Path.GetTempPath(),StringComparison.OrdinalIgnoreCase)||!Path.GetFileName(directory).StartsWith("roulette-browsercheck-"))throw new ArgumentException("Test directory must be a dedicated temporary directory");
        Directory.CreateDirectory(directory);
        var rule=new Rule("browser",1,"브라우저 통합 검사",true,"mock","test",100,100,1,"outfit",true,"g",[new("alpha","검증 A",1,"alpha"),new("beta","검증 B",3,"beta")],true,Design:new(Background:"#ff0000",Color:"#ff0000",SpinSeconds:2,ResultSeconds:.5));
        using var workflow=new Workflow(Path.Combine(directory,"events.db"));var commands=new RuntimeChecks.Commands();
        var music=new RuntimeChecks.FakeAudio();
        using var runtime=new Runtime(workflow,new(1,"browser",[new("browser","browser",[rule])]),music,new RuntimeChecks.FakeAudio(),commands.Create);
        var secrets=new LocalSecrets(directory);var testKey=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        await using var server=LocalServer.Create(runtime,workflow,secrets,0);
        var test=server.MapGroup("/test");
        test.AddEndpointFilter(async(context,next)=>LocalSecrets.Matches(context.HttpContext.Request.Headers["X-Test-Key"].ToString(),testKey)?await next(context):Results.Unauthorized());
        test.MapPost("/admit",()=>Results.Json(new{Id=runtime.Receive(new("mock",Guid.NewGuid().ToString(),"<img src=x onerror='window.pwned=true'>",100,"test",true))}));
        test.MapPost("/admit-fixed",()=>Results.Json(new{Id=runtime.Manual(new("fixed","지정 항목",1,"fixed"),"outfit","fixed",true)}));
        test.MapPost("/admit-music",()=>Results.Json(new{Id=runtime.Manual(new("song","검증 음악",1,"song.wav"),"music","music",true)}));
        test.MapPost("/finish-music",()=>{music.Complete();return Results.Ok();});
        test.MapGet("/state",()=>Results.Text(JsonSerializer.Serialize(new{Jobs=workflow.Jobs(),Sent=commands.Sent.ToArray(),Flags=workflow.Flags}),"application/json"));
        test.MapPost("/replay/{id}",(string id)=>{runtime.ReplayDisplay(id);return Results.Ok();});
        test.MapPost("/resume-display",()=>{runtime.ResumeLane("display");return Results.Ok();});
        test.MapPost("/stop",()=>{server.Lifetime.StopApplication();return Results.Ok();});
        await server.StartAsync();runtime.Resume();runtime.Start();
        File.WriteAllText(Path.Combine(directory,"connection.json"),JsonSerializer.Serialize(new{Url=server.Urls.Single(),ScreenKey=secrets.Screen,TestKey=testKey}));
        await server.WaitForShutdownAsync();
    }
}
