using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
namespace DonationRoulette;
public static class HttpChecks
{
 public static async Task Run()
 {
  var root=Path.Combine(Path.GetTempPath(),"roulette-http-"+Guid.NewGuid());Directory.CreateDirectory(root);
  var count=0;void Check(bool ok,string name){if(!ok)throw new Exception(name);count++;}
  try
  {
   var rule=new Rule("http",1,"HTTP 검사",true,"soop","별풍선",33,33,1,"outfit",true,"group",[new("a","A",1,"a"),new("b","B",1,"b")],true);
   using var workflow=new Workflow(Path.Combine(root,"events.db"));using var runtime=new Runtime(workflow,new(1,"p",[new("p","p",[rule])]));var secrets=new LocalSecrets(root);
   await using var server=LocalServer.Create(runtime,workflow,secrets,0);await server.StartAsync();
   using var client=new HttpClient{BaseAddress=new Uri(server.Urls.Single()),Timeout=TimeSpan.FromSeconds(5)};
   using var anonymous=new HttpClient{BaseAddress=client.BaseAddress,Timeout=client.Timeout};
   client.DefaultRequestHeaders.Add("X-Screen-Key",secrets.Screen);client.DefaultRequestHeaders.Add("X-Bridge-Key",secrets.Bridge);
   Check((await anonymous.GetAsync("/screen/state?owner=test&preview=false")).StatusCode==HttpStatusCode.Unauthorized,"screen requires key");
   Check((await anonymous.PostAsJsonAsync("/bridge/donation",new BridgeRequest("event","DRT1|soop|33|0|test"))).StatusCode==HttpStatusCode.Unauthorized,"bridge requires key");
   using(var request=new HttpRequestMessage(HttpMethod.Get,"/roulette")){request.Headers.Host="example.com";Check((await client.SendAsync(request)).StatusCode==HttpStatusCode.Forbidden,"DNS rebinding host blocked");}
   using(var request=new HttpRequestMessage(HttpMethod.Get,"/roulette")){request.Headers.Add("Origin","https://example.com");Check((await client.SendAsync(request)).StatusCode==HttpStatusCode.Forbidden,"foreign origin blocked");}
   var page=await client.GetAsync("/roulette");var html=await page.Content.ReadAsStringAsync();Check(page.IsSuccessStatusCode&&page.Headers.Contains("Content-Security-Policy"),"HTML security policy present");Check(html.Contains("textContent")&&!html.Contains("innerHTML")&&!html.Contains(secrets.Screen),"HTML uses safe text and embeds no secret");
   Check((await client.GetAsync("/screen/state?owner=preview&preview=true")).IsSuccessStatusCode&&runtime.ScreenOwner==null,"preview does not claim broadcast lease");
   Check((await client.GetAsync("/screen/state?owner=broadcast&preview=false")).IsSuccessStatusCode,"broadcast lease acquired");
   Check((await client.GetAsync("/screen/state?owner=second&preview=false")).StatusCode==HttpStatusCode.Conflict,"second broadcast rejected");
   var body=new BridgeRequest("test-event","DRT1|soop|33|0|<script>alert(1)</script>");
   Check((await client.PostAsJsonAsync("/bridge/donation",body)).IsSuccessStatusCode,"bridge event accepted");
   Check((await client.PostAsJsonAsync("/bridge/donation",body)).IsSuccessStatusCode&&workflow.Jobs().Count==1,"replayed browser delivery deduplicated");
   var job=workflow.Jobs().Single();Check(job.Donation.IsTest&&job.Donation.PlatformEventId==null&&job.Donation.ReceivedAt!=null&&job.Donation.RawPayload==body.Message,"test/source/time/raw metadata preserved");
   Check((await client.PostAsync("/bridge/donation",new StringContent("{\"Id\":\"bad\",\"Message\":null}",Encoding.UTF8,"application/json"))).StatusCode==HttpStatusCode.BadRequest,"null message rejected without server error");
   Check((await client.PostAsJsonAsync("/bridge/donation",new BridgeRequest("oversize",new string('x',20000)))).StatusCode==HttpStatusCode.RequestEntityTooLarge,"oversized request rejected");
   workflow.SetFlag("restart",false);workflow.ConfirmResult(job.Id);var attempt=workflow.BeginDisplay(job.Id);
   Check((await client.PostAsJsonAsync("/screen/started",new RevealRequest("broadcast",job.Id,attempt))).IsSuccessStatusCode,"authenticated display start accepted");
   Check((await client.PostAsJsonAsync("/screen/reveal",new RevealRequest("preview",job.Id,attempt))).StatusCode==HttpStatusCode.Conflict,"preview cannot submit broadcast completion");
   await client.PostAsJsonAsync("/screen/reveal",new RevealRequest("broadcast",job.Id,"late"));Check(workflow.FindJob(job.Id).State=="displaying","HTTP stale attempt does not release execution");
   Check((await client.PostAsJsonAsync("/screen/reveal",new RevealRequest("broadcast",job.Id,attempt))).IsSuccessStatusCode,"matching reveal accepted");
   await client.PostAsJsonAsync("/screen/reveal",new RevealRequest("broadcast",job.Id,attempt));Check(workflow.FindJob(job.Id).State=="ready"&&workflow.Jobs().Count==1,"HTTP repeated reveal releases only one job");
   await server.StopAsync();
   File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"http-test-result.txt"),$"PASS {count} HTTP checks; isolated loopback server; no Warudo commands or audio; {DateTimeOffset.UtcNow:O}");
  }
  finally{Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();Directory.Delete(root,true);}
 }
}
