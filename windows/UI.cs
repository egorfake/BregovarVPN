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
 Engine engine;
 [STAThread] static void Main(string[] args){
 if(args.Contains("--test-core")){
 try{Engine.SmokeTest();}catch(Exception ex){File.WriteAllText("core-test-error.txt",ex.Message); Environment.ExitCode=1;}return;}
 bool test=args.Contains("--test");
 if(!test) AppDomain.CurrentDomain.UnhandledException+=(_,e)=>{
 if(e.ExceptionObject is Exception ex) Log("Crash: "+ex.GetType().Name+" "+ex.StackTrace);};
 var app=new Application();
 var w=new Client(test);
 if(test)w.ContentRendered+=async (_,_)=>{
 foreach(bool light in new[]{true,false}){
 w.Theme(light);w.Save();if(JsonSerializer.Deserialize<Settings>(File.ReadAllText(w.file)).Light!=light)throw new Exception();
 w.UpdateLayout();var v=(FrameworkElement)w.Content;var bmp=new RenderTargetBitmap((int)v.ActualWidth,(int)v.ActualHeight,96,96,PixelFormats.Pbgra32);bmp.Render(v);
 var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));using var fs=File.Create(light?"light.png":"dark.png");enc.Save(fs);}
 var dummy=Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"cmd.exe"),"/d /c exit 17"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true});
 w.core=dummy;
 await w.MonitorCore(dummy,true);
 if(w.core!=null || !w.status.Text.Contains("17")) throw new Exception("Exit handling failed");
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
 if(test){file=Path.GetFullPath("test.json");s.Sites["example.com"]=true;s.Apps[@"C:\Windows\notepad.exe"]=false;}
 else if(File.Exists(file))s=JsonSerializer.Deserialize<Settings>(File.ReadAllText(file));
 Theme(s.Light);day.Click+=(_,_)=>Safe(()=>{Theme(true);Save();});night.Click+=(_,_)=>Safe(()=>{Theme(false);Save();});
 void Profile()=>profile.Text=s.Profile==""?"Профиль сервера не выбран":Path.GetFileName(s.Profile);
 Profile();choose.Click+=(_,_)=>Safe(()=>{var d=new OpenFileDialog{Filter="VLESS outbound|*.json"};if(d.ShowDialog()!=true)return;s.Config(JsonNode.Parse(File.ReadAllText(d.FileName)).AsObject());s.Profile=d.FileName;Profile();Save();});
 power.Click+=(_,_)=>Safe(Connect);Closing+=(_,_)=>Stop();
 Box(true,s.Apps);Box(false,s.Sites);
 void Mode(){boxes.IsEnabled=!s.Full;boxes.Opacity=s.Full?.5:1;hint.Text=s.Full?"Локальная сеть остаётся доступной напрямую.":"Через VPN идут только включённые программы и сайты.";}
 full.IsChecked=s.Full;Mode();full.Click+=(_,_)=>Safe(()=>{s.Full=full.IsChecked==true;Mode();Save();});}
 void Box(bool app,Dictionary<string,bool> data){
 var panel=new DockPanel();var card=new Border{Style=(Style)Resources["glass"],Child=panel};Grid.SetColumn(card,app?0:2);boxes.Children.Add(card);
 void Top(FrameworkElement el){DockPanel.SetDock(el,Dock.Top);panel.Children.Add(el);}
 Top(new TextBlock{Text=app?"Программы":"Сайты",FontSize=21,FontWeight=FontWeights.SemiBold});
 var sub=new TextBlock{Text=app?"Выберите файл или запущенный процесс":"Укажите домен или ссылку вместе с поддоменами",Margin=new Thickness(0,5,0,18),FontSize=13};sub.SetResourceReference(ForegroundProperty,"sub");Top(sub);
 var bar=new DockPanel{Margin=new Thickness(0,0,0,13)};Top(bar);
 var list=new StackPanel();panel.Children.Add(new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
 Button Btn(string t,Action act){var b=new Button{Content=t};b.Click+=(_,_)=>Safe(act);return b;}
 void Refresh(){
 list.Children.Clear();
 if(data.Count==0)list.Children.Add(new TextBlock{Text=app?"Пока нет программ":"Пока нет сайтов",HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,40,0,0),Opacity=.7});
 foreach(var key in data.Keys){
 var row=new DockPanel();var del=Btn("×",()=>{data.Remove(key);Save();Refresh();});del.ToolTip="Удалить";del.FontSize=19;del.Padding=new Thickness(10,3,10,5);del.Background=Brushes.Transparent;DockPanel.SetDock(del,Dock.Right);row.Children.Add(del);
 var check=new CheckBox{IsChecked=data[key],ToolTip=key,Content=new TextBlock{Text=app?Path.GetFileName(key):key,TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=210}};
 check.Click+=(_,_)=>Safe(()=>{data[key]=check.IsChecked==true;Save();});row.Children.Add(check);
 var wrap=new Border{Child=row,CornerRadius=new CornerRadius(15),Margin=new Thickness(0,3,0,3),Padding=new Thickness(14,7,3,7)};wrap.SetResourceReference(BackgroundProperty,"fill");list.Children.Add(wrap);}}
 Refresh();
 void Add(string k){if(data.Keys.Contains(k,StringComparer.OrdinalIgnoreCase))throw new Exception("Уже есть в списке");data.Add(k,true);Save();Refresh();}
 if(app){
 var pick=Btn("＋  Файл .exe",()=>{var d=new OpenFileDialog{Filter="Программы|*.exe"};if(d.ShowDialog()==true)Add(d.FileName);});pick.Margin=new Thickness(0,0,9,0);bar.Children.Add(pick);
 bar.Children.Add(Btn("Из запущенных",()=>{
 var paths=new SortedSet<string>();foreach(var proc in Process.GetProcesses())using(proc)try{paths.Add(proc.MainModule.FileName);}catch{}
 var l=new ListBox{ItemsSource=paths,Background=(Brush)Resources["pane"],Foreground=(Brush)Resources["ink"],BorderThickness=new Thickness(0)};
 var p=new DockPanel{Margin=new Thickness(14)};var f=new Window{Owner=this,Title="Выберите программу",Content=p,Width=680,Height=440,Background=Background,WindowStartupLocation=WindowStartupLocation.CenterOwner};
 var ok=Btn("Добавить",()=>f.DialogResult=true);ok.Style=(Style)FindResource(typeof(Button));ok.Foreground=Foreground;ok.Background=(Brush)Resources["fill"];DockPanel.SetDock(ok,Dock.Bottom);p.Children.Add(ok);p.Children.Add(l);l.MouseDoubleClick+=(_,_)=>f.DialogResult=true;if(f.ShowDialog()==true&&l.SelectedItem is string k)Add(k);}));}
 else{
 var input=new TextBox{Background=Brushes.Transparent,Foreground=Foreground,CaretBrush=Foreground,BorderThickness=new Thickness(0),VerticalContentAlignment=VerticalAlignment.Center,ToolTip="example.com"};input.SetResourceReference(ForegroundProperty,"ink");input.SetResourceReference(TextBox.CaretBrushProperty,"ink");
 void Submit(){Add(Domain(input.Text));input.Clear();}
 var add=Btn("＋  Добавить",Submit);DockPanel.SetDock(add,Dock.Right);bar.Children.Add(add);input.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter)Safe(Submit);};
 var frame=new Border{Child=input,CornerRadius=new CornerRadius(15),Margin=new Thickness(0,0,9,0),Padding=new Thickness(11,0,11,0),BorderThickness=new Thickness(1)};frame.SetResourceReference(BorderBrushProperty,"off");bar.Children.Add(frame);}}
 static string Domain(string str){
 str=str.Trim();
 if(!Uri.TryCreate(str.Contains("://")?str:"https://"+str,UriKind.Absolute,out var u)||u.HostNameType!=UriHostNameType.Dns||!u.Host.Contains('.')||u.UserInfo!=""||u.Scheme is not ("http" or "https"))throw new Exception("Введите домен или ссылку, например example.com");
 return u.IdnHost.TrimEnd('.').ToLowerInvariant();
 }
 void Save(){
 Directory.CreateDirectory(Path.GetDirectoryName(file));
 File.WriteAllText(file+".tmp",JsonSerializer.Serialize(s));File.Move(file+".tmp",file,true);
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
 static async Task<string> ReadReason(StreamReader reader){
 string reason="Причина не указана";
 try{
 while(await reader.ReadLineAsync().ConfigureAwait(false) is string line){
 var l=line.ToLowerInvariant();
 if(!l.Contains("fatal")&&!l.Contains("error")&&!l.Contains("panic"))continue;
 reason=l switch{
 _ when l.Contains("access is denied")||l.Contains("permission denied")=>"Недостаточно прав",
 _ when l.Contains("already exists")||l.Contains("already in use")=>"Конфликт адаптера или порта",
 _ when l.Contains("wintun")||l.Contains("tun interface")=>"Ошибка адаптера TUN",
 _ when l.Contains("timeout")=>"Истекло время ожидания",
 _ when l.Contains("refused")=>"Соединение отклонено",
 _ when l.Contains("handshake")||l.Contains("certificate")=>"Ошибка TLS",
 _ when l.Contains("dns")=>"Ошибка DNS",
 _ when l.Contains("panic")=>"Внутренняя ошибка ядра",
 _=>"Ошибка sing-box"};
 }
 }catch(IOException){}catch(ObjectDisposedException){}
 return reason;
 }
 async Task MonitorCore(Process p,bool test=false){
 try{
 var reason=ReadReason(p.StandardError);
 await p.WaitForExitAsync();
 var detail=await reason;
 if(core!=p)return;
 var code=p.ExitCode;
 Stop();
 status.Text=$"Ядро остановлено ({code})";
 profile.Text=detail;
 if(!test)Log($"Exit {code}: {detail}");
 }catch(Exception e){
 if(core!=p)return;
 Log("Monitor: "+e.GetType().Name);
 Stop();
 status.Text="Ошибка контроля ядра";
 }
 }
 void Stop(){
 var p=core;core=null;
 if(p!=null){
 try{if(!p.HasExited){p.Kill();p.WaitForExit(3000);}}
 catch(InvalidOperationException){}
 catch(System.ComponentModel.Win32Exception){if(!p.HasExited){core=p;status.Text="Не удалось отключить";return;}}
 p.Dispose();}
 engine?.Dispose();engine=null;editor.IsEnabled=true;choose.IsEnabled=true;power.Content="Подключить";status.Text="Отключено";}
 void Connect(){
 if(core!=null){Stop();return;}
 if(!File.Exists(s.Profile))throw new Exception("Сначала выберите JSON-профиль сервера.");
 if(!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))throw new Exception("Для TUN запустите программу от имени администратора.");
 var cfg=s.Config(JsonNode.Parse(File.ReadAllText(s.Profile)).AsObject());
 try{
 engine=new Engine();
 engine.Check(cfg);
 var proc=Process.Start(engine.Info("run"));core=proc;
 choose.IsEnabled=false;editor.IsEnabled=false;power.Content="Отключить";status.Text="Ядро запущено";
 profile.Text=Path.GetFileName(s.Profile);
 Log("Start 0.3.1: "+(s.Full?"full":"split"));
 _=MonitorCore(proc);
 if(core!=proc)return;
 proc.StandardInput.Write(cfg);proc.StandardInput.Close();}
 catch(Exception e){Log("Start failed: "+e.GetType().Name);Stop();throw;}
 }
}
