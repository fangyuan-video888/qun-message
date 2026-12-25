using System;
using System.Linq;
using System.Text;
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Media.Ocr;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

static class LocalGroups {
    public static string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"群消息助手","分组");
    public static string[] Parse(string s){
        return s.Split('\n','\r').Select(v=>v.Trim().Trim('\ufeff')).Where(v=>v.Length>0)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }
    public static string[] Names(){
        return Directory.Exists(Folder)?Directory.GetFiles(Folder,"*.txt").Select(p=>Path.GetFileNameWithoutExtension(p)).OrderBy(s=>s).ToArray():new string[0];
    }
    static string FileFor(string name){
        if(String.IsNullOrWhiteSpace(name)||name.Length>48||name.EndsWith(".")||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||
            System.Text.RegularExpressions.Regex.IsMatch(name,@"(?i)^(con|prn|aux|nul|com[1-9]|lpt[1-9])(\.|$)"))
            throw new Exception("请换一个简短的分组名，避免使用特殊符号。");
        return Path.Combine(Folder,name+".txt");
    }
    public static string[] Read(string name){return Parse(File.ReadAllText(FileFor(name),Encoding.UTF8));}
    public static void Delete(string name){File.Delete(FileFor(name));}
    public static void Save(string name,string[] names){
        if(names.Length==0)throw new Exception("先填写群名，每行一个。");
        string path=FileFor(name);
        Directory.CreateDirectory(Folder);
        string temp=Path.Combine(Folder,Guid.NewGuid().ToString("N")+".tmp");
        try{
            File.WriteAllLines(temp,names,new UTF8Encoding(true));
            if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    public static string[] Recognize(byte[] bytes,int w,int h){
        var engine=OcrEngine.TryCreateFromUserProfileLanguages();
        if(engine==null)throw new Exception("未找到系统文字识别，请直接粘贴群名。");
        using(var writer=new DataWriter()){
            writer.WriteBytes(bytes);
            using(var image=SoftwareBitmap.CreateCopyFromBuffer(writer.DetachBuffer(),BitmapPixelFormat.Bgra8,w,h,BitmapAlphaMode.Ignore)){
                var op=engine.RecognizeAsync(image);
                var clock=System.Diagnostics.Stopwatch.StartNew();
                while(op.Status==Windows.Foundation.AsyncStatus.Started){
                    if(clock.ElapsedMilliseconds>15000){op.Cancel();throw new Exception("识别超时，请截取更小的区域。");}
                    System.Threading.Thread.Sleep(20);
                }
                var text=op.GetResults();
                return Parse(string.Join("\n",text.Lines.Select(row=>string.Concat(row.Words.Select(word=>word.Text)))));
            }
        }
    }
}
partial class App {
    bool live=true;
    bool Live {get{return live&&!demo;}}
    bool book=true;
    ComboBox Groups {get{return N<ComboBox>("groups");}}
    string Active {get{return Groups.SelectedItem as string;}}
    bool Picking {get{return book&&!demo&&!live;}}
    Button ActionButton(string caption){
        return new Button{Content=caption,Style=(Style)main.FindResource(typeof(Button)),Margin=new Thickness(4,0,0,0)};
    }
    void ChooseBook(string name){
        string[] choices=LocalGroups.Names();
        changing=true;
        Groups.ItemsSource=choices;
        Groups.SelectedItem=choices.FirstOrDefault(s=>String.Equals(s,name,StringComparison.OrdinalIgnoreCase))??choices.FirstOrDefault();
        changing=false;
        list.Clear();Reload();
    }
    bool changing;
    void SyncMode(){
        N<StackPanel>("bookTools").Visibility=Vis(Picking);
        N<DockPanel>("keys").Visibility=Vis(!Picking);
        B("refresh").Visibility=Vis(!Picking&&!Live);
        BatchSummary("");pendingOnly=false;
        N<CheckBox>("skipUnclear").Visibility=Vis(Live);
        B("load").Visibility=Vis(Live);
        B("preview").Content=demo?"预览模拟":Picking?"预览转发清单":"预览并确认";
        L("sub").Text=demo?"模拟体验中，只使用示例群，不会操作微信。":Picking?"写好消息后直接去微信选群，也可以使用常用名单。":"在电脑微信里双击群聊，再回来刷新列表。";
        L("notice").Text=Picking?"点击「去微信选群」会复制消息并打开微信。逐个选群，粘贴后在微信里确认发送。左侧勾选仅用于转发清单。":"列表也可能包含私聊。请只勾选目标群，保持输入框为空，发送时暂停使用鼠标和键盘。按 F8 可停止。";
        L("searchHint").Text=Picking||demo?"搜索群名":"搜索窗口名称";
        if(Live){
            L("sub").Text="从微信通讯录读取群聊，默认全选，点击开始群发后逐群发送。";
            L("notice").Text="请确认群聊同意接收消息，输入框没有草稿或附件。发送时请勿操作电脑，按 F8 可停止。";
            L("searchHint").Text="搜索微信群名";
            B("preview").Content="开始群发";
        }
        NavState();
        list.Clear();
        if(Picking)ChooseBook(Active);else Reload();
    }
    void BookInit(){
        B("source").Click+=delegate{if(!Picking){demo=live=false;book=true;SyncMode();}};
        B("mode").Click+=delegate{if(demo||book||live){demo=live=book=false;SyncMode();}};
        B("load").Click+=async delegate{await LoadDirectory();};
        Groups.SelectionChanged+=delegate{if(!changing&&Picking){list.Clear();Reload();}};
        B("create").Click+=delegate{EditGroup(false);};
        B("edit").Click+=delegate{EditGroup(true);};
        SyncMode();
    }
    void EditGroup(bool edit){
        string current=edit?Active:null;
        var win=new Window{Title=edit?"编辑分组":"新建分组",Owner=main,Width=550,Height=Math.Min(570,SystemParameters.WorkArea.Height-24),MinHeight=440,MinWidth=460,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Brushes.White,FontFamily=main.FontFamily,FontSize=14,Foreground=ColorOf("#102D59")};
        var panel=new DockPanel{Margin=new Thickness(23)};
        win.Content=panel;
        Action<UIElement,Dock> add=(el,where)=>{DockPanel.SetDock(el,where);panel.Children.Add(el);};
        add(new TextBlock{Text="分组名称",FontWeight=FontWeights.Bold,FontSize=17},Dock.Top);
        var title=new TextBox{Text=current??"",IsReadOnly=edit,Padding=new Thickness(9),BorderBrush=ColorOf("#D1DDDB"),Margin=new Thickness(0,8,0,16),MaxLength=48};
        add(title,Dock.Top);
        var top=new DockPanel();
        var scan=ActionButton("从剪贴板识别截图");
        DockPanel.SetDock(scan,Dock.Right);top.Children.Add(scan);
        top.Children.Add(new TextBlock{Text="群名   ·   每行一个",FontSize=16,FontWeight=FontWeights.Bold,VerticalAlignment=VerticalAlignment.Center});
        add(top,Dock.Top);
        add(new TextBlock{Text="直接粘贴名单，或按 Win + Shift + S 只截取一列群名，再点击识别。可以分多次添加，请核对识别结果。",TextWrapping=TextWrapping.Wrap,Foreground=ColorOf("#50696A"),Margin=new Thickness(0,9,0,10)},Dock.Top);
        var foot=new DockPanel{Margin=new Thickness(0,13,0,0)};
        var save=ActionButton("保存分组");save.Foreground=Brushes.White;save.Background=ColorOf("#087967");
        var back=ActionButton("取消");back.IsCancel=true;
        var del=ActionButton("删除分组");del.Visibility=Vis(edit);del.Foreground=ColorOf("#A53C31");del.Background=Brushes.Transparent;
        foreach(var el in new[]{save,back,del}){DockPanel.SetDock(el,el==del?Dock.Left:Dock.Right);foot.Children.Add(el);}
        add(foot,Dock.Bottom);
        var note=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,0),Foreground=ColorOf("#33655A")};
        add(note,Dock.Bottom);
        var body=new TextBox{Padding=new Thickness(9),BorderBrush=ColorOf("#D1DDDB"),AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        TextBlock.SetLineHeight(body,24);
        panel.Children.Add(body);
        Action update=delegate{note.Text="去重后共 "+LocalGroups.Parse(body.Text).Length+" 个群名，名单仅保存在本机。";};
        body.TextChanged+=delegate{update();};
        if(edit)body.Text=string.Join("\r\n",list.Select(c=>c.Title));
        update();
        string next=current;
        del.Click+=delegate{
            if(MessageBox.Show(win,"从本机删除分组「"+current+"」及其名单？","删除分组",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            try{LocalGroups.Delete(current);next=null;win.DialogResult=true;}catch(Exception e){note.Text=e.Message;}
        };
        scan.Click+=async delegate{
            try{
                var pic=Clipboard.GetImage();
                if(pic==null){note.Text="剪贴板里没有图片，请先截取群名。";return;}
                scan.IsEnabled=save.IsEnabled=del.IsEnabled=body.IsEnabled=false;
                note.Text="正在本机识别图片…";
                var src=new FormatConvertedBitmap(pic,PixelFormats.Bgra32,null,0);
                double factor=Math.Min(2.0,3100.0/Math.Max(src.PixelWidth,src.PixelHeight));
                var scaled=new TransformedBitmap(src,new ScaleTransform(factor,factor));
                int w=scaled.PixelWidth,h=scaled.PixelHeight;
                var data=new byte[4*w*h];scaled.CopyPixels(data,w*4,0);
                var names=await Task.Run(()=>LocalGroups.Recognize(data,w,h));
                if(names.Length==0){note.Text="没有识别到文字，请重新截图或直接粘贴。";return;}
                body.Text=string.Join("\r\n",LocalGroups.Parse(body.Text+"\n"+string.Join("\n",names)));
                body.ScrollToEnd();note.Text="当前共 "+LocalGroups.Parse(body.Text).Length+" 个群名。请校对空格、符号和错字，删除无关文字。";
            }catch(Exception e){note.Text="无法识别，可改用粘贴名单。"+e.Message;}
            finally{scan.IsEnabled=save.IsEnabled=del.IsEnabled=body.IsEnabled=true;}
        };
        save.Click+=delegate{
            try{
                var name=title.Text.Trim();
                if(!edit&&LocalGroups.Names().Contains(name,StringComparer.OrdinalIgnoreCase)){note.Text="分组名已存在，请换个名称或编辑原分组。";return;}
                LocalGroups.Save(name,LocalGroups.Parse(body.Text));next=name;win.DialogResult=true;
            }catch(Exception e){note.Text=e.Message;}
        };
        if(win.ShowDialog()==true)ChooseBook(next);
    }
    void Checklist(List<Chat> chosen,string text){
        var win=new Window{Title="微信多选转发清单",Width=428,Height=Math.Min(586,SystemParameters.WorkArea.Height-32),MinHeight=430,MinWidth=380,Owner=main,WindowStartupLocation=WindowStartupLocation.CenterOwner,Foreground=ColorOf("#102D59"),FontFamily=main.FontFamily,FontSize=14,Topmost=true,Background=Brushes.White};
        var root=new DockPanel{Margin=new Thickness(18)};
        win.Content=root;
        Action<UIElement,Dock> add=(el,d)=>{DockPanel.SetDock(el,d);root.Children.Add(el);};
        var progress=new TextBlock{FontSize=19,FontWeight=FontWeights.Bold};
        add(progress,Dock.Top);
        add(new TextBlock{Text="复制消息，发给微信文件传输助手。右键该消息，选「转发」→「多选」。在微信中核对群名并发送。",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,9,0,10),Foreground=ColorOf("#466764")},Dock.Top);
        var preview=new TextBox{IsReadOnly=true,Text=text,TextWrapping=TextWrapping.Wrap,MaxHeight=104,Padding=new Thickness(7),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,BorderThickness=new Thickness(0),Background=ColorOf("#F2F6F5")};
        add(preview,Dock.Top);
        var copy=ActionButton("复制消息");copy.Margin=new Thickness(0,9,0,10);copy.Background=ColorOf("#087967");copy.Foreground=Brushes.White;
        add(copy,Dock.Top);
        var note=new TextBlock{Text="勾选仅记录核对进度，不会自动选群或发送。",TextWrapping=TextWrapping.Wrap,Foreground=ColorOf("#416C61"),Margin=new Thickness(0,6,0,0)};
        var close=ActionButton("返回");close.IsCancel=true;close.Margin=new Thickness(0,8,0,0);add(close,Dock.Bottom);add(note,Dock.Bottom);
        Action<string,string> put=(value,msg)=>{try{Clipboard.SetText(value);note.Text=msg;}catch{note.Text="剪贴板正忙，请重试。";}};
        copy.Click+=delegate{put(text,"已复制消息，请粘贴到微信文件传输助手。");};
        int done=0;
        Action refresh=delegate{progress.Text="已核对 "+done+" / "+chosen.Count+" 个群";};
        refresh();
        var rows=new StackPanel();
        foreach(var item in chosen){
            var row=new DockPanel{Margin=new Thickness(0,4,0,4)};
            var btn=ActionButton("复制群名");btn.Style=(Style)main.FindResource("link");
            btn.Click+=delegate{put(item.Title,"已复制「"+item.Title+"」，可在微信转发窗口中搜索。");};
            DockPanel.SetDock(btn,Dock.Right);row.Children.Add(btn);
            var cb=new CheckBox{Content=new TextBlock{Text=item.Title,TextWrapping=TextWrapping.Wrap},VerticalAlignment=VerticalAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center};
            cb.Checked+=delegate{done++;refresh();};cb.Unchecked+=delegate{done--;refresh();};
            row.Children.Add(cb);rows.Children.Add(row);
        }
        root.Children.Add(new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
        win.ShowDialog();
    }
}
