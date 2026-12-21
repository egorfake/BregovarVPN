using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Diagnostics;
using System.Security.Principal;
using Microsoft.Win32;
using Forms=System.Windows.Forms;

partial class Settings {
    public bool CloseToTray {get;set;}
    public bool AutoConnect {get;set;}
    public byte[] Vault {get;set;}
    public byte[] Salt {get;set;}
    public byte[] Verifier {get;set;}
    [JsonIgnore] public Dictionary<string,bool> PrivateSites {get;private set;}=new();
    public void ReadVault(){
        if(Vault==null)return;
        var bytes=ProtectedData.Unprotect(Vault,null,DataProtectionScope.CurrentUser);
        try{PrivateSites=JsonSerializer.Deserialize<Dictionary<string,bool>>(bytes)??throw new InvalidDataException();}
        finally{CryptographicOperations.ZeroMemory(bytes);}
    }
    public void Seal(){
        if(PrivateSites.Count==0){Vault=null;return;}
        var bytes=JsonSerializer.SerializeToUtf8Bytes(PrivateSites);
        try{Vault=ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser);}
        finally{CryptographicOperations.ZeroMemory(bytes);}
    }
    static byte[] Derive(string p,byte[] salt)=>Rfc2898DeriveBytes.Pbkdf2(p,salt,600000,HashAlgorithmName.SHA256,32);
    public bool Verify(string p)=>Verifier!=null&&CryptographicOperations.FixedTimeEquals(Verifier,Derive(p,Salt));
    public void SetPassword(string p){
        Salt=RandomNumberGenerator.GetBytes(16);
        Verifier=Derive(p,Salt);
    }
}

public partial class Client {
    const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
    static string Command=>"\""+Environment.ProcessPath+"\" --startup";
    static bool IsRegistered(){
        using var key=Registry.CurrentUser.OpenSubKey(RunKey);
        return string.Equals(key?.GetValue("BregovarVPN") as string,Command,StringComparison.OrdinalIgnoreCase);
    }
    static void Register(bool on){
        using var key=Registry.CurrentUser.CreateSubKey(RunKey);
        if(on){
            if(Command.Length>260)throw new Exception("Переместите EXE в папку с более коротким путём.");
            key.SetValue("BregovarVPN",Command);
        }else key.DeleteValue("BregovarVPN",false);
    }
    Forms.NotifyIcon tray;
    bool exiting;
    void RestoreWindow(){
        Show();WindowState=WindowState.Normal;Activate();
    }
    void InitTray(){
        var menu=new Forms.ContextMenuStrip();
        menu.Items.Add("Открыть",null,(_,_)=>RestoreWindow());
        var toggle=menu.Items.Add("Подключить",null,(_,_)=>Safe(Connect));
        menu.Opening+=(_,_)=>toggle.Text=pendingRetry?"Отменить повтор":core==null?"Подключить":"Отключить";
        menu.Items.Add("Выход",null,(_,_)=>{exiting=true;Close();});
        using var stream=Application.GetResourceStream(new Uri("Bregovar.ico",UriKind.Relative)).Stream;
        tray=new Forms.NotifyIcon{Icon=new System.Drawing.Icon(stream,32,32),Text="BregovarVPN",ContextMenuStrip=menu,Visible=true};
        tray.DoubleClick+=(_,_)=>RestoreWindow();
        Application.Current.SessionEnding+=(_,_)=>exiting=true;
        Closing+=(_,e)=>{
            if(s.CloseToTray&&!exiting){e.Cancel=true;Hide();return;}
            Stop();
            tray.Visible=false;tray.Icon.Dispose();tray.Dispose();menu.Dispose();
        };
    }
    bool StartNormally(string[] args){
        if(!s.AutoConnect)return true;
        if(!File.Exists(s.Profile)){
            profile.Text="Автоподключение: выберите профиль";
            return true;
        }
        if(!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator)){
            if(args.Contains("--elevated"))return true;
            try{
                var next=Process.Start(new ProcessStartInfo(Environment.ProcessPath,"--elevated"){UseShellExecute=true,Verb="runas"});
                return next==null;
            }catch(System.ComponentModel.Win32Exception){profile.Text="Автоподключение отменено. Для VPN нужны права администратора.";return true;}
        }
        Loaded+=(_,_)=>Safe(Connect);
        return true;
    }
    Window Dialog(Window owner,string title,StackPanel body){
        var f=new Window{Owner=owner,Title=title,Icon=Icon,WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Width=490,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,Background=Background,
            Foreground=Foreground,FontSize=14,Content=body,ShowInTaskbar=false};
        body.Margin=new Thickness(25);
        foreach(var k in new[]{"fill","ink","pane","sub","bg","off"})f.Resources[k]=Resources[k];
        foreach(var t in new[]{typeof(Button),typeof(CheckBox)})f.Resources[t]=FindResource(t);
        body.Children.Add(new TextBlock{Text=title,FontSize=21,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,15)});
        return f;
    }
    static TextBlock Info(string value)=>new TextBlock{Text=value,TextWrapping=TextWrapping.Wrap,Opacity=.85,Margin=new Thickness(0,6,0,14)};
    bool Password(Window owner,bool change=false){
        var create=s.Verifier==null;
        var panel=new StackPanel();
        var f=Dialog(owner,create?"Задайте пароль":change?"Смена пароля":"Скрытые сайты",panel);
        PasswordBox Field(string title){
            panel.Children.Add(Info(title));
            var field=new PasswordBox{Padding=new Thickness(8),FontSize=16,MaxLength=128};
            panel.Children.Add(field);return field;
        }
        var old=create?null:Field(change?"Текущий пароль":"Введите пароль для просмотра");
        var first=create||change?Field("Новый пароль · от 8 символов"):null;
        var second=first==null?null:Field("Повторите пароль");
        var error=Info("");panel.Children.Add(error);
        var ok=new Button{Content=first==null?"Показать":"Сохранить",IsDefault=true};
        panel.Children.Add(ok);
        ok.Click+=(_,_)=>Safe(()=>{
            if(old!=null&&!s.Verify(old.Password)){error.Text="Неверный пароль";old.Clear();old.Focus();return;}
            if(first!=null){
                if(first.Password.Trim().Length<8||first.Password!=second.Password){error.Text="Проверьте длину и совпадение паролей.";return;}
                var salt=s.Salt;var hash=s.Verifier;
                try{s.SetPassword(first.Password);Save();}catch{s.Salt=salt;s.Verifier=hash;throw;}
            }
            f.DialogResult=true;
        });
        f.Loaded+=(_,_)=>(old??first).Focus();
        return f.ShowDialog()==true;
    }
    void Preferences(){
        var panel=new StackPanel();
        var f=Dialog(this,"Настройки",panel);
        void Switch(string title,bool initial,Action<bool> action){
            var box=new CheckBox{Content=title,IsChecked=initial,Margin=new Thickness(0,9,0,9)};
            box.Click+=(_,_)=>Safe(()=>{
                bool value=box.IsChecked==true;
                try{action(value);}catch{box.IsChecked=!value;throw;}
            });
            panel.Children.Add(box);
        }
        Switch("При закрытии сворачивать в трей",s.CloseToTray,v=>{s.CloseToTray=v;Save();});
        Switch("Запускать при входе в Windows",IsRegistered(),Register);
        Switch("Подключаться при запуске",s.AutoConnect,v=>{
            if(v&&!File.Exists(s.Profile))throw new Exception("Сначала выберите профиль Windows.");
            s.AutoConnect=v;Save();
        });
        panel.Children.Add(Info("Windows может запросить права администратора. После перемещения EXE включите автозагрузку заново. Полный выход — через меню значка в трее."));
        var btn=new Button{Content=s.Verifier==null?"Задать пароль для сайтов":"Сменить пароль для сайтов"};
        btn.Click+=(_,_)=>Safe(()=>{if(Password(f,true))btn.Content="Сменить пароль для сайтов";});
        panel.Children.Add(btn);
        panel.Children.Add(Info("Пароль защищает просмотр в приложении. Скрытые домены хранятся с защитой учётной записи Windows и участвуют в маршрутизации без ввода пароля."));
        var done=new Button{Content="Готово",IsCancel=true};
        panel.Children.Add(done);f.ShowDialog();
    }
    void InspectSite(string key,Action refresh){
        if(!Password(this))return;
        var panel=new StackPanel();var f=Dialog(this,"Скрытый сайт",panel);
        panel.Children.Add(new TextBlock{Text=key,TextWrapping=TextWrapping.Wrap,FontSize=18});
        var enabled=new CheckBox{Content="Через VPN",IsChecked=s.PrivateSites[key],Margin=new Thickness(0,18,0,18)};
        panel.Children.Add(enabled);
        void Act(string label,Action action){
            var b=new Button{Content=label,Margin=new Thickness(0,5,0,0)};
            b.Click+=(_,_)=>Safe(()=>{EditSites(action);f.Close();refresh();});
            panel.Children.Add(b);
        }
        Act("Сохранить и скрыть",()=>s.PrivateSites[key]=enabled.IsChecked==true);
        Act("Снять скрытие",()=>{s.Sites[key]=enabled.IsChecked==true;s.PrivateSites.Remove(key);});
        Act("Удалить из списка",()=>s.PrivateSites.Remove(key));
        var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(30)};
        timer.Tick+=(_,_)=>f.Close();f.Closed+=(_,_)=>timer.Stop();f.Deactivated+=(_,_)=>{if(f.IsVisible)f.Hide();};
        timer.Start();f.ShowDialog();
    }
}