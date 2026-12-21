using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Runtime.InteropServices;
using System.Diagnostics;

public partial class Client {
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
    static extern uint ExtractIconEx(string file,int index,out IntPtr large,IntPtr small,uint count);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct ShellInfo {
        public IntPtr Icon;
        public int Index;
        public uint Attributes;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)] public string Type;
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
    static extern IntPtr SHGetFileInfo(string path,uint attrs,out ShellInfo info,uint size,uint flags);
    static readonly Dictionary<string,ImageSource> cache=new(StringComparer.OrdinalIgnoreCase);
    static ImageSource AppIcon(string path){
        if(cache.TryGetValue(path,out var value))return value;
        IntPtr handle=IntPtr.Zero;
        try{
            if(!Path.IsPathFullyQualified(path)||path.StartsWith(@"\\")||
                new DriveInfo(Path.GetPathRoot(path)).DriveType!=DriveType.Fixed)return null;
            if(ExtractIconEx(path,0,out handle,IntPtr.Zero,1)==0||handle==IntPtr.Zero){
                if(SHGetFileInfo(path,0,out var info,(uint)Marshal.SizeOf<ShellInfo>(),0x100)==IntPtr.Zero)return null;
                handle=info.Icon;
            }
            var bitmap=Imaging.CreateBitmapSourceFromHIcon(handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
            bitmap.Freeze();
            return cache[path]=bitmap;
        }catch{return null;}finally{if(handle!=IntPtr.Zero)DestroyIcon(handle);}
    }
    static FrameworkElement Badge(string path,int size){
        var icon=AppIcon(path);
        FrameworkElement element=icon==null
            ?new TextBlock{Text="▣",FontSize=size*.8,VerticalAlignment=VerticalAlignment.Center}
            :new Image{Source=icon,Height=size,Width=size};
        element.Margin=new Thickness(0,0,10,0);
        return element;
    }
    static FrameworkElement LabelFor(string key,bool app){
        var panel=new DockPanel();
        if(app)panel.Children.Add(Badge(key,22));
        panel.Children.Add(new TextBlock{Text=app?Path.GetFileName(key):key,MaxWidth=app?176:210,
            VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis});
        return panel;
    }
    record Entry(string File,string Name,int Count);
    static Entry[] Snapshot(){
        var paths=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        foreach(var p in Process.GetProcesses())using(p)try{
            var path=p.MainModule?.FileName;
            if(path!=null&&path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)&&!path.StartsWith(@"\\"))
                paths[path]=paths.GetValueOrDefault(path)+1;
        }catch{}
        return paths.Select(k=>{
            string title=null;
            try{title=FileVersionInfo.GetVersionInfo(k.Key).FileDescription;}catch{}
            return new Entry(k.Key,string.IsNullOrWhiteSpace(title)?Path.GetFileName(k.Key):title,k.Value);
        }).ToArray();
    }
    static IEnumerable<Entry> Filter(Entry[] items,string query,int sort){
        var q=query.Trim();
        var rows=items.Where(x=>x.Name.Contains(q,StringComparison.CurrentCultureIgnoreCase)
            ||x.File.Contains(q,StringComparison.OrdinalIgnoreCase));
        var cmp=StringComparer.CurrentCultureIgnoreCase;
        return sort switch{
            1=>rows.OrderByDescending(x=>x.Name,cmp),
            2=>rows.OrderBy(x=>Path.GetFileName(x.File),cmp),
            3=>rows.OrderByDescending(x=>x.Count).ThenBy(x=>x.Name,cmp),
            _=>rows.OrderBy(x=>x.Name,cmp)};
    }
    void Pick(Action<string> add){
        var panel=new DockPanel{Margin=new Thickness(22)};
        var f=new Window{Owner=this,Title="Запущенные программы",Icon=Icon,Content=panel,
            Width=730,Height=560,MinWidth=550,MinHeight=370,Background=Background,Foreground=Foreground,
            FontSize=14,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        foreach(var k in new[]{"fill","ink","pane","sub","bg"})f.Resources[k]=Resources[k];
        var bar=new DockPanel{Margin=new Thickness(0,0,0,15)};
        DockPanel.SetDock(bar,Dock.Top);panel.Children.Add(bar);
        var order=new ComboBox{ItemsSource=new[]{"Название А–Я","Название Я–А","Имя файла","Число процессов"},
            SelectedIndex=0,Width=180,Padding=new Thickness(10,8,10,8),Margin=new Thickness(12,0,0,0)};
        DockPanel.SetDock(order,Dock.Right);bar.Children.Add(order);
        var search=new TextBox{Background=Brushes.Transparent,Foreground=Foreground,CaretBrush=Foreground,
            BorderThickness=new Thickness(0),VerticalContentAlignment=VerticalAlignment.Center};
        var wrapper=new Grid();
        var placeholder=new TextBlock{Text="Поиск по названию, .exe или пути",Foreground=(Brush)Resources["sub"],
            VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false};
        wrapper.Children.Add(search);wrapper.Children.Add(placeholder);
        bar.Children.Add(new Border{Background=(Brush)Resources["fill"],CornerRadius=new CornerRadius(14),
            Padding=new Thickness(14,8,14,8),Child=wrapper});
        var footer=new DockPanel{Margin=new Thickness(0,15,0,0)};
        DockPanel.SetDock(footer,Dock.Bottom);panel.Children.Add(footer);
        var ok=new Button{Content="Добавить",IsEnabled=false,IsDefault=true,Style=(Style)FindResource(typeof(Button)),
            Background=Brushes.SlateBlue,Foreground=Brushes.White};
        DockPanel.SetDock(ok,Dock.Right);footer.Children.Add(ok);
        var count=new TextBlock{Text="Загрузка…",VerticalAlignment=VerticalAlignment.Center};footer.Children.Add(count);
        var list=new ListBox{Background=(Brush)Resources["pane"],Foreground=Foreground,BorderThickness=new Thickness(0)};
        ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);panel.Children.Add(list);
        Entry[] entries=[];
        void Refresh(){
            list.Items.Clear();
            foreach(var e in Filter(entries,search.Text,order.SelectedIndex)){
                bool exists=s.Apps.Keys.Contains(e.File,StringComparer.OrdinalIgnoreCase);
                var tile=new DockPanel{Margin=new Thickness(8,5,8,5)};
                tile.Children.Add(Badge(e.File,32));
                var label=new StackPanel();
                label.Children.Add(new TextBlock{Text=e.Name+(e.Count>1?"  ×"+e.Count:"")+(exists?"  ·  Уже добавлено":""),FontWeight=FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis});
                label.Children.Add(new TextBlock{Text=e.File,FontSize=12,Opacity=.78,TextTrimming=TextTrimming.CharacterEllipsis});
                tile.Children.Add(label);
                list.Items.Add(new ListBoxItem{Content=tile,Tag=e.File,ToolTip=e.File,IsEnabled=!exists,
                    HorizontalContentAlignment=HorizontalAlignment.Stretch,Foreground=Foreground});
            }
            count.Text=list.Items.Count==0?"Совпадений нет":$"Найдено {list.Items.Count} из {entries.Length}";
            placeholder.Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Hidden;
        }
        search.TextChanged+=(_,_)=>Refresh();order.SelectionChanged+=(_,_)=>Refresh();
        list.SelectionChanged+=(_,_)=>ok.IsEnabled=list.SelectedItem is ListBoxItem {IsEnabled:true};
        ok.Click+=(_,_)=>f.DialogResult=true;
        list.MouseDoubleClick+=(_,e)=>{if(ok.IsEnabled&&ItemsControl.ContainerFromElement(list,e.OriginalSource as DependencyObject)==list.SelectedItem)f.DialogResult=true;};
        f.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Escape)f.Close();};
        f.Loaded+=async (_,_)=>{
            search.Focus();
            try{entries=await Task.Run(Snapshot);if(f.IsVisible)Refresh();}
            catch{count.Text="Не удалось загрузить список. Выберите файл .exe.";}
        };
        if(f.ShowDialog()==true&&list.SelectedItem is ListBoxItem item)add((string)item.Tag);
    }
}