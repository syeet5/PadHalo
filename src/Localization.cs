using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Reflection;

namespace PadHalo
{
    /// <summary>
    /// Implement this interface in a new source file to contribute a language.
    /// PadHalo discovers every implementation in the executable assembly at
    /// startup; missing keys fall back to built-in English.
    /// </summary>
    internal interface ILanguagePack
    {
        string Code { get; }
        string NativeName { get; }
        IDictionary<string, string> Strings { get; }
    }

    internal sealed class AppLanguage
    {
        internal readonly string Code;
        internal readonly string NativeName;
        internal readonly int BuiltInIndex;
        internal readonly IDictionary<string, string> ExtensionStrings;

        internal AppLanguage(string code, string nativeName, int builtInIndex,
            IDictionary<string, string> extensionStrings)
        {
            Code = code;
            NativeName = nativeName;
            BuiltInIndex = builtInIndex;
            ExtensionStrings = extensionStrings;
        }

        public static readonly AppLanguage SimplifiedChinese =
            new AppLanguage("zh-hans", "简体中文", 0, null);
        public static readonly AppLanguage TraditionalChinese =
            new AppLanguage("zh-hant", "繁體中文", 1, null);
        public static readonly AppLanguage English =
            new AppLanguage("en", "English", 2, null);

        public override string ToString()
        {
            return Code;
        }
    }

    /// <summary>
    /// Small, dependency-free string table. Each entry is ordered
    /// 简体中文 / 繁體中文 / English so the selected UI language applies
    /// everywhere without relying on a satellite assembly.
    /// </summary>
    internal static class Loc
    {
        private static AppLanguage _current = AppLanguage.SimplifiedChinese;
        private static readonly List<AppLanguage> _languages = new List<AppLanguage>();
        private static readonly ReadOnlyCollection<AppLanguage> _readOnlyLanguages;

        static Loc()
        {
            _languages.Add(AppLanguage.SimplifiedChinese);
            _languages.Add(AppLanguage.TraditionalChinese);
            _languages.Add(AppLanguage.English);
            _readOnlyLanguages = _languages.AsReadOnly();
        }

        private static readonly Dictionary<string, string[]> Strings =
            new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            { "settings.title", new[] { "PadHalo 设置", "PadHalo 設定", "PadHalo Settings" } },
            { "editor.title", new[] { "PadHalo 自定义布局", "PadHalo 自訂版面", "PadHalo Layout Editor" } },
            { "tray.openSettings", new[] { "打开设置…", "開啟設定…", "Open settings…" } },
            { "tray.showHud", new[] { "显示悬浮窗", "顯示懸浮窗", "Show HUD" } },
            { "tray.hideHud", new[] { "隐藏悬浮窗", "隱藏懸浮窗", "Hide HUD" } },
            { "tray.tooltip", new[] { "PadHalo · 手柄状态悬浮窗", "PadHalo · 手柄狀態懸浮窗", "PadHalo · Controller HUD" } },
            { "err.openSettings", new[]
                {
                    "无法打开 PadHalo 设置窗口：\n{0}\n\n日志：{1}",
                    "無法開啟 PadHalo 設定視窗：\n{0}\n\n記錄：{1}",
                    "Could not open PadHalo settings:\n{0}\n\nLog: {1}"
                } },
            { "err.openEditor", new[]
                {
                    "无法打开自定义布局窗口：\n{0}",
                    "無法開啟自訂版面視窗：\n{0}",
                    "Could not open the layout editor:\n{0}"
                } },
            { "err.fatal", new[]
                {
                    "PadHalo 启动失败：{0}\n\n诊断日志：{1}",
                    "PadHalo 啟動失敗：{0}\n\n診斷記錄：{1}",
                    "PadHalo could not start: {0}\n\nDiagnostic log: {1}"
                } },
            { "err.ui", new[]
                {
                    "PadHalo 遇到了一个错误：\n{0}\n\n日志：{1}",
                    "PadHalo 發生錯誤：\n{0}\n\n記錄：{1}",
                    "PadHalo encountered an error:\n{0}\n\nLog: {1}"
                } },
            { "hud.waiting", new[] { "等待手柄连接", "等待手柄連線", "Connect controller" } },
            { "status.connected", new[] { "手柄已连接", "手柄已連線", "Controller connected" } },
            { "status.waiting", new[] { "等待手柄连接", "等待手柄連線", "Waiting for controller" } },
            { "status.count", new[] { "{0} 个手柄已连接", "{0} 個手柄已連線", "{0} controllers connected" } },
            { "controller.section", new[] { "手柄", "手柄", "Controllers" } },
            { "controller.selectHint", new[] { "选择要编辑的手柄", "選擇要編輯的手柄", "Choose a HUD to edit" } },
            { "controller.editing", new[] { "正在编辑 · {0}", "正在編輯 · {0}", "Editing · {0}" } },
            { "controller.current", new[] { "当前编辑", "目前編輯", "Now editing" } },
            { "controller.showLabel", new[] { "显示", "顯示", "Show" } },
            { "controller.genericName", new[] { "通用手柄", "通用手把", "Generic gamepad" } },
            { "controller.defaultName", new[] { "手柄 {0}", "手柄 {0}", "Controller {0}" } },
            { "controller.rename", new[] { "重命名", "重新命名", "Rename" } },
            { "controller.renameTitle", new[] { "重命名手柄", "重新命名手柄", "Rename controller" } },
            { "cal.title", new[] { "校准手柄", "校準手柄", "Calibrate controller" } },
            { "cal.error", new[]
                {
                    "校准过程中出现错误：\n{0}\n\n原校准保持不变。",
                    "校準過程中發生錯誤：\n{0}\n\n原校準保持不變。",
                    "Calibration failed:\n{0}\n\nYour previous calibration was kept."
                } },
            { "cal.calibrate", new[] { "校准", "校準", "Calibrate" } },
            { "cal.titleFormat", new[] { "校准手柄 · {0}", "校準手柄 · {0}", "Calibrate controller · {0}" } },
            { "cal.scopeHint", new[] {
                "仅调整此 HUD 的显示：不会修改真实手柄输入，也不影响其他已连接手柄的 HUD。",
                "僅調整此 HUD 的顯示：不會修改真實手柄輸入，也不影響其他已連線手柄的 HUD。",
                "Display-only: real controller input and other HUDs are untouched." } },
            { "cal.stepTriggers", new[] { "扳机行程", "扳機行程", "Triggers" } },
            { "cal.stepSticks", new[] { "摇杆中心", "搖桿中心", "Stick center" } },
            { "cal.stepButtons", new[] { "按键绑定", "按鍵綁定", "Button mapping" } },
            { "cal.next", new[] { "下一步", "下一步", "Next" } },
            { "cal.previous", new[] { "上一步", "上一步", "Previous" } },
            { "cal.apply", new[] { "应用校准", "套用校準", "Apply calibration" } },
            { "cal.defaults", new[] { "恢复默认", "恢復預設", "Restore defaults" } },
            { "cal.skipStep", new[] { "跳过此步", "略過此步", "Skip this step" } },
            { "cal.skipButtons", new[] { "保留当前绑定并继续", "保留目前綁定並繼續", "Keep current mapping" } },
            { "cal.cancel", new[] { "取消", "取消", "Cancel" } },
            { "cal.disconnected", new[] { "手柄已断开，请重新连接后继续。", "手柄已中斷，請重新連線後繼續。", "Controller disconnected. Reconnect it to continue." } },
            { "cal.triggerHelp", new[] {
                "先松开 LT 和 RT，然后分别从 0 行程缓慢按到满。左右两边都要覆盖完整行程。",
                "先放開 LT 和 RT，然後分別從 0 行程緩慢按到滿。左右兩邊都要覆蓋完整行程。",
                "Release LT and RT first, then slowly squeeze each trigger from zero to full travel. Both sides must cover the full range." } },
            { "cal.triggerManualHelp", new[] {
                "拖动每个扳机的两个滑块，决定 HUD 的 0% 和 100% 分别对应哪个原始读数。例如起点 0、终点 255；右侧原始读数与下方 HUD 预览只用于观察，不会测试或改动手柄。",
                "拖動每個扳機的兩個滑桿，決定 HUD 的 0% 和 100% 分別對應哪個原始讀數。例如起點 0、終點 255；右側原始讀數與下方 HUD 預覽只用於觀察，不會測試或改動手把。",
                "Drag each trigger's two sliders to set which raw values HUD shows as 0% and 100% (for example 0 and 255). Live readings and previews are reference only; nothing changes on the controller." } },
            { "cal.rawNow", new[] { "当前原始值 {0}", "目前原始值 {0}", "Current raw {0}" } },
            { "cal.hudZero", new[] { "HUD 0%", "HUD 0%", "HUD 0%" } },
            { "cal.hudFull", new[] { "HUD 100%", "HUD 100%", "HUD 100%" } },
            { "cal.hudPercent", new[] { "HUD 显示 {0}%", "HUD 顯示 {0}%", "HUD displays {0}%" } },
            { "cal.useCurrentZero", new[] { "当前位置 → 0%", "目前位置 → 0%", "Current → 0%" } },
            { "cal.useCurrentFull", new[] { "当前位置 → 100%", "目前位置 → 100%", "Current → 100%" } },
            { "cal.triggerRange", new[] { "记录范围 {0}–{1}（原始值）", "記錄範圍 {0}–{1}（原始值）", "Recorded range {0}–{1} (raw value)" } },
            { "cal.triggerDone", new[] { "行程已覆盖全程", "行程已覆蓋全程", "Full travel captured" } },
            { "cal.triggerWaiting", new[] { "等待从释放到按满…", "等待從釋放到按滿…", "Waiting for zero-to-full travel…" } },
            { "cal.sticksCenterHelp", new[] {
                "松开左右摇杆并保持不动，正在采集无操作时的中心位置…",
                "放開左右搖桿並保持不動，正在採集無操作時的中心位置…",
                "Release both sticks and hold still. Capturing the no-input center position…" } },
            { "cal.sticksRangeHelp", new[] {
                "把左、右摇杆分别拉到最外侧，沿圆周转一整圈以采集各方向的满行程。",
                "把左、右搖桿分別拉到最外側，沿圓周轉一整圈以採集各方向的滿行程。",
                "Push each stick to its outer edge and roll it around a full circle to capture every direction's full travel." } },
            { "cal.sticksManualHelp", new[] {
                "在左右两个圆盘里直接拖动或点击，自行决定 HUD 的无操作中心点。亮色十字圈是 HUD 中心，橙色小点是实时原始位置预览；这只是 HUD 映射，不会测试或修改手柄。",
                "在左右兩個圓盤裡直接拖動或點擊，自行決定 HUD 的無操作中心點。亮色十字圈是 HUD 中心，橙色小點是即時原始位置預覽；這只是 HUD 對應，不會測試或修改手把。",
                "Click or drag in each pad to set the HUD's no-input center (bright crosshair). The amber dot only previews the live raw position; the controller is not tested or changed." } },
            { "cal.centerValue", new[] { "HUD 中心 X {0} / Y {1}", "HUD 中心 X {0} / Y {1}", "HUD center X {0} / Y {1}" } },
            { "cal.rawStick", new[] { "实时原始 X {0} / Y {1}", "即時原始 X {0} / Y {1}", "Live raw X {0} / Y {1}" } },
            { "cal.useCurrentLeftCenter", new[] { "当前位置 → 左摇杆中心", "目前位置 → 左搖桿中心", "Current → left center" } },
            { "cal.useCurrentRightCenter", new[] { "当前位置 → 右摇杆中心", "目前位置 → 右搖桿中心", "Current → right center" } },
            { "cal.stickLeft", new[] { "左摇杆", "左搖桿", "Left stick" } },
            { "cal.stickRight", new[] { "右摇杆", "右搖桿", "Right stick" } },
            { "cal.centerCaptured", new[] { "中心已记录", "中心已記錄", "Center captured" } },
            { "cal.sectors", new[] { "外圈方向 {0}/8", "外圈方向 {0}/8", "Outer directions {0}/8" } },
            { "cal.rangeDone", new[] { "摇杆外圈采集完成", "搖桿外圈採集完成", "Stick outer range captured" } },
            { "cal.bindHelp", new[] {
                "按下手柄上的实体键，把当前高亮项绑定为「{0}」，然后松开。",
                "按下手把上的實體鍵，把目前醒目項綁定為「{0}」，然後放開。",
                "Press a physical button to bind “{0}”, then release it." } },
            { "cal.bindRelease", new[] { "请先松开当前按住的按键…", "請先放開目前按住的按鍵…", "Release the held button first…" } },
            { "cal.bindCount", new[] { "当前 HUD 按键：{0}", "目前 HUD 按鍵：{0}", "Current HUD button: {0}" } },
            { "cal.bindDone", new[] { "14 个按键绑定完成", "14 個按鍵綁定完成", "All 14 buttons mapped" } },
            { "cal.bindHint", new[] {
                "点击另一行可改选目标；冲突的实体键会自动腾换，其他绑定保持不变。",
                "點擊另一行可改選目標；衝突的實體鍵會自動騰換，其他綁定保持不變。",
                "Click another row to choose its target. Conflicting buttons swap; all other mappings stay unchanged." } },
            { "controller.nameLabel", new[] { "手柄名称", "手柄名稱", "Controller name" } },
            { "controller.addTitle", new[] { "检测到多个手柄", "偵測到多個手柄", "Multiple controllers detected" } },
            { "controller.addPrompt", new[] {
                "检测到 {0} 个手柄，是否增加显示手柄？\n\n选择“是”将为当前所有已连接的手柄分别显示 HUD。",
                "偵測到 {0} 個手柄，是否增加顯示手柄？\n\n選擇「是」將為目前所有已連線的手柄分別顯示 HUD。",
                "Detected {0} controllers. Add a HUD for each one?\n\nChoose Yes to show a separate HUD for every connected controller."
            } },
            { "action.ok", new[] { "确定", "確定", "OK" } },
            { "action.cancel", new[] { "取消", "取消", "Cancel" } },
            { "section.language", new[] { "语言", "語言", "Language" } },
            { "section.screens", new[] { "显示屏幕", "顯示螢幕", "Display" } },
            { "screen.name", new[] { "屏幕 {0}", "螢幕 {0}", "Display {0}" } },
            { "screen.showHere", new[] { "在此屏幕显示", "在此螢幕顯示", "Show on this screen" } },
            { "section.layout", new[] { "手柄布局", "手柄版面", "Controller layout" } },
            { "workspace.appearance", new[] { "布局与外观", "版面與外觀", "Layout & appearance" } },
            { "workspace.placement", new[] { "屏幕与位置", "螢幕與位置", "Display & position" } },
            { "layout.edit", new[] { "编辑自定义布局…", "編輯自訂版面…", "Edit custom layout…" } },
            { "layout.size", new[] { "布局大小", "版面大小", "Size" } },
            { "section.dpad", new[] { "方向键", "方向鍵", "D-pad" } },
            { "dpad.chevron", new[] { "折线", "折線", "Chevrons" } },
            { "dpad.pentagon", new[] { "五边形", "五邊形", "Pentagon" } },
            { "dpad.keycap", new[] { "键帽", "鍵帽", "Keycaps" } },
            { "layout.opacity", new[] { "透明度", "透明度", "Opacity" } },
            { "trail.label", new[] { "摇杆轨迹", "搖桿軌跡", "Stick trail" } },
            { "trail.off", new[] { "关闭", "關閉", "Off" } },
            { "trail.unit", new[] { " 秒", " 秒", " s" } },
            { "trigger.display", new[] { "扳机读数", "扳機讀數", "Trigger readout" } },
            { "trigger.percent", new[] { "百分比", "百分比", "Percentage" } },
            { "trigger.raw", new[] { "数值 0–255", "數值 0–255", "Value 0–255" } },
            { "theme.label", new[] { "软件颜色", "軟體顏色", "App theme" } },
            { "theme.default", new[] { "默认", "預設", "Default" } },
            { "theme.dark", new[] { "暗色", "暗色", "Dark" } },
            { "theme.light", new[] { "亮色", "亮色", "Light" } },
            { "theme.system", new[] { "跟随系统", "跟隨系統", "System" } },
            { "footer.settings", new[] { "设置", "設定", "Settings" } },
            { "footer.github", new[] { "GitHub 仓库", "GitHub 儲存庫", "GitHub" } },
            { "footer.license", new[] { "许可与免责声明", "授權與免責聲明", "License & notice" } },
            { "footer.back", new[] { "返回", "返回", "Back" } },
            { "prefs.title", new[] { "界面与偏好", "介面與偏好", "Appearance & preferences" } },
            { "prefs.licenseHint", new[] { "许可、非商用、付费退款提示与其他免责声明", "授權、非商用、付費退款提示與其他免責聲明", "License, non-commercial terms, paid-purchase refund notice and disclaimers" } },
            { "prefs.openLog", new[] { "打开日志", "開啟記錄", "Open log" } },
            { "prefs.uninstall", new[] { "卸载 PadHalo", "解除安裝 PadHalo", "Uninstall PadHalo" } },
            { "prefs.shortcuts", new[] { "全局快捷键", "全域快捷鍵", "Global shortcuts" } },
            { "prefs.shortcutsHint", new[] { "显示 · 大小 · 透明度", "顯示 · 大小 · 透明度", "Show · Size · Opacity" } },
            { "prefs.shortcutsOff", new[] { "已停用 · 点击自定义快捷键", "已停用 · 點擊自訂快速鍵", "Off · click to customize shortcuts" } },
            { "update.title", new[] { "检查更新", "檢查更新", "Updates" } },
            { "update.check", new[] { "检查更新", "檢查更新", "Check now" } },
            { "update.checking", new[] { "正在检查…", "正在檢查…", "Checking…" } },
            { "update.versionAndSource", new[] {
                "当前版本 v{0} · 更新来源 github.com/syeet5/PadHalo",
                "目前版本 v{0} · 更新來源 github.com/syeet5/PadHalo",
                "Current v{0} · Updates from github.com/syeet5/PadHalo" } },
            { "update.auto", new[] { "自动检查更新", "自動檢查更新", "Automatically check for updates" } },
            { "update.interval.never", new[] { "从不", "從不", "Never" } },
            { "update.interval.launch", new[] { "每次打开", "每次開啟", "Every launch" } },
            { "update.interval.weekly", new[] { "每周", "每週", "Weekly" } },
            { "update.interval.monthly", new[] { "每月", "每月", "Monthly" } },
            { "update.status.notChecked", new[] { "尚未检查更新", "尚未檢查更新", "Not checked yet" } },
            { "update.status.latest", new[] {
                "已是最新版本 · 上次检查 {0}",
                "已是最新版本 · 上次檢查 {0}",
                "Up to date · checked {0}" } },
            { "update.status.available", new[] {
                "发现新版本 v{0} · 点击“检查更新”查看",
                "發現新版本 v{0} · 點擊「檢查更新」查看",
                "New version v{0} · click “Check now”" } },
            { "update.status.failed", new[] {
                "检查失败 · 点击“检查更新”重试",
                "檢查失敗 · 點擊「檢查更新」重試",
                "Check failed · click “Check now” to retry" } },
            { "update.availableTitle", new[] { "发现新版本", "發現新版本", "Update available" } },
            { "update.availableMessage", new[] {
                "发现新版本 v{0}。\n\n当前版本：v{1}\n\n是否打开 GitHub Releases 页面查看并下载？",
                "發現新版本 v{0}。\n\n目前版本：v{1}\n\n是否開啟 GitHub Releases 頁面查看並下載？",
                "PadHalo v{0} is available.\n\nCurrent version: v{1}\n\nOpen the GitHub Releases page to view and download it?" } },
            { "update.latestTitle", new[] { "已是最新版本", "已是最新版本", "You're up to date" } },
            { "update.latestMessage", new[] {
                "当前版本 v{0} 已是最新版本。\n\n更新来源：github.com/syeet5/PadHalo",
                "目前版本 v{0} 已是最新版本。\n\n更新來源：github.com/syeet5/PadHalo",
                "PadHalo v{0} is the latest version.\n\nUpdate source: github.com/syeet5/PadHalo" } },
            { "update.failedTitle", new[] { "无法检查更新", "無法檢查更新", "Could not check for updates" } },
            { "update.failedNetwork", new[] {
                "无法连接到 GitHub 检查更新：\n{0}\n\n请检查网络连接后重试。",
                "無法連線到 GitHub 檢查更新：\n{0}\n\n請檢查網路連線後重試。",
                "Could not reach GitHub to check for updates:\n{0}\n\nCheck your network connection and try again." } },
            { "update.failedHttp", new[] {
                "GitHub 返回了 HTTP {0}。\n\n请稍后重试。如果频繁出现，可能是匿名请求暂时达到了 GitHub 的访问频率限制。",
                "GitHub 傳回了 HTTP {0}。\n\n請稍後重試。如果頻繁出現，可能是匿名請求暫時達到了 GitHub 的存取頻率限制。",
                "GitHub returned HTTP {0}.\n\nPlease try again later. If this keeps happening, anonymous GitHub API requests may be temporarily rate-limited." } },
            { "update.failedInvalid", new[] {
                "GitHub 返回的数据无法识别，暂时无法检查更新。\n\n{0}",
                "GitHub 傳回的資料無法識別，暫時無法檢查更新。\n\n{0}",
                "The response from GitHub could not be understood, so updates cannot be checked right now.\n\n{0}" } },
            { "hotkey.title", new[] { "自定义快捷键", "自訂快速鍵", "Custom shortcuts" } },
            { "hotkey.subtitle", new[] {
                "点击一行后按下新组合键；需含 Ctrl 或 Alt，或单独使用 F1–F24。",
                "點選一列後按下新組合鍵；需含 Ctrl 或 Alt，或單獨使用 F1–F24。",
                "Click a row, then press a shortcut. Use Ctrl/Alt, or F1–F24 alone." } },
            { "hotkey.footer", new[] {
                "调整大小和不透明度作用于当前选中的 HUD；显示开关作用于全部 HUD。",
                "調整大小與不透明度只影響目前選取的手柄；顯示開關影響全部 HUD。",
                "Size and opacity affect the selected HUD; visibility affects all HUDs." } },
            { "hotkey.toggle.title", new[] { "全局显示 / 隐藏 HUD", "全域顯示 / 隱藏 HUD", "Show / hide all HUDs" } },
            { "hotkey.toggle.hint", new[] {
                "立即隐藏或恢复全部 HUD。",
                "立即隱藏或恢復全部 HUD。",
                "Hide or restore every HUD." } },
            { "hotkey.sizeUp.title", new[] { "增大当前 HUD 大小", "放大目前 HUD", "Increase HUD size" } },
            { "hotkey.sizeUp.hint", new[] { "沿大小滑块调大一档。", "沿大小滑桿放大一段。", "One step up the size slider." } },
            { "hotkey.sizeDown.title", new[] { "减小当前 HUD 大小", "縮小目前 HUD", "Decrease HUD size" } },
            { "hotkey.sizeDown.hint", new[] { "沿大小滑块调小一档。", "沿大小滑桿縮小一段。", "One step down the size slider." } },
            { "hotkey.opacityUp.title", new[] { "提高当前 HUD 不透明度", "提高目前 HUD 不透明度", "Increase HUD opacity" } },
            { "hotkey.opacityUp.hint", new[] { "每次增加 5%，最高 100%。", "每次增加 5%，最高 100%。", "5% brighter per press (max 100%)." } },
            { "hotkey.opacityDown.title", new[] { "降低当前 HUD 不透明度", "降低目前 HUD 不透明度", "Decrease HUD opacity" } },
            { "hotkey.opacityDown.hint", new[] { "每次降低 5%，最低 10%。", "每次降低 5%，最低 10%。", "5% dimmer per press (min 10%)." } },
            { "hotkey.unbound", new[] { "未设置", "未設定", "Not set" } },
            { "hotkey.capturing", new[] { "请按组合键…", "請按組合鍵…", "Press a shortcut…" } },
            { "hotkey.capture", new[] {
                "请为「{0}」按下组合键；Esc 取消，退格清除。",
                "請為「{0}」按下組合鍵；Esc 取消，退格清除。",
                "Press a combination for “{0}”. Esc cancels; Backspace clears." } },
            { "hotkey.needCombo", new[] {
                "请继续按住修饰键，并按下主按键。",
                "請繼續按住修飾鍵，並按下主按鍵。",
                "Keep holding the modifiers, then press the main key." } },
            { "hotkey.needModifier", new[] {
                "请至少使用 Ctrl 或 Alt；也可以单独使用 F1–F24。",
                "請至少使用 Ctrl 或 Alt；也可以單獨使用 F1–F24。",
                "Include Ctrl or Alt, or use a bare F1–F24 function key." } },
            { "hotkey.conflict", new[] {
                "该组合键已用于「{0}」，请先修改那一项。",
                "此組合鍵已用於「{0}」，請先修改該項目。",
                "That shortcut is already used by “{0}”. Edit that row first." } },
            { "hotkey.resetDone", new[] { "已恢复默认快捷键，点击确定后生效。", "已恢復預設快速鍵，點擊確定後生效。", "Defaults restored. Choose OK to apply." } },
            { "hotkey.cleared", new[] { "已清除这一项的快捷键。", "已清除這一項的快速鍵。", "Shortcut cleared for this action." } },
            { "hotkey.reset", new[] { "恢复默认", "恢復預設", "Defaults" } },
            { "hotkey.clear", new[] { "清除", "清除", "Clear" } },
            { "hotkey.unavailable", new[] {
                "这些快捷键已被其他程序占用，暂时无法全局注册：\n· {0}\n\n设置已经保存；请关闭占用它的程序，或重新打开快捷键设置换一个组合。",
                "這些快速鍵已被其他程式佔用，暫時無法全域註冊：\n· {0}\n\n設定已經儲存；請關閉佔用它的程式，或重新開啟快速鍵設定換一個組合。",
                "These shortcuts are reserved by another application and could not be registered globally:\n· {0}\n\nYour choices are saved. Close the conflicting app or choose another combination." } },
            { "uninstall.title", new[] { "卸载 PadHalo", "解除安裝 PadHalo", "Uninstall PadHalo" } },
            { "uninstall.confirm", new[] {
                "确定要卸载 PadHalo 并永久删除所有本地数据吗？\n\n卸载会移除程序、开始菜单快捷方式及桌面快捷方式。\n同时会删除 %LOCALAPPDATA%\\PadHalo 中的全部设置、手柄名称、布局、校准、颜色、日志和本程序保存的其他本地数据。\n\n此操作无法恢复。",
                "確定要解除安裝 PadHalo 並永久刪除所有本機資料嗎？\n\n解除安裝會移除程式、開始功能表捷徑及桌面捷徑。\n同時會刪除 %LOCALAPPDATA%\\PadHalo 中的全部設定、手把名稱、版面、校準、顏色、記錄和本程式儲存的其他本機資料。\n\n此操作無法復原。",
                "Uninstall PadHalo and permanently delete all local data?\n\nThis removes the program, Start menu shortcut and optional desktop shortcut.\nIt also deletes every setting, controller name, layout, calibration, color, log and other local data saved by PadHalo in %LOCALAPPDATA%\\PadHalo.\n\nThis cannot be undone." } },
            { "uninstall.portable", new[] {
                "当前运行的是便携版，没有安装卸载程序。\n\n将退出 PadHalo、删除便携程序文件，并永久删除 %LOCALAPPDATA%\\PadHalo 中的全部设置、手柄名称、布局、校准、颜色、日志及其他本地数据。\n\n此操作无法恢复。",
                "目前執行的是可攜版，沒有安裝解除安裝程式。\n\n將結束 PadHalo、刪除可攜程式檔案，並永久刪除 %LOCALAPPDATA%\\PadHalo 中的全部設定、手把名稱、版面、校準、顏色、記錄及其他本機資料。\n\n此操作無法復原。",
                "This is the portable edition and has no installed uninstaller.\n\nPadHalo will exit, delete its portable program file and permanently erase every setting, controller name, layout, calibration, color, log and other local data in %LOCALAPPDATA%\\PadHalo.\n\nThis cannot be undone." } },
            { "uninstall.missing", new[] { "未找到 PadHalo 卸载程序。", "找不到 PadHalo 解除安裝程式。", "The PadHalo uninstaller was not found." } },
            { "uninstall.deleteFailed", new[] {
                "无法删除部分本地数据：\n{0}\n\n请关闭占用这些文件的程序后手动删除，或重新运行卸载。",
                "無法刪除部分本機資料：\n{0}\n\n請關閉佔用這些檔案的程式後手動刪除，或重新執行解除安裝。",
                "Some local data could not be deleted:\n{0}\n\nClose any program using those files and remove them manually, or run the uninstall again." } },
            { "license.title", new[] { "许可、非商用与免责声明", "授權、非商用與免責聲明", "License, non-commercial use & disclaimer" } },
            { "license.github", new[] { "打开 GitHub 仓库", "開啟 GitHub 儲存庫", "Open GitHub repository" } },
            { "license.close", new[] { "关闭", "關閉", "Close" } },
            { "license.missing", new[] {
                "许可文件 LICENSE.txt 未找到。\n\nPadHalo 是免费、禁止商用的软件；从未授权任何人销售。若已付款请立即要求收款方全额退款。\n\n仓库：https://github.com/syeet5/PadHalo\n条款：https://github.com/syeet5/PadHalo/blob/main/LICENSE.txt",
                "授權檔案 LICENSE.txt 找不到。\n\nPadHalo 是免費、禁止商用的軟體；從未授權任何人銷售。若已付款請立即要求收款方全額退款。\n\n儲存庫：https://github.com/syeet5/PadHalo\n條款：https://github.com/syeet5/PadHalo/blob/main/LICENSE.txt",
                "LICENSE.txt was not found.\n\nPadHalo is free and non-commercial; nobody is authorised to sell it. If you paid, request a full refund from the payee immediately.\n\nRepository: https://github.com/syeet5/PadHalo\nTerms: https://github.com/syeet5/PadHalo/blob/main/LICENSE.txt" } },
            { "layout.custom", new[] { "自定义", "自訂", "Custom" } },
            { "size.small", new[] { "小", "小", "Small" } },
            { "size.medium", new[] { "中", "中", "Medium" } },
            { "size.large", new[] { "大", "大", "Large" } },
            { "section.colors", new[] { "颜色", "顏色", "Colors" } },
            { "colors.one", new[] { "颜色 1", "顏色 1", "Color 1" } },
            { "colors.base", new[] { "基础颜色", "基礎顏色", "Base color" } },
            { "colors.two", new[] { "颜色 2", "顏色 2", "Color 2" } },
            { "colors.pressed", new[] { "按下颜色", "按下顏色", "Pressed color" } },
            { "section.position", new[] { "窗口位置", "視窗位置", "Position" } },
            { "action.exit", new[] { "退出 PadHalo", "結束 PadHalo", "Exit PadHalo" } },
            { "editor.buttonsShown", new[] { "显示的按键", "顯示的按鍵", "Buttons shown" } },
            { "editor.iconStyle", new[] { "图标样式", "圖示樣式", "Icon style" } },
            { "editor.snap", new[] { "吸附网格", "吸附網格", "Snap to grid" } },
            { "editor.reset", new[] { "恢复默认", "還原預設", "Reset" } },
            { "editor.done", new[] { "完成", "完成", "Done" } },
            { "editor.empty", new[] { "还没有显示任何按键，请在右侧勾选", "尚未顯示任何按鍵，請在右側勾選", "No buttons shown — select some on the right" } },
            { "el.triggerLeft", new[] { "左扳机", "左扳機", "Left trigger" } },
            { "el.triggerRight", new[] { "右扳机", "右扳機", "Right trigger" } },
            { "el.shoulderLeft", new[] { "左肩键", "左肩鍵", "Left bumper" } },
            { "el.shoulderRight", new[] { "右肩键", "右肩鍵", "Right bumper" } },
            { "el.minus", new[] { "减号键", "減號鍵", "Minus" } },
            { "el.plus", new[] { "加号键", "加號鍵", "Plus" } },
            { "el.share", new[] { "分享键", "分享鍵", "Share" } },
            { "el.options", new[] { "选项键", "選項鍵", "Options" } },
            { "el.view", new[] { "视图键", "檢視鍵", "View" } },
            { "el.menu", new[] { "菜单键", "選單鍵", "Menu" } },
            { "el.leftStick", new[] { "左摇杆", "左搖桿", "Left stick" } },
            { "el.rightStick", new[] { "右摇杆", "右搖桿", "Right stick" } },
            { "el.dpad", new[] { "十字键", "十字鍵", "D-pad" } },
            { "el.up", new[] { "上键", "上鍵", "Up" } },
            { "el.left", new[] { "左键", "左鍵", "Left" } },
            { "el.right", new[] { "右键", "右鍵", "Right" } },
            { "el.down", new[] { "下键", "下鍵", "Down" } }
        };

        public static AppLanguage Current
        {
            get { return _current; }
            set
            {
                if (value == null || !_languages.Contains(value)) value = _languages[0];
                _current = value;
            }
        }

        public static IList<AppLanguage> Languages
        {
            get { return _readOnlyLanguages; }
        }

        public static string T(string key)
        {
            string[] localized;
            if (!Strings.TryGetValue(key, out localized))
            {
                return key;
            }
            string text;
            if (_current.ExtensionStrings != null && _current.ExtensionStrings.TryGetValue(key, out text))
            {
                return text;
            }
            if (_current.BuiltInIndex >= 0 && _current.BuiltInIndex < localized.Length)
            {
                return localized[_current.BuiltInIndex];
            }
            // Community packs may be partial. Untranslated keys stay readable
            // through the built-in English fallback.
            return localized[2];
        }

        public static string F(string key, params object[] args)
        {
            return string.Format(CultureInfo.InvariantCulture, T(key), args);
        }

        /// <summary>
        /// Registers a community language. Call this from an ILanguagePack, or
        /// directly before the first window opens. Codes are case-insensitive.
        /// </summary>
        public static AppLanguage Register(string code, string nativeName, IDictionary<string, string> strings)
        {
            string normalizedCode = (code ?? string.Empty).Trim().Replace('_', '-').ToLowerInvariant();
            string displayName = (nativeName ?? string.Empty).Trim();
            if (normalizedCode.Length == 0 || displayName.Length == 0) return null;
            for (int i = 0; i < _languages.Count; i++)
            {
                if (string.Equals(_languages[i].Code, normalizedCode, StringComparison.OrdinalIgnoreCase))
                    return _languages[i];
            }
            Dictionary<string, string> copy = new Dictionary<string, string>(StringComparer.Ordinal);
            if (strings != null)
            {
                foreach (KeyValuePair<string, string> pair in strings)
                {
                    if (!string.IsNullOrEmpty(pair.Key) && pair.Value != null) copy[pair.Key] = pair.Value;
                }
            }
            AppLanguage language = new AppLanguage(normalizedCode, displayName, -1, copy);
            _languages.Add(language);
            return language;
        }

        /// <summary>
        /// Discovers ILanguagePack implementations in the program assembly.
        /// Adding a new language only needs a new source file, not an edit to
        /// the settings form, enum, installer, or core translation tables.
        /// </summary>
        public static void LoadExtensions()
        {
            Type[] types;
            try
            {
                types = typeof(Loc).Assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                types = ex.Types ?? new Type[0];
            }
            for (int i = 0; i < types.Length; i++)
            {
                Type type = types[i];
                if (type == null || !type.IsClass || type.IsAbstract ||
                    !typeof(ILanguagePack).IsAssignableFrom(type)) continue;
                try
                {
                    ILanguagePack pack = (ILanguagePack)Activator.CreateInstance(type, true);
                    if (pack != null) Register(pack.Code, pack.NativeName, pack.Strings);
                }
                catch (Exception ex)
                {
                    AppLog.Write("Could not load language pack " + type.FullName + ": " + ex.Message);
                }
            }
        }

        public static bool TryParse(string value, out AppLanguage language)
        {
            language = AppLanguage.SimplifiedChinese;
            if (string.IsNullOrEmpty(value)) return false;
            string normalized = value.Trim().Replace("_", "-").ToLowerInvariant();
            switch (normalized)
            {
                case "zh-hans":
                case "zh-cn":
                case "chs":
                case "simplified":
                case "simplifiedchinese":
                    language = AppLanguage.SimplifiedChinese;
                    return true;
                case "zh-hant":
                case "zh-tw":
                case "zh-hk":
                case "cht":
                case "traditional":
                case "traditionalchinese":
                    language = AppLanguage.TraditionalChinese;
                    return true;
                case "en":
                case "en-us":
                case "en-gb":
                case "english":
                    language = AppLanguage.English;
                    return true;
            }
            for (int i = 0; i < _languages.Count; i++)
            {
                AppLanguage candidate = _languages[i];
                if (string.Equals(candidate.Code, normalized, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(candidate.NativeName, normalized, StringComparison.OrdinalIgnoreCase))
                {
                    language = candidate;
                    return true;
                }
            }
            return false;
        }
    }
}
