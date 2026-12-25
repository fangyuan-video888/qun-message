using System.IO.Compression;
using System.Collections.Generic;
using System.Diagnostics;
using System;
using System.Net;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using System.Windows;
[assembly:AssemblyVersion("1.0.3.0")]
partial class App {
 class Asset{public string name{get;set;}public string digest{get;set;}}
 class Release{public string tag_name{get;set;}public Asset[] assets{get;set;}}
 async void CheckUpdate(){
    if(cancel!=null)return;
    B("upgrade").IsEnabled=false;
    try{
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        using(var net=new WebClient()){
            net.Headers["User-Agent"]="QunMessage/1.0";
            Status("正在检查 GitHub 更新…");
            string raw;
            try{raw=await net.DownloadStringTaskAsync("https://github.com/fangyuan-video888/qun-message/releases/latest/download/update.json");}
            catch(WebException){raw=null;} if(raw==null){raw=await net.DownloadStringTaskAsync("https://api.github.com/repos/fangyuan-video888/qun-message/releases/latest");}
            var r=new JavaScriptSerializer().Deserialize<Release>(raw);
            Version v;
            if(!Version.TryParse(r.tag_name.TrimStart('v'),out v)||r.tag_name!="v"+v.ToString())throw new InvalidDataException();
            if(v<=new Version("1.0.3")){Status("已是最新版本");return;}
            var asset=r.assets.Single(a=>a.name=="QunMessage.zip");
            if(cancel!=null)return;
            if(!main.IsVisible||main.OwnedWindows.Count!=0)return;
            if(MessageBox.Show(main,"发现 "+r.tag_name+"，是否自动下载并覆盖当前版本？安装后将重启，未保存的草稿会丢失。","在线更新",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes){Status("已取消更新");return;}
            main.IsEnabled=false;
            Status("正在下载并校验 "+r.tag_name);
            var bin=await net.DownloadDataTaskAsync("https://github.com/fangyuan-video888/qun-message/releases/download/"+r.tag_name+"/QunMessage.zip");
            using(var hash=SHA256.Create())if("sha256:"+BitConverter.ToString(hash.ComputeHash(bin)).Replace("-","").ToLowerInvariant()!=asset.digest)throw new InvalidDataException("更新校验失败");
            if(!main.IsVisible||cancel!=null)return;
            var root=AppDomain.CurrentDomain.BaseDirectory;
            Install(root,bin,v,exe=>{
                if(Process.Start(new ProcessStartInfo(exe,"--updated"){WorkingDirectory=root,UseShellExecute=false})==null)
                    throw new IOException("无法启动新版");
            });
            main.Close();
        }
    }catch(WebException e){var resp=e.Response as HttpWebResponse;Status(resp!=null&&resp.StatusCode==HttpStatusCode.NotFound?"暂无公开发行版":"无法连接 GitHub，请稍后再试");}
    catch(Exception e){Status("更新未完成。"+e.Message);}
    finally{main.IsEnabled=true;B("upgrade").IsEnabled=true;}
 }

 internal static void Install(string root,byte[] bin,Version version,Action<string> launch){
    const string app="群消息助手.exe";
    string[] names={"Microsoft.Web.WebView2.Core.dll","Microsoft.Web.WebView2.Wpf.dll","Microsoft.Web.WebView2.WinForms.dll","WebView2Loader.dll","README.md","CHANGELOG.md","LICENSE.txt","NOTICE.txt",app};
    var files=new Dictionary<string,byte[]>();
    using(var archive=new ZipArchive(new MemoryStream(bin),ZipArchiveMode.Read)){
        foreach(var entry in archive.Entries){
            if(!names.Contains(entry.FullName)||entry.Length>32000000||entry.Length<=0)throw new InvalidDataException("无效的更新文件");
            using(var input=entry.Open())using(var data=new MemoryStream()){
                input.CopyTo(data);files.Add(entry.FullName,data.ToArray());
            }
        }
    }
    if(files.Count!=names.Length)throw new InvalidDataException("更新包不完整");
    var stage=Directory.CreateDirectory(Path.Combine(root,".update-"+Guid.NewGuid().ToString("N"))).FullName;
    var backup=Directory.CreateDirectory(Path.Combine(stage,"backup")).FullName;
    foreach(var name in names)File.WriteAllBytes(Path.Combine(stage,name),files[name]);
    if(AssemblyName.GetAssemblyName(Path.Combine(stage,app)).Version!=new Version(version.Major,version.Minor,version.Build,0))
        throw new InvalidDataException("更新包版本错误");
    var moved=new Stack<string>();
    try{
        foreach(var name in names){
            string old=Path.Combine(root,name),next=Path.Combine(stage,name);
            if(File.Exists(old)){
                if(File.ReadAllBytes(old).SequenceEqual(files[name])){File.Delete(next);continue;}
                File.Move(old,Path.Combine(backup,name));
            }
            moved.Push(name);
            File.Move(next,old);
        }
        launch(Path.Combine(root,app));
    }catch{
        while(moved.Count>0){
            string name=moved.Pop(),old=Path.Combine(root,name),saved=Path.Combine(backup,name);
            if(File.Exists(old))File.Move(old,Path.Combine(stage,name));
            if(File.Exists(saved))File.Move(saved,old);
        }
        throw;
    }
 }
}
