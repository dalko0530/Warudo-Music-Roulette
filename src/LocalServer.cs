using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace DonationRoulette;

public static class LocalServer
{
    public static WebApplication Create(Runtime runtime,Workflow workflow,LocalSecrets secrets,int port,bool testOnly=false)
    {
        var builder=WebApplication.CreateBuilder();builder.WebHost.UseUrls($"http://127.0.0.1:{port}");builder.WebHost.ConfigureKestrel(options=>options.Limits.MaxRequestBodySize=16384);builder.Logging.SetMinimumLevel(LogLevel.Warning);var server=builder.Build();
        server.Use(async(context,next)=>{
            if(context.Request.Host.Host is not ("127.0.0.1" or "localhost")){context.Response.StatusCode=403;return;}
            var origin=context.Request.Headers.Origin.ToString();
            if(origin.Length>0&&origin!=$"http://{context.Request.Host}"){context.Response.StatusCode=403;return;}
            context.Response.Headers.CacheControl="no-store";context.Response.Headers.XContentTypeOptions="nosniff";
            context.Response.Headers["Content-Security-Policy"]="default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; font-src 'self'; connect-src 'self'; frame-ancestors 'none'";
            await next();
        });
        server.MapGet("/roulette",()=>Results.Content(RoulettePage.Html,"text/html; charset=utf-8"));
        server.MapGet("/fonts/{name}",(string name)=>{
            if(name is not ("Regular" or "SemiBold" or "Bold" or "ExtraBold"))return Results.NotFound();
            var stream=typeof(LocalServer).Assembly.GetManifestResourceStream("DonationRoulette.Fonts.Pretendard-"+name+".otf");
            return stream==null?Results.NotFound():Results.Stream(stream,"font/otf");
        });
        server.MapGet("/bridge",()=>Results.Content(DonationBridge.Html,"text/html; charset=utf-8"));
        server.MapPost("/bridge/donation",(HttpContext context,BridgeRequest r)=>{
            if(!LocalSecrets.Matches(context.Request.Headers["X-Bridge-Key"].ToString(),secrets.Bridge))return Results.Unauthorized();
            try{var donation=DonationBridge.Parse(r.Message,r.Id);runtime.Receive(testOnly?donation with{IsTest=true}:donation);runtime.BridgeHeartbeat();return Results.Ok();}catch(ArgumentException){return Results.BadRequest("후원 메시지 검증 실패");}
        });
        server.MapPost("/bridge/heartbeat",(HttpContext context)=>{
            if(!LocalSecrets.Matches(context.Request.Headers["X-Bridge-Key"].ToString(),secrets.Bridge))return Results.Unauthorized();
            runtime.BridgeHeartbeat();return Results.Ok();
        });
        server.MapGet("/screen/state",(HttpContext context,string owner,bool preview)=>{
            if(!LocalSecrets.Matches(context.Request.Headers["X-Screen-Key"].ToString(),secrets.Screen))return Results.Unauthorized();
            if(string.IsNullOrWhiteSpace(owner)||owner.Length>100)return Results.BadRequest();
            if(!preview&&!runtime.Heartbeat(owner))return Results.Conflict();
            var view=runtime.Presentation();return Results.Text(JsonSerializer.Serialize(new{Stopped=workflow.Stopped,view.Job,view.Phase}),"application/json");
        });
        server.MapPost("/screen/reveal",(HttpContext context,RevealRequest r)=>{
            if(!LocalSecrets.Matches(context.Request.Headers["X-Screen-Key"].ToString(),secrets.Screen))return Results.Unauthorized();
            try{runtime.Reveal(r.Owner,r.Id,r.Attempt);return Results.Ok();}catch(InvalidOperationException){return Results.Conflict();}
        });
        server.MapPost("/screen/started",(HttpContext context,RevealRequest r)=>{
            if(!LocalSecrets.Matches(context.Request.Headers["X-Screen-Key"].ToString(),secrets.Screen))return Results.Unauthorized();
            try{runtime.DisplayStarted(r.Owner,r.Id,r.Attempt);return Results.Ok();}catch(InvalidOperationException){return Results.Conflict();}
        });
        server.MapPost("/screen/error",(HttpContext context,RevealRequest r)=>{
            if(!LocalSecrets.Matches(context.Request.Headers["X-Screen-Key"].ToString(),secrets.Screen))return Results.Unauthorized();
            try{runtime.DisplayFailed(r.Owner,r.Id,r.Attempt);return Results.Ok();}catch(InvalidOperationException){return Results.Conflict();}
        });
        return server;
    }
}
