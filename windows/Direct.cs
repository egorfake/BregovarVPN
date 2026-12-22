using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;

internal sealed record Plan(string Json,string Hosts){
    public string Prepare(){
        if(Hosts.Length==0)return Json;
        var hosts=Hosts.Split('\n');
        using var limit=new CancellationTokenSource(TimeSpan.FromSeconds(4));
        try{
            var requests=hosts.Select(h=>Dns.GetHostAddressesAsync(h,limit.Token)).ToArray();
            var answers=Task.WhenAll(requests).WaitAsync(limit.Token).GetAwaiter().GetResult();
            if(answers.Any(a=>a.Length==0))throw new SocketException();
            return Exclude(answers.SelectMany(a=>a));
        }catch(Exception e) when(e is SocketException or OperationCanceledException or ArgumentException){
            throw new Exception("Не удалось получить IP для обхода TUN. Проверьте домены в списке «Напрямую» или отключите обход.");
        }
    }
    public string Exclude(IEnumerable<IPAddress> addresses){
        var config=JsonNode.Parse(Json);
        var routes=addresses.Distinct().Select(ip=>ip.ToString()+(ip.AddressFamily==AddressFamily.InterNetwork?"/32":"/128")).ToArray();
        config["inbounds"][0]["route_exclude_address"]=JsonSerializer.SerializeToNode(routes);
        return config.ToJsonString();
    }
}

public partial class Client {
    void DirectDialog(){
        var body=new StackPanel();
        var f=Dialog(this,"Напрямую",body);
        body.Children.Add(new TextBlock{Text="Домены и поддомены имеют приоритет над программами и полным VPN. Список хранится открыто. После изменений нажмите «Применить» в основном окне.",TextWrapping=TextWrapping.Wrap});
        var bar=new DockPanel{Margin=new Thickness(0,12,0,10)};
        var add=new Button{Content="Добавить"};
        DockPanel.SetDock(add,Dock.Right);
        bar.Children.Add(add);
        var input=new TextBox{ToolTip="Домен или ссылка",VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,8,0),Padding=new Thickness(6)};
        bar.Children.Add(input);body.Children.Add(bar);
        var list=new StackPanel();
        body.Children.Add(new ScrollViewer{Content=list,Height=245,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        void Change(Action edit){
            var before=new Dictionary<string,bool>(s.DirectSites);
            var bypass=new HashSet<string>(s.OutsideTun);
            var old4=new HashSet<string>(s.DirectIPv4);
            try{edit();Save();}
            catch{s.DirectSites=before;s.OutsideTun=bypass;s.DirectIPv4=old4;throw;}
            finally{Refresh();}
        }
        void Refresh(){
            list.Children.Clear();
            if(s.DirectSites.Count==0)list.Children.Add(new TextBlock{Text="Введите домен, например 4pda.to",Margin=new Thickness(0,20,0,0)});
            foreach(var host in s.DirectSites.Keys){
                var row=new DockPanel{Margin=new Thickness(0,8,0,4)};
                var remove=new Button{Content="Удалить",Padding=new Thickness(9,4,9,4)};
                DockPanel.SetDock(remove,Dock.Right);
                remove.Click+=(_,_)=>Safe(()=>Change(()=>{s.DirectSites.Remove(host);s.OutsideTun.Remove(host);s.DirectIPv4.Remove(host);}));
                row.Children.Add(remove);
                var on=new CheckBox{IsChecked=s.DirectSites[host],Content=new TextBlock{Text=host,Width=235,TextTrimming=TextTrimming.CharacterEllipsis,ToolTip=host}};
                on.Click+=(_,_)=>Safe(()=>Change(()=>s.DirectSites[host]=on.IsChecked==true));
                row.Children.Add(on);list.Children.Add(row);
                var only4=new CheckBox{Content="Только IPv4",IsChecked=s.DirectIPv4.Contains(host),IsEnabled=s.DirectSites[host],Margin=new Thickness(16,3,0,6),
                    ToolTip="Для точного имени, когда ядро распознало домен. Отключает обход TUN по IP."};
                only4.Click+=(_,_)=>Safe(()=>Change(()=>{
                    if(only4.IsChecked==true){s.OutsideTun.Remove(host);s.DirectIPv4.Add(host);}
                    else s.DirectIPv4.Remove(host);
                }));
                list.Children.Add(only4);
                var bypass=new CheckBox{Content="Обход TUN по IP",IsChecked=s.OutsideTun.Contains(host),IsEnabled=s.DirectSites[host],Margin=new Thickness(16,3,0,12)};
                bypass.Click+=(_,_)=>Safe(()=>{
                    bool enable=bypass.IsChecked==true;
                    if(enable && MessageBox.Show(f,"При подключении Windows получит IP этого точного имени через DNS. Все приложения, включая выбранные для VPN, и другие сайты на этих IP пойдут напрямую даже в полном режиме. При смене IP переподключитесь. Включить?", "Обход TUN",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes){
                        bypass.IsChecked=false;return;
                    }
                    Change(()=>{if(enable){s.DirectIPv4.Remove(host);s.OutsideTun.Add(host);}else s.OutsideTun.Remove(host);});
                });
                list.Children.Add(bypass);
            }
        }
        add.Click+=(_,_)=>Safe(()=>{
            var key=Domain(input.Text);
            if(s.DirectSites.ContainsKey(key))throw new Exception("Домен уже добавлен.");
            Change(()=>s.DirectSites.Add(key,true));input.Clear();
        });
        input.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter){e.Handled=true;add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}};
        Refresh();f.ShowDialog();
    }
}
