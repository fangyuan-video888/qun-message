# 群消息助手

[下载 Windows x64 版](https://github.com/fangyuan-video888/qun-message/releases/latest/download/QunMessage.zip) · [更新日志](CHANGELOG.md)

面向中文桌面微信的第三方 Windows 工具，支持群聊选择、图文编辑、常用分组和模拟体验。

![群消息助手主界面](screen.png)

## 使用

1. 将压缩包完整解压至新文件夹，打开群消息助手.exe。需安装 .NET Framework 4.8 和 Edge WebView2 运行时。
2. 先用「模拟体验」熟悉操作，再登录微信并读取通讯录。群聊默认全选，搜索不会取消隐藏项的选择。
3. 确认群聊、草稿和发送快捷键。图片按顺序逐张提交，最后提交文字。请先在一个测试群确认兼容性。
4. 任务期间不要切换聊天。F8 停止后续操作，已提交的消息无法撤回。重试前请检查微信，避免重复。

本工具通过屏幕识别和键鼠操作工作，界面变化可能导致误识别、误发或跳过。请遵守平台规则，只向同意接收的群聊发送消息。侧栏推广链接指向第三方网站。应用与微信及 OpenAI 无隶属关系。

## 构建与测试

在 Windows x64 上安装 Node.js、npm 和 .NET Framework 4.8。使用 PowerShell 在源码目录运行 ./build.ps1 test，随后运行 ./test-demo.ps1。工作台前端测试需要 Python、Playwright 和 Edge，运行 python test_studio.py。测试采用模拟数据，未验证真实消息送达。

## 更新

「检查更新」读取本仓库最新 GitHub Release，下载 QunMessage.zip 并校验公开摘要。从 1.0.3 起，确认后自动覆盖并重启。首次安装或从更早版本升级需完整解压一次。源码包与可运行的 Windows 压缩包分开提供。
