global using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Diagnostics;
using System.Security.Principal;
using Microsoft.Win32;
public partial class Client:Window{
 Settings s=new();
 string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BregovarVPN","settings.json");
 Process core;
 IDisposable coreJob;
 Engine engine;
 [STAThread] static void Main(string[] args){
 if(args.Contains("--test-core")){
 try{Engine.SmokeTest();}catch(Exception ex){File.WriteAllText("core-test-error.txt",ex.Message); Environment.ExitCode=1;}return;}
 bool test=args.Contains("--test");
 if(!test) AppDomain.CurrentDomain.UnhandledException+=(_,e)=>{
 if(e.ExceptionObject is Exception ex) Log("Crash: "+ex.GetType().Name+" "+ex.StackTrace);};
 var app=new Application();
 Client w;
 try{w=new Client(test);}catch(Exception e){MessageBox.Show("Не удалось открыть настройки. Данные не перезаписаны. "+e.GetType().Name,"BregovarVPN");return;}
 if(!test){
 if(!w.StartNormally(args))return;
 w.InitTray();
 }
 if(test)w.ContentRendered+=async (_,_)=>{
 if(!args.Contains("--ui-only")){
 var vtest=new Settings{AutoConnect=true,CloseToTray=true};
 vtest.SetPassword("test-password");
 vtest.PrivateSites.Add("hidden.example",true);
 vtest.Seal();
 var raw=JsonSerializer.Serialize(vtest);
 var restored=JsonSerializer.Deserialize<Settings>(raw);
 restored.ReadVault();
 if(raw.Contains("hidden.example")||raw.Contains("test-password")||!restored.Verify("test-password")||restored.Verify("wrong")||!restored.AutoConnect||!restored.CloseToTray||
 !restored.Config(new JsonObject{["type"]="vless",["server"]="192.0.2.1",["uuid"]="test"}).Contains("hidden.example"))throw new Exception("Vault failed");
 }
 if(args.Contains("--ui-only")){
 w.s.PrivateSites.Clear();
 w.s.SetPassword("test-password");
 if(!w.s.Verify("test-password")||w.s.Verify("wrong"))throw new Exception("Verification failed");
 }
 foreach(bool light in new[]{true,false}){
 w.Theme(light);w.Save();if(JsonSerializer.Deserialize<Settings>(File.ReadAllText(w.file)).Light!=light)throw new Exception();
 w.UpdateLayout();var v=(FrameworkElement)w.Content;var bmp=new RenderTargetBitmap((int)v.ActualWidth,(int)v.ActualHeight,96,96,PixelFormats.Pbgra32);bmp.Render(v);
 var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));using var fs=File.Create(light?"light.png":"dark.png");enc.Save(fs);}
 var sample=new Traffic();
 sample.Observe(@"INFO[0000] [42 0ms] router: found process path: C:\Test\a.exe");
 sample.Observe(@"INFO[0000] [43 0ms] outbound/vless[vpn]: outbound connection to ignored");
 sample.Observe(@"INFO[0000] [42 0ms] outbound/vless[vpn]: outbound connection to ignored");
 if(!sample.Rows().Single().Contains("a.exe")||sample.Rows()[0].Contains("ignored"))throw new Exception("Traffic");
 var now=DateTime.Now;
 var root=new Proc(1,0,"a",now);
 if(Children(new(){root,new(2,1,"b",now),new(3,2,"c",now),new(4,1,"d",now.AddMinutes(-1))},root).Count()!=2)throw new Exception("Tree");
 var entries=new[]{new Entry("B.exe","Beta",4),new Entry("A.exe","Alpha",1)};
 if(Filter(entries,"a.EXE",0).Single().Count!=1||Filter(entries,"",3).First().Count!=4||Filter(entries,"",0).First().Count!=1)throw new Exception("Picker");
 if(!w.editor.IsEnabled||!w.boxes.IsEnabled)throw new Exception("Editor");
 var tmp=Path.GetTempFileName();
 try{
 File.WriteAllText(tmp,"{\"type\":\"vless\",\"server\":\"192.0.2.1\",\"uuid\":\"example\"}");
 w.s.Profile=tmp;
 w.activeConfig=w.ConfigNow();
 w.s.Full=true;w.ShowMode();
 if(!w.applyRules.IsVisible||!w.boxes.IsEnabled)throw new Exception("Apply missing");
 w.s.Full=false;w.ShowMode();
 if(w.applyRules.IsVisible)throw new Exception("Apply stale");
 }finally{File.Delete(tmp);}
 var dummy=Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"cmd.exe"),"/d /c exit 17"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true});
 w.core=dummy;
 await w.MonitorCore(dummy,true);
 if(w.core!=null || !w.status.Text.Contains("17")) throw new Exception("Exit handling failed");
 var testName=@"Local\BregovarVPN.Test."+Guid.NewGuid();
 using(var first=ReserveAdapter(testName)){
 bool blocked=false;
 try{using var other=ReserveAdapter(testName);}catch(InvalidOperationException){blocked=true;}
 if(!blocked)throw new Exception("Second client not blocked");
 }
 using(var next=ReserveAdapter(testName)){}
 using(var reader=new StreamReader(new MemoryStream(System.Text.Encoding.UTF8.GetBytes("FATAL set ipv4 address: already exists private.example\\nERROR timeout".Replace("\\n","\n"))))){
 var reason=await ReadReason(reader,()=>{});
 if(!reason.Contains("[set ipv4 address]")||reason.Contains("private.example"))throw new Exception("Diagnostic classification failed");
 }
 int retries=0;
 if(!CanRetry(1,10000,"timeout")||CanRetry(2,10000,"timeout")||CanRetry(1,40000,"timeout")||CanRetry(1,100,"Недостаточно прав"))throw new Exception("Retry policy failed");
 await w.RetryOnce(()=>retries++,10);
 var waiting=w.RetryOnce(()=>retries++,20);
 w.Connect();
 await waiting;
 if(retries!=1||w.pendingRetry)throw new Exception("Retry cancellation failed");
 w.Close();};
 app.Run(w);}
 void Theme(bool light){
 s.Light=light;
 string[] colors=light?["#EDF2FC","#192044","#424E71","#BFFFFFFF","#FFFFFFFF","#C9E6E9FB","#919BB6"]:["#0B1125","#FAFAFF","#CBD3F1","#C319213C","#42FFFFFF","#B33D466B","#626C8F"];
 int i=0;foreach(string k in new[]{"bg","ink","sub","pane","line","fill","off"})Resources[k]=new SolidColorBrush((Color)ColorConverter.ConvertFromString(colors[i++]));
 day.Background=light?(Brush)Resources["fill"]:Brushes.Transparent;night.Background=!light?(Brush)Resources["fill"]:Brushes.Transparent;}
 void Safe(Action a){try{a();}catch(Exception e){MessageBox.Show(e.Message,"BregovarVPN");}}
 Client(bool test){
 InitializeComponent();
 using(var stream=Application.GetResourceStream(new Uri("Bregovar.ico",UriKind.Relative)).Stream){
 var frames=new IconBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames;
 logo.Source=frames.OrderByDescending(f=>f.PixelWidth).First();}
 if(test){file=Path.GetFullPath("test.json");s.Sites["example.com"]=true;s.PrivateSites["secret.example"]=true;s.Apps[@"C:\Windows\notepad.exe"]=false;}
 else if(File.Exists(file))s=JsonSerializer.Deserialize<Settings>(File.ReadAllText(file));
 s.ReadVault();options.Click+=(_,_)=>Safe(Preferences);
 Theme(s.Light);day.Click+=(_,_)=>Safe(()=>{Theme(true);Save();});night.Click+=(_,_)=>Safe(()=>{Theme(false);Save();});
 void Profile()=>profile.Text=s.Profile==""?"Профиль сервера не выбран":Path.GetFileName(s.Profile);
 Profile();choose.Click+=(_,_)=>Safe(()=>{var d=new OpenFileDialog{Filter="VLESS outbound|*.json"};if(d.ShowDialog()!=true)return;s.Config(JsonNode.Parse(File.ReadAllText(d.FileName)).AsObject());s.Profile=d.FileName;Profile();Save();});
 power.Click+=(_,_)=>Safe(Connect);
 Box(true,s.Apps);Box(false,s.Sites);
 void Mode()=>ShowMode();
 applyRules.Click+=(_,_)=>Safe(ApplyChanges);
 appsOnly.IsChecked=s.AppsOnly;appsOnly.Click+=(_,_)=>Safe(()=>{s.AppsOnly=appsOnly.IsChecked==true;Save();});
 full.IsChecked=s.Full;Mode();full.Click+=(_,_)=>Safe(()=>{s.Full=full.IsChecked==true;Mode();Save();});}
 void Box(bool app,Dictionary<string,bool> data){
 var panel=new DockPanel();var card=new Border{Style=(Style)Resources["glass"],Child=panel};Grid.SetColumn(card,app?0:2);boxes.Children.Add(card);
 void Top(FrameworkElement el){DockPanel.SetDock(el,Dock.Top);panel.Children.Add(el);}
 Top(new TextBlock{Text=app?"Программы":"Сайты",FontSize=21,FontWeight=FontWeights.SemiBold});
 if(!app){
    var direct=new Button{Content="Напрямую  →",Margin=new Thickness(0,6,0,2),Padding=new Thickness(10,6,10,6)};
    void Caption()=>direct.Content=$"Напрямую  ·  {s.DirectSites.Values.Count(on=>on)}  →";
    Caption();direct.Click+=(_,_)=>Safe(()=>{DirectDialog();Caption();});Top(direct);
 }
 var sub=new TextBlock{Text=app?"Выберите файл или запущенный процесс":"◉ — добавить сразу под блюр",Margin=new Thickness(0,5,0,18),FontSize=13};sub.SetResourceReference(ForegroundProperty,"sub");Top(sub);
 var bar=new DockPanel{Margin=new Thickness(0,0,0,13)};Top(bar);
 var list=new StackPanel();panel.Children.Add(new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
 Button Btn(string t,Action act){var b=new Button{Content=t};b.Click+=(_,_)=>Safe(act);return b;}
 void Refresh(){
 list.Children.Clear();
 if(data.Count==0&&(app||s.PrivateSites.Count==0))list.Children.Add(new TextBlock{Text=app?"Пока нет программ":"Пока нет сайтов",HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,40,0,0),Opacity=.7});
 if(app){AppRows(list,Refresh);return;}
 foreach(var key in data.Keys){
 var row=new DockPanel();var del=Btn("×",()=>{data.Remove(key);Save();Refresh();});del.ToolTip="Удалить";del.FontSize=19;del.Padding=new Thickness(10,3,10,5);del.Background=Brushes.Transparent;DockPanel.SetDock(del,Dock.Right);row.Children.Add(del);
 if(!app){
 var hide=Btn("Скрыть",()=>{
 if(s.Verifier==null&&!Password(this,true))return;
 EditSites(()=>{s.PrivateSites[key]=data[key];data.Remove(key);});Refresh();});
 hide.Padding=new Thickness(9,4,9,4);hide.Margin=new Thickness(8,0,0,0);DockPanel.SetDock(hide,Dock.Right);row.Children.Add(hide);
 }
 var check=new CheckBox{IsChecked=data[key],ToolTip=key,Content=LabelFor(key,app)};
 check.Click+=(_,_)=>Safe(()=>{data[key]=check.IsChecked==true;Save();});row.Children.Add(check);
 var wrap=new Border{Child=row,CornerRadius=new CornerRadius(15),Margin=new Thickness(0,3,0,3),Padding=new Thickness(14,7,3,7)};wrap.SetResourceReference(BackgroundProperty,"fill");list.Children.Add(wrap);}
 if(!app)foreach(var secret in s.PrivateSites.Keys){
 var row=new DockPanel();
 var reveal=Btn("Показать",()=>InspectSite(secret,Refresh));DockPanel.SetDock(reveal,Dock.Right);row.Children.Add(reveal);
 row.Children.Add(new TextBlock{Text="•••••  ••••••••  ••••",VerticalAlignment=VerticalAlignment.Center,FontSize=17,Effect=new System.Windows.Media.Effects.BlurEffect{Radius=8}});
 var box=new Border{Child=row,CornerRadius=new CornerRadius(14),Padding=new Thickness(14,6,9,6),Margin=new Thickness(0,3,0,3)};
 box.SetResourceReference(BackgroundProperty,"fill");list.Children.Add(box);
 }
 }
 Refresh();
 void Add(string k){if(!app&&s.PrivateSites.ContainsKey(k)){if(Password(this))MessageBox.Show("Уже есть в скрытых сайтах");return;}if(data.Keys.Contains(k,StringComparer.OrdinalIgnoreCase))throw new Exception("Уже есть в списке");data.Add(k,true);Save();Refresh();}
 if(app){
 var pick=Btn("＋  Файл .exe",()=>{var d=new OpenFileDialog{Filter="Программы|*.exe"};if(d.ShowDialog()==true)Add(d.FileName);});pick.Margin=new Thickness(0,0,9,0);bar.Children.Add(pick);
 var live=Btn("Активность",Activity);live.Padding=new Thickness(9,5,9,5);live.Margin=new Thickness(7,0,0,0);DockPanel.SetDock(live,Dock.Right);bar.Children.Add(live);
 bar.Children.Add(Btn("Из запущенных",()=>Pick(Add)));}
 else{
 var input=new TextBox{IsUndoEnabled=false,Background=Brushes.Transparent,Foreground=Foreground,CaretBrush=Foreground,BorderThickness=new Thickness(0),VerticalContentAlignment=VerticalAlignment.Center,ToolTip="example.com"};input.SetResourceReference(ForegroundProperty,"ink");input.SetResourceReference(TextBox.CaretBrushProperty,"ink");
 void Submit(){var host=Domain(input.Text);input.Clear();Add(host);}
 var add=Btn("Добавить",Submit);DockPanel.SetDock(add,Dock.Right);bar.Children.Add(add);
 var secretBtn=Btn("◉",()=>{
 var host=Domain(input.Text);
 if(s.Verifier==null&&!Password(this,true))return;
 input.Clear();
 if(!s.PrivateSites.ContainsKey(host)){
 EditSites(()=>{s.PrivateSites[host]=data.TryGetValue(host,out var was)?was:true;
 data.Remove(host);});Refresh();}
 });
 secretBtn.Padding=new Thickness(10,4,10,4);secretBtn.ToolTip="Добавить сразу под блюр";secretBtn.Margin=new Thickness(0,0,6,0);
 DockPanel.SetDock(secretBtn,Dock.Right);bar.Children.Add(secretBtn);
 input.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter)Safe(Submit);};
 var frame=new Border{Child=input,CornerRadius=new CornerRadius(15),Margin=new Thickness(0,0,9,0),Padding=new Thickness(11,0,11,0),BorderThickness=new Thickness(1)};frame.SetResourceReference(BorderBrushProperty,"off");bar.Children.Add(frame);}}
 static string Domain(string str){
 str=str.Trim();
 if(!Uri.TryCreate(str.Contains("://")?str:"https://"+str,UriKind.Absolute,out var u)||u.HostNameType!=UriHostNameType.Dns||!u.Host.Contains('.')||u.UserInfo!=""||u.Scheme is not ("http" or "https"))throw new Exception("Введите домен или ссылку, например example.com");
 return u.IdnHost.TrimEnd('.').ToLowerInvariant();
 }
 void EditSites(Action action){
 var visible=s.Sites.ToArray();var hidden=s.PrivateSites.ToArray();var vault=s.Vault;
 try{action();Save();}
 catch{
 s.Sites.Clear();s.PrivateSites.Clear();s.Vault=vault;
 foreach(var kv in visible)s.Sites.Add(kv.Key,kv.Value);
 foreach(var kv in hidden)s.PrivateSites.Add(kv.Key,kv.Value);
 throw;
 }
 }
 void Save(){
 Directory.CreateDirectory(Path.GetDirectoryName(file));
 try{s.Seal();}catch(System.Security.Cryptography.CryptographicException){throw new Exception("Windows не смогла защитить список сайтов. Изменения не сохранены.");}File.WriteAllText(file+".tmp",JsonSerializer.Serialize(s));File.Move(file+".tmp",file,true);ShowMode();
 }
 static void Log(string message){
 try{
 var dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BregovarVPN");
 Directory.CreateDirectory(dir);
 var path=Path.Combine(dir,"diagnostics.log");
 if(File.Exists(path)&&new FileInfo(path).Length>262144)File.Move(path,path+".old",true);
 File.AppendAllText(path,$"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message}\n");
 }catch(IOException){}catch(UnauthorizedAccessException){}
 }
 System.Threading.Mutex connectionGuard;
 static System.Threading.Mutex ReserveAdapter(string name){
    var guard=new System.Threading.Mutex(false,name,out bool fresh);
    if(fresh)return guard;
    guard.Dispose();
    throw new InvalidOperationException("Подключение уже запущено в другом окне BregovarVPN. Проверьте значок в трее.");
 }
 static string FailureStage(string line){
    foreach(var stage in new[]{"open existing adapter","create adapter","set ipv4 address","set ipv6 address","set ipv4 dns","set ipv6 dns","set ipv4 options","set ipv6 options","configure tun","create tun","start tun","add route","set routes","listen tcp","listen udp","wintun","inbound/tun"})
        if(line.Contains(stage))return stage;
    return "unknown";
 }
 static async Task<string> ReadReason(StreamReader reader,Action ready,Traffic traffic=null){
 string reason="Причина не указана";int priority=0;
 try{
 while(await reader.ReadLineAsync().ConfigureAwait(false) is string line){
 traffic?.Observe(line);
 var l=line.ToLowerInvariant();
 if(l.Contains("sing-box started"))ready();
 if(!l.Contains("fatal")&&!l.Contains("error")&&!l.Contains("panic"))continue;
 int level=l.Contains("fatal")||l.Contains("panic")?2:1;
 if(level<priority)continue;
 priority=level;
 string stage=FailureStage(l);
 reason=l switch{
 _ when l.Contains("access is denied")||l.Contains("permission denied")=>"Недостаточно прав",
 _ when l.Contains("already exists")||l.Contains("already in use")||l.Contains("уже существует")=>stage switch{
    "listen tcp" or "listen udp"=>"Порт уже занят",
    "set ipv4 address" or "set ipv6 address"=>"Адрес адаптера уже используется",
    "add route" or "set routes"=>"Маршрут уже существует",
    "unknown"=>"Объект уже существует или занят",
    _=>"Конфликт настройки TUN"},
 _ when l.Contains("deadline exceeded")=>"Истекло время запуска",
 _ when l.Contains("network is unreachable")=>"Сеть недоступна",
 _ when l.Contains("default interface")=>"Основной адаптер не определён",
 _ when l.Contains("wintun")||l.Contains("tun interface")=>"Ошибка адаптера TUN",
 _ when l.Contains("timeout")=>"Истекло время ожидания",
 _ when l.Contains("refused")=>"Соединение отклонено",
 _ when l.Contains("handshake")||l.Contains("certificate")=>"Ошибка TLS",
 _ when l.Contains("dns")=>"Ошибка DNS",
 _ when l.Contains("panic")=>"Внутренняя ошибка ядра",
 _=>"Ошибка sing-box"};
 if(reason!="Недостаточно прав")reason+=" ["+stage+"]";
 }
 }catch(IOException){}catch(ObjectDisposedException){}
 return reason;
 }
 bool pendingRetry;
 long generation;
 static bool CanRetry(int attempt,long elapsed,string reason)=>
     attempt==1 && elapsed<=30000 && reason!="Недостаточно прав";
 async Task RetryOnce(Action restart,int delay=2000){
    var id=++generation;
    pendingRetry=true;
    power.Content="Отменить";
    status.Text="Повторный запуск…";
    profile.Text="VPN отключён. Повтор через 2 секунды.";
    await Task.Delay(delay);
    if(id!=generation||!pendingRetry||core!=null)return;
    pendingRetry=false;
    power.Content="Подключить";
    status.Text="Отключено";
    Safe(restart);
 }
 async Task MonitorCore(Process p,bool test=false,int attempt=1){
    var clock=Stopwatch.StartNew();
    bool ready=false;
    try{
        var session=recent=new Traffic();
        var output=ReadReason(p.StandardError,()=>{
            Dispatcher.InvokeAsync(()=>{
                if(core!=p||ready)return;
                ready=true;
                status.Text="Ядро запущено";
                if(!test)Log($"Ready attempt={attempt} ms={clock.ElapsedMilliseconds}");
            });
        },session);
        try{await p.WaitForExitAsync();}
        catch(Exception ex){
            if(core!=p)return;
            if(!test)Log("Wait fallback: "+ex.GetType().Name);
            while(core==p&&!p.HasExited)await Task.Delay(500);
        }
        if(core!=p)return;
        long ms=clock.ElapsedMilliseconds;
        var code=p.ExitCode;
        string detail;
        try{detail=await output.WaitAsync(TimeSpan.FromSeconds(1));}
        catch(Exception ex){detail="Ошибка чтения журнала: "+ex.GetType().Name;}
        if(core!=p)return;
        Plan previous=activeConfig;
        Stop();
        status.Text=$"Ядро остановлено ({code})";
        profile.Text=detail;
        if(!test)Log($"Exit {code} attempt={attempt} ms={ms} ready={ready}: {detail}");
        if(!test&&previous!=null&&CanRetry(attempt,ms,detail))
            await RetryOnce(()=>Connect(previous,2));
    }catch(Exception e){
        if(core!=p)return;
        Log("Monitor: "+e.GetType().Name);
        status.Text="Проверьте подключение";
        profile.Text="Ошибка контроля ядра. Отключите VPN вручную.";
    }
 }
 void Stop(){
 generation++;pendingRetry=false;
 var p=core;core=null;
 if(p!=null){
 try{if(!p.HasExited){
 if(CoreShutdown.Interrupt(p))Log("Stop graceful");
 else if(!p.HasExited){
 Log("Stop forced");p.Kill();
 if(!p.WaitForExit(3000)){core=p;status.Text="Ядро ещё работает";return;}
 }
 }}
 catch(InvalidOperationException){}
 catch(System.ComponentModel.Win32Exception){if(!p.HasExited){core=p;status.Text="Не удалось отключить";return;}}
 p.Dispose();}
 coreJob?.Dispose();coreJob=null;
 engine?.Dispose();engine=null;connectionGuard?.Dispose();connectionGuard=null;activeConfig=null;ShowMode();power.Content="Подключить";status.Text="Отключено";}
 Plan activeConfig;
 Plan ConfigNow()=>new(s.Config(JsonNode.Parse(File.ReadAllText(s.Profile)).AsObject()),s.BypassHosts());
 void ShowMode(){
 appsOnly.IsEnabled=!s.Full;
 bool dirty=false;
 if(activeConfig!=null)try{dirty=ConfigNow()!=activeConfig;}catch{dirty=true;}
 applyRules.Visibility=dirty?Visibility.Visible:Visibility.Collapsed;
 hint.Text=!s.HasRoutes()?(dirty?"Нажмите «Применить» для отключения VPN.":"Нет активных правил. Туннель не запустится."):dirty?"Есть изменения. При применении VPN прервётся.":s.Full?(s.DirectSites.ContainsValue(true)?"Весь трафик, кроме списка «Напрямую».":"Списки сохраняются для выборочного режима."):s.AppsOnly?"Сайты VPN отключены. Исключения действуют.":"Через VPN идут только включённые программы и сайты.";
 }
 void ApplyChanges(){
 if(core==null)return;
 if(!s.HasRoutes()){
 if(MessageBox.Show(this,"Активных правил нет. Отключить VPN и вернуть обычное подключение?","BregovarVPN",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes)Stop();
 return;
 }
 var cfg=ConfigNow();
 if(cfg==activeConfig){ShowMode();return;}
 var prepared=cfg.Prepare();
 engine.Check(prepared);
 if(MessageBox.Show(this,"Для применения правил ядро перезапустится. В этот момент трафик может идти напрямую. Продолжить?","BregovarVPN",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
 Stop();
 if(core==null)Connect(cfg,1,prepared);
 }
 void Connect()=>Connect(null);
 void Connect(Plan validated,int attempt=1,string prepared=null){
 if(core!=null||pendingRetry){Stop();return;}
 if(!s.HasRoutes()){
 status.Text="Отключено";profile.Text="Нет активных правил. Туннель не запущен.";return;
 }
 if(validated==null&&!File.Exists(s.Profile))throw new Exception("Сначала выберите JSON-профиль сервера.");
 if(!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))throw new Exception("Для TUN запустите программу от имени администратора.");
 var cfg=validated??ConfigNow();
 prepared??=cfg.Prepare();
 try{
 connectionGuard=ReserveAdapter(@"Local\BregovarVPN.Connection");
 engine=new Engine();
 engine.Check(prepared);
 var proc=Process.Start(engine.Info("run"));core=proc;
 // The core waits for stdin. Bind it before handing over the VPN profile.
 coreJob=CoreJob.Bind(proc);
 power.Content="Отключить";status.Text="Запуск ядра…";
 profile.Text=Path.GetFileName(s.Profile);
 activeConfig=cfg;ShowMode();
 Log($"Start 0.6.3 attempt={attempt}");
 _=MonitorCore(proc,attempt:attempt);
 if(core!=proc)return;
 proc.StandardInput.Write(prepared);proc.StandardInput.Close();}
 catch(Exception e){Log("Start failed: "+e.GetType().Name);Stop();throw;}
 }
}
