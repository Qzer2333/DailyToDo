# DailyToDo · 每日任务记录

一款 Windows 桌面单机应用：记录每天要完成的任务、签到打卡，并用日历和图表回看自己的坚持。界面用 HTML/CSS/JS 渲染（WebView2），核心逻辑为 C#（.NET 8），数据保存在本地 JSON 文件中。

## ✨ 功能

- **三类任务**
  - 每日任务：每天按可配置时刻重置，当天全部完成即签到
  - 限时任务：设置截止时间，实时倒计时，逾期可补勾（不计入统计）
  - 预定任务：开始时间 + 持续时长（可提前显示），到点自动转为限时
- **面板**
  - 日历：未来日期置灰、过去日期按是否签到显示绿/红、今天绿色描边；支持月/年网格视图、滚轮翻月、悬停查看当日明细、日期跳转输入
  - 统计图：固定 7 根柱，滚轮在「天 / 周 / 月 / 年」间切换计量单位，数值网格线，底部胶囊滑块平移时间窗
  - 连续签到计数 + 每日名言
- **桌面浮窗**：最小化主窗口后出现在桌面右上角，置顶可开关、可拖拽调大小、可直接勾选完成任务
- **提醒**：预定任务到点、限时任务临期时发送 Windows 通知中心提醒（可开关、可设置提前分钟数）
- **设置**：每日重置时刻、通知、开机自启、浅色/深色主题、数据目录
- **数据**：单文件 JSON（`%APPDATA%\DailyToDo\data.json`），编辑/删除任务不影响历史快照，可手动备份

## 📦 下载与安装

从 [Releases](https://github.com/Qzer2333/DailyToDo/releases) 下载：

| 文件 | 说明 |
| --- | --- |
| `DailyToDo-Setup.exe` | 安装包：无需管理员权限，自动创建开始菜单/桌面快捷方式，可卸载 |
| `DailyToDo.exe` | 绿色版单文件：解压后直接双击运行 |

两者均为**框架依赖**发布（不含 .NET 运行时），**首次使用前请先安装 [.NET 8 桌面运行时（x64）](https://dotnet.microsoft.com/zh-cn/download/dotnet/8.0)**。需要 Windows 10/11（系统自带 Edge WebView2 运行时）。

## 🔧 从源码构建

环境要求：.NET 8 SDK；构建安装包还需要 [Inno Setup 6](https://jrsoftware.org/isinfo.php)（`ISCC.exe` 在 PATH 中）。

```powershell
# 发布框架依赖单文件 exe（输出到 publish\DailyToDo.exe，用户需自行安装 .NET 8 桌面运行时）
dotnet publish src/DailyToDo -c Release -r win-x64 --self-contained false `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish

# 构建安装包（在项目根目录执行，输出 installer\Output\DailyToDo-Setup.exe）
# 将 ISCC.exe 所在目录加入 PATH，或用完整路径，例如：& 'D:\Inno Setup 7\ISCC.exe' installer\setup.iss
ISCC.exe installer\setup.iss
```

## 🧱 技术栈

- **宿主与核心**：C# / .NET 8（WPF 窗口承载 WebView2、系统托盘、通知、数据逻辑）
- **界面**：HTML + CSS + JavaScript（内嵌资源，启动时解压到缓存目录）
- **通信**：WebView2 `postMessage`（JS 操作 → C# 核心 → 快照推送回页面）
- **数据**：System.Text.Json 单文件存储，仓储层封装（便于将来替换 SQLite）

## 📁 项目结构

```
src/DailyToDo.Core      # 纯逻辑层：数据模型、JSON 仓储、任务/签到/统计
src/DailyToDo            # WPF 宿主：主窗口、浮窗、托盘、通知、Web 资源
src/DailyToDo/Web        # 界面源码（index.html / styles.css / app.js）
installer/setup.iss      # Inno Setup 安装包脚本
```

## 🔍 开发调试

- `DailyToDo.exe --smoke`：自检模式，等待网页就绪并校验核心逻辑后退出（回归用）
- 设置环境变量 `DAILY_TODO_CDP=1` 可开启 WebView2 远程调试端口 9222，用 Chrome DevTools 协议检查界面
- 异常会写入 `%APPDATA%\DailyToDo\error.log`

## 📄 许可证

[MIT](LICENSE)

