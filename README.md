# CrosshairWidget · 屏幕准星工具

> **Xbox Game Bar 小组件版本（UWP）：** 本分支还包含纯 UWP 的 Game Bar 准星版本，源码、构建说明和本机一键安装包见 [uwp/README.md](uwp/README.md)。

CrosshairWidget 是一个轻量的 Windows 屏幕准星工具：常驻系统托盘，在屏幕中央显示透明、置顶的准星。它内置参数化准星设计器，也支持导入自己的图片。项目提供正式 Windows 安装程序，安装到 `C:\Program Files\CrosshairWidget`，带桌面/开始菜单快捷方式、Windows 应用列表登记、卸载程序和设置面板内的一键更新。

## 功能

- **两种准星来源**：内置准星设计器生成，或导入 PNG、JPG、BMP、GIF 图片，随时切换。
- **正式安装与一键更新**：安装包自带应用和卸载程序，安装到 Program Files 并登记到 Windows「已安装的应用」。设置面板和托盘菜单可直接「检查更新…」，确认后自动下载、关闭旧实例、安装并重启。
- **参数化准星设计器**：长度、厚度、间距、旋转角度、臂数、主体颜色、双层描边、中心点形状与颜色均可调整，修改实时生效。
- **内置预设**：提供 12 款常用预设，包括经典绿十字、细线、圆点、T 形、X 形、空心双线、三叉 120°、爱心、一字等；参数可继续微调，也可恢复当前预设。
- **通用显示设置**：支持调整图片尺寸、整体透明度、水平 / 垂直偏移，并带一键居中。
- **多种显示开关**：支持随时显示或隐藏准星、按住鼠标右键时隐藏、仅在窗口铺满屏幕时显示。
- **截图 / 录屏中隐藏**：开启后，准星不会出现在截图和录屏画面中（默认开启）。
- **像素风锐利缩放**：使用最近邻插值放大图片，保持像素硬边。
- **本地存储**：配置与自定义图片只保存在本机 `%AppData%\CrosshairWidget\`。程序启动和日常使用不联网；只有主动点击「检查更新…」时才会访问 GitHub Releases。

## 运行要求

- Windows 10 / 11。
- Windows 自带的 .NET Framework 4.x，无需安装 Visual Studio、.NET SDK 或任何第三方依赖。
- 安装和更新会请求管理员权限（写入 `Program Files` 和系统应用列表）。

## 安装与开始使用

### 普通安装（推荐）

> 如果仓库的 Releases 页面暂时没有安装包（首次发布前），请直接使用下一节的「从源码一键构建并安装」，或由维护者先推送 `v*` 标签触发自动发布。

1. 打开 [GitHub Releases](https://github.com/AnninF1sh/crosshair-widget/releases)，下载最新版本的 `CrosshairWidgetSetup-<版本>.exe`。
2. 双击安装程序，按向导安装到 `C:\Program Files\CrosshairWidget`，可勾选创建桌面快捷方式和开始菜单快捷方式。
3. 安装完成后会启动 CrosshairWidget 并打开设置面板；右下角系统托盘出现准星图标，屏幕中央显示准星。
4. 以后直接双击桌面上的 **CrosshairWidget** 图标即可。程序已经常驻时再次双击快捷方式，会唤醒已有实例的设置面板，不会重复启动，也不会再提示“已经在运行”。
5. 右键托盘图标可打开菜单；关闭设置面板只会隐藏窗口，程序继续在托盘运行。要完全退出，请右键托盘图标选择「退出」。

安装程序会同时完成以下登记：

- 程序目录：`C:\Program Files\CrosshairWidget\CrosshairWidget.exe`，同目录还有 `Uninstall.exe` 和说明文档。
- 桌面快捷方式：`CrosshairWidget.lnk`，指向已安装的 exe。
- 开始菜单快捷方式：`%AppData%\Microsoft\Windows\Start Menu\Programs\CrosshairWidget.lnk`。
- Windows 应用列表：设置 → 应用 → 已安装的应用 中显示 **CrosshairWidget 屏幕准星**，可查看版本或卸载。

### 从源码一键构建并安装

双击项目根目录的 `build.bat` 即可。它会自动：

1. 编译 `CrosshairWidget.exe`、卸载程序和安装程序；
2. 生成发布物到 `dist\`（`CrosshairWidgetSetup-<版本>.exe`、便携包和 `SHA256SUMS.txt`）；
3. 自动调用静默安装，把新版本覆盖到已安装的 Program Files 目录，保留用户快捷方式和 `%AppData%\CrosshairWidget` 里的个人设置；
4. 重启已安装的 CrosshairWidget（显示设置面板）。

因此源码更新后不需要手动进入 `dist` 找 exe，也不需要手动复制文件。只想构建发布物而不安装时，在 PowerShell 中运行：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

若要构建、安装并重启，等价命令是：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Install -Run
```

> 命令行直接运行 `build.ps1` 默认只生成 `dist\` 发布物，方便 CI；`build.bat` 是“构建并安装并启动”的便捷入口。

## 更新与卸载

### 应用内检查更新

在设置面板右下角点击 **检查更新…**，或在托盘右键菜单中选择 **检查更新…**。程序只在此时访问 GitHub 的 Releases 信息：

- 当前已是最新版本：提示版本号，不下载任何文件。
- 发现新版本：确认后下载 `CrosshairWidgetSetup-<新版本>.exe` 到 `%LocalAppData%\CrosshairWidget\Updates\`，再请求管理员权限启动安装程序。
- 安装程序会让正在运行的程序先保存配置并退出，然后替换 Program Files 中的文件、保留快捷方式和用户数据，最后自动启动新版本。
- 取消 UAC 管理员授权不会中断当前实例；之后可再次尝试。

### 源码更新后的重新部署

修改源码（需要发布新版本号时同步修改 `src\AppInfo.cs` 中的 `Version`）后，双击 `build.bat` 或运行 `build.ps1 -Install -Run`，即可自动重新编译并覆盖安装。不要直接运行 `dist` 或 `_build` 里的开发产物，它们只是构建中间/发布产物。

### 卸载

在 Windows「设置 → 应用 → 已安装的应用」中找到 **CrosshairWidget 屏幕准星** 并卸载，或双击 `C:\Program Files\CrosshairWidget\Uninstall.exe`。卸载程序会：

- 让正在运行的程序退出；
- 删除安装目录、桌面和开始菜单快捷方式、Windows 应用列表登记；
- **保留** `%AppData%\CrosshairWidget\` 中的准星参数和自定义图片。需要彻底清除个人设置时，卸载后手动删除该目录即可。

## 使用说明

### 设置面板

双击托盘图标打开设置面板，可以调整：

| 设置项 | 说明 |
| --- | --- |
| 尺寸 | 自定义图片的整体显示尺寸，范围 8–512 像素；仅对导入图片生效 |
| 透明度 | 准星整体透明度，0–100% |
| 水平偏移 X / 垂直偏移 Y | 相对屏幕中心的偏移，范围 ±1000 像素；滑块与数字框双向同步 |
| 一键居中 | 将 X / Y 偏移归零，让准星回到屏幕正中 |
| 显示准星 | 对应热键 `Ctrl+Alt+X`，也可从托盘菜单切换 |
| 按住鼠标右键时隐藏 | 按下右键时收起准星，松开后恢复，方便开镜时不被遮挡 |
| 截图 / 录屏中隐藏准星 | 开启后，捕获到的画面不包含准星 |
| 像素风锐利缩放 | 放大低分辨率图片时保持清晰硬边，不做平滑插值 |
| 仅当窗口铺满屏幕时显示 | 只有前台窗口铺满整块屏幕时才显示准星 |
| 检查更新… | 手动检查 GitHub Releases；发现新版本后自动下载安装程序并重启更新，当前版本号显示在按钮右侧 |

### 选择或替换准星图片

- 在设置面板点击「选择 PNG…」，选择 PNG、JPG、BMP 或 GIF 文件。
- 也可以直接把图片文件拖进设置面板窗口。
- 图片会复制为 `%AppData%\CrosshairWidget\crosshair.png`，之后移动或删除原文件不会影响准星。
- 导入新图片后准星来源自动切换为图片模式。

### 准星设计器

在设置面板点击「准星设计器…」打开设计器。设计器左侧是实时预览，右侧是预设和参数控件；所有修改立即显示在预览和屏幕准星上，关闭设计器时自动保存。

**几何参数**

| 参数 | 范围 | 说明 |
| --- | --- | --- |
| 长度 | 0–40 | 每条臂的长度（像素）。设为 0 时只显示中心点 |
| 厚度 | 1–10 | 臂的线宽（像素） |
| 间距 | 0–20 | 中心到臂内侧的距离（像素） |
| 旋转 | 0–359° | 0° 为标准十字，45° 为 X 形 |
| 臂数 | 2–8 | 2 = 一字线，3 = 三叉（120° 均分），4 = 十字，5–8 = 多芒星形 |
| 臂不透明度 | 0–100% | 只作用于臂及其两层描边，不影响中心点 |

**颜色与描边**

- **主体颜色**：准星臂和中心点的默认颜色。
- **外描边**：位于最外层的描边，可单独开关、设置 0–6 像素粗细和颜色。
- **次描边**：夹在主体与外描边之间，用于双色描边效果，同样可单独设置开关、粗细和颜色。
- **中心点颜色**：默认跟随主体颜色；单独修改后保持独立，不再跟随主体色变化。

**中心点**

- 可单独开关，直径 1–30 像素。
- 可选形状：方块、圆形、爱心、三角、菱形、五角星。
- **点不透明度**：只作用于中心点及其描边，与臂的不透明度互不影响。

**参数规则**

- 所有几何参数直接对应屏幕像素：长度填 15 就是 15 像素，间距填 5 就是 5 像素，不乘任何缩放系数，也不受设置面板中的「尺寸」滑块影响。
- 中心点是锚点：间距从中心点边缘算起，臂从间距外端继续向外延伸；未启用中心点时，间距从画布中心算起。
- 描边只向外扩展，不会缩窄臂之间的间距。
- **T 形**：勾选后隐藏上臂，仅在臂数为 4 时生效。
- 预设下拉框可切换 12 款内置预设；「恢复此预设」会把当前参数还原为所选预设的默认值。

### 托盘图标与热键

- 双击托盘图标：打开设置面板。
- 托盘图标右键菜单：打开设置、检查更新、切换「显示准星」、切换「截图 / 录屏中隐藏」、退出程序。
- 全局热键 `Ctrl+Alt+X`：随时显示或隐藏准星。
- 按住鼠标右键：若已开启「按住鼠标右键时隐藏」，松开后准星自动恢复。

### 配置位置

- 配置文件：`%AppData%\CrosshairWidget\settings.ini`。
- 自定义图片：`%AppData%\CrosshairWidget\crosshair.png`。
- 更新下载缓存：`%LocalAppData%\CrosshairWidget\Updates\`（仅在应用内更新时生成）。
- 安装日志：`%LocalAppData%\CrosshairWidget\install.log`（安装、更新或卸载出现问题时可用于排查）。
- 在设置面板点击「打开配置目录」可直接打开该文件夹。
- 删除配置文件和图片后重新启动程序，可恢复到首次运行时的默认状态。

## 注意事项

- **独占全屏游戏看不到准星。** 独占全屏模式下系统不允许其他窗口覆盖画面，请将游戏改为「窗口化全屏 / 无边框窗口」模式。
- **开启「截图 / 录屏中隐藏准星」后，自己的截图里也不会出现准星。** 这是预期行为，可在设置面板或托盘菜单中关闭。
- 若热键 `Ctrl+Alt+X` 已被其他程序占用，设置面板会提示；仍可通过托盘菜单或设置面板开关准星。
- 设计器的臂和中心点透明度、通用设置里的整体透明度会共同生效。
- 更新或卸载都不会删除个人设置；要恢复默认，请在退出程序后删除 `%AppData%\CrosshairWidget\settings.ini` 与 `crosshair.png`。

## 常见问题

**从源码构建时报错「找不到 csc.exe」**  
请在「启用或关闭 Windows 功能」中确认已启用 .NET Framework 4.8（或 4.x）；Windows 10 / 11 默认自带。普通用户直接使用 Releases 里的安装程序不需要构建。

**“检查更新”提示无法连接 GitHub**  
检查更新是可选的手动操作，只访问 `github.com/AnninF1sh/crosshair-widget/releases`。网络不可用、代理拦截或 GitHub 暂时不可访问时，当前程序仍可正常离线使用；也可以打开 [Releases 页面](https://github.com/AnninF1sh/crosshair-widget/releases) 手动下载安装。

**安装或更新被 UAC 拦截**  
安装程序需要管理员权限才能写入 `Program Files` 并登记卸载信息。点击“是”继续；点击“否”不会中断正在使用的旧版本。

**热键 `Ctrl+Alt+X` 没反应**  
可能被其他程序占用。设置面板打开时会提示，改用托盘右键菜单切换即可。

**准星偏离屏幕中心**  
在设置面板点击「一键居中」重置偏移。如仍偏离，请检查 Windows 显示缩放设置是否为推荐值。

**想恢复内置默认准星**  
关闭程序后删除 `%AppData%\CrosshairWidget\settings.ini` 与 `crosshair.png`，再重新启动。

**导入图片失败**  
请确认文件是有效的 PNG、JPG、BMP 或 GIF，且尺寸不超过 8192 × 8192 像素。

## 目录结构

```
crosshair-widget/
├── build.bat                  双击：构建 → 更新安装 → 启动已安装版本
├── build.ps1                  构建发布物；-Install 安装，-Run 启动
├── app.ico                    应用图标
├── README.md                  本说明
├── src/
│   ├── AppInfo.cs             产品名 / 版本号 / 仓库地址（版本号唯一来源）
│   ├── AssemblyInfo.cs        exe 文件属性（产品、说明、版本）
│   ├── app.manifest           现代 Windows 兼容性、DPI 声明
│   ├── AppControl.cs          单实例唤醒与退出信号
│   ├── UpdateChecker.cs       读取 GitHub Releases 并下载安装程序
│   ├── Native.cs              Win32 API 声明
│   ├── CrosshairStyle.cs      准星参数模型、几何生成与预设
│   ├── CrosshairSettings.cs   配置读写与图片加载
│   ├── FlatSlider.cs          暗色滑块控件
│   ├── OverlayForm.cs         透明置顶准星窗口
│   ├── SettingsForm.cs        设置面板
│   ├── CrosshairDesignerForm.cs  准星设计器
│   └── Program.cs             托盘、单实例、命令入口与生命周期
├── installer/
│   ├── InstallerCommon.cs     安装/卸载共用：路径安全、快捷方式、注册表、优雅退出
│   ├── Setup.cs               安装向导（WinForms）与静默安装 / 更新引擎
│   ├── Uninstaller.cs         卸载程序（保留用户配置）
│   ├── setup.manifest         安装程序 requireAdministrator
│   └── uninstall.manifest     卸载程序 requireAdministrator
├── .github/workflows/release.yml  推送 v* 标签时自动构建并发布 GitHub Release
├── dist/                      构建产物（不纳入版本控制）
│   ├── CrosshairWidgetSetup-<版本>.exe
│   ├── CrosshairWidget-<版本>-portable.zip
│   └── SHA256SUMS.txt
└── tools/
    └── make-icon.js           生成 app.ico
```

## 发布与维护

- 版本号在 `src\AppInfo.cs` 的 `Version` 中维护（语义化版本 `主.次.修订`）。应用 exe、安装程序、卸载程序和发布文件名都从它读取。
- 发布正式版本：确认 `Version` 后提交代码，创建并推送 `v<Version>` 标签（例如 `v1.0.0`）。GitHub Actions 的 `release.yml` 会在 Windows runner 上运行 `build.ps1`，生成安装程序、便携包和 `SHA256SUMS.txt`，并创建对应 GitHub Release。标签版本与 `AppInfo.Version` 不一致时工作流会失败，避免发布错版本。
- 本地验证发布物：运行 `build.ps1` 后可直接运行 `dist\CrosshairWidgetSetup-<版本>.exe`，或先做静默安装验证：`CrosshairWidgetSetup-<版本>.exe /quiet /restart`。
- 需要回退时，下载旧版本安装程序并运行即可覆盖安装；用户配置位于 `%AppData%\CrosshairWidget`，不会随程序版本变化被删除。
