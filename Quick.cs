using System;
using System.Text;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Automation;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

internal static class MainChat {
    delegate bool WindowCallback(IntPtr h, IntPtr param);
    [DllImport("user32.dll")] static extern bool EnumWindows(WindowCallback callback, IntPtr param);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder text,int n);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder text,int n);
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h,out int pid);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h,int cmd);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out NativeRect rect);
    [StructLayout(LayoutKind.Sequential)] struct NativeRect {public int left,top,right,bottom;}
#if UITEST
    public static IntPtr Sample;
#endif
    public static bool IsMain(IntPtr h){
        if(h==IntPtr.Zero||!IsWindowVisible(h)||!IsWindowEnabled(h))return false;
#if UITEST
        return h==Sample;
#else
        var buf=new StringBuilder(260);
        GetClassName(h,buf,260);
        string cls=buf.ToString();
        if(!(cls.StartsWith("Qt",StringComparison.Ordinal)&&cls.EndsWith("QWindowIcon",StringComparison.Ordinal))&&cls!="WeChatMainWndForPC")return false;
        GetWindowText(h,buf,260);
        if(!new[]{"微信","Weixin","WeChat"}.Contains(buf.ToString()))return false;
        int pid;
        GetWindowThreadProcessId(h,out pid);
        try{
            using(var p=Process.GetProcessById(pid)){
                if(!new[]{"Weixin","WeChat"}.Contains(p.ProcessName,StringComparer.OrdinalIgnoreCase))return false;
            }
            NativeRect r;
            return IsIconic(h)||(GetWindowRect(h,out r)&&r.right-r.left>=640&&r.bottom-r.top>=420);
        }catch{return false;}
#endif
    }
    public static IntPtr Find(){
        var matches=new List<IntPtr>();
        EnumWindows(delegate(IntPtr h,IntPtr unused){if(IsMain(h))matches.Add(h);return true;},IntPtr.Zero);
        if(matches.Count>1)throw new Exception("检测到多个微信主窗口，请只保留要使用的微信主窗口。");
        if(matches.Count==0)throw new Exception("请先登录电脑版微信，打开聊天主窗口后再点「去微信选群」。");
        return matches[0];
    }
    public static async Task<bool> Raise(IntPtr h){
        if(!IsMain(h))return false;
        if(IsIconic(h)){
            ShowWindowAsync(h,9);
            for(int i=0;i<10&&IsIconic(h);i++)await Task.Delay(60);
        }
        if(!IsMain(h))return false;
        SetForegroundWindow(h);
        await Task.Delay(140);
        return h==GetForegroundWindow();
    }
    public static void Place(Window pad,IntPtr h){
        var area=SystemParameters.WorkArea;
        NativeRect r;
        if(GetWindowRect(h,out r)){
            var mon=System.Windows.Forms.Screen.FromHandle(h).WorkingArea;
            var src=PresentationSource.FromVisual(pad);
            if(src!=null){
                var from=src.CompositionTarget.TransformFromDevice;
                area=new Rect(from.Transform(new Point(mon.Left,mon.Top)),from.Transform(new Point(mon.Right,mon.Bottom)));
                var tl=from.Transform(new Point(r.left,r.top));
                var br=from.Transform(new Point(r.right,r.bottom));
                double desired=br.X+6;
                if(desired+pad.Width>area.Right-6)desired=tl.X-pad.Width-6;
                if(desired<area.Left+6)desired=area.Right-pad.Width-12;
                pad.Left=Math.Max(area.Left+4,Math.Min(desired,area.Right-pad.Width-4));
                pad.Top=Math.Max(area.Top+6,Math.Min(tl.Y+50,area.Bottom-pad.Height-6));
                return;
            }
        }
        pad.Left=area.Right-pad.Width-12;
        pad.Top=area.Top+50;
    }
    // Only use navigation controls explicitly exposed by the client.
    static bool Active(IntPtr h){return IsMain(h)&&h==GetForegroundWindow();}
    static AutomationElement Unique(AutomationElement root,string label,ControlType type){
        var match=root.FindAll(TreeScope.Descendants,new AndCondition(
            new PropertyCondition(AutomationElement.NameProperty,label),
            new PropertyCondition(AutomationElement.ControlTypeProperty,type),
            new PropertyCondition(AutomationElement.IsOffscreenProperty,false)));
        return match.Count==1?match[0]:null;
    }
    public static bool OpenGroups(IntPtr h,Func<bool> alive){
        try{
            if(!alive()||!Active(h))return false;
            var root=AutomationElement.FromHandle(h);
            var nav=Unique(root,"通讯录",ControlType.TabItem)??Unique(root,"通讯录",ControlType.Button);
            object pat;
            if(nav==null||!alive()||!Active(h))return false;
            var pos=nav.Current.BoundingRectangle;
            var bounds=root.Current.BoundingRectangle;
            if(pos.IsEmpty||bounds.IsEmpty||pos.Left>bounds.Left+bounds.Width*.2)return false;
            if(nav.TryGetCurrentPattern(SelectionItemPattern.Pattern,out pat))((SelectionItemPattern)pat).Select();
            else if(nav.TryGetCurrentPattern(InvokePattern.Pattern,out pat))((InvokePattern)pat).Invoke();
            else return false;
            for(int i=0;i<4;i++){
                System.Threading.Thread.Sleep(150);
                if(!alive()||!Active(h))return false;
                var header=Unique(root,"群聊",ControlType.TreeItem)??Unique(root,"群聊",ControlType.Group);
                if(header==null||!header.TryGetCurrentPattern(ExpandCollapsePattern.Pattern,out pat))continue;
                if(!alive()||!Active(h))return false;
                var group=(ExpandCollapsePattern)pat;
                if(group.Current.ExpandCollapseState==ExpandCollapseState.Collapsed)group.Expand();
                return group.Current.ExpandCollapseState==ExpandCollapseState.Expanded;
            }
        }catch{}
        return false;
    }
}
partial class App {
    Window floating;
    void QuickInit(){
        B("quick").Click+=async delegate{
            if(!Picking||cancel!=null||floating!=null)return;
            var message=X("body").Text;
            if(String.IsNullOrWhiteSpace(message)){Status("请先输入消息。");X("body").Focus();return;}
            try{await StartManual(MainChat.Find(),message);}
            catch(Exception e){if(floating!=null)floating.Close();Status(e.Message);}
        };
    }
    async Task StartManual(IntPtr target,string message){
        var w=new Window{Title="逐群发送",Width=302,Height=400,ResizeMode=ResizeMode.NoResize,
            ShowInTaskbar=true,Topmost=true,ShowActivated=false,Background=Brushes.White,
            FontFamily=main.FontFamily,Foreground=ColorOf("#102D59"),FontSize=14,WindowStartupLocation=WindowStartupLocation.Manual};
        var root=new DockPanel{Margin=new Thickness(15,12,15,13)};
        w.Content=root;
        Action<UIElement,Dock> add=(el,d)=>{DockPanel.SetDock(el,d);root.Children.Add(el);};
        var heading=new TextBlock{Text="在微信里逐群发送",FontSize=18,FontWeight=FontWeights.Bold,Margin=new Thickness(0,0,0,7)};
        add(heading,Dock.Top);
        var note=new TextBlock{Text="正在打开微信…",FontSize=13,TextWrapping=TextWrapping.Wrap,LineHeight=20,Foreground=ColorOf("#196456"),MinHeight=42,Margin=new Thickness(0,0,0,6)};
        add(note,Dock.Top);
        var foot=new StackPanel();
        var how=new TextBlock{Text="选中一个群，点输入框按 Ctrl + V，核对群名后在微信点发送。换群后可直接再粘贴。",TextWrapping=TextWrapping.Wrap,LineHeight=20,FontSize=13,Margin=new Thickness(0,10,0,10),Foreground=ColorOf("#344F57")};
        foot.Children.Add(how);
        var bar=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
        var copy=ActionButton("重新复制");copy.Margin=new Thickness(0,0,4,0);
        var open=ActionButton("微信通讯录");open.Margin=new Thickness(4,0,0,0);
        bar.Children.Add(copy);bar.Children.Add(open);foot.Children.Add(bar);
        var back=ActionButton("返回编辑");back.Margin=new Thickness(0,9,0,0);
        back.Background=ColorOf("#087967");back.Foreground=Brushes.White;
        foot.Children.Add(back);
        add(foot,Dock.Bottom);
        var body=new TextBox{Text=message,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=new Thickness(8),BorderThickness=new Thickness(0),Background=ColorOf("#F1F6F5"),Foreground=ColorOf("#102D59")};
        root.Children.Add(body);
        back.Click+=delegate{w.Close();};
        var life=new System.Threading.CancellationTokenSource();
        var token=life.Token;
        w.Closed+=delegate{
            life.Cancel();floating=null;
            main.Show();main.Activate();Update();
        };
        Func<bool> copyText=delegate{
            try{
#if UITEST
                copied=message;
#else
                Clipboard.SetText(message);
#endif
                return true;
            }catch{note.Text="剪贴板忙，请点「重新复制」后再粘贴。";return false;}
        };
        Func<Task> navigate=async delegate{
            open.IsEnabled=false;
            try{
                if(Desktop.GetForegroundWindow()!=target&&!await MainChat.Raise(target)){note.Text="请切到微信主窗口，点「通讯录」→「群聊」。";return;}
                if(token.IsCancellationRequested)return;
                var request=Task.Run(()=>MainChat.OpenGroups(target,()=>!token.IsCancellationRequested));
                if(await Task.WhenAny(request,Task.Delay(1800))!=request){
                    life.Cancel();note.Text="请在微信中点「通讯录」→「群聊」。";return;
                }
                note.Text=await request?"已展开群聊，请在微信中选择一个群。":"请在微信中点「通讯录」→「群聊」，也可直接选择最近的群聊。";
            }catch{note.Text="请在微信中手动选择群聊。";}
            finally{open.IsEnabled=!token.IsCancellationRequested;}
        };
        copy.Click+=async delegate{
            if(!copyText())return;
            note.Text="已复制消息。请核对当前群名后粘贴。";
            await MainChat.Raise(target);
        };
        open.Click+=async delegate{await navigate();};
        if(!copyText())throw new Exception("剪贴板正忙，请稍后再点「去微信选群」。");
        floating=w;
        w.Show();
        main.Hide();
        MainChat.Place(w,target);
        if(await MainChat.Raise(target)){
            if(token.IsCancellationRequested)return;
            MainChat.Place(w,target);
            note.Text="消息已复制，正在查找群聊列表…";
            await navigate();
        }else note.Text="消息已复制，请切到微信主窗口选群。";
    }
#if UITEST
    string copied;
    void CheckManual(){
        System.Threading.SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext(main.Dispatcher));
        var fake=new Window{Title="本地模拟窗口",Width=740,Height=490,Content=new TextBlock{Text="仅测试选择群聊的入口"}};
        fake.Show();
        MainChat.Sample=new WindowInteropHelper(fake).Handle;
        if(MainChat.Find()!=MainChat.Sample)throw new Exception("模拟窗口未找到");
        X("body").Text="测试文字一\r\n第二行";
        if(!B("quick").IsEnabled||B("preview").IsEnabled||list.Count!=0)throw new Exception("无名单入口错误");
        var task=StartManual(MainChat.Sample,X("body").Text);
        var pump=new System.Windows.Threading.DispatcherFrame();
        task.ContinueWith(t=>main.Dispatcher.BeginInvoke(new Action(()=>{pump.Continue=false;})));
        System.Windows.Threading.Dispatcher.PushFrame(pump);
        if(task.IsFaulted)throw task.Exception;
        if(main.IsVisible||floating==null||copied!=X("body").Text)throw new Exception("消息或面板错误");
        floating.UpdateLayout();
        var panel=(DockPanel)floating.Content;
        if(((TextBox)panel.Children[3]).ActualHeight<28)throw new Exception("消息预览过小");
        ((Button)((StackPanel)panel.Children[2]).Children[2]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(!main.IsVisible||floating!=null||X("body").Text!=copied)throw new Exception("返回编辑错误");
        fake.Close();X("body").Clear();
        Console.WriteLine("Quick select / no list / message / return PASS");
    }
#endif
}
