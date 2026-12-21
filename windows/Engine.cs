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
        WorkingDirectory=dir, UseShellExecute=false, CreateNoWindow=true,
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
        settings.Apps[@"C:\Windows\notepad.exe"]=true;
        settings.Sites["example.org"]=true;
        foreach(bool all in new[]{false,true}) {
            settings.Full=all;
            var outbound=JsonNode.Parse("""
            {"type":"vless","server":"192.0.2.1","server_port":8443,
             "uuid":"25ec95d2-8e4d-40c3-99ed-28f804e17317","flow":"xtls-rprx-vision",
             "tls":{"enabled":true,"server_name":"example.org","utls":{"enabled":true,"fingerprint":"chrome"},
             "reality":{"enabled":true,"public_key":"CQAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA","short_id":"1234567890abcdef"}}}
            """).AsObject();
            engine.Check(settings.Config(outbound),true);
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