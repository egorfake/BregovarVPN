using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

public partial class Client {
    sealed class Traffic {
        readonly Dictionary<string,string> paths=new();
        readonly Dictionary<string,(int count,DateTime last)> totals=new(StringComparer.OrdinalIgnoreCase);
        static readonly Regex pattern=new(@"\[(\d+) [^\]]+\] (?:router: found process path: (.+)|outbound/vless\[vpn\]: outbound .+)",RegexOptions.Compiled);
        public void Observe(string line){
            if(!line.Contains("found process path:")&&!line.Contains("outbound/vless[vpn]"))return;
            var match=pattern.Match(line);
            if(!match.Success)return;
            var id=match.Groups[1].Value;
            if(match.Groups[2].Success){
                if(paths.Count>=8192)paths.Clear();
                paths[id]=match.Groups[2].Value;
            }else if(paths.Remove(id,out var path)){
                lock(totals){
                    if(totals.Count>=1024&&!totals.ContainsKey(path))return;
                    totals[path]=(totals.GetValueOrDefault(path).count+1,DateTime.Now);
                }
            }
        }
        public string[] Rows(){
            lock(totals)return totals.OrderByDescending(x=>x.Value.last).Select(x=>
                $"{x.Value.last:HH:mm:ss}   {Path.GetFileName(x.Key)}   ×{x.Value.count}\n{x.Key}").ToArray();
        }
    }
    Traffic recent=new();
    void Activity(){
        var body=new StackPanel();
        var f=Dialog(this,"Активность VPN",body);
        body.Children.Add(new TextBlock{Text="Попытки подключения через VPN с известным процессом за последний запуск. Это не подтверждение передачи данных.",TextWrapping=TextWrapping.Wrap});
        var list=new StackPanel();
        body.Children.Add(new ScrollViewer{Content=list,Height=275,Margin=new Thickness(0,12,0,0)});
        void Update(){
            var rows=recent.Rows();
            list.Children.Clear();
            if(rows.Length==0)rows=["Пока нет записей"];
            foreach(var row in rows)list.Children.Add(new TextBlock{Text=row,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,5,0,8)});
        }
        var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
        timer.Tick+=(_,_)=>Update();
        Update();timer.Start();
        try{f.ShowDialog();}finally{timer.Stop();}
    }

    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct ProcEntry {
        public uint size,usage,pid;
        public UIntPtr heap;
        public uint module,threads,parent;
        public int priority;
        public uint flags;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)]public string name;
    }
    [DllImport("kernel32.dll")]static extern IntPtr CreateToolhelp32Snapshot(uint flags,uint id);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool Process32FirstW(IntPtr handle,ref ProcEntry entry);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool Process32NextW(IntPtr handle,ref ProcEntry entry);
    [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr handle);
    record Proc(uint id,uint parent,string path,DateTime start);
    static List<Proc> Processes(){
        var result=new List<Proc>();
        var h=CreateToolhelp32Snapshot(2,0);
        if(h==new IntPtr(-1))throw new Exception("Список процессов недоступен.");
        try{
            var entry=new ProcEntry{size=(uint)Marshal.SizeOf<ProcEntry>()};
            if(Process32FirstW(h,ref entry))do{
                try{
                    using var p=Process.GetProcessById((int)entry.pid);
                    var path=p.MainModule?.FileName;
                    if(path!=null&&Path.IsPathFullyQualified(path)&&!path.StartsWith(@"\\")&&path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))
                        result.Add(new(entry.pid,entry.parent,path,p.StartTime));
                }catch(Exception ex) when(ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException){}
            }while(Process32NextW(h,ref entry));
        }finally{CloseHandle(h);}
        return result;
    }
    static IEnumerable<Proc> Children(List<Proc> all,Proc root){
        var byParent=all.ToLookup(p=>p.parent);
        var seen=new HashSet<uint>{root.id};
        var queue=new Queue<Proc>();
        queue.Enqueue(root);
        while(queue.TryDequeue(out var parent))
            foreach(var child in byParent[parent.id])
                if(child.start>=parent.start&&seen.Add(child.id)){
                    queue.Enqueue(child);
                    yield return child;
                }
    }
    void Family(string path,Action refresh){
        var all=Processes();
        var eq=StringComparer.OrdinalIgnoreCase;
        var roots=all.Where(p=>eq.Equals(path,p.path)).OrderBy(p=>p.start).ToArray();
        if(roots.Length==0)throw new Exception("Сначала запустите программу.");
        var body=new StackPanel();
        var f=Dialog(this,"Дочерние программы",body);
        var combo=new ComboBox{ItemsSource=roots.Select(p=>$"{Path.GetFileName(path)}   PID {p.id}   с {p.start:HH:mm:ss}").ToArray()};
        body.Children.Add(combo);
        body.Children.Add(new TextBlock{Text="Снимок на момент открытия. Выберите пути. VPN затронет все экземпляры каждого выбранного файла, включая запущенные другими программами. Новые пути добавляйте вручную.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,8)});
        var list=new StackPanel();
        body.Children.Add(new ScrollViewer{Content=list,Height=218});
        var add=new Button{Content="Добавить выбранные",Margin=new Thickness(0,10,0,0)};
        body.Children.Add(add);
        var choices=new List<CheckBox>();
        combo.SelectionChanged+=(_,_)=>{
            list.Children.Clear();choices.Clear();
            if(combo.SelectedIndex<0)return;
            foreach(var file in Children(all,roots[combo.SelectedIndex]).Select(p=>p.path).Distinct(eq).Where(k=>!s.Apps.Keys.Contains(k,eq))){
                var box=new CheckBox{Tag=file,Content=new TextBlock{Text=file,TextWrapping=TextWrapping.Wrap,Width=340},Margin=new Thickness(0,7,0,7)};
                list.Children.Add(box);choices.Add(box);
            }
            if(choices.Count==0)list.Children.Add(new TextBlock{Text="Новых доступных путей нет."});
        };
        combo.SelectedIndex=0;
        add.Click+=(_,_)=>Safe(()=>{
            foreach(var box in choices.Where(b=>b.IsChecked==true))s.Apps.TryAdd((string)box.Tag,true);
            Save();refresh();f.Close();
        });
        f.ShowDialog();
    }
    void AppRows(StackPanel list,Action refresh){
        foreach(var group in s.Apps.Keys.GroupBy(k=>Path.GetFileName(k),StringComparer.OrdinalIgnoreCase)){
            var stack=new StackPanel();
            var header=new DockPanel();
            var details=new StackPanel{Visibility=Visibility.Collapsed};
            Button Right(string text,Action act){
                var b=new Button{Content=text,Padding=new Thickness(8,4,8,4),Margin=new Thickness(4,0,0,0)};
                b.Click+=(_,_)=>Safe(act);
                DockPanel.SetDock(b,Dock.Right);header.Children.Add(b);return b;
            }
            var paths=group.ToArray();
            var toggle=Right(paths.Length>1?$"×{paths.Length} ▾":"⋯",()=>details.Visibility=details.IsVisible?Visibility.Collapsed:Visibility.Visible);
            toggle.ToolTip="Пути, дочерние процессы и удаление";
            var check=new CheckBox{Content=LabelFor(paths[0],true),IsChecked=paths.All(k=>s.Apps[k]),ToolTip="Все пути группы"};
            check.Click+=(_,_)=>Safe(()=>{foreach(var key in paths)s.Apps[key]=check.IsChecked==true;Save();refresh();});
            header.Children.Add(check);
            stack.Children.Add(header);stack.Children.Add(details);
            foreach(var key in paths){
                var box=new CheckBox{Content=new TextBlock{Text=key,TextWrapping=TextWrapping.Wrap,MaxWidth=260,FontSize=12},IsChecked=s.Apps[key],Margin=new Thickness(0,10,0,6)};
                box.Click+=(_,_)=>Safe(()=>{s.Apps[key]=box.IsChecked==true;check.IsChecked=paths.All(k=>s.Apps[k]);Save();});
                details.Children.Add(box);
                var actions=new StackPanel{Orientation=Orientation.Horizontal};
                var family=new Button{Content="Дочерние",Padding=new Thickness(10,4,10,4)};
                family.Click+=(_,_)=>Safe(()=>Family(key,refresh));
                var del=new Button{Content="Удалить",Padding=family.Padding,Margin=new Thickness(6,0,0,0)};
                del.Click+=(_,_)=>Safe(()=>{s.Apps.Remove(key);Save();refresh();});
                actions.Children.Add(family);actions.Children.Add(del);details.Children.Add(actions);
            }
            var wrap=new Border{Child=stack,CornerRadius=new CornerRadius(15),Margin=new Thickness(0,3,0,3),Padding=new Thickness(12,8,9,8)};
            wrap.SetResourceReference(BackgroundProperty,"fill");list.Children.Add(wrap);
        }
    }
}