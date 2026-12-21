using System;
using System.Collections.Generic;
using System.Globalization;

namespace PadHalo
{
    internal enum UiLanguage
    {
        SimplifiedChinese = 0,
        TraditionalChinese = 1,
        English = 2
    }

    /// <summary>
    /// Small, dependency-free string table. Each entry is ordered
    /// 简体中文 / 繁體中文 / English so the selected UI language applies
    /// everywhere without relying on a satellite assembly.
    /// </summary>
    internal static class Loc
    {
        private static UiLanguage _current = UiLanguage.SimplifiedChinese;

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
            { "section.language", new[] { "语言", "語言", "Language" } },
            { "section.screens", new[] { "显示屏幕", "顯示螢幕", "Display" } },
            { "screen.name", new[] { "屏幕 {0}", "螢幕 {0}", "Display {0}" } },
            { "screen.showHere", new[] { "在此屏幕显示", "在此螢幕顯示", "Show on this screen" } },
            { "section.layout", new[] { "手柄布局", "手柄版面", "Controller layout" } },
            { "layout.edit", new[] { "编辑自定义布局…", "編輯自訂版面…", "Edit custom layout…" } },
            { "layout.size", new[] { "布局大小", "版面大小", "Size" } },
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

        public static UiLanguage Current
        {
            get { return _current; }
            set
            {
                if (!Enum.IsDefined(typeof(UiLanguage), value))
                {
                    value = UiLanguage.SimplifiedChinese;
                }
                _current = value;
            }
        }

        public static string T(string key)
        {
            string[] localized;
            if (!Strings.TryGetValue(key, out localized))
            {
                return key;
            }
            return localized[(int)_current];
        }

        public static string F(string key, params object[] args)
        {
            return string.Format(CultureInfo.InvariantCulture, T(key), args);
        }

        public static bool TryParse(string value, out UiLanguage language)
        {
            language = UiLanguage.SimplifiedChinese;
            if (string.IsNullOrEmpty(value)) return false;
            string normalized = value.Trim().Replace("_", "-").ToLowerInvariant();
            switch (normalized)
            {
                case "zh-hans":
                case "zh-cn":
                case "chs":
                case "simplified":
                case "simplifiedchinese":
                    language = UiLanguage.SimplifiedChinese;
                    return true;
                case "zh-hant":
                case "zh-tw":
                case "zh-hk":
                case "cht":
                case "traditional":
                case "traditionalchinese":
                    language = UiLanguage.TraditionalChinese;
                    return true;
                case "en":
                case "en-us":
                case "en-gb":
                case "english":
                    language = UiLanguage.English;
                    return true;
                default:
                    return false;
            }
        }
    }
}
