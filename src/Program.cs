using System.IO;
using System.Text.Json;
using System.Windows;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
namespace DonationRoulette;
public record RevealRequest(string Owner,string Id,string Attempt);
public record BridgeRequest(string Id,string Message);
public static class Program
{
 [STAThread] public static void Main(string[] args)
 {
  if(args.Contains("--self-test")){SelfTest.Run();return;}
  if(args.Length==2&&args[0]=="--write-sample-tone"){TestTone.Write(args[1]);return;}
  if(args.Length>1&&args[0]=="--audio-file-test"){AudioChecks.Run(args.Skip(1).ToArray());return;}
  if(args.Length>1&&args[0]=="--library-audio-test"){AudioChecks.Run(args.Skip(1).ToArray(),generatedTone:false);return;}
  if(args.Contains("--runtime-test")){RuntimeChecks.Run().GetAwaiter().GetResult();return;}
  if(args.Contains("--http-test")){HttpChecks.Run().GetAwaiter().GetResult();return;}
  if(args.Length==2&&args[0]=="--browser-test-server"){BrowserHarness.Run(args[1]).GetAwaiter().GetResult();return;}
  if(args.Length==2&&args[0]=="--studio-test-server"){StudioHarness.Run(args[1]).GetAwaiter().GetResult();return;}
  if(args.Contains("--ui-smoke")){UiSmoke.Run();return;}
  if(args.Contains("--crash-test")){CrashChecks.Run();return;}
  if(args.Contains("--backlog-test")){BacklogChecks.Run();return;}
  if(args.Length==3&&args[0]=="--crash-worker"){CrashChecks.Worker(args[1],args[2]);return;}
  using var mutex=new Mutex(true,"Local\\WarudoDonationRoulette",out var owner);if(!owner){SilentNotice.Show("룰렛 프로그램이 이미 실행 중입니다. 업데이트한 실행본을 사용하려면 기존 룰렛 프로그램을 종료한 뒤 실행하세요.","이미 실행 중");return;}
  var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WarudoDonationRoulette");Directory.CreateDirectory(root);
  FileStream dataLock;try{dataLock=DataDirectoryLock.Acquire(root);}catch(IOException e){SilentNotice.Show("다른 인스턴스가 데이터 폴더를 사용 중이거나 열 수 없습니다.\n"+e.Message,"데이터 보호: 실행 중지");return;}
  using var heldDataLock=dataLock;
  var settings=new ConfigurationFile(Path.Combine(root,"configuration.json"));
  Configuration config;try{
   var packaged=Path.Combine(PortableMusic.DirectoryPath,"configuration.json");
   config=!File.Exists(Path.Combine(root,"configuration.json"))&&File.Exists(packaged)
    ?ConfigurationFile.ResolvePaths(ConfigurationFile.Parse(File.ReadAllText(packaged)),PortableMusic.DirectoryPath):settings.Load();
   config=config with{Profiles=config.Profiles.Select(p=>p with{
    Music=p.Music?.Select(i=>i with{Target=PortableMusic.Resolve(i.Target,PortableMusic.DirectoryPath).FullSong()}).ToArray(),
    Rules=p.Rules.Select(r=>r.Kind=="music"?r with{Candidates=r.Candidates.Select(c=>PortableMusic.Resolve(c,PortableMusic.DirectoryPath).FullSong()).ToArray()}:r).ToArray()
   }).ToArray()};
   if(string.IsNullOrWhiteSpace(config.MusicDevice)){try{config=config with{MusicDevice=AudioEngine.DefaultDevice()};}catch{ /* Operator can select an endpoint after connecting hardware. */ }}
   settings.Save(config);
  }catch(Exception e){SilentNotice.Show(e.Message,"설정 오류");return;}
  using var workflow=new Workflow(Path.Combine(root,"workflow.db"));using var runtime=new Runtime(workflow,config);
  LocalSecrets secrets;try{secrets=new LocalSecrets(root);}catch(Exception e){SilentNotice.Show("Windows 보호 키를 읽을 수 없습니다. 기존 연결 키를 자동 대체하지 않습니다.\n"+e.Message,"연결 정보 오류");return;}
  var server=LocalServer.Create(runtime,workflow,secrets,config.Port);
  try{server.StartAsync().GetAwaiter().GetResult();}catch(Exception e){SilentNotice.Show(e.Message,"서버 시작 오류");return;}
  runtime.Start();var app=new Application();var window=new OperatorWindow(runtime,workflow,settings,secrets);if(args.Contains("--background"))window.ShowActivated=false;if(args.Contains("--minimized"))window.WindowState=WindowState.Minimized;app.Run(window);
  server.StopAsync().GetAwaiter().GetResult();server.DisposeAsync().AsTask().GetAwaiter().GetResult();
 }
}
