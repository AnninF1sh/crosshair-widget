# CrosshairWidget · Xbox Game Bar 小组件版（UWP）

本目录是 CrosshairWidget 的纯 UWP 版本，以 **Xbox Game Bar 小组件**的形式运行。它与根目录的 Win32 桌面版相互独立：由 Game Bar 承载，钉住（pinned）后窗口变透明，只绘制准星。

## 功能

- **12 个内置预设**：CS2 经典绿、CS2 细线、Valorant 青色、Valorant 圆点、守望先锋绿点、T 形准星、粗白十字、X 形准星、空心双线、OW 三叉 120°、爱心准星、一字准星。
- **参数化准星设计器**：长度、厚度、间距、旋转角度、臂数 2–8、臂不透明度、点不透明度。
- **颜色与描边**：主体颜色、外描边（开关、粗细、颜色）、次描边（开关、粗细、颜色）；每项颜色可用 24 个快速色块或 R/G/B 滑块调整。
- **中心点**：独立开关、直径 1–30 像素、方块/圆形/爱心/三角/菱形/五角星六种形状，点颜色默认跟随主体色，可单独修改。
- **T 形准星**：4 臂时隐藏上臂。
- **自定义图片**：通过文件选择器导入 PNG / JPG / BMP / GIF，图片复制到应用数据目录；可调整体尺寸 8–512 px，支持像素风最近邻缩放（仅对图片生效）。
- **显示设置**：整体透明度、水平偏移 X ±300、垂直偏移 Y ±260、一键居中。
- **钉住透明准星**：Game Bar 中钉住并开启点击穿透后，只显示准星；透明度跟随 Game Bar 设置。
- **热键**：`Ctrl+Alt+X` 开关准星（使用 Game Bar 的 `XboxGameBarHotkeyWatcher`）。
- **仅当窗口铺满屏幕时显示（实验）**：使用 `XboxGameBarAppTargetTracker` 检测前台窗口是否全屏。
- **本地保存**：修改自动保存到应用本地数据目录（`ApplicationData.Current.LocalFolder\CrosshairWidget\`）。

## 运行要求

- 64 位 Windows 10（1809 及以上）或 Windows 11。
- 已安装 Xbox Game Bar（Windows 10/11 自带）。
- 使用本目录的安装包时**不需要**开发者模式，也不需要 Microsoft Store 开发者账号。

## 安装到本机（推荐）

本分支的 [`release/CrosshairWidget-1.1.0-x64-Install.zip`](release/CrosshairWidget-1.1.0-x64-Install.zip) 是给普通用户准备的一键安装包：

1. 把 ZIP 全部解压到任意文件夹（不要在压缩包里直接运行）。
2. 双击 `Install.bat`（或“一键安装.bat”）。
3. 在“用户帐户控制”弹窗点“是”。
4. 等黑色窗口出现绿色“安装成功”，按回车关闭。
5. 按 `Win+G` 打开 Game Bar → “小组件 / Widgets”菜单（或“小组件商店 → 已安装 / Installed”）→ 打开 **Crosshair Widget**。
6. 点小组件标题栏的图钉钉到屏幕上；需要鼠标穿透时在 Game Bar 里打开“点击穿透”。

安装脚本会：把随包的本地自签名证书 `CrosshairSpikeDev` 加入本机“受信任的人”；检查并安装缺少的 64 位运行依赖（.NET Native 2.3、VCLibs 140）；安装签名的 MSIX。ZIP 内附中文 `使用说明.txt`。

这个包只在本机侧载使用，不会出现在 Microsoft Store 的公开浏览中，也没有自动更新；新版本需要重新分发新的安装包。

## 从源码构建

- 用 Visual Studio（2022 或 2026，安装“通用 Windows 平台开发”工作负载）打开 `CrosshairSpikeUwp/CrosshairSpikeUwp.csproj`。
- 主要依赖：`Microsoft.Gaming.XboxGameBar` 7.3.2607010、`Microsoft.NETCore.UniversalWindowsPlatform` 6.2.15。
- 选择 `Release` + `x64` 生成 MSIX，产物在 `AppPackages/CrosshairSpikeUwp_1.1.0.0_x64_Test/`。

> 构建环境注记（本分支安装包产生的环境）：VS 2026 生成的清单要求 `Microsoft.NET.Native.Framework.2.3` 最低 `2.3.60521.0`，但随 VS 附带安装的依赖包版本是 `2.3.60518.0`。`release/` 里的签名 MSIX 已把这两项最低版本调整为 `2.3.60518.0`；在正常的、依赖版本匹配的开发机上按 Visual Studio 默认流程构建即可。

如果要自己签名分发，需要自备代码签名证书，并把证书主题设为清单里的 `Publisher`（当前为 `CN=CrosshairSpikeDev`）。仓库**不包含**签名私钥。

## 目录结构

```
uwp/
├── README.md
├── release/
│   ├── CrosshairWidget-1.1.0-x64-Install.zip   小白一键安装包（含自签证书和依赖）
│   └── SHA256SUMS.txt
└── CrosshairSpikeUwp/
    ├── CrosshairSpikeUwp.csproj
    ├── Package.appxmanifest
    ├── App.xaml / App.xaml.cs
    ├── DesignerPage.xaml / DesignerPage.xaml.cs
    ├── CrosshairStyle.cs
    ├── CrosshairVectorRenderer.cs
    ├── CrosshairSettings.cs
    ├── SpikeLog.cs
    ├── Assets/                          应用图标与磁贴素材
    ├── GameBar/Icons/                   Game Bar 小组件图标
    └── Properties/
```

## 与 Win32 桌面版的功能差异

UWP 版没有迁移以下仅依赖 Win32 的能力：

- 托盘图标、单实例、开机启动（由 Game Bar 承载，不再适用）。
- 按住鼠标右键时隐藏（纯 UWP 读不到游戏内全局鼠标按键）。
- 截图 / 录屏中隐藏（依赖 Win32 的 `SetWindowDisplayAffinity`）。
- 偏移范围：为适配小组件窗口，X 限制在 ±300、Y 限制在 ±260（Win32 版为 ±1000）。

日志写入应用本地数据目录的 `LocalState\spike.log`，只包含状态变化与错误信息，不联网、不上传。
