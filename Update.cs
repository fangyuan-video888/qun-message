using System;
using System.Net;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using System.Windows;
[assembly:AssemblyVersion("1.0.2.0")]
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
            if(v<=new Version("1.0.2")){Status("已是最新版本");return;}
            var asset=r.assets.Single(a=>a.name=="QunMessage.zip");
            if(cancel!=null)return;
            var save=new Microsoft.Win32.SaveFileDialog{Title="下载新版本 "+r.tag_name,FileName="QunMessage-"+r.tag_name+".zip",Filter="ZIP|*.zip"};
            if(save.ShowDialog(main)!=true){Status("已取消更新");return;}
            var bin=await net.DownloadDataTaskAsync("https://github.com/fangyuan-video888/qun-message/releases/download/"+r.tag_name+"/QunMessage.zip");
            using(var hash=SHA256.Create())if("sha256:"+BitConverter.ToString(hash.ComputeHash(bin)).Replace("-","").ToLowerInvariant()!=asset.digest)throw new InvalidDataException("更新校验失败");
            File.WriteAllBytes(save.FileName,bin);
            Status("更新包已校验，请解压到新目录后打开。");
        }
    }catch(WebException e){var resp=e.Response as HttpWebResponse;Status(resp!=null&&resp.StatusCode==HttpStatusCode.NotFound?"暂无公开发行版":"无法连接 GitHub，请稍后再试");}
    catch(Exception e){Status("更新未完成。"+e.Message);}
    finally{B("upgrade").IsEnabled=true;}
 }
}


