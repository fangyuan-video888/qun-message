using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Linq;
using System.Runtime.InteropServices;
using System.Collections.Generic;

static class Integration{
    [DllImport("user32")] static extern bool SetProcessDPIAware();
    [DllImport("user32")]static extern void mouse_event(uint f,int x,int y,uint d,UIntPtr ex);
    [DllImport("user32")]static extern IntPtr WindowFromPoint(Point p);
    public static int Receiver;
    static readonly string msg="本地测试：第一行\r\n第二行 🌱";
    static int total;
    static Form Fake(string title,bool ctrl,string text){
        var f=new Form{Text=title,Size=new Size(525,436),StartPosition=FormStartPosition.CenterScreen};
        var input=new TextBox{Multiline=true,Dock=DockStyle.Bottom,Height=175,Text=text};
        input.KeyDown+=delegate(object sender, KeyEventArgs e){
            if(e.KeyCode==Keys.A&&e.Control){input.SelectAll();e.SuppressKeyPress=true;return;}
            if(e.KeyCode==Keys.Enter&&e.Control==ctrl){
                e.SuppressKeyPress=true;
                if(input.Text!=msg||text.Length>0)Environment.Exit(9);
                input.Clear();total++;
            }
        };
        f.Controls.Add(input);
        f.Controls.Add(new Label{Dock=DockStyle.Top,Text="群消息助手 | 本地测试窗口，不连接微信",Height=40});
        return f;
    }
    [STAThread]static int Main(string[] args){
        SetProcessDPIAware();
        if(args.Length>0){
            var a=Fake("Mock1",false,"");
            var b=Fake("Mock2",true,"");
            var c=Fake("Mock3",false,"已有草稿");
            var d=Fake("Mock4",false,"");
            var e=Fake("Mock4",false,"");
            var timer=new System.Windows.Forms.Timer{Interval=350};
            timer.Tick+=delegate{try{if(Process.GetProcessById(int.Parse(args[0])).HasExited)Application.Exit();}catch{Application.Exit();}};
            timer.Start();
            a.FormClosed+=delegate{Application.Exit();};
            e.Show();d.Show();c.Show();b.Show();Application.Run(a);
            return total==2?0:7;
        }
        int result=1;
        var driver=new Form{Text="本地模拟测试",Size=new Size(300,155)};
        driver.Shown+=async delegate{
            var backup=new ClipboardBackup();
            var original=Clipboard.GetText();
            var child=Process.Start(new ProcessStartInfo(Application.ExecutablePath,Process.GetCurrentProcess().Id.ToString()){UseShellExecute=false});
            Receiver=child.Id;
            try{
                await Task.Delay(1000);
                driver.TopMost=true;
                await Task.Delay(100);
                var old=Cursor.Position;
                var loc=driver.PointToScreen(new Point(30,30));
                if(WindowFromPoint(loc)!=driver.Handle)throw new Exception("Test window not visible");
                Cursor.Position=loc;
                mouse_event(6,0,0,0,UIntPtr.Zero);
                await Task.Delay(250);
                Cursor.Position=old;
                driver.TopMost=false;
                var chats=Desktop.Scan();
                if(chats.Count!=5||chats.Count(c=>c.Duplicate)!=2)throw new Exception("同名测试失败");
                Console.WriteLine("dedup OK");
                var token=new CancellationTokenSource();
                await Desktop.Deliver(chats[0],msg,false,token.Token,Console.WriteLine,null);
                await Desktop.Deliver(chats[1],msg,true,token.Token,Console.WriteLine,null);
                bool blocked=false;
                try{await Desktop.Deliver(chats[2],msg,false,token.Token,Console.WriteLine,null);}
                catch(Exception e){Console.WriteLine(e.Message);blocked=e.Message.Contains("草稿");}
                if(!blocked)throw new Exception("draft test failed");
                token.CancelAfter(200);bool stopped=false;
                try{await Desktop.Deliver(chats[0],msg,false,token.Token,Console.WriteLine,null);}catch(OperationCanceledException){stopped=true;}
                if(!stopped)throw new Exception("stop test failed");
                Console.WriteLine("stop OK");
                result=0;
            }catch(Exception e){Console.WriteLine(e);}
            finally{
                backup.Restore();if(original!=Clipboard.GetText()){Console.WriteLine("clipboard failed");result=2;}
                child.CloseMainWindow();
                if(!child.WaitForExit(2000)||child.ExitCode!=0)result=3;
                driver.Close();
            }
        };
        Application.Run(driver);
        Console.WriteLine("result="+result);return result;
    }
}
