using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Identity.Web;
namespace IDFC.Intelligence.Portal.Services;
public record Source(string Label,string? Url);
public record AgentReply(string? Id,string Text,List<Source> Sources,List<string> Tools,double Seconds);
public class FoundryException(string message):Exception(message) { }
public class FoundryService(HttpClient http, ITokenAcquisition tokens, IConfiguration config)
{
 public async Task<AgentReply> AskAsync(string message,string? previous,CancellationToken ct)
 {
  var sw=Stopwatch.StartNew();
  var token=await tokens.GetAccessTokenForUserAsync(new[]{config["Foundry:Scope"]!});
  var payload=new Dictionary<string,object>{["input"]=message,["agent_reference"]=new {name=config["Foundry:AgentName"],type="agent_reference"}};
  if(previous!=null) payload["previous_response_id"]=previous;
  using var req=new HttpRequestMessage(HttpMethod.Post,config["Foundry:Endpoint"]!.TrimEnd('/')+"/openai/v1/responses");
  req.Headers.Authorization=new AuthenticationHeaderValue("Bearer",token); req.Content=JsonContent.Create(payload);
  using var res=await http.SendAsync(req,ct); var body=await res.Content.ReadAsStringAsync(ct);
  if(!res.IsSuccessStatusCode) throw new FoundryException($"Foundry HTTP {(int)res.StatusCode}. Check agent access, endpoint, consent and Foundry traces. Request ID: { (res.Headers.TryGetValues("x-ms-request-id",out var ids)?ids.FirstOrDefault():"not returned") }");
  using var doc=JsonDocument.Parse(body); var root=doc.RootElement;
  var texts=new List<string>(); var sources=new List<Source>(); var tools=new List<string>();
  string? Get(JsonElement e,string key)=>e.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString():null;
  var status=Get(root,"status"); if(status != null && status!="completed") throw new FoundryException("Agent response status: "+status+". Review Foundry traces for details.");
  if(root.TryGetProperty("output",out var output)&&output.ValueKind==JsonValueKind.Array) foreach(var item in output.EnumerateArray()) {
   var type=Get(item,"type")??"unknown";
   if(type!="message") { if(type.Contains("call")) tools.Add(type+" • "+(Get(item,"status")??"status not returned")); continue; }
   if(!item.TryGetProperty("content",out var content)||content.ValueKind!=JsonValueKind.Array) continue;
   foreach(var part in content.EnumerateArray()) {
    var text=Get(part,"text")??Get(part,"refusal"); if(text!=null) texts.Add(text);
    if(part.TryGetProperty("annotations",out var a)&&a.ValueKind==JsonValueKind.Array) foreach(var ann in a.EnumerateArray()) {
     var url=Get(ann,"url"); if(!Uri.TryCreate(url,UriKind.Absolute,out var uri)||uri.Scheme!="https") url=null;
     var label=Get(ann,"title")??Get(ann,"filename")??Get(ann,"file_id")??url??"Source annotation"; sources.Add(new(label,url));
    }
   }
  }
  if(texts.Count==0) throw new FoundryException("No text returned. Check Foundry traces for tool or consent requirements.");
  return new(Get(root,"id"),string.Join("\n\n",texts),sources.Distinct().ToList(),tools,Math.Round(sw.Elapsed.TotalSeconds,1));
 }
}
