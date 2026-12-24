# 源码扩展指南

PadHalo 是单个 .NET Framework 4.x WinForms 程序，没有第三方包。构建脚本会递归编译 `src\` 下所有 `.cs`（C# 5 语法）。为了让社区改动尽量互不冲突，新能力请优先放到独立文件，通过现有模型接入，而不是继续往 `SettingsForm` 或 `TrayApplicationContext` 堆代码。

## 新增一个全局快捷键动作

快捷键的“动作表”是 `src\Shortcuts.cs`：

1. 在 `ShortcutAction` 末尾增加一个不重复的值（只能追加，不要改已有值的顺序，原生注册 ID 用这个值）。
2. 在 `ShortcutCatalog.Actions` 增加该动作，并在 `Defaults()`、`TitleKey()`、`HintKey()` 给出默认组合键和本地化 key。
3. 在 `Localization.cs` 的三个内置数组加入标题/提示（社区语言可回退英文）。

编辑器 `ShortcutEditorForm` 完全按 `ShortcutCatalog.Actions` 循环绘制/录制，不需要为每个动作复制界面代码。`GlobalHotkeyManager.Apply` 自动注册所有动作，`TrayApplicationContext.OnGlobalHotkeyPressed` 只需为这个动作分派实际行为。若动作不再只是“当前 HUD”的，请在分派器里明确作用范围，并同步更新帮助文档。

默认注册使用 `MOD_NOREPEAT`。编辑录制期间会 `Suspend()` 全部旧热键，退出时无论确定或取消都会按当前配置重新 `Apply()`。**不要**在编辑器中直接调用系统级键盘钩子；继续走 `RegisterHotKey`。

全局总开关保存在 `HudConfiguration.ShortcutsEnabled`（`shortcutsenabled=1|0`）。`GlobalHotkeyManager.Apply(settings, enabled)` 在 `enabled=false` 时先注销并立即返回全 `false`，不会注册任何键；开关回调 `OnSettingsShortcutsEnabledRequested` 重新调用它并保存，所以新增动作无需另写禁用逻辑。录制窗体仍可在总开关关闭时打开和确认修改，但 `finally` 必须把 `_configuration.ShortcutsEnabled` 一起传给 `Apply`，否则会在“已停用”状态下意外重新注册。

## 给摇杆轨迹增加新的视觉效果或数据

`src\StickTrail.cs` 中的 `StickTrailHistory` 只负责：

- 每次输入轮询都采样并归一化左右摇杆坐标，不额外设用户节流；绘制前由 `HudRenderer.SmoothTrail` 做 Chaikin 曲线细分来消除折线生硬感；
- 固定容量/按暂留毫秒淘汰样本；
- 产生带 `Alpha` 的 `StickTrailFrame`，由每块屏幕的 `OverlayForm` 共用；
- `Update` 只在路径可见、正在淡出或刚清空时返回 `true`，避免静止时轮询导致每帧重画。

渲染位于 `HudRenderer.DrawStickTrail`，只读 `StickTrailPoint[]`，颜色来自该 HUD 的 `Accent`（用户按下色）。它先用 Chaikin 细分平滑路径，再把渐隐量化为 24 个透明度带；每个带用一条 `GraphicsPath` 和**平头端点**只描边一次，避免逐小段圆头描边在连接处重复 alpha（亮绿点）。要加新形状（点阵、速度粗细曲线、方向箭头等）只需改这个绘制函数，但请保持“每段只合成一次”的原则；要加新的轨迹数据源则保持 `StickTrailFrame` 为不可变值，避免让渲染器反向依赖输入轮询或窗体。

暂留时间 UI 是 `SettingsForm.DrawColorSection` 的通用滑块和 `TrayApplicationContext.OnSettingsTrailDurationRequested`；持久化字段为每 HUD 的 `trailms`。记得不要超过 `MaxDurationMs = 2000`，增加步进时同步更新 `StepMs` 和文档。

## 接入更多输入协议

输入后端统一产出 `PadState`（连接、按钮位、左右扳机、左右摇杆），上层校准 `PadCalibration.Apply`、渲染器、设置界面都不感知协议。

- XInput 槽位 0–3、经典 DirectInput/WinMM 槽位 4–19 在 `InputReader` 内做适配。
- 型号和布局建议在 `ControllerModels.Recommend` 中，通过名称和 VID/PID 判断；不要硬编码单个玩家的手柄名。
- 新协议最好在 `InputReader.Capacity` 增大之前先定义稳定槽位映射和旧 `settings.ini` 迁移策略。`Settings.LoadControllerValue` 只接受小于 `InputReader.Capacity` 的槽位。
- 输入读取必须在 UI 线程短小无阻塞；设备探测结果缓存/限频，不要每帧做 WMI/注册表查询。热插拔重扫可以仿照 `ScanLegacyDevices` 的倒计时。
- 自动布局识别是“建议”不是强制：新接入的不同系列才采用建议并脱离继承，已有配置不要静默改掉玩家手选的布局。

## 新增 HUD 图元/外观选项

`HudElement`、`HudGeometry.GetBounds/DefaultAnchor`、`HudText.ElementName`、`HudRenderer` 的 `switch` 是四处分派点。`HudLayout.Count` 是元素总数，自定义编辑器自动遍历。若新元素也有自己的形态或颜色，请把值加入 `ControllerProfile`、`CopyAppearanceFrom` 和 `Settings` 的保存/读取，使继承与多屏幕副本一致。

样式密集的绘制（方向键形态、轨迹线等）请拆成静态 `Draw...` 方法；不要把状态写进长期存活字段。渲染器当前为 UI 线程顺序调用，新增静态临时字段时要注意每次 `Render` 都重置。

## 新增全局设置（界面与偏好）

1. 在 `HudConfiguration` 加字段和默认值；在 `Settings.Load/Save` 加带校验的读写，缺失或损坏时回退默认，不要求用户重置。
2. 在 `SettingsForm` 加命中区和绘制；需要实时预览的滑块用 `xxxRequested(value, committed)` 两阶段事件：拖动时只调用 `UpdateLiveAppearance`，松开时再 `SyncAllOverlays/SyncSettings/SaveSettings`。
3. 全局设置放“界面与偏好”；每 HUD 设置放主工作区，始终在标签或标题里显示 `HUDn` 以避免串改。
4. 选中/未选中/悬停/禁用状态应使用 `UiTheme` 内的颜色或 `Color.FromArgb(alpha, Accent...)`，确保默认、暗色、亮色、跟随系统都可读。

## 更新检查与安装偏好

`src\UpdateChecker.cs` 不依赖窗体，拆成三层：`UpdatePolicy` 负责频率解析/存储、到期判断（周期、7 天、日历月）及一次性安装偏好；`UpdateChecker.CheckLatest` 负责 GitHub API、版本比较、URL 白名单和错误分类；`TrayApplicationContext` 负责在后台线程调用、用隐藏消息窗口 `BeginInvoke` 回 UI 线程、保存时间和弹窗。新配置字段的读写集中在 `Settings.Load/Save`，网络或 JSON 解析异常必须转成 `UpdateCheckResult.Failure`，不能让后台线程异常终止程序。更新永远不会下载或执行文件；只允许打开 `https://github.com/syeet5/PadHalo/releases/...`。

不要在 `OnTick` 里同步发 HTTP 请求。自动检查只在启动时由 `StartScheduledUpdateCheckIfDue()` 决定一次，在启动/保存设置时有 `_updateChecking` 防重入；手动“检查更新”与自动检查共用同一 worker。后台回调执行前要检查 `_disposed/_exiting`。要测试网络行为，可调用同程序集内部的 `UpdateChecker.CheckLatest(currentVersion, new Uri("http://127.0.0.1:端口/..."), timeoutMs)` 指向本机 `TcpListener`，分别覆盖更新、同版、旧版、坏 JSON、404/500 与超时；不要把真实 `%LOCALAPPDATA%\PadHalo\settings.ini` 用作测试目录，可通过反射临时设置 `AppPaths._dataDirectory`。

安装器 [INI] 写入的是 `%LOCALAPPDATA%\PadHalo\installer-preferences.ini`，不是 `settings.ini`。`UpdatePolicy.ApplyInstallerPreference` 下一次启动只改 `UpdateInterval`（`EveryLaunch` / `Never`）、清掉旧的已通知版本并删除标记，然后由应用的正常 `Save` 写回完整设置，所以不会覆盖已有手柄、布局或校准。新增安装期偏好时沿用“安装器写一次性标记、应用校验并消费”的模式，不要用 `SaveStringToFile` 直接改用户正在使用的扁平配置。

## 语言

主程序见 [LANGUAGE_PACKS.md](LANGUAGE_PACKS.md)。`src\Languages\*.cs` 中的 `ILanguagePack` 会被自动发现，缺失 key 回退英文。新增可见文字时请同时在 `Localization.Strings` 加入三种内置语言；安装器语言另由 `installer\PadHalo.iss` 的 `[Languages]/[CustomMessages]` 管理。

## 性能约定

- 每个 16 ms 的 `OnTick` 只读输入并比较状态；无变化时不请求 `OverlayForm` 重绘。
- 轨迹活动时随轮询更新淡出并在新样本到达时重绘，淡出结束后立即停止；`StickTrailHistory.Update` 的返回值是重绘闸门。
- 只改位置或整窗透明度时走 `OverlayForm.RepushSurface` 复用缓存位图；只有像素真正改变才 `UpdateSurface` 重新渲染。
- 不要默认调用全量的 `SyncAllOverlays()` 来更新单个手柄：实时拖动/单项改值只调用 `UpdateLiveAppearance(target)`；只有连接、显示拓扑、继承关系或应用设置发生全局变化才全量同步。

## 构建与验证建议

- 构建：`powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1`（生成 `dist\PadHalo.exe`，不自动打包安装器）。
- 构建脚本会额外引用 Windows .NET Framework 自带的 `System.Web.Extensions.dll`（`JavaScriptSerializer` 读取 GitHub JSON），不需要 NuGet。安装脚本使用 Inno Setup 6/7；`build-installer.ps1` 从 `PadHalo.iss` 的 `PadHaloVersion` 读取版本以核对预期输出，但不会自动上传 Release。改动安装器后至少检查 `[INI]`、`[Code]` 与本机化 `[CustomMessages]` 的三种语言。
- 测试期间用 `AppPaths` 的数据目录重定向到隔离目录，绝不要把试验配置写到真实的 `%LOCALAPPDATA%\PadHalo\settings.ini`。
- 对配置/时间序列/快捷键表写纯模型测试；对自绘 UI 在 150% DPI（本项目实测环境）至少看一眼字体裁切、底部按钮和暗色/亮色主题。
- 修改快捷键或轨迹后检查 `padhalo.log`：默认五个快捷键应全部 `registered`；如 `unavailable` 通常是其他程序占用了组合。
