using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Reflection;
using System.IO;
using System.Windows.Markup;
using System.Windows.Media.Imaging;

partial class App {
    Window main;
    List<Chat> list=new List<Chat>();
    bool demo;
    CancellationTokenSource cancel;
    string result="";
    IntPtr handle;
    const string helpText=@"1    在电脑微信左侧的聊天列表里，双击一个群聊，让它变成独立窗口。对其他目标群重复这一步，窗口保持打开。

2    回到助手点「刷新列表」。可按名称搜索，点「查看」切到原窗口确认身份。列表可能包含私聊或其他微信窗口，只勾选确认过的群聊。同名窗口需先关掉多余的一个。

3    确认每个群的输入框为空，没有草稿、引用或待发附件。输入文字，按微信设置选 Enter 或 Ctrl + Enter。预览名单与全文后再确认。第一次建议只选一个测试群。

4    发送期间不要操作电脑。按 F8 可停止后续操作，已经发出的消息不会撤回。请在微信核实结果，不要直接重复发送。

只支持独立窗口的纯文字消息。微信版本、窗口布局、输入法和权限可能影响操作。助手按窗口名称选择目标，无法自动判断是否为群聊。发送临时使用系统剪贴板，会尝试恢复常用格式，重要内容请先保存。助手不保存消息或聊天名单到文件。请仅向同意接收消息的群发送。";
    T N<T>(string id) where T:class{return (T)main.FindName(id);}
    Button B(string id){return N<Button>(id);}
    TextBox X(string id){return N<TextBox>(id);}
    TextBlock L(string id){return N<TextBlock>(id);}
    static SolidColorBrush ColorOf(string hex){return (SolidColorBrush)new BrushConverter().ConvertFromString(hex);}
    static Visibility Vis(bool b){return b?Visibility.Visible:Visibility.Collapsed;}
    static int LengthOf(string s){return new System.Globalization.StringInfo(s.Replace("\r\n","\n")).LengthInTextElements;}
    bool pendingOnly;

    void BatchSummary(string message){

        L("batch").Text=message;
        L("batch").ToolTip=message;
        N<Border>("batchBox").Visibility=Vis(message.Length>0);
    }
    bool SkipUnclear {get{return Live&&N<CheckBox>("skipUnclear").IsChecked==true;}}
    bool Match(Chat c){return (!Live||!pendingOnly||c.Pending!=null)&&c.Title.IndexOf(X("search").Text.Trim(),StringComparison.CurrentCultureIgnoreCase)>=0;}
    void Status(string s){L("status").Text=s;L("status").ToolTip=s;}
    System.Drawing.Bitmap photo;
    void SetPhoto(System.Drawing.Bitmap value){
        foreach(var old in pictures)old.Dispose();pictures.Clear();if(value!=null)pictures.Add(value);
        photo=value;
        B("photo").Content=photo==null?"添加图片":"移除图片";
        B("photo").ToolTip=photo==null?(object)"支持 PNG、JPG、BMP，也可粘贴截图":new Image{Width=230,Height=160,Source=DirectoryReader.Snapshot(photo,new System.Drawing.Rectangle(0,0,photo.Width,photo.Height))};
        Update();
    }
    void Update(){
        B("studio").Visibility=Vis(Live||demo);B("photo").Content=photo==null?"添加图片":"移除全部图 ("+pictures.Count+")";B("photo").Visibility=Vis(Live||demo);
        if(!Live&&!demo&&photo!=null){SetPhoto(null);return;}
        L("hint").Text=photo!=null?"已选图片，工作台可编辑顺序。逐张发送图片，最后发文字":"在这里输入消息内容，支持多行文字";
        int n=list.Count(c=>c.Selected);
        var text=X("body").Text;
        L("hint").Visibility=Vis(text.Length==0);
        L("length").Text=LengthOf(text)+" 字";
        L("count").Text=(demo?"模拟体验    ·    ":"")+"已选 "+n+(Picking||Live||demo?" 个群":" 个窗口");
        int hidden=list.Count(c=>c.Selected&&!Match(c));
        B("preview").IsEnabled=n>0&&(photo!=null||!string.IsNullOrWhiteSpace(text))&&text.IndexOf('\0')<0;
        bool hasText=!string.IsNullOrWhiteSpace(text)&&text.IndexOf('\0')<0;
        B("quick").Visibility=Vis(Picking&&cancel==null);
        B("quick").IsEnabled=hasText;
        B("preview").Visibility=Vis(cancel==null&&(!Picking||n>0));
        if(Live&&list.Any(c=>c.Selected&&c.Pending!=null)){
            Status("已选择上次跳过的群，发送时会自动重试。");
            return;
        }
        if(Live&&list.Count==0){
            Status("点击群聊列表右上方的「读取微信群聊」。");
            return;
        }
        if(Picking&&n==0){
            L("count").Text="微信逐群发送";
            Status(hasText?"点击后会复制消息并调出微信主窗口。":"先写消息，无需新建分组。");
            return;
        }
        Status(hidden>0?"有 "+hidden+" 个已选项未显示，发送范围包含隐藏的已选项。":
            demo?"仅使用示例群，不会操作微信。":n==0?"请先选择要发送的群聊。":!B("preview").IsEnabled?"请填写消息内容。":Picking?"打开清单后，在微信中多选转发。":"确认后逐个发送，按 F8 可停止。");
    }
    async Task LoadDirectory(){
        if(cancel!=null||!Live)return;
        cancel=new CancellationTokenSource();
        var t=cancel.Token;
        bool hot=false;
        Busy(true);
        B("stop").Content="停止读取  F8";
        L("count").Text="正在读取微信通讯录";
        Status("列表仅在本次使用时保留。请等待识别完成。");
        try{
            var h=MainChat.Find();
            hot=Desktop.RegisterHotKey(handle,1708,0x4000,119);
            if(!hot)throw new Exception("F8 被占用，请先关闭占用 F8 的程序。");
            var scanner=new DirectoryReader(h,t,false);
            IProgress<int> progress=new Progress<int>(n=>{if(cancel!=null&&!t.IsCancellationRequested)L("count").Text="正在读取 · "+n+" 个群聊";});
            var rows=await Task.Run(()=>scanner.Load(n=>progress.Report(n)),t);
            t.ThrowIfCancellationRequested();
            pendingOnly=false;
            list=rows.Select(r=>new Chat{Handle=h,Group=r,Title=r.Name,Selected=!r.Duplicate,Duplicate=r.Duplicate}).ToList();
            X("search").Clear();
            Render();
            int count=rows.Count(r=>!r.Duplicate);
            Status("读取 "+rows.Count+" 个，可选 "+count+" 个。重名、截断或未识别的群已禁选。");
        }catch(OperationCanceledException){Update();Status("已停止读取。");}
        catch(Exception e){Update();Status(e.Message);}
        finally{
            if(hot)Desktop.UnregisterHotKey(handle,1708);
            cancel.Dispose();cancel=null;Busy(false);B("stop").Content="停止发送  F8";
        }
    }
    void Reload(){
        if(Live){X("search").Clear();Render();return;}
        if(Picking){
            B("edit").IsEnabled=Active!=null;
            try{list=(Active==null?new string[0]:LocalGroups.Read(Active)).Select(s=>new Chat{Title=s}).ToList();}
            catch(Exception e){list.Clear();Render();Status(e.Message);return;}
            X("search").Clear();Render();return;
        }
        var prev=list.Where(c=>c.Selected).Select(c=>c.Id).ToList();
        list=demo?new[]{"周末骑行群","春日读书会","项目协作群","羽毛球约球群","社区活动通知群"}.Select((s,i)=>new Chat{Title=s,Handle=new IntPtr(-i-1)}).ToList():Desktop.Scan();
        foreach(var c in list)c.Selected=!c.Duplicate&&prev.Contains(c.Id);
        X("search").Clear();Render();
    }
    void Render(){
        var rows=N<StackPanel>("rows");rows.Children.Clear();
        L("searchHint").Visibility=Vis(X("search").Text.Length==0);
        int waiting=Live?list.Count(c=>c.Pending!=null):0;
        if(waiting==0)pendingOnly=false;
        B("pending").Visibility=Vis(waiting>0);
        B("pending").Content=pendingOnly?"返回全部群聊":"只看已跳过（"+waiting+"）";
        var items=list.Where(Match).ToArray();
        foreach(var c in items){
            var panel=new DockPanel{Margin=new Thickness(2,4,2,4),MinHeight=47};
            var view=new Button{Content="查看",Style=(Style)main.FindResource("link"),Visibility=Vis(!demo&&!Picking&&!Live),VerticalAlignment=VerticalAlignment.Center};
            view.IsEnabled=!c.Duplicate;
            view.Click+=delegate{try{Desktop.Raise(c);}catch(Exception e){Status(e.Message);}};
            DockPanel.SetDock(view,Dock.Right);panel.Children.Add(view);
            var label=new TextBlock{Text=c.Title+(c.Duplicate?"（重名，已禁选）":""),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(7,0,0,0),Foreground=ColorOf(c.Duplicate?"#B45330":"#203B40"),FontSize=14};
            var check=new CheckBox{Content=label,ToolTip=c.Title,IsChecked=c.Selected,IsEnabled=!c.Duplicate,VerticalContentAlignment=VerticalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Cursor=System.Windows.Input.Cursors.Hand};
            if(c.Group!=null&&c.Group.Picture!=null){
                var item=new StackPanel{Margin=new Thickness(6,0,0,0)};
                item.Children.Add(new Image{Source=c.Group.Picture,Width=193,Height=38,Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Left});
                if(c.Duplicate)item.Children.Add(new TextBlock{Text="重名或识别不清 · 已禁选",FontSize=12,Foreground=ColorOf("#A65326")});
                check.Content=item;
                System.Windows.Automation.AutomationProperties.SetName(check,c.Title);
            }
            check.Checked+=delegate{c.Selected=true;Update();};check.Unchecked+=delegate{c.Selected=false;Update();};
            if(c.Pending!=null){
                var flag=new TextBlock{Text="已跳过",FontSize=12,Foreground=ColorOf("#965116"),ToolTip=c.Pending,VerticalAlignment=VerticalAlignment.Center};
                DockPanel.SetDock(flag,Dock.Right);panel.Children.Add(flag);
                check.ToolTip=c.Pending;
            }
            check.Padding=new Thickness(8,4,8,4);
            label.SetResourceReference(TextBlock.ForegroundProperty,"ink");
            var selectedMark=new TextBlock{Text="已选择",Margin=new Thickness(7,0,14,0),FontSize=12,VerticalAlignment=VerticalAlignment.Center,Visibility=Vis(c.Selected)};
            selectedMark.SetResourceReference(TextBlock.ForegroundProperty,"blue");
            check.Checked+=delegate{selectedMark.Visibility=Visibility.Visible;};
            check.Unchecked+=delegate{selectedMark.Visibility=Visibility.Hidden;};
            DockPanel.SetDock(selectedMark,Dock.Right);panel.Children.Add(selectedMark);
            if(c.Group==null){
                check.Content=null;var content=new StackPanel{Orientation=Orientation.Horizontal};
                string[] paints={"#4683E9","#7069D8","#279E96","#C77640","#5577C8"};
                content.Children.Add(new Border{Width=34,Height=34,CornerRadius=new CornerRadius(10),Margin=new Thickness(3,0,5,0),Background=ColorOf(paints[rows.Children.Count%5]),Child=new TextBlock{Text=String.IsNullOrEmpty(c.Title)?"群":System.Globalization.StringInfo.GetNextTextElement(c.Title),Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center}});
                label.VerticalAlignment=VerticalAlignment.Center;label.MaxWidth=390;content.Children.Add(label);check.Content=content;
                System.Windows.Automation.AutomationProperties.SetName(check,c.Title);
            }
            panel.Children.Add(check);
            var rowBorder=new Border{Child=panel,BorderThickness=new Thickness(0,0,0,1)};rowBorder.SetResourceReference(Border.BorderBrushProperty,"edge");rows.Children.Add(rowBorder);
        }
        N<StackPanel>("empty").Visibility=Vis(items.Length==0);
        L("emptyTitle").Text=list.Count>0?"没有匹配的窗口":"还没有独立聊天窗口";
        L("emptyNote").Text=list.Count>0?"换个关键词，或清空搜索框。":"在微信左侧双击要发送的群聊，\n让每个群都单独打开，再点刷新列表。";
        L("total").Text=items.Length==list.Count?"共 "+items.Length+(demo?" 个群":" 个窗口"):"显示 "+items.Length+" / "+list.Count;
        if(Picking){
            L("emptyTitle").Text=list.Count>0?"没有匹配的群聊":"常用分组（可选）";
            L("emptyNote").Text=list.Count>0?"换个关键词，或清空搜索框。":"直接在右侧写消息，点「去微信选群」。\n需要保存名单时，再点「新建分组」。";
            L("total").Text="共 "+items.Length+" 个群";
        }
        if(Live){
            L("emptyTitle").Text=list.Count==0?"从微信读取群聊":"没有匹配的群聊";
            L("emptyNote").Text=list.Count==0?"登录微信，点击上方「读取微信群聊」。\n无需独立窗口，名单只保存在内存中。":"请换个关键词。";
            L("total").Text="可选 "+items.Count(c=>!c.Duplicate)+" 个群";
        }
        B("all").IsEnabled=items.Any(c=>!c.Duplicate);
        B("none").IsEnabled=list.Count>0;
        Update();
    }
    bool Dialog(string title,string data,string confirm,List<Chat> recipients=null){
        var win=new Window{Owner=main,Title=title,WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=556,Height=Math.Min(550,SystemParameters.WorkArea.Height-36),MinHeight=345,MinWidth=410,Background=Brushes.White,FontFamily=main.FontFamily,Foreground=ColorOf("#102D59"),FontSize=14,ShowInTaskbar=false};
        var panel=new DockPanel{Margin=new Thickness(24)};
        var heading=new TextBlock{Text=title,FontWeight=FontWeights.Bold,FontSize=20,Margin=new Thickness(0,0,0,16)};
        DockPanel.SetDock(heading,Dock.Top);panel.Children.Add(heading);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,17,0,0)};
        var back=new Button{Content=confirm==null?"知道了":"返回修改",Style=(Style)main.FindResource(typeof(Button)),IsCancel=true,Padding=new Thickness(22,11,22,11)};
        actions.Children.Add(back);
        DockPanel.SetDock(actions,Dock.Bottom);panel.Children.Add(actions);
        if(confirm!=null){
            var yes=new Button{Content=confirm,Style=back.Style,Background=ColorOf("#087967"),Foreground=Brushes.White,Margin=new Thickness(12,0,0,0),Padding=back.Padding};
            var agree=new CheckBox{Content=demo?"我知道这里只会模拟发送":"我已核对群名，确认都是目标群，输入框已清空",Margin=new Thickness(0,14,0,0),VerticalContentAlignment=VerticalAlignment.Center};
            DockPanel.SetDock(agree,Dock.Bottom);panel.Children.Add(agree);
            yes.IsEnabled=false;agree.Checked+=delegate{yes.IsEnabled=true;};agree.Unchecked+=delegate{yes.IsEnabled=false;};
            yes.Click+=delegate{win.DialogResult=true;};actions.Children.Add(yes);
        }
        var content=new TextBox{Text=data,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Background=ColorOf("#F3F7F6"),Padding=new Thickness(12),BorderThickness=new Thickness(0),Foreground=ColorOf("#102D59")};
        TextBlock.SetLineHeight(content,24);
        if(recipients==null)panel.Children.Add(content);
        else{
            var preview=new StackPanel();
            foreach(var c in recipients){
                var line=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(4,3,0,3)};
                line.Children.Add(new TextBlock{Text=(preview.Children.Count+1).ToString(),Width=32,VerticalAlignment=VerticalAlignment.Center});
                if(c.Group.Picture!=null)line.Children.Add(new Image{Source=c.Group.Picture,Width=225,Height=44,Stretch=Stretch.Uniform});
                else line.Children.Add(new TextBlock{Text=c.Title});
                preview.Children.Add(line);
            }
            content.Margin=new Thickness(0,9,0,0);
            preview.Children.Add(content);
            panel.Children.Add(new ScrollViewer{Content=preview,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
        }
        win.Content=panel;
        return win.ShowDialog()==true;
    }
    void Busy(bool busy){
        N<Grid>("editor").IsEnabled=!busy;
        B("changes").IsEnabled=B("shop").IsEnabled=B("source").IsEnabled=B("home").IsEnabled=B("preferences").IsEnabled=B("mode").IsEnabled=B("practice").IsEnabled=B("history").IsEnabled=B("help").IsEnabled=!busy;
        B("preview").Visibility=Vis(!busy);B("stop").Visibility=Vis(busy);
    }
    static async Task<bool> TryRecipient(Chat c,bool skip,CancellationToken token,Func<Task> perform,Action<string> stage){
        token.ThrowIfCancellationRequested();
        c.Pending=null;
        try{
            await perform();
            c.Selected=false;
            return true;
        }catch(Desktop.SkippedBeforeInput e){
            token.ThrowIfCancellationRequested();
            if(c.Group==null)throw;
            if(!skip){c.Pending=e.Message;throw;}
            c.Selected=false;
            c.Pending=e.Message;
            stage("已跳过，未发送。"+e.Message);
            return false;
        }
    }
    async Task Start(){
        if(cancel!=null)return;
        bool skip=SkipUnclear;
        var selected=list.Where(c=>c.Selected).ToList();
        var text=X("body").Text;
        var ctrl=N<RadioButton>("ctrl").IsChecked==true;
        if(selected.Count==0||(photo==null&&string.IsNullOrWhiteSpace(text)))return;
        if(Picking){Checklist(selected,text);return;}
        string names=string.Join("\n",selected.Select((c,i)=>(i+1)+".  "+c.Title));
        string preview=(demo?"模拟体验，不会操作微信":"请确认没有私聊或其他窗口。按 F8 可停止。")+"\n\n接收窗口（"+selected.Count+"）\n"+names+"\n\n发送键　"+(ctrl?"Ctrl + Enter":"Enter")+"\n\n消息全文\n"+text;
        if(Live){
            if(selected.Any(c=>c.Group==null||c.Duplicate)||selected.GroupBy(c=>c.Title,StringComparer.OrdinalIgnoreCase).Any(g=>g.Count()>1)){
                Status("名单包含重名或无效条目，请重新读取。");return;
            }

            preview="确认后每群发送一次，按 F8 可停止。\n\n发送键　"+(ctrl?"Ctrl + Enter":"Enter")+"\n\n消息全文\n"+text;
        }
        if(photo!=null)preview="含 "+pictures.Count+" 张图片，先图后文。\n"+preview;
        if(!Live&&!Dialog(demo?"模拟发送预览":"发送前核对",preview,demo?"开始模拟":"确认发送到 "+selected.Count+(Live?" 个群":" 个窗口"),Live?selected:null))return;
        cancel=new CancellationTokenSource();var token=cancel.Token;
        BatchSummary("");
        var stages=selected.Select(c=>"未尝试").ToArray();
        string summary="";int done=0,skipped=0;bool stopped=false;
        bool registered=false;
        ClipboardBackup backup=null;
        Busy(true);
        try{
            registered=Desktop.RegisterHotKey(handle,1708,0x4000,119);
            if(!registered)throw new Exception("F8 已被其他程序占用，未发送。请释放 F8 后再试。");
            if(!demo){
                foreach(var c in selected)Desktop.Check(c);
                for(int i=3;i>0;i--){Status(i+" 秒后开始，请勿操作电脑。按 F8 停止。");await Task.Delay(1000,token);}
                backup=new ClipboardBackup();
            }
            for(int i=0;i<selected.Count;i++){
                token.ThrowIfCancellationRequested();
                var c=selected[i];
                if(!demo&&Desktop.GetForegroundWindow()!=(i==0?handle:selected[i-1].Handle))
                    throw new Exception("当前窗口已切换，请保持助手在前台开始发送。");
                L("count").Text=(demo?"模拟中":"发送中")+"   "+(i+1)+" / "+selected.Count;
                Status(c.Title+"    ·    按 F8 停止");
                Action<string> record=value=>{
                    stages[i]=value;
                    Status(value+"　·　按 F8 停止");
                };
                bool completed=await TryRecipient(c,skip,token,async delegate{
                    if(demo){await Task.Delay(620,token);record("模拟完成");}
                    else await Desktop.Deliver(c,text,ctrl,token,record,pictures.ToArray());
                },record);
                if(completed)done++;else skipped++;
                if(i<selected.Count-1&&!demo)await Task.Delay(1100,token);
            }
            summary=demo?"模拟完成，没有操作微信。":"本次操作已完成，请在微信核对实际发送结果。";
        }catch(OperationCanceledException){stopped=true;summary="已停止。已发出的消息无法自动撤回。";}
        catch(Exception e){stopped=true;summary="已停止。"+e.Message;}
        finally{
            if(registered)Desktop.UnregisterHotKey(handle,1708);
            if(backup!=null)try{backup.Restore();}catch{summary+=" 剪贴板未能恢复。";}
            cancel.Dispose();cancel=null;Busy(false);
        }
        for(int k=0;k<selected.Count;k++)selected[k].Selected=Live&&(stages[k]=="未尝试"||stages[k].EndsWith("尚未发送"));
        string report=(demo?"模拟完成 ":"已按发送键且输入框清空 ")+done+" / "+selected.Count;
        if(skipped>0)report+="，跳过 "+skipped+" 个";
        result=report+"\n"+summary+"\n\n"+string.Join("\n\n",selected.Select((c,i)=>c.Title+"\n"+stages[i]));
        B("history").Visibility=Visibility.Visible;
        if(Live)X("search").Clear();
        Render();
        if(Live){

            string state=stopped?"已停止":done==0?"本次未发送":"本次已结束";
            string info=state+"　按发送键 "+done+" / "+selected.Count+"　跳过 "+skipped;
            if(stopped)info+="\n"+summary;
            else if(skipped>0)info+="\n点「只看已跳过」，查看原因。";
            BatchSummary(info);
        }
        Status((stopped?summary:report)+"。详情见上次结果。");
        if(demo)Dialog("模拟结果",result,null);
        else if(main.WindowState==WindowState.Minimized)main.WindowState=WindowState.Normal;
    }
    void Init(){
        using(var input=Assembly.GetExecutingAssembly().GetManifestResourceStream("main.xaml"))main=(Window)XamlReader.Load(input);
        using(var icon=Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png")){
            var logo=BitmapFrame.Create(icon,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
            N<Image>("brand").Source=main.Icon=logo;
        }

        using(var icon=Assembly.GetExecutingAssembly().GetManifestResourceStream("shop.png"))
            N<Image>("shopIcon").Source=BitmapFrame.Create(icon,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
        B("shop").Click+=delegate{
            if(cancel!=null)return;
            try{Process.Start(new ProcessStartInfo("https://catfk.com/shop/song888"){UseShellExecute=true});}
            catch{Status("无法打开默认浏览器，请检查系统设置。");}
        };
        main.MaxHeight=SystemParameters.WorkArea.Height;
        main.SourceInitialized+=delegate{
            handle=new WindowInteropHelper(main).Handle;
            HwndSource.FromHwnd(handle).AddHook(delegate(IntPtr h,int m,IntPtr w,IntPtr l,ref bool handled){
                if(m==0x312&&w.ToInt32()==1708&&cancel!=null){cancel.Cancel();handled=true;}return IntPtr.Zero;});
        };
        main.Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs e){if(cancel!=null){e.Cancel=true;cancel.Cancel();}};
        B("all").Click+=delegate{foreach(var c in list.Where(Match))if(!c.Duplicate)c.Selected=true;Render();};
        B("none").Click+=delegate{foreach(var c in list)c.Selected=false;Render();};
        B("refresh").Click+=delegate{Reload();};
        B("help").Click+=delegate{Dialog("使用说明",Live?@"1    登录中文电脑版微信，保持浅色界面、默认字号与正常窗口宽度。点「读取微信群聊」，助手会打开通讯录并滚动读取其中的群聊。仅覆盖通讯录可见的群，名单不会保存到磁盘。

2    按群头像和原始名称勾选，添加图片或输入文字，图文分两条发送，按微信设置选择发送快捷键。先在一个测试群验证。选群后如切换微信账号或群名发生变化，请重新读取。

3    点击「开始群发」，倒计时 3 秒后自动开始。聊天标题是否带人数不影响发送。发送时请勿操作电脑，按 F8 可停止。

4    使用本机文字识别，可能漏读或误读。重名、截断或无法核对的群请手动处理。若中途停止，请先查看微信和操作记录，避免重复发送。仅向同意接收消息的群发送，遵守微信使用规则。

助手会临时使用剪贴板，尝试恢复常用格式。重要内容请先另存。":Picking?@"直接选群

输入文字后点「去微信选群」。助手会把文字放到剪贴板并调出已登录的微信，尝试展开群聊列表。若未展开，点微信里的「通讯录」和「群聊」，或直接点最近聊天。每次选择一个群，在空白输入框按 Ctrl + V，核对群名和内容后自行发送。点「返回编辑」可修改文字。助手中的分组勾选只用于转发清单。

使用常用名单

1    新建分组，填写分组名称。把群名一行一个粘贴进来，或按 Win + Shift + S 截一列群名，再点击「从剪贴板识别截图」。检查错字和无关文字后保存。重复的群名只保留一行，遇到同名群请在微信核对身份。

2    选分组、勾选群聊、输入文字，点击「预览转发清单」。清单可以拖动。

3    点击「复制消息」，在微信发给文件传输助手。右键该消息，选「转发」和「多选」，按清单选择群聊并确认发送。清单勾选只记录核对进度。

名单保存在本机，切换微信账号时请重新核对分组。编辑分组时可以删除名单。":helpText,null);};
        B("pending").Click+=delegate{
            pendingOnly=!pendingOnly;
            if(pendingOnly)foreach(var c in list)if(c.Pending==null)c.Selected=false;
            X("search").Clear();Render();
            if(pendingOnly)Status("这些群尚未发送。可勾选后重试。");
        };
        B("history").Click+=delegate{Dialog("发送记录",string.IsNullOrEmpty(result)?"本次启动后还没有发送记录。":result,null);};
        B("stop").Click+=delegate{if(cancel!=null)cancel.Cancel();};
        B("preview").Click+=async delegate{await Start();};
        B("practice").Click+=delegate{
            if(!demo){demo=true;SyncMode();}else{demo=false;live=book=true;SyncMode();}};
        X("search").TextChanged+=delegate{Render();};
        X("body").TextChanged+=delegate{Update();};
        var grip=N<System.Windows.Controls.Primitives.Thumb>("grip");
        var layout=N<Grid>("editor").RowDefinitions;
        var body=X("body");
        var editor=N<Grid>("editor");
        double? manual=null;
        bool dirty=true;
        Action resize=delegate{
            if(!dirty||editor.ActualHeight<=0||body.ActualWidth<=0)return;
            dirty=false;
            // Keep the list usable even when the status banner appears.
            double max=Math.Max(layout[0].MinHeight,editor.ActualHeight-layout[1].ActualHeight-layout[2].MinHeight);
            int lines=Math.Min(8,Math.Max(3,body.LineCount));
            double wanted=manual??(114+62+2+24+8+lines*24);
            double height=Math.Max(layout[0].MinHeight,Math.Min(max,wanted));
            if(!layout[0].Height.IsAbsolute||Math.Abs(layout[0].Height.Value-height)>.5)
                layout[0].Height=new GridLength(height);
        };
        body.TextChanged+=delegate{dirty=true;};
        body.SizeChanged+=delegate{dirty=true;};
        editor.SizeChanged+=delegate{dirty=true;};
        double banner=-1; editor.LayoutUpdated+=delegate{if(banner!=layout[1].ActualHeight){banner=layout[1].ActualHeight;dirty=true;}resize();};
        grip.DragDelta+=(sender,e)=>{
            manual=Math.Max(layout[0].MinHeight,layout[0].ActualHeight+e.VerticalChange);
            dirty=true;resize();
        };
        grip.MouseDoubleClick+=delegate{manual=null;dirty=true;resize();};
        B("studio").Click+=delegate{Studio();};
        B("changes").Click+=delegate{Dialog("更新日志",Resource("CHANGELOG.md").Replace("## ","").Replace("# 更新日志","").Trim(),null);};
        B("upgrade").Click+=delegate{CheckUpdate();};
        LakeInit();
        QuickInit();
        BookInit();
    }
#if UITEST
    public void Smoke(){
        LocalGroups.Folder=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString());
        Init();main.Show();main.UpdateLayout();
        Action<string> shot=delegate(string name){
            main.UpdateLayout();
            var visual=(FrameworkElement)main.Content;var pic=new RenderTargetBitmap((int)visual.ActualWidth,(int)visual.ActualHeight,96,96,PixelFormats.Pbgra32);
            pic.Render(visual);var e=new PngBitmapEncoder();e.Frames.Add(BitmapFrame.Create(pic));
            using(var f=File.Create(name+".png"))e.Save(f);
        };
        Action<string> click=id=>B(id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        list.Clear();Render();shot("empty");
        if(!Live||B("load").Visibility!=Visibility.Visible)throw new Exception("默认模式");
        var button=B("studio");
        var hit=main.InputHitTest(button.TranslatePoint(new Point(button.ActualWidth/2,button.ActualHeight/2),main)) as DependencyObject;
        Console.WriteLine("Studio hit: "+hit+" inside="+button.IsAncestorOf(hit));
        if(!button.IsAncestorOf(hit))throw new Exception("按钮被挡住");
        click("studio");
        var testRows=new List<GroupRow>{new GroupRow{Name="周末读书群"},new GroupRow{Name="同名群"},new GroupRow{Name="同名群"},new GroupRow{Name=""},new GroupRow{Name="名字…"}};
        DirectoryReader.Mark(testRows);
        if(testRows.Count(r=>!r.Duplicate)!=1)throw new Exception("目标核验失败");
        list=testRows.Select(r=>new Chat{Title=r.Name,Group=r,Selected=!r.Duplicate,Duplicate=r.Duplicate}).ToList();
        Render();X("body").Text="模拟消息";
        if(list.Count(c=>c.Selected)!=1||!B("preview").IsEnabled)throw new Exception("禁选错误");
        new DirectoryReader(handle,CancellationToken.None,false).TitleTest();
        SetPhoto(new System.Drawing.Bitmap(32,24));
        X("body").Clear();
        if(!B("preview").IsEnabled)throw new Exception("图片不能单发");
        X("body").Text="附文";
        if(!B("preview").IsEnabled)throw new Exception("图文不可用");
        click("photo");
        if(photo!=null)throw new Exception("图片未移除");
        Console.WriteLine("Image only / mixed / remove PASS");
        if(!DirectoryReader.LeftGroup("你已被移出群聊")||DirectoryReader.LeftGroup("张三退出了群聊"))throw new Exception("退群判断错误");
        if(!SkipUnclear)throw new Exception("默认跳过未启用");
        list=new[]{"读书群","周末骑行","摄影群"}.Select(n=>new Chat{Selected=true,Title=n,Group=new GroupRow{Name=n}}).ToList();
        int passes=0;
        foreach(var item in list){
            var ok=TryRecipient(item,true,CancellationToken.None,delegate{
                if(item==list[0])throw new Desktop.SkippedBeforeInput(new DirectoryReader.IdentityFailure("未进入群聊"));
                return Task.FromResult(0);
            },x=>{}).GetAwaiter().GetResult();
            if(ok)passes++;
        }
        if(passes!=2||list[0].Pending==null||list.Any(c=>c.Selected))throw new Exception("首群核对失败后继续错误");
        Render();click("pending");
        if(list.Count(Match)!=1||!Match(list[0]))throw new Exception("已跳过筛选错误");
        click("all");
        if(list.Count(c=>c.Selected)!=1||!list[0].Selected)throw new Exception("已跳过重选错误");
        BatchSummary("本次未发送　按发送键 0 / 3　跳过 3\n请查看已跳过群聊。");
        click("pending");click("none");click("all");
        if(L("batch").Text.Length==0||!L("status").Text.Contains("重试"))throw new Exception("状态丢失");
        shot("retry");
        foreach(int failure in new[]{0,1,2,3}){
            bool caught=false;
            try{TryRecipient(list[2],failure!=2,CancellationToken.None,delegate{
                if(failure==0)throw new OperationCanceledException();
                if(failure==1)throw new InvalidOperationException();
                if(failure==2)throw new Desktop.SkippedBeforeInput(new DirectoryReader.IdentityFailure("跳过未启用"));
                throw new DirectoryReader.IdentityFailure("窗口变化");
            },x=>{}).GetAwaiter().GetResult();}
            catch(Exception){caught=true;}
            if(!caught)throw new Exception("应当停止");
        }
        Console.WriteLine("Skip first, finish two, pending filter and safety stop PASS");
        X("body").Clear();click("source");
        CheckManual();
        var data=LocalGroups.Parse("社区活动群\r\n项目协作群\n社区活动群 \n亲友团");
        LocalGroups.Save("通知",data);
        LocalGroups.Save("通知",data);
        ChooseBook("通知");click("all");
        if(list.Count(c=>c.Selected)!=3||!Picking)throw new Exception("分组错误");
        X("body").Text="周六上午九点在公园东门集合。";shot("book");
        list.Last().Selected=false;
        bool checkedList=false;
        main.Dispatcher.BeginInvoke(new Action(delegate{
            Window open=main.OwnedWindows.Cast<Window>().Single();
            var scroll=((DockPanel)open.Content).Children.OfType<ScrollViewer>().Single();
            var marks=((StackPanel)scroll.Content).Children.Cast<DockPanel>().Select(x=>x.Children.OfType<CheckBox>().Single()).ToList();
            marks[0].IsChecked=true;
            checkedList=marks.Count==2&&((TextBlock)marks[0].Content).Text=="社区活动群"&&((TextBlock)marks[1].Content).Text=="项目协作群"&&((TextBlock)((DockPanel)open.Content).Children[0]).Text=="已核对 1 / 2 个群";
            open.Close();
        }));
        click("preview");
        if(!checkedList)throw new Exception("清单不一致");
        Console.WriteLine("Checklist PASS");
        LocalGroups.Delete("通知");
        Directory.Delete(LocalGroups.Folder);
        using(var bmp=new System.Drawing.Bitmap(520,170)){
            using(var g=System.Drawing.Graphics.FromImage(bmp)){
                g.Clear(System.Drawing.Color.White);
                g.DrawString("项目协作群\n社区活动群",new System.Drawing.Font("Microsoft YaHei",30),System.Drawing.Brushes.Black,10,10);
            }
            var bits=bmp.LockBits(new System.Drawing.Rectangle(0,0,520,170),System.Drawing.Imaging.ImageLockMode.ReadOnly,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            var bytes=new byte[520*170*4];
            System.Runtime.InteropServices.Marshal.Copy(bits.Scan0,bytes,0,bytes.Length);
            bmp.UnlockBits(bits);
            var ocr=Task.Run(()=>LocalGroups.Recognize(bytes,520,170)).Result;
            Console.WriteLine("OCR "+string.Join("/",ocr));
            if(ocr.Length!=2)throw new Exception("OCR");
        }
        click("practice");X("search").Text="群";click("all");X("search").Clear();X("body").Text="大家好，周六上午九点在公园东门集合。\r\n记得带水，我们到时见！";
        if(list.Count(c=>c.Selected)!=4||!B("preview").IsEnabled)throw new Exception("选择错误");
        Studio();if(list.Count(c=>c.Selected)!=4)throw new Exception("工作台选群");
        main.UpdateLayout();
        Action settle=delegate{for(int i=0;i<4;i++)main.UpdateLayout();};
        var field=X("body");
        var sample=field.Text;
        settle();double oldHeight=field.ActualHeight;
        field.Text=new string('群',900);settle();double cap=field.ActualHeight;
        Console.WriteLine("short / wrapped / lines "+oldHeight+" / "+cap+" / "+field.LineCount);
        if(cap<=oldHeight+60)throw new Exception("自动换行未展开");
        field.Text=string.Join("\r\n",Enumerable.Repeat("消息正文",30));settle();
        if(Math.Abs(field.ActualHeight-cap)>2)throw new Exception("超出上限");
        field.Text=sample;settle();
        if(Math.Abs(field.ActualHeight-oldHeight)>2)throw new Exception("删除未收起");
        var grip=N<System.Windows.Controls.Primitives.Thumb>("grip");
        grip.RaiseEvent(new System.Windows.Controls.Primitives.DragDeltaEventArgs(0,160){RoutedEvent=System.Windows.Controls.Primitives.Thumb.DragDeltaEvent});
        main.UpdateLayout();if(X("body").ActualHeight<oldHeight+50)throw new Exception("高度未改变");
        double manualHeight=field.ActualHeight;
        field.Text=sample+"\\r\\n手动调整后继续输入";settle();
        if(manualHeight<=cap||Math.Abs(field.ActualHeight-manualHeight)>2)throw new Exception("手动高度错误");
        field.Text=sample;settle();
        shot("expanded");
        grip.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0,System.Windows.Input.MouseButton.Left){RoutedEvent=Control.MouseDoubleClickEvent});
        settle();if(Math.Abs(oldHeight-X("body").ActualHeight)>2)throw new Exception("双击未还原");
        Console.WriteLine("Drag / reset PASS");
        shot("demo");click("moon");shot("night");main.Width=875;main.Height=632;main.UpdateLayout();shot("compact");if(N<ScrollViewer>("navScroll").ScrollableHeight>0)throw new Exception("侧栏拥挤");click("sun");click("none");if(B("preview").IsEnabled)throw new Exception("清空错误");
        main.Close();Console.WriteLine("UI PASS");
    }
#endif
    void PreviewOnce(object sender,EventArgs args){
        main.ContentRendered-=PreviewOnce;
        B("practice").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        B("all").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        X("body").Text="周六晨骑集合通知\r\n\r\n大家好，周六上午 9 点在公园东门集合，请带好头盔和饮用水。到时见！";
        Studio();
    }
    [STAThread]static void Main(){
        var app=new Application();
        var ui=new App();
#if UITEST
        try{ui.Smoke();}catch(Exception error){for(var e=error;e!=null;e=e.InnerException){Console.WriteLine(e.GetType().FullName);try{Console.WriteLine(e.Message);}catch{}try{Console.WriteLine(e.StackTrace);}catch{}}Environment.Exit(17);}
#else
        bool first;
        using(var mutex=new Mutex(true,@"Local\QunMessageAssistant.Release100",out first)){
            if(!first&&Environment.GetCommandLineArgs().Contains("--updated")){
                try{first=mutex.WaitOne(15000);}catch(AbandonedMutexException){first=true;}
            }
            if(!first){MessageBox.Show("群消息助手已打开，请从任务栏切换。");return;}
            try{ui.Init();if(Environment.GetCommandLineArgs().Contains("--preview"))ui.main.ContentRendered+=ui.PreviewOnce;app.Run(ui.main);}catch(Exception e){MessageBox.Show("无法继续运行。"+e.Message,"群消息助手");}
        }
#endif
    }
}





