using System;
using System.Collections.Generic;
using System.Drawing;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Forms=System.Windows.Forms;

class Chat {
    public IntPtr Handle;
    public int Pid;
    public string Title,Class;
    public GroupRow Group;
    public bool Selected,Duplicate;
    public string Pending;
    public string Id {get{return Handle+"|"+Pid+"|"+Class+"|"+Title;}}
}
static class Desktop {
    delegate bool Callback(IntPtr h,IntPtr p);
    [DllImport("user32")] static extern bool EnumWindows(Callback call,IntPtr x);
    [DllImport("user32")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32")] static extern bool IsWindowEnabled(IntPtr h);
    [DllImport("user32")] static extern int GetWindowThreadProcessId(IntPtr h,out int pid);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder b,int n);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder b,int n);
    [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32")] static extern bool ShowWindowAsync(IntPtr h,int cmd);
    [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] static extern bool GetClientRect(IntPtr h,out Rectangle rect);
    [DllImport("user32")] static extern bool ClientToScreen(IntPtr h,ref Point pos);
    [DllImport("user32")] static extern IntPtr GetAncestor(IntPtr h,int k);
    [DllImport("user32")] static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32")] static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32")] static extern bool SetCursorPos(int x,int y);
    [DllImport("user32")] static extern bool GetCursorPos(out Point p);
    [DllImport("user32")] static extern short GetAsyncKeyState(int vk);
    [DllImport("user32")] public static extern bool RegisterHotKey(IntPtr w,int id,uint flags,uint vk);
    [DllImport("user32")] public static extern bool UnregisterHotKey(IntPtr w,int id);
    [DllImport("user32")] static extern uint SendInput(uint n,Input[] inputs,int size);
    [StructLayout(LayoutKind.Sequential)] struct Input{public uint type;public Part value;}
    [StructLayout(LayoutKind.Explicit)] struct Part{
        [FieldOffset(0)] public Mouse mouse;[FieldOffset(0)] public Key key;
    }
    [StructLayout(LayoutKind.Sequential)] struct Mouse{public int x,y;public uint data,flags,time;public UIntPtr extra;}
    [StructLayout(LayoutKind.Sequential)] struct Key{public ushort vk,scan;public uint flags,time;public UIntPtr extra;}
    static Input K(int vk,bool up){return new Input{type=1,value=new Part{key=new Key{vk=(ushort)vk,flags=up?2u:0u}}};}
    static Input M(uint f){return new Input{value=new Part{mouse=new Mouse{flags=f}}};}
    static void Send(params Input[] args){
        if(SendInput((uint)args.Length,args,Marshal.SizeOf(typeof(Input)))!=args.Length)throw new Exception("Windows 未完成输入操作，请检查微信。");
    }
    static string Caption(IntPtr h,bool cls){
        var b=new StringBuilder(1024);
        if(cls)GetClassName(h,b,b.Capacity);else GetWindowText(h,b,b.Capacity);
        return b.ToString();
    }
    static readonly string[] excluded={"微信","WeChat","Weixin","微信设置","设置","图片和视频","图片查看器","聊天记录","微信小程序","朋友圈","通讯录管理","收藏","文件管理","聊天文件","搜一搜","视频号","看一看","微信支付","公众号","微信更新","微信登录","小程序","微信键盘","服务号","订阅号","Settings","Moments","Chat History","Contacts","Favorites","Channels","Search","图片与视频","文件传输助手"};
    static Chat Inspect(IntPtr h){
        int pid;GetWindowThreadProcessId(h,out pid);
        if(!IsWindowVisible(h)||!IsWindowEnabled(h))return null;
        var cl=Caption(h,true);
#if SIMULATOR
        if(pid!=Integration.Receiver||!cl.StartsWith("WindowsForms10."))return null;
#else
        if(!(cl.StartsWith("Qt")&&cl.EndsWith("QWindowIcon"))&&cl!="ChatWnd")return null;
        try{
            using(var p=Process.GetProcessById(pid)){
                if(!new[]{"Weixin","WeChat"}.Contains(p.ProcessName,StringComparer.OrdinalIgnoreCase))return null;
            }
        }catch{return null;}
#endif
        var title=Caption(h,false);
        if(string.IsNullOrWhiteSpace(title)||excluded.Contains(title.Trim(),StringComparer.OrdinalIgnoreCase)||title.Any(char.IsControl))return null;
        return new Chat{Handle=h,Title=title,Pid=pid,Class=cl};
    }
    public static List<Chat> Scan(){
        var a=new List<Chat>();
        EnumWindows(delegate(IntPtr h,IntPtr x){var c=Inspect(h);if(c!=null)a.Add(c);return true;},IntPtr.Zero);
        foreach(var g in a.GroupBy(z=>z.Title.Trim(),StringComparer.OrdinalIgnoreCase).Where(g=>g.Count()>1))
            foreach(var z in g)z.Duplicate=true;
        return a.OrderBy(c=>c.Title).ToList();
    }
    public static void Check(Chat c){
        if(c.Group!=null){
            if(!MainChat.IsMain(c.Handle)||c.Duplicate||c.Group.Duplicate||c.Title!=c.Group.Name)
                throw new Exception("群聊或微信窗口已经变化，请重新读取。");
            return;
        }
        var match=Scan().SingleOrDefault(z=>z.Id==c.Id);
        if(match==null||match.Duplicate)throw new Exception("窗口关闭、改名或存在同名窗口，请刷新后重新选择。");
    }
    public static void Raise(Chat c){
        Check(c);
        if(IsIconic(c.Handle)) ShowWindowAsync(c.Handle,9);
        #if SIMULATOR
        Console.WriteLine("Before focus: "+GetForegroundWindow()+" "+Caption(GetForegroundWindow(),true)+" target="+c.Handle+" success? "+SetForegroundWindow(c.Handle)+" after:"+GetForegroundWindow());
#else
        SetForegroundWindow(c.Handle);
#endif
    }
    static void Guard(Chat c,CancellationToken t){
        t.ThrowIfCancellationRequested();
        if((GetAsyncKeyState(119)&0x8000)!=0)throw new OperationCanceledException();
        var now=c.Group==null?Inspect(c.Handle):(MainChat.IsMain(c.Handle)?c:null);
#if SIMULATOR
        if(GetForegroundWindow()!=c.Handle)Console.WriteLine("Focus: "+GetForegroundWindow()+" "+Caption(GetForegroundWindow(),true));
#endif
        if(now==null||now.Id!=c.Id||GetForegroundWindow()!=c.Handle||IsIconic(c.Handle))
            throw new Exception("窗口发生变化或未在前台，已停止。");
        foreach(var k in new[]{1,2,16,17,18,91,92})if((GetAsyncKeyState(k)&0x8000)!=0)
            throw new Exception("检测到其他键鼠操作，已停止。");
    }
    static void Press(Chat c,CancellationToken t,int vk,bool ctrl){
        Guard(c,t);
        if(ctrl)Send(K(17,false),K(vk,false),K(vk,true),K(17,true));
        else Send(K(vk,false),K(vk,true));
    }
    static Point FocusBox(Chat c,CancellationToken t){
        Guard(c,t);
        Rectangle r;
        double scale=GetDpiForWindow(c.Handle)/96.0;
        if(!GetClientRect(c.Handle,out r)||scale<=0||r.Width<320*scale||r.Height<260*scale)
            throw new Exception("窗口过小，请放大独立聊天窗口。");
        var p=new Point((int)Math.Min(133*scale,r.Width*.36),r.Height-(int)(68*scale));
        if(c.Group!=null)p=new Point((int)(r.Width*.66),r.Height-(int)(65*scale));
        if(!ClientToScreen(c.Handle,ref p)||GetAncestor(WindowFromPoint(p),2)!=c.Handle||!SetCursorPos(p.X,p.Y))
            throw new Exception("聊天输入区被遮挡，请移开其他窗口。");
        Guard(c,t);
        Point mouse;
        if(!GetCursorPos(out mouse)||mouse!=p||GetAncestor(WindowFromPoint(mouse),2)!=c.Handle)
            throw new Exception("鼠标位置变化，已停止。");
        Send(M(2),M(4));
        return p;
    }
    static async Task<string> ReadBox(Chat c,CancellationToken t){
        Guard(c,t);
        Forms.Clipboard.Clear();
        Press(c,t,65,true);
        await Task.Delay(100,t);
        Press(c,t,67,true);
        await Task.Delay(250,t);
        Guard(c,t);
        if(Forms.Clipboard.ContainsText())return Forms.Clipboard.GetText();
        var data=Forms.Clipboard.GetDataObject();
        if(data!=null&&data.GetFormats(false).Length!=0)throw new Exception("检测到非文字内容，请检查输入框。");
        return "";
    }
    static string LineEnds(string s){return s.Replace("\r\n","\n").Replace('\r','\n');}
    public sealed class SkippedBeforeInput : Exception {
        public SkippedBeforeInput(DirectoryReader.IdentityFailure e):base(e.Message,e){}
    }
    public static async Task Deliver(Chat c,string message,bool ctrl,CancellationToken t,Action<string> phase,Bitmap[] photos){
        t.ThrowIfCancellationRequested();
        DirectoryReader directory=null;
        if(c.Group!=null){
            Check(c);
            if(!await MainChat.Raise(c.Handle))throw new Exception("微信不在前台。");
            directory=new DirectoryReader(c.Handle,t,true);
            phase("正在打开群聊，尚未发送");

            try{await Task.Run(()=>directory.Navigate(c.Group),t);}
            catch(DirectoryReader.IdentityFailure e){throw new SkippedBeforeInput(e);}
            phase("已进入群聊，尚未发送");
        }else{
            Raise(c);
            await Task.Delay(550,t);
        }
        Point original; GetCursorPos(out original);
        var click=FocusBox(c,t);
        try {
            await Task.Delay(190,t);
            var before=await ReadBox(c,t);
            if(before.Length!=0){
                Press(c,t,39,false);
                throw new Exception("输入框内已有内容，请先处理草稿。");
            }
            Guard(c,t);
            // Collapse a selection if the chat did not copy a pending draft.
            Press(c,t,39,false);
            await Task.Delay(90,t);
            Guard(c,t);

            Guard(c,t);
            var record=phase;
            int index=0;
            foreach(var photo in photos??new Bitmap[0]){
                index++;
                phase=value=>record("第 "+index+" 张 / "+photos.Length+" · "+value);
                phase("正在粘贴图片，请检查草稿");
                Forms.Clipboard.SetImage(photo);
                Press(c,t,86,true);
                await Task.Delay(850,t);
                Forms.Clipboard.Clear();
                Press(c,t,65,true);
                await Task.Delay(120,t);
                Press(c,t,67,true);
                await Task.Delay(430,t);
                Guard(c,t);
                using(var copy=Forms.Clipboard.GetImage()){
                    if(copy==null||copy.Width!=photo.Width||copy.Height!=photo.Height)
                        throw new Exception("未能从微信输入框读回图片，未按发送键。请检查草稿。");
                }
                Press(c,t,39,false);
                await Task.Delay(120,t);
                Point pos;
                if(!GetCursorPos(out pos)||pos!=click||GetAncestor(WindowFromPoint(pos),2)!=c.Handle)
                    throw new Exception("鼠标或窗口位置变化，未发送图片。");
                phase("图片提交状态不明，请检查微信");
                Press(c,t,13,ctrl);
                await Task.Delay(1200,t);
                if((await ReadBox(c,t)).Length!=0)throw new Exception("发送图片后仍有草稿，已停止。");
                phase("图片已按发送键，输入框已清空");
                if(index<photos.Length)continue;
                if(string.IsNullOrWhiteSpace(message))return;
                var previous=phase;
                phase=value=>previous("图片已按发送键，文字"+value);
            }
            Forms.Clipboard.SetText(message);
            if(Forms.Clipboard.GetText()!=message)throw new Exception("剪贴板被占用。");
            phase("已尝试粘贴，请检查草稿");
            Press(c,t,86,true);
            await Task.Delay(370,t);
            var pasted=await ReadBox(c,t);
            if(LineEnds(pasted)!=LineEnds(message))throw new Exception("粘贴内容未通过核对，未按发送键。");
            Press(c,t,39,false);
            await Task.Delay(140,t);
            Check(c);

            Point now;
            #if SIMULATOR
            GetCursorPos(out now);Console.WriteLine("click="+click+" current="+now+" under="+GetAncestor(WindowFromPoint(now),2)+" target="+c.Handle);
#endif
            if(!GetCursorPos(out now)||now!=click||GetAncestor(WindowFromPoint(now),2)!=c.Handle)
                throw new Exception("鼠标或窗口位置变化，未按发送键。");
            phase("提交状态不明，请先到微信核实");
            Press(c,t,13,ctrl);
            await Task.Delay(850,t);
            if((await ReadBox(c,t)).Length!=0)throw new Exception("输入框仍有内容，请检查微信发送快捷键和草稿。");
            phase("已按发送键，输入框已清空");
        } finally {
            Point now;
            if(GetCursorPos(out now)&&now==click)SetCursorPos(original.X,original.Y);
        }
    }
}

sealed class ClipboardBackup {
    readonly Forms.DataObject saved=new Forms.DataObject();
    readonly bool empty;
    public ClipboardBackup(){
        var data=Forms.Clipboard.GetDataObject();
        if(data==null||data.GetFormats(false).Length==0){empty=true;return;}
        foreach(string f in data.GetFormats(false)){
            try{
                var value=data.GetData(f,false);
                if(value is string||value is string[]||value is byte[]) saved.SetData(f,false,value);
                else if(value is Image)saved.SetData(f,false,new Bitmap((Image)value));
                else if(value is System.IO.MemoryStream)saved.SetData(f,false,new System.IO.MemoryStream(((System.IO.MemoryStream)value).ToArray()));
            }catch{}
        }
        if(saved.GetFormats(false).Length==0)throw new Exception("无法暂存当前剪贴板，请先保存其中的内容。");
    }
    public void Restore(){if(empty)Forms.Clipboard.Clear();else Forms.Clipboard.SetDataObject(saved,true,6,80);}
}





