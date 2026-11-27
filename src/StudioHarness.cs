using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace DonationRoulette;

// Explicit developer acceptance mode: real WASAPI and Warudo transport, isolated test records.
// No operator routes are added to the normal application's server.
public static class StudioHarness
{
 public static async Task Run(string directory)
 {
  directory=Path.GetFullPath(directory);
  var parent=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WarudoDonationRoulette");
  if(!Path.GetDirectoryName(directory)!.Equals(parent,StringComparison.OrdinalIgnoreCase)||!Path.GetFileName(directory).StartsWith("studio-test-"))throw new ArgumentException("Dedicated studio-test directory required");
  Directory.CreateDirectory(directory);using var held=DataDirectoryLock.Acquire(directory);
  var settings=new ConfigurationFile(Path.Combine(directory,"configuration.json"));var config=settings.Load();
  using var workflow=new Workflow(Path.Combine(directory,"workflow.db"));using var runtime=new Runtime(workflow,config);
  var secrets=new LocalSecrets(directory);var key=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
  await using var server=LocalServer.Create(runtime,workflow,secrets,config.Port,testOnly:true);
  var tests=server.MapGroup("/studio");
  tests.AddEndpointFilter(async(context,next)=>LocalSecrets.Matches(context.HttpContext.Request.Headers["X-Test-Key"].ToString(),key)?await next(context):Results.Unauthorized());
  tests.MapGet("/state",()=>Results.Text(JsonSerializer.Serialize(new{Mode="실환경 테스트 — 실제 결제 없음",Jobs=workflow.Jobs(),workflow.Flags,runtime.ScreenConnected,runtime.BridgeConnected,runtime.LastCommand,History=workflow.History(0,size:100).Rows}),"application/json"));
  tests.MapGet("/devices",()=>Results.Json(AudioEngine.Devices()));
  tests.MapPost("/configure",(Configuration value)=>{var parsed=ConfigurationFile.Parse(JsonSerializer.Serialize(value));if(parsed.Port!=config.Port) return Results.BadRequest("Test server port cannot change");runtime.ApplyConfiguration(parsed,settings.Save);return Results.Ok();});
  tests.MapPost("/resume",()=>{runtime.Resume();return Results.Ok();});
  tests.MapPost("/emergency",()=>{runtime.Emergency();return Results.Ok();});
  tests.MapPost("/resume-display",()=>{runtime.ResumeLane("display");return Results.Ok();});
  tests.MapPost("/replay/{id}",(string id)=>{runtime.ReplayDisplay(id);return Results.Ok();});
  tests.MapPost("/stop",()=>{runtime.Emergency();server.Lifetime.StopApplication();return Results.Ok();});
  await server.StartAsync();runtime.Start();
  File.WriteAllText(Path.Combine(directory,"connection.json"),JsonSerializer.Serialize(new{Url=$"http://127.0.0.1:{config.Port}",ScreenKey=secrets.Screen,BridgeKey=secrets.Bridge,TestKey=key}));
  await server.WaitForShutdownAsync();
 }
}
