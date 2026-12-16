<h1 align="center"><img src="docs/images/cover.svg" width="100%" alt="今日小笺 · 把今天的计划，贴在桌面上。"></h1>

<p align="center">
  <img src="docs/images/platform.svg" alt="Windows x64">
  <img src="docs/images/runtime.svg" alt=".NET Framework 4.8">
  <a href="LICENSE"><img src="docs/images/license.svg" alt="MIT 开源许可证"></a>
</p>

<p align="center">一张放在 Windows 桌面角落的便签。写下计划，安排时间，做完打勾。<br>无需登录，离线可用，数据保存在本机。</p>

<p align="center">
  <a href="https://github.com/LafeyetteZzz/JinRiXiaoJian/releases/latest"><img src="docs/images/download.svg" width="242" alt="下载 Windows x64 版"></a>
</p>
<p align="center"><a href="#五套主题">主题预览</a> · <a href="#计划与提醒">功能截图</a> · <a href="使用说明.md">使用说明</a> · <a href="#本地构建">从源码构建</a></p>

## 五套主题

点击右上角的齿轮，选择主题即可预览。保存后，下次打开会沿用你的选择。

<table>
  <tr>
    <td width="33%" align="center" valign="top"><b>晴空白</b><br><img src="docs/images/sky.png" alt="晴空白主题，白底与淡蓝色勾选框"></td>
    <td width="33%" align="center" valign="top"><b>抹茶森林</b><br><img src="docs/images/forest.png" alt="抹茶森林主题，浅绿底与三叶草装饰"></td>
    <td width="33%" align="center" valign="top"><b>蜜桃粉</b><br><img src="docs/images/peach.png" alt="蜜桃粉主题，猫咪和粉色圆角卡片"></td>
  </tr>
  <tr>
    <td align="center" valign="top"><b>奶油便签</b><br><img src="docs/images/butter.png" alt="奶油便签主题，淡黄色纸张与琥珀色进度条"></td>
    <td align="center" valign="top"><b>静谧夜晚</b><br><img src="docs/images/night.png" alt="静谧夜晚主题，深蓝底和月亮装饰"></td>
    <td align="center" valign="top"><b>设置与主题</b><br><img src="docs/images/options.png" alt="切换主题、选择内置提醒和管理自定义提醒"></td>
  </tr>
</table>

## 计划与提醒

<table>
  <tr>
    <td width="50%" valign="top"><b>给一件事留出弹性</b><p>下午 2 点到 5 点之间整理笔记，预计需要 1 小时。小笺会在 13:50 提前提醒，今日总用时只加 1 小时。</p></td>
    <td width="50%" valign="top"><b>让提醒配合你的作息</b><p>每天 09:00 到 18:00，每隔 20 分钟提醒自己看看远处。只想提醒一次时，取消勾选「按间隔重复」即可。</p></td>
  </tr>
  <tr>
    <td align="center" valign="top"><img src="docs/images/plan.png" width="330" alt="同时勾选预计用时和时间段，设置提前 10 分钟提醒"></td>
    <td align="center" valign="top"><img src="docs/images/repeat.png" width="330" alt="自定义远眺提醒的首次时间、间隔与截止时间"></td>
  </tr>
</table>

- **只写任务也可以。** 时间和用时都能留空。完成后打勾，昨天没做完的事可以选回今天。
- **首页只显示开启的提醒。** 喝水、起立和饭后吃药可以分别开启，也能自己添加每天的提醒。
- **随时收起便签。** 拖动标题可移动，点减号折叠，点 × 隐藏到托盘，提醒继续运行。

## 开始使用

1. 在 [Releases](https://github.com/LafeyetteZzz/JinRiXiaoJian/releases) 的 **Assets** 中选择带有 `Windows-x64` 的 ZIP。没有发布包时，可按下方步骤自行构建。
2. 将压缩包解压到固定目录，双击 **今日小笺.exe**。需要 64 位 Windows 和 .NET Framework 4.8。
3. 点击 **＋ 添加今日计划** 写下第一件事。程序默认随 Windows 登录启动，可在齿轮设置中关闭。

## 本地构建

在安装 .NET Framework 4.8 的 64 位 Windows 上，解压源码，在源码目录用 PowerShell 运行以下命令。

```powershell
.\build.ps1
& .\今日小笺.exe --test | Out-Null
Get-Content .\test.log
```

构建脚本调用系统自带的 C# 编译器。界面测试需要可交互的 Windows 桌面。测试样例、预览图和日志写在当前目录的 checks 文件夹及 test.log 中。

## 数据与隐私

程序将计划和提醒以明文保存在当前用户的本地应用数据目录。请勿把 plan.json、备份或包含个人任务的截图提交到仓库。运行时仅读写本机数据和当前用户的自启动设置。

## 许可证

<img src="docs/images/logo.svg" width="24" alt="今日小笺 Logo"> 本项目采用 [MIT 许可证](LICENSE)。

Copyright (c) 2026 LafeyetteZzz
