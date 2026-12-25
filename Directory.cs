using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Windows.Media.Imaging;

class GroupRow {
    public string Name;
    public BitmapImage Picture;

    public byte[] TextShape;
    public int Y;
    public int Index;
    public bool Duplicate;

}
sealed partial class DirectoryReader {
    [DllImport("user32.dll")]static extern bool GetClientRect(IntPtr h,out Rectangle r);
    [DllImport("user32.dll")]static extern bool PrintWindow(IntPtr h,IntPtr dc,uint flags);
    [DllImport("user32.dll")]static extern bool PostMessage(IntPtr h,int m,IntPtr w,IntPtr l);
    [DllImport("user32.dll")]static extern bool ClientToScreen(IntPtr h,ref Point p);
    [DllImport("user32.dll")]static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32.dll")]static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")]static extern bool ShowWindow(IntPtr h,int n);
    public readonly IntPtr Handle;
    readonly CancellationToken token;
    readonly double scale;
    int width,height;
    bool foreground;
    public DirectoryReader(IntPtr h,CancellationToken t,bool focus){
        token=t;Handle=h;foreground=focus;scale=GetDpiForWindow(h)/120.0;
        if(scale<.78||scale>2.1)throw new Exception("请使用常规显示缩放。");
    }
    void Guard(){
        token.ThrowIfCancellationRequested();
        if(!MainChat.IsMain(Handle)||IsIconic(Handle)||foreground&&Desktop.GetForegroundWindow()!=Handle)
            throw new Exception("微信已切换或最小化，操作停止。");
        Rectangle r;
        if(!GetClientRect(Handle,out r)||r.Width<820*scale||r.Height<600*scale||width>0&&(r.Width!=width||r.Height!=height))
            throw new Exception("请放大微信主窗口，操作时不要调整大小。");
        width=r.Width;height=r.Height;
    }
    int S(double px){return (int)Math.Round(px*scale);}
    Bitmap Capture(){
        Guard();
        var b=new Bitmap(width,height,PixelFormat.Format32bppRgb);
        using(var g=Graphics.FromImage(b)){
            var dc=g.GetHdc();bool ok=PrintWindow(Handle,dc,3);g.ReleaseHdc(dc);
            if(!ok){b.Dispose();throw new Exception("无法读取微信界面，请恢复微信窗口。");}
        }
        return b;
    }
    void Post(int msg,int key,int x,int y){
        if(!PostMessage(Handle,msg,new IntPtr(key),new IntPtr((x&65535)|(y<<16))))throw new Exception("微信没有响应。");
    }
    void Click(int x,int y){
        Guard();
        if(x<0||y<0||x>=width||y>=height)throw new Exception("窗口布局发生变化。");
        Post(513,1,x,y);Post(514,0,x,y);
        Pause(370);
    }
    void Pause(int ms){if(token.WaitHandle.WaitOne(ms))token.ThrowIfCancellationRequested();}
    void Scroll(int ticks){
        Guard();Point p=new Point(S(201),height/2);ClientToScreen(Handle,ref p);
        for(int i=0;i<Math.Abs(ticks);i++){
            Guard();Post(522,(ticks<0?120:-120)<<16,p.X,p.Y);Pause(65);
        }
        Pause(390);
    }
    static bool Green(Color c){return c.G-c.R>82&&c.G>130&&c.G-c.B>22;}
    bool OnContacts(Bitmap b){
        int count=0;
        for(int y=S(188);y<=S(214);y+=2)for(int x=S(25);x<S(54);x+=2)if(Green(b.GetPixel(x,y)))count++;
        
        return count>9;
    }
    // Return 1 for expanded, -1 for collapsed and 0 for no arrow.
    int Arrow(Bitmap b,int y){
        int left=width,right=0,top=height,bottom=0;
        for(int j=y-S(10);j<=y+S(10);j++)for(int i=S(94);i<S(116);i++){
            Color c=b.GetPixel(i,j);
            if(c.R<178&&Math.Abs(c.G-c.R)<22){
                left=Math.Min(left,i);right=Math.Max(right,i);top=Math.Min(top,j);bottom=Math.Max(bottom,j);
            }
        }
        if(right-left<S(5)||bottom-top<S(5))return 0;
        return right-left>bottom-top?1:-1;
    }
    static byte[] Bytes(Bitmap b){
        var lockData=b.LockBits(new Rectangle(0,0,b.Width,b.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        try{
            byte[] data=new byte[lockData.Stride*b.Height];
            Marshal.Copy(lockData.Scan0,data,0,data.Length);return data;
        }finally{b.UnlockBits(lockData);}
    }
    static string Read(Bitmap src,Rectangle r,bool invert,int factor=2){
        using(var dst=new Bitmap(Math.Min(3050,r.Width*factor),r.Height*factor,PixelFormat.Format32bppArgb)){
            using(var g=Graphics.FromImage(dst)){
                g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.DrawImage(src,new Rectangle(0,0,dst.Width,dst.Height),r,GraphicsUnit.Pixel);
            }
            var data=Bytes(dst);
            for(int i=0;i<data.Length;i+=4){
                int x=invert?255-data[i+2]:data[i+2];
                byte v=(byte)Math.Max(0,Math.Min(255,(x-45)*1.6));
                data[i]=data[i+1]=data[i+2]=v;data[i+3]=255;
            }
            string label=string.Join("",LocalGroups.Recognize(data,dst.Width,dst.Height)).Trim();

            return label;
        }
    }
    bool Top(Bitmap b){
        if(!OnContacts(b)||Arrow(b,S(189))==0)return false;
        var label=Read(b,new Rectangle(S(115),S(169),S(101),S(39)),false);

        return label.Contains("新的朋友");
    }
    void Home(){
        using(var first=Capture())if(!OnContacts(first))Click(S(37),S(201));
        using(var check=Capture())if(!OnContacts(check))throw new Exception("没有识别到通讯录，请打开微信通讯录后重试。");
        for(int i=0;i<120;i++){
            using(var b=Capture()){
                if(Top(b)){
                    if(Arrow(b,S(189))==1)Click(S(104),S(189));
                    using(var page=Capture()){
                        if(!OnContacts(page)||!Read(page,new Rectangle(S(116),S(214),S(110),S(40)),false).Contains("群聊"))
                            throw new Exception("没有找到群聊栏目，请展开通讯录里的群聊。");
                        int arrow=Arrow(page,S(234));
                        if(arrow==-1)Click(S(104),S(234));
                    }
                    using(var after=Capture())if(Arrow(after,S(234))!=1)throw new Exception("无法展开群聊列表。");
                    return;
                }
            }
            Scroll(-8);
            if(i==1){using(var b=Capture())if(!OnContacts(b))throw new Exception("请将微信通讯录滚动到顶部。");}
        }
        throw new Exception("请把通讯录滚到顶部再试。");
    }

    bool IsEnd(Bitmap b,int cy){
        if(cy+S(14)>=height)return false;
        for(int row=cy-S(25);row<=cy+S(12);row+=2){
            if(row<=S(165))continue;
            if(Arrow(b,row)!=0)return true;
        }
        return false;
    }
    int Center(Bitmap b,int y){
        bool inverse=Green(b.GetPixel(S(86),y));
        int min=y+S(21),max=y-S(21);
        for(int j=y-S(20);j<=y+S(20);j++){
            for(int x=S(165);x<S(352);x+=2){
                int r=b.GetPixel(x,j).R;
                if(inverse?r>185:r<143){min=Math.Min(min,j);max=Math.Max(max,j);break;}
            }
        }
        return max>=min&&(max-min)<S(30)?(min+max+1)/2:y;
    }
    byte[] NamePixels(Bitmap b,int y,bool inverse){
        int w=S(196),h=S(36);
        var data=new byte[w*h];
        for(int i=0;i<h;i++)for(int j=0;j<w;j++){
            var c=b.GetPixel(S(164)+j,y-S(18)+i);
            data[i*w+j]=(byte)((inverse?c.R>140:c.R<142)?1:0);
        }
        return data;
    }
    static string Key(string value){
        return Regex.Replace((value??"").Normalize(System.Text.NormalizationForm.FormKC),@"\s+","").ToUpperInvariant();
    }
    bool RowMatches(GroupRow current,GroupRow selected){
        string a=Key(current.Name),b=Key(selected.Name);
        if(b.Length==0)return false;
        if(a==b)return true;
        if(Regex.Replace(a,@"\D","")!=Regex.Replace(b,@"\D",""))return false;
        return SameDisplay(current.TextShape,selected.TextShape);
    }
    bool SameDisplay(byte[] a,byte[] b){
        if(a==null||b==null||a.Length!=b.Length)return false;
        int w=S(196),h=S(36);
        for(int move=-S(3);move<=S(3);move++){
            int mismatch=0,ink=0;
            for(int i=S(3);i<h-S(3);i++)for(int x=0;x<w;x++){
                byte p=a[i*w+x],q=b[(i+move)*w+x];
                if(p!=q)mismatch++;
                if(p+q>0)ink++;
            }
            if(ink>40&&mismatch*100<=ink*17)return true;
        }
        return false;
    }
    GroupRow Item(Bitmap b,int y){
        y=Center(b,y);
        var row=new GroupRow{Y=y};
        bool invert=Green(b.GetPixel(S(87),y));
        row.TextShape=NamePixels(b,y,invert);
        row.Name=Read(b,new Rectangle(S(160),y-S(21),S(205),S(42)),invert);
        using(var crop=b.Clone(new Rectangle(S(115),y-S(24),S(246),S(48)),PixelFormat.Format24bppRgb))
        using(var stream=new MemoryStream()){
            crop.Save(stream,ImageFormat.Png);stream.Position=0;
            row.Picture=new BitmapImage();row.Picture.BeginInit();row.Picture.CacheOption=BitmapCacheOption.OnLoad;row.Picture.StreamSource=stream;row.Picture.EndInit();row.Picture.Freeze();
        }
        return row;
    }
    int Shift(Bitmap prev,Bitmap next){
        int best=-1;double error=1e8;
        int bottom=height-S(13),top=height-S(186);
        for(int d=0;d<=height-S(350);d++){
            long total=0;
            for(int x=S(123);x<=S(154);x+=S(6))for(int y=top;y<bottom;y+=S(5)){
                Color a=prev.GetPixel(x,y),b=next.GetPixel(x,y-d);
                total+=Math.Abs(a.R-b.R)+Math.Abs(a.B-b.B)+Math.Abs(a.G-b.G);
            }
            if(total<error){best=d;error=total;}
        }
        if(error>15000)throw new Exception("列表滚动时位置发生变化，已暂停读取。");
        return best;
    }
    public List<GroupRow> Scan(Action<int> report,GroupRow target=null,int limit=int.MaxValue){
        Home();
        var rows=new List<GroupRow>();
        Bitmap page=Capture();int moved=0;
        try{
            for(int i=0;i<600;i++){
                Guard();
                if(!OnContacts(page))throw new Exception("已离开微信通讯录。");
                while(rows.Count<limit){
                    int y=S(290+67.5*rows.Count)-moved;
                    if(y+S(26)>=height)break;
                    if(y<S(177))throw new Exception("翻页时未能核对行位置，请重新读取。");
                    if(IsEnd(page,y)){
#if DIRECTORY_TEST
                        Console.WriteLine("section end "+rows.Count);
#endif
                        return rows;
                    }
                    int corrected=Center(page,y);
                    if(Math.Abs(corrected-y)>S(3)&&Math.Abs(corrected-y)<S(12)){
                        moved+=y-corrected;y=corrected;
                    }
                    if(target!=null&&rows.Count!=target.Index){rows.Add(null);continue;}
                    GroupRow next=Item(page,y);next.Index=rows.Count;
                    if(target!=null){
                        if(!RowMatches(next,target))throw new IdentityFailure("列表群名与所选群不同，请重新读取。");
                        return new List<GroupRow>{next};
                    }
                    rows.Add(next);report(rows.Count);token.ThrowIfCancellationRequested();
                }
                if(rows.Count>=limit)return rows;
                Scroll(height>=S(780)?3:2);
                var after=Capture();
                int shift;
                try{shift=Shift(page,after);}catch{after.Dispose();throw;}
                page.Dispose();page=after;
                if(shift<2){Console.WriteLine("scroll stopped");return rows;}
                moved+=shift;
            }
            return rows;
        }finally{page.Dispose();}
    }
    public static void Mark(List<GroupRow> rows){
        foreach(var g in rows.GroupBy(r=>Key(r.Name),StringComparer.OrdinalIgnoreCase)){
            bool dup=g.Count()>1||string.IsNullOrWhiteSpace(g.Key)||g.Key.Contains("…")||g.Key.Contains("...");
            foreach(var r in g)r.Duplicate=dup;
        }
    }
    Point Entry(GroupRow row){
        Guard();
        using(var b=Capture()){
            if(!OnContacts(b)||!Green(b.GetPixel(S(88),row.Y)))throw new Exception("微信未选中目标群，已停止。");
            return FindEntry(b);
        }
    }
    int divider;
    int Split(Bitmap b){
        // Locate the vertical boundary between the gray navigation pane and the chat area.
        int best=0,score=0;
        for(int x=S(265);x<width-S(320);x++){
            int n=0;
            for(int y=S(106);y<height-S(14);y+=S(13)){
                int a=b.GetPixel(x-1,y).R,c=b.GetPixel(x,y).R;
                if(a<=243&&c>=246&&c-a>=6)n++;
            }
            if(n>score){score=n;best=x;}
        }
        return score>(height-S(120))/S(13)*.44?best:0;
    }
    Point FindEntry(Bitmap b){
        int boundary=Split(b);
        if(boundary==0)boundary=S(375);
        int center=(boundary+width)/2;
        int start=Math.Max(boundary+S(8),center-S(185)),end=Math.Min(width-S(10),center+S(185));
        int top=-1,bottom=0,left=width,right=0;
        var found=new System.Collections.Generic.List<Rectangle>();
        for(int y=height/2-S(105);y<=height/2+S(135);y++){
            int first=end,last=0,green=0;
            for(int x=start;x<end;x++)if(Green(b.GetPixel(x,y))){green++;first=Math.Min(first,x);last=x;}
            if(green>=S(44)&&last-first>=S(78)&&last-first<=S(133)){
                if(top<0)top=y;
                bottom=y;left=Math.Min(first,left);right=Math.Max(last,right);
            }else if(top>=0&&y-bottom>S(3)){
                if(bottom-top>=S(25)&&bottom-top<=S(53))found.Add(Rectangle.FromLTRB(left,top,right+1,bottom+1));
                top=-1;left=width;right=0;
            }
        }
        foreach(var rect in found.OrderBy(f=>Math.Abs(f.Left+f.Width/2-center))){
            int cx=rect.Left+rect.Width/2,cy=rect.Top+rect.Height/2;
            if(Math.Abs(cx-center)>S(106))continue;
            var area=new Rectangle(cx-S(62),cy-S(18),S(124),S(36));
            if(Read(b,area,true)!="进入群聊"&&Read(b,new Rectangle(rect.Left,rect.Top,rect.Width,rect.Height),true)!="进入群聊")continue;
            divider=boundary;

            return new Point(cx,cy);
        }
        throw new IdentityFailure("未识别到进入群聊按钮，请确认微信已显示群资料。");
    }
    public class IdentityFailure : Exception {
        public IdentityFailure(string reason):base(reason){}
    }
    public static BitmapImage Snapshot(Bitmap b,Rectangle box){
        using(var part=b.Clone(box,PixelFormat.Format24bppRgb))
        using(var memory=new MemoryStream()){
            part.Save(memory,ImageFormat.Png);
            memory.Position=0;
            var pic=new BitmapImage();
            pic.BeginInit();pic.CacheOption=BitmapCacheOption.OnLoad;pic.StreamSource=memory;pic.EndInit();
            pic.Freeze();return pic;
        }
    }
#if UITEST
    public void TitleTest(){
        var selectedRow=new GroupRow{Name="青蛙素材网交流群１"};
        if(!RowMatches(new GroupRow{Name="青蛙 素材网交流群1"},selectedRow)||
            RowMatches(new GroupRow{Name="青蛙素材网交流群2"},selectedRow))throw new Exception("群名匹配失败");
        Console.WriteLine("Name normalization / different numbers PASS");
        string wide=Environment.GetEnvironmentVariable("WX_WIDE");
        if(!string.IsNullOrEmpty(wide)){
            using(var sample=new Bitmap(wide)){
                width=sample.Width;height=sample.Height;
                if(S(100)==100){
                    var point=FindEntry(sample);
                    Console.WriteLine("Entry "+point+" divider "+divider);
                    if(Math.Abs(point.X-824)>3||Math.Abs(point.Y-390)>3||Math.Abs(divider-441)>2)throw new Exception("按钮定位错误");
                    using(var g=Graphics.FromImage(sample))g.FillRectangle(Brushes.White,770,366,112,52);
                    bool rejected=false;try{FindEntry(sample);}catch(IdentityFailure){rejected=true;}
                    if(!rejected)throw new Exception("未找到按钮也通过");
                }
            }
            divider=0;
        }
    }
#endif
    public static bool LeftGroup(string text){
        return Regex.IsMatch(Regex.Replace(text,@"\s+",""),@"[你您](已经|已)?(退出(了)?(该|本)?群聊|被移出(了)?(该|本)?群聊|不在(该|本)?群聊中|不再是(该|本)?群聊成员)|该群聊已解散");
    }
    public void Navigate(GroupRow desired){
        var next=Scan(n=>{},desired);
        if(next.Count!=1||next[0]==null)throw new IdentityFailure("目标群已变化，请重新读取。");
        var row=next[0];
        Click(S(145),row.Y);
        Point entry;
        try{entry=Entry(row);}catch(IdentityFailure){Pause(460);entry=Entry(row);}
        Click(entry.X,entry.Y);Pause(380);
        using(var b=Capture()){
            int x=Split(b);if(x<=0)x=S(375);
            int h=Math.Min(b.Height,S(190));
            if(x<b.Width&&LeftGroup(Read(b,new Rectangle(x,b.Height-h,b.Width-x,h),false)))
                throw new IdentityFailure("已退群、被移出或群聊已解散。");
            if(OnContacts(b))throw new IdentityFailure("微信尚未进入群聊。");
        }
    }
    public List<GroupRow> Load(Action<int> report){
        bool minimized=IsIconic(Handle);
        try{
            if(minimized){ShowWindow(Handle,4);Pause(620);}
            var rows=Scan(report);
            Mark(rows);
            return rows;
        }finally{if(minimized&&MainChat.IsMain(Handle)&&Desktop.GetForegroundWindow()!=Handle)ShowWindow(Handle,7);}
    }
#if DIRECTORY_TEST
    [DllImport("user32")] static extern bool SetProcessDPIAware();
    [STAThread]public static void Main(string[] args){SetProcessDPIAware();
        var h=MainChat.Find();
        bool mini=IsIconic(h);
        if(mini){ShowWindow(h,4);Thread.Sleep(620);}
        var reader=new DirectoryReader(h,CancellationToken.None,false);
        try{
            var rows=reader.Scan(n=>{},null,int.Parse(args[0]));
            Mark(rows);
            Console.WriteLine("rows="+rows.Count+" nonempty="+rows.Count(r=>r.Name.Length>0)+" unique="+rows.Count(r=>!r.Duplicate));
            if(rows.Count>0){
                var row=rows.Last(r=>!r.Duplicate);
                var match=reader.Scan(i=>{},row).Single();
                Console.WriteLine("row matched="+(match.Name==row.Name));reader.Click(reader.S(144),match.Y);reader.Entry(match);Console.WriteLine("entry verified");
            }
        }catch(Exception e){Console.WriteLine(e.Message+" "+e.StackTrace);Environment.ExitCode=1;}
        finally{
            try{reader.Home();reader.Click(reader.S(104),reader.S(234));reader.Click(reader.S(104),reader.S(189));reader.Click(reader.S(37),reader.S(140));}catch{}
            if(mini)ShowWindow(h,7);
        }
    }
#endif
}





