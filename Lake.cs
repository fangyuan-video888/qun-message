using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

partial class App {
    static DrawingBrush Lake(bool night){
        var rnd=new Random(738);
        var group=new DrawingGroup();
        Func<string,SolidColorBrush> brush=ColorOf;
        Func<string,string,LinearGradientBrush> fade=(a,b)=>new LinearGradientBrush(brush(a).Color,brush(b).Color,90);
        using(var d=group.Open()){
            Action<string,string> path=(fill,data)=>d.DrawGeometry(brush(fill),null,Geometry.Parse(data));
            Action<double,double,double,double,string,double> line=(x,y,u,v,c,t)=>d.DrawLine(new Pen(brush(c),t),new Point(x,y),new Point(u,v));
            d.DrawRectangle(fade(night?"#172B63":"#82BAFA",night?"#AC86B2":"#FFE2C7"),null,new Rect(0,0,900,202));
            var glow=new RadialGradientBrush(brush(night?"#9EE8EEFF":"#FFFFE5AE").Color,brush("#00FFDFBE").Color);
            d.DrawEllipse(glow,null,new Point(655,112),295,192);
            for(int i=0;i<29;i++){
                double x=rnd.Next(300,900),y=rnd.Next(12,110);
                line(x,y,x+rnd.Next(40,215),y-3,"#45FFF2DE",rnd.NextDouble()*1.6);
            }
            d.DrawEllipse(brush(night?"#EAF4FF":"#FFFADE"),null,new Point(655,88),29,35);
            d.DrawRectangle(fade(night?"#8686BE":"#F9C6AD",night?"#324781":"#7197DC"),null,new Rect(0,133,900,69));
            for(int i=0;i<480;i++){
                double y=133+rnd.NextDouble()*69,x=320+rnd.NextDouble()*580;
                line(x,y,x+4+rnd.NextDouble()*85,y,"#36F0FAFF",rnd.NextDouble()*1.3);
                if(i%3==0){
                    x=655+(rnd.NextDouble()-.5)*(y-110)*1.7;
                    line(x-9,y,x+rnd.Next(23),y,night?"#62E4EFFF":"#8FFFF3BC",rnd.NextDouble()*1.7);
                }
            }
            Action<string,double[],double,bool> hill=(col,knots,baseY,trees)=>{
                var geo=new StreamGeometry();
                using(var p=geo.Open()){
                    p.BeginFigure(new Point(knots[0],baseY),true,true);
                    double noise=0;
                    for(int i=0;i<knots.Length-2;i+=2){
                        double a=knots[i],b=knots[i+2];
                        for(double x=a;x<b;x+=1.4){
                            noise=noise*.85+(rnd.NextDouble()-.5)*3;
                            double y=knots[i+1]+(knots[i+3]-knots[i+1])*(x-a)/(b-a)+noise;
                            p.LineTo(new Point(x,y),true,false);
                            if(trees&&rnd.NextDouble()<.51){
                                double h=(rnd.NextDouble()*17+4)*Math.Min(1,(baseY-y)/40);
                                if(h>1){
                                    p.LineTo(new Point(x+1,y-h),true,false);
                                    p.LineTo(new Point(x+2.6,y+1),true,false);
                                }
                            }
                        }
                    }
                    p.LineTo(new Point(knots[knots.Length-2],baseY),true,false);
                }
                d.DrawGeometry(brush(col),null,geo);
            };
            hill(night?"#6C6CAB":"#B4B7E9",new double[]{0,65,245,98,355,60,410,88,458,71,490,99,512,94,575,126,599,116,639,134},134,false);
            hill(night?"#7068A5":"#D9AED5",new double[]{673,134,715,103,752,115,799,74,820,83,900,42},134,false);
            hill(night?"#53578F":"#8E9FE6",new double[]{0,117,222,61,318,93,342,74,443,119,492,110,555,140},140,false);
            hill(night?"#384981":"#7E88D3",new double[]{700,142,771,104,788,112,854,54,873,72,900,56},142,false);
            hill(night?"#2B3971":"#556FC3",new double[]{0,66,240,78,348,108,393,107,443,135,500,144,539,156},157,true);
            hill(night?"#223865":"#435FAD",new double[]{735,159,789,138,845,123,900,87},159,true);
            hill(night?"#132551":"#2A509C",new double[]{0,98,200,110,312,134,395,155,454,187,492,202},203,true);
            hill(night?"#0D2049":"#1B377F",new double[]{707,202,784,183,842,151,899,106,902,90},203,true);
            for(int i=0;i<28;i++){
                double x=798+rnd.Next(105),y=192-(x-798)*.66,h=(x-791)*(.21+rnd.NextDouble()*.57);
                var tree=new StreamGeometry();
                using(var p=tree.Open()){
                    p.BeginFigure(new Point(x,y-h),true,true);
                    for(int k=1;k<=8;k++){
                        p.LineTo(new Point(x-k*h*.015,y-h+k*h*.14),true,false);
                        p.LineTo(new Point(x-k*h*.006,y-h+k*h*.12),true,false);
                    }
                    p.LineTo(new Point(x+h*.115,y+6),true,false);
                }
                d.DrawGeometry(brush(night?"#09193B":"#122C6E"),null,tree);
            }
            path("#26376B","M590,167 L619,167 613,171 596,171Z");
            path("#FFFFED","M605,141 L605,165 594,165 Z");
            path("#FFF1D1","M607,146 L607,165 616,165Z");
            line(605,140,605,167,"#7C6580",.7);
            line(596,173,614,173,"#7F3F5393",1.5);
            foreach(var pt in new[]{new Point(492,43),new Point(519,35),new Point(535,29),new Point(556,49),new Point(743,61),new Point(762,52)}){
                d.PushTransform(new TranslateTransform(pt.X,pt.Y));
                path(night?"#F4E9FF":"#334F83","M-8,-3 Q-2,-3 0,1 Q2,-4 9,-5 Q3,-3 0,3 Q-3,-2 -8,-3Z");
                d.Pop();
            }
            var mist=new LinearGradientBrush();
            mist.StartPoint=new Point(0,0);mist.EndPoint=new Point(1,0);
            string sky=night?"1B315A":"E1F2FF";
            foreach(var pair in new[]{Tuple.Create(0.0,"FF"),Tuple.Create(.21,"FA"),Tuple.Create(.37,"B5"),Tuple.Create(.57,"00")})
                mist.GradientStops.Add(new GradientStop(brush("#"+pair.Item2+sky).Color,pair.Item1));
            d.DrawRectangle(mist,null,new Rect(0,0,900,202));
        }
        var result=new DrawingBrush(group){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,900,202),Stretch=Stretch.Fill};
        result.Freeze();return result;
    }
    void NavState(){
        if(demo)L("notice").Text="示例群只用于演示，不会操作微信或发送真实消息。";
        foreach(string key in new[]{"home","source","mode","practice"}){
            bool active=key=="home"?Live:key=="source"?Picking:key=="practice"?demo:!Live&&!Picking&&!demo;
            B(key).Tag=active?"on":"off";
        }
        L("headline").Text=Live?"群聊群发":Picking?"常用分组":demo?"模拟体验":"独立窗口";
        L("sub").Text=Live?"读取后默认全选，可取消勾选。点击开始群发后倒计时 3 秒":Picking?"管理常用名单，按清单在微信中转发":demo?"仅使用示例群聊，不会操作微信":"在微信双击群聊打开独立窗口，再刷新列表";
    }
    void LakeInit(){
        N<Border>("sky").Background=Lake(false);
        B("home").Click+=delegate{if(!Live){demo=false;live=book=true;SyncMode();}};
        B("photo").Click+=delegate{
            if(photo!=null){SetPhoto(null);return;}
            var picker=new Microsoft.Win32.OpenFileDialog{Filter="图片|*.png;*.jpg;*.jpeg;*.bmp"};
            if(picker.ShowDialog(main)!=true)return;
            try{using(var source=System.Drawing.Image.FromFile(picker.FileName))SetPhoto(new System.Drawing.Bitmap(source));}
            catch{Status("图片读取失败，请检查图片文件。");}
        };
        B("paste").Click+=delegate{try{
            if((Live||demo)&&System.Windows.Forms.Clipboard.ContainsImage()){
                using(var src=System.Windows.Forms.Clipboard.GetImage())SetPhoto(new System.Drawing.Bitmap(src));
                return;
            }
            if(Clipboard.ContainsText()){var box=X("body");int pos=box.SelectionStart;var str=Clipboard.GetText();box.SelectedText=str;box.Select(pos+str.Length,0);box.Focus();}else Status("剪贴板中没有文字。");}catch{Status("剪贴板正忙，请稍后重试。");}};
        B("preferences").Click+=delegate{N<System.Windows.Controls.Primitives.Popup>("settings").IsOpen=true;};
        B("history").ToolTip="查看最近一次任务的发送记录";
        B("help").ToolTip="查看当前模式的说明";
        B("sun").Click+=delegate{Theme(false);};B("moon").Click+=delegate{Theme(true);};
        Theme(false);
    }
    void Theme(bool dark){
        var values=dark?new[]{"#101B31","#182842","#E3EAFF","#A7BCDF","#304665","#233A5A","#8FBAFF","#253E66","#101D35"}:
            new[]{"#F4F7FD","#FFFFFF","#102D59","#59719A","#DCE6F6","#F1F6FE","#195AD9","#E7F0FF","#FBFCFF"};
        int i=0;
        foreach(var key in new[]{"page","paper","ink","muted","edge","soft","blue","pale","hover"})main.Resources[key]=ColorOf(values[i++]);
        B("sun").Tag=dark?"off":"on";B("moon").Tag=dark?"on":"off";
        N<Border>("sky").Background=Lake(dark);
    }
}
