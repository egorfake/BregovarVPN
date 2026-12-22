using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Security.Principal;
partial class Settings { public bool Light {get;set;}
 public Dictionary<string,bool> Apps {get;set;}=new();
 public Dictionary<string,bool> Sites {get;set;}=new();
 public Dictionary<string,bool> DirectSites {get;set;}=new();
 public HashSet<string> OutsideTun {get;set;}=new();
 public HashSet<string> DirectIPv4 {get;set;}=new();
 public string BypassHosts()=>string.Join("\n",OutsideTun.Where(k=>DirectSites.GetValueOrDefault(k)&&!DirectIPv4.Contains(k)).OrderBy(k=>k,StringComparer.Ordinal));
 public string Profile {get;set;}="";
 public bool AppsOnly {get;set;}
 public bool Full {get;set;}
 public bool HasRoutes()=>Full || Apps.Values.Any(v=>v) ||
    (!AppsOnly&&(Sites.Values.Any(v=>v)||PrivateSites.Values.Any(v=>v)));
 public string Config(JsonObject vpn){
 if((string)vpn["type"]!="vless" || vpn["server"]==null || vpn["uuid"]==null)throw new Exception("Нужен объект VLESS outbound.");
 vpn["tag"]="vpn";
 bool isolated=!Full && (AppsOnly || !(Sites.Values.Any(v=>v)||PrivateSites.Values.Any(v=>v)));
 var rules=new List<object>();
 var direct=DirectSites.Where(p=>p.Value).Select(p=>p.Key).OrderBy(k=>k,StringComparer.Ordinal).ToArray();
 if(isolated && direct.Length>0)rules.Add(new{action="sniff"});
 if(!isolated){
    rules.Add(new{action="sniff"});
    rules.Add(new{protocol="dns",action="hijack-dns"});
 }
 rules.Add(new{ip_is_private=true,outbound="direct"});
 var ipv4=direct.Where(DirectIPv4.Contains).ToArray();
 var exits=new List<object>{vpn,new{type="direct",tag="direct"}};
 var dnsRules=new List<object>();
 if(ipv4.Length>0){
    exits.Add(new{type="direct",tag="direct4",domain_resolver=new{server="local",strategy="ipv4_only"}});
    // Only rewrite an exact hostname. Never redirect a subdomain to its parent.
    foreach(var host in ipv4)
        rules.Add(new{domain=new[]{host},action="route",override_address=host,outbound="direct4"});
    if(!isolated)dnsRules.Add(new{domain=ipv4,query_type=new[]{"AAAA"},action="predefined",rcode="NOERROR"});
 }
 if(direct.Length>0)rules.Add(new{domain_suffix=direct,outbound="direct"});
 var apps=Apps.Where(i=>i.Value).Select(i=>i.Key).ToArray();
 var sites=Sites.Concat(PrivateSites).Where(i=>i.Value).Select(i=>i.Key).OrderBy(k=>k).ToArray();
 if(!Full && apps.Length>0)rules.Add(new{process_path=apps,outbound="vpn"});
 if(!Full && !isolated && sites.Length>0)rules.Add(new{domain_suffix=sites,outbound="vpn"});
 return JsonSerializer.Serialize(new{
 dns=new{rules=dnsRules,servers=new[]{new{type="local",tag="local"}},reverse_mapping=!isolated},
 inbounds=new[]{new{type="tun",interface_name="BregovarVPN",address=new[]{"172.29.111.1/30","fdfe:1234:abcd::1/126"},auto_route=true,strict_route=!isolated,dns_mode=isolated?"disabled":"hijack"}},
 outbounds=exits,
 log=new{level="info"},route=new{default_domain_resolver="local",rules,auto_detect_interface=true,find_process=true,final=Full?"vpn":"direct"}});
 }
}
