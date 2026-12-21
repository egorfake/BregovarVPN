using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Security.Principal;
partial class Settings { public bool Light {get;set;}
 public Dictionary<string,bool> Apps {get;set;}=new();
 public Dictionary<string,bool> Sites {get;set;}=new();
 public string Profile {get;set;}="";
 public bool Full {get;set;}
 public string Config(JsonObject vpn){
 if((string)vpn["type"]!="vless" || vpn["server"]==null || vpn["uuid"]==null)throw new Exception("Нужен объект VLESS outbound.");
 vpn["tag"]="vpn";
 var rules=new List<object>{new{action="sniff"},new{protocol="dns",action="hijack-dns"},new{ip_is_private=true,outbound="direct"}};
 var apps=Apps.Where(i=>i.Value).Select(i=>i.Key).ToArray();
 var sites=Sites.Concat(PrivateSites).Where(i=>i.Value).Select(i=>i.Key).OrderBy(k=>k).ToArray();
 if(!Full && apps.Length>0)rules.Add(new{process_path=apps,outbound="vpn"});
 if(!Full && sites.Length>0)rules.Add(new{domain_suffix=sites,outbound="vpn"});
 return JsonSerializer.Serialize(new{
 dns=new{servers=new[]{new{type="local",tag="local"}},reverse_mapping=true},
 inbounds=new[]{new{type="tun",interface_name="BregovarVPN",address=new[]{"172.29.111.1/30","fdfe:1234:abcd::1/126"},auto_route=true,strict_route=true}},
 outbounds=new object[]{vpn,new{type="direct",tag="direct"}},
 route=new{rules,auto_detect_interface=true,find_process=true,final=Full?"vpn":"direct"}});
 }
}
