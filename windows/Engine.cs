using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;

internal sealed class Engine : IDisposable
{
    readonly string dir;
    readonly string exe;

    public Engine(bool test=false)
    {
        using var resource = typeof(Engine).Assembly.GetManifestResourceStream("core.zip")
            ?? throw new Exception("Сборка без ядра. Скачайте релиз Lite или Full.");
        using var archive = new ZipArchive(resource);
        var entry = archive.Entries.Single(e => e.Name.Equals("sing-box.exe", StringComparison.OrdinalIgnoreCase));
        var root = test ? Path.GetTempPath() : Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        dir = Path.Combine(root,"BregovarVPN-"+Guid.NewGuid().ToString("N"));
        exe = Path.Combine(dir,"sing-box.exe");
        Directory.CreateDirectory(dir);
        try {
            entry.ExtractToFile(exe);
            foreach(var item in archive.Entries.Where(i=>i.Name.Equals("wintun.dll",StringComparison.OrdinalIgnoreCase)))
                item.ExtractToFile(Path.Combine(dir,"wintun.dll"));
        } catch { Dispose(); throw; }
    }

    public ProcessStartInfo Info(string verb) => new(exe,verb+" -c stdin") {
        WorkingDirectory=dir, UseShellExecute=false, CreateNoWindow=verb!="run", WindowStyle=ProcessWindowStyle.Hidden,
        RedirectStandardInput=true, StandardInputEncoding=new UTF8Encoding(false),
        RedirectStandardError=true
    };

    public void Check(string json,bool test=false)
    {
        using var p = Process.Start(Info("check"));
        var errors=p.StandardError.ReadToEndAsync();
        p.StandardInput.Write(json);
        p.StandardInput.Close();
        if(!p.WaitForExit(12000)) {p.Kill(); throw new TimeoutException("Ядро не ответило.");}
        if(p.ExitCode!=0)
            throw new Exception(test ? errors.Result : "Ядро отклонило настройки. Проверьте профиль Windows.");
    }

    public static void SmokeTest()
    {
        using var engine=new Engine(true);
        var settings=new Settings();
        if(settings.HasRoutes())throw new Exception("Empty routes");
        settings.PrivateSites["example.net"]=true;
        if(!settings.HasRoutes())throw new Exception("Hidden route");
        settings.AppsOnly=true;
        if(settings.HasRoutes())throw new Exception("Disabled site route");
        settings.PrivateSites.Clear();
        settings.AppsOnly=false;
        using(var orphan=Process.Start(engine.Info("run"))){
            try{
                var job=CoreJob.Bind(orphan);
                if(orphan.HasExited)throw new Exception("Core exited early");
                job.Dispose();
                if(!orphan.WaitForExit(5000))throw new Exception("Job shutdown failed");
            }finally{if(!orphan.HasExited)orphan.Kill();}
        }
        settings.Apps[@"C:\Windows\notepad.exe"]=true;
        settings.Sites["example.org"]=true;
        using(var idle=Process.Start(engine.Info("run"))){
            try{
                using var job=CoreJob.Bind(idle);
                idle.StandardInput.Write("{}");
                idle.StandardInput.Close();
                var line=Task.Run(async ()=>{
                    while(await idle.StandardError.ReadLineAsync() is string text)
                        if(text.Contains("sing-box started"))return true;
                    return false;
                });
                if(!line.Wait(5000)||!line.Result||!CoreShutdown.Interrupt(idle)||idle.ExitCode!=0)
                    throw new Exception("Clean shutdown failed "+(idle.HasExited?idle.ExitCode:"alive"));
            }finally{if(!idle.HasExited)idle.Kill();}
        }
        foreach(int mode in new[]{0,1,2}) {
            settings.Full=mode==2;
            settings.AppsOnly=mode!=0;
            var outbound=JsonNode.Parse("""
            {"type":"vless","server":"192.0.2.1","server_port":8443,
             "uuid":"25ec95d2-8e4d-40c3-99ed-28f804e17317","flow":"xtls-rprx-vision",
             "tls":{"enabled":true,"server_name":"example.org","utls":{"enabled":true,"fingerprint":"chrome"},
             "reality":{"enabled":true,"public_key":"CQAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA","short_id":"1234567890abcdef"}}}
            """).AsObject();
            var json=settings.Config(outbound);
            
            if(json.Contains("domain_suffix")!=(mode==0)||json.Contains("process_path")!=(mode!=2)||
               json.Contains("hijack-dns")!=(mode!=1)||json.Contains("\"strict_route\":true")!=(mode!=1))
                throw new Exception("Mode failed");
            engine.Check(json,true);
            settings.DirectSites["direct.example"]=true;
            settings.OutsideTun.Add("direct.example");
            var direct=settings.Config(outbound);
            var rules=JsonNode.Parse(direct)["route"]["rules"].AsArray();
            var first=rules.First(r=>r["domain_suffix"]!=null||r["process_path"]!=null);
            if((string)first["outbound"]!="direct" || (string)first["domain_suffix"][0]!="direct.example" ||
               settings.BypassHosts()!="direct.example") throw new Exception("Direct rule priority");
            engine.Check(direct,true);
            var prepared=new Plan(direct,settings.BypassHosts()).Exclude(new[]{
                System.Net.IPAddress.Parse("192.0.2.55"),System.Net.IPAddress.Parse("2001:db8::2")});
            if(!prepared.Contains("192.0.2.55/32")||!prepared.Contains("2001:db8::2/128"))throw new Exception("Host masks");
            engine.Check(prepared,true);
            settings.DirectIPv4.Add("direct.example");
            var force=settings.Config(outbound);
            var parsed=JsonNode.Parse(force);
            var ordered=parsed["route"]["rules"].AsArray();
            var special=ordered.First(r=>r["domain"]!=null||r["domain_suffix"]!=null||r["process_path"]!=null);
            if((string)special["outbound"]!="direct4"||(string)special["domain"][0]!="direct.example"||
               (string)special["override_address"]!="direct.example"||settings.BypassHosts()!=""||
               (string)parsed["outbounds"][2]["domain_resolver"]["strategy"]!="ipv4_only"||
               parsed["dns"]["rules"].AsArray().Any(r=>(string)r["query_type"][0]=="AAAA"&&(string)r["domain"][0]=="direct.example"&&(string)r["rcode"]=="NOERROR")!=(mode!=1))throw new Exception("IPv4 rule failed");
            engine.Check(force,true);
            settings.DirectSites["direct.example"]=false;
            if(settings.BypassHosts()!=""||settings.Config(outbound)!=json)throw new Exception("Disabled exception");
            settings.DirectSites.Clear();settings.OutsideTun.Clear();settings.DirectIPv4.Clear();
        }
    }

    public void Dispose()
    {
        try {
            File.Delete(exe);
            File.Delete(Path.Combine(dir,"wintun.dll"));
            Directory.Delete(dir);
        } catch(IOException) {} catch(UnauthorizedAccessException) {}
    }
}
