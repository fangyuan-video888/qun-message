$ErrorActionPreference="Stop"
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class TestSignal{
[DllImport("user32")]public static extern bool PostMessage(IntPtr h,uint m,IntPtr w,IntPtr l);
}
"@
$ui=[Windows.Automation.AutomationElement]
$ts=[Windows.Automation.TreeScope]::Descendants
function Find-Control($prop,$value){
 $f=[Windows.Automation.PropertyCondition]::new($prop,$value)
 for($i=0;$i -lt 15;$i++){
    $el=$root.FindFirst($ts,$f)
    if($el){return $el}
    Start-Sleep -Milliseconds 100
 }
 throw "Failed to find $value"
}
function Press-Control($name){
 $obj=Find-Control $ui::NameProperty $name
 for($wait=0;$wait -lt 30 -and !$obj.Current.IsEnabled;$wait++){Start-Sleep -Milliseconds 100}
 $obj.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
 Start-Sleep -Milliseconds 260
}
$app=Start-Process -FilePath (Resolve-Path ..\QunMessage-1.0.3\群消息助手.exe) -PassThru -WindowStyle Hidden
try{
 for($i=0;$i -lt 60;$i++){Start-Sleep -Milliseconds 200;$app.Refresh();if($app.MainWindowHandle -ne 0){break}}
 Start-Sleep -Milliseconds 600
 $app.Refresh()
 $hw=$app.MainWindowHandle
 $root=$ui::FromHandle($hw)
 if(!$root){throw "no UI"}
 Press-Control "模拟体验"
 Press-Control "全选当前"
 $box=Find-Control $ui::AutomationIdProperty "body"
 $box.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue("模拟消息")
 Press-Control "预览模拟"
 Press-Control "返回修改"
 "preview cancel OK"
 Press-Control "预览模拟"
 $ack=Find-Control $ui::NameProperty "我知道这里只会模拟发送"
 $ack.GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle()
 Press-Control "开始模拟"
 [TestSignal]::PostMessage($hw,0x312,[IntPtr]1708,[IntPtr]0)
 Start-Sleep -Milliseconds 400
 $data=($root.FindAll($ts,[Windows.Automation.PropertyCondition]::new($ui::ControlTypeProperty,[Windows.Automation.ControlType]::Edit)) | ForEach-Object {$_.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).Current.Value}) -join "|"
 if($data -notmatch '已停止'){throw "stop failed"}
 "F8 handler OK"
 Press-Control "知道了"
 Press-Control "全选当前"
 Press-Control "预览模拟"
 $ack=Find-Control $ui::NameProperty "我知道这里只会模拟发送"
 $ack.GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle()
 Press-Control "开始模拟"
 Start-Sleep -Milliseconds 3500
 $data=($root.FindAll($ts,[Windows.Automation.PropertyCondition]::new($ui::ControlTypeProperty,[Windows.Automation.ControlType]::Edit)) | ForEach-Object {$_.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).Current.Value}) -join "|"
 if($data -notmatch '模拟完成 5 / 5'){throw "batch failed"}
 "5/5 demo OK"
 Press-Control "知道了"
}finally{if(!$app.HasExited){$app.CloseMainWindow()|Out-Null; if(!$app.WaitForExit(1000)){Stop-Process -Id $app.Id}}}





