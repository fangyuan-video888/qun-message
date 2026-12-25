using System;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using Microsoft.Web.WebView2.Wpf;
using Microsoft.Web.WebView2.Core;
using Bitmap=System.Drawing.Bitmap;
partial class App {
    List<Bitmap> pictures=new List<Bitmap>();
    class Draft { public string body{get;set;} public int[] ids{get;set;} public string[] pics{get;set;} }
    static string Png(BitmapSource b){
        if(b==null)return null;
        var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(b));
        using(var m=new MemoryStream()){enc.Save(m);return "data:image/png;base64,"+Convert.ToBase64String(m.ToArray());}
    }
    static string Resource(string name){
        using(var r=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(name)))return r.ReadToEnd();
    }
    void Studio(){
        if(cancel!=null||(!Live&&!demo))return;
        var browser=new WebView2{AllowExternalDrop=true};
        var window=new Window{Owner=main,Title="群消息助手 · 图文工作台",Content=browser,Width=1100,Height=782,MinWidth=840,MinHeight=620,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        var json=new JavaScriptSerializer{MaxJsonLength=180000000};
        window.Loaded+=async delegate {
            try{
                var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"QunMessage","Studio"));
                await browser.EnsureCoreWebView2Async(env);
                var core=browser.CoreWebView2;
                core.Settings.AreDefaultContextMenusEnabled=false;
                core.Settings.AreDevToolsEnabled=false;
                bool started=false;
                core.NavigationStarting+=(s,e)=>{if(started)e.Cancel=true;started=true;};
#if UITEST
                core.NavigationCompleted+=async (sender,ev)=>{
                    await System.Threading.Tasks.Task.Delay(1500);
                    Console.WriteLine("studio loaded "+ev.IsSuccess+" "+await core.ExecuteScriptAsync("document.body.innerText.slice(0,80)"));
                    if(await core.ExecuteScriptAsync("!!document.querySelector('textarea')")!="true")Environment.Exit(19);
                    await core.ExecuteScriptAsync("document.querySelector('footer .primary').click()");
                };
#endif
                core.NewWindowRequested+=(s,e)=>e.Handled=true;
                core.WebMessageReceived+=(s,e)=>{
                    try{
                        var raw=e.TryGetWebMessageAsString();
                        if(raw=="cancel"){window.Close();return;}
                        if(raw=="ready"){
                            core.PostWebMessageAsJson(json.Serialize(new{text=X("body").Text,demo=demo,dark=(string)B("moon").Tag=="on",
                                rows=list.Select((c,i)=>new{id=i,name=c.Title,disabled=c.Duplicate,pic=c.Group==null?null:Png(c.Group.Picture)}).ToArray(),
                                selected=Enumerable.Range(0,list.Count).Where(i=>list[i].Selected).ToArray(),
                                pics=pictures.Select(b=>Png(DirectoryReader.Snapshot(b,new System.Drawing.Rectangle(0,0,b.Width,b.Height)))).ToArray()}));
                            return;
                        }
                        var d=json.Deserialize<Draft>(raw);
                        if(d.pics.Length>6||d.ids.Any(i=>i<0||i>=list.Count))throw new InvalidDataException();
                        var incoming=new List<Bitmap>();
                        try{
                            foreach(var src in d.pics){
                                using(var m=new MemoryStream(Convert.FromBase64String(src.Substring(src.IndexOf(',')+1))))
                                using(var image=new Bitmap(m))incoming.Add(new Bitmap(image));
                            }
                        }catch{foreach(var b in incoming)b.Dispose();throw;}
                        for(int i=0;i<list.Count;i++)list[i].Selected=!list[i].Duplicate&&d.ids.Contains(i);
                        X("body").Text=d.body;
                        SetPhoto(incoming.FirstOrDefault());
                        pictures.AddRange(incoming.Skip(1));
                        X("search").Clear();pendingOnly=false;Render();
                        Status("草稿已应用 · "+pictures.Count+" 张图片 · 未发送");
                        window.Close();
                    }catch(Exception err){MessageBox.Show(window,err.Message,"无法应用草稿");}
                };
                core.NavigateToString("<!doctype html><meta charset=utf-8><meta http-equiv=Content-Security-Policy content=\"default-src 'none'; img-src data: blob:; script-src 'unsafe-inline'; style-src 'unsafe-inline'\"><style>"+Resource("studio.css")+"</style><div id=root></div><script>"+Resource("studio.js").Replace("</script","<\\/script")+"</script>");
            }catch(Exception e){MessageBox.Show(window,e.Message,"无法加载工作台");window.Close();}
        };
        try{window.ShowDialog();}finally{browser.Dispose();}
    }
}
