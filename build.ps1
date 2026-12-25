$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$out=New-Item -ItemType Directory -Force '..\QunMessage-1.0.3'
if(!(Test-Path web/lib/net462)){
    Invoke-WebRequest https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/1.0.3903.40/microsoft.web.webview2.1.0.3903.40.nupkg -OutFile web.zip
    if((Get-FileHash web.zip).Hash -ne 'EF128016DD1E51C59178C827ED5B8AA3322C57AFA8675D930F8109505542AD74'){throw "SDK hash"}
    Expand-Archive web.zip web -Force
}
if(!(Test-Path node_modules)){npm ci; if($LASTEXITCODE){throw "npm ci"}}
Copy-Item CHANGELOG.md,README.md -Destination $out.FullName
node_modules\.bin\esbuild.cmd studio.jsx --bundle --minify --outfile=studio.js
if($LASTEXITCODE){throw "web build"}
Copy-Item web/lib/net462/*.dll,web/runtimes/win-x64/native/WebView2Loader.dll,web/LICENSE.txt,web/NOTICE.txt -Destination $out.FullName
Copy-Item web/lib/net462/*.dll,web/runtimes/win-x64/native/WebView2Loader.dll -Destination .
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$base=@('/nologo','/optimize+','/platform:x64','/codepage:65001',"/r:$fx\WPF\PresentationFramework.dll","/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\WindowsBase.dll",'/r:System.Xaml.dll','/resource:main.xaml,main.xaml')
$base+=@("/r:$fx\WPF\UIAutomationClient.dll","/r:$fx\WPF\UIAutomationTypes.dll")
$base+=@('/r:System.IO.Compression.dll','/r:System.Web.Extensions.dll','/r:Microsoft.Web.WebView2.Core.dll','/r:Microsoft.Web.WebView2.Wpf.dll','/resource:CHANGELOG.md,CHANGELOG.md','/resource:shop.png,shop.png','/resource:logo.png,logo.png','/resource:studio.js,studio.js','/resource:studio.css,studio.css')
$md="$env:windir\System32\WinMetadata"
$base+=@("System.Runtime.WindowsRuntime.dll","System.Runtime.dll","System.Runtime.InteropServices.WindowsRuntime.dll","$md\Windows.Foundation.winmd","$md\Windows.Media.winmd","$md\Windows.Graphics.winmd","$md\Windows.Storage.winmd","$md\Windows.Globalization.winmd") | ForEach-Object {"/r:$_"}
& "$fx\csc.exe" @base /win32icon:app.ico /target:winexe /out:..\QunMessage-1.0.3\群消息助手.exe App.cs Delivery.cs Groups.cs Quick.cs Directory.cs Lake.cs Studio.cs Update.cs
if($LASTEXITCODE){throw '编译失败'}
if($args -contains 'test'){
    & "$fx\csc.exe" @base /define:UITEST /out:UiTest.exe App.cs Delivery.cs Groups.cs Quick.cs Directory.cs Lake.cs Studio.cs Update.cs
    if($LASTEXITCODE){throw '测试编译失败'}
    .\UiTest.exe
    if($LASTEXITCODE){throw '测试未通过'}
}


