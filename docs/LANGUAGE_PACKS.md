# 添加一种界面语言

PadHalo 的界面语言是数据驱动的。简体中文、繁體中文和 English 是内置语言；其他语言只需要在 `src\Languages\` 下增加一个实现 `ILanguagePack` 的 C# 文件，不需要修改枚举、设置界面、核心翻译表或 `Program.cs`。

## 最小示例：法语

新建 `src\Languages\FrenchLanguagePack.cs`：

```csharp
using System.Collections.Generic;

namespace PadHalo
{
    internal sealed class FrenchLanguagePack : ILanguagePack
    {
        // 写进 settings.ini 的 language= 值；建议用小写 BCP 47 代码。
        public string Code { get { return "fr"; } }

        // 显示在“界面与偏好 → 语言”按钮上的名称，尽量简短。
        public string NativeName { get { return "Français"; } }

        public IDictionary<string, string> Strings
        {
            get
            {
                Dictionary<string, string> text = new Dictionary<string, string>();
                text["settings.title"] = "Paramètres PadHalo";
                text["action.exit"] = "Quitter PadHalo";
                text["section.language"] = "Langue";
                text["theme.label"] = "Thème";
                text["section.dpad"] = "Croix directionnelle";
                text["dpad.chevron"] = "Chevrons";
                text["dpad.pentagon"] = "Pentagone";
                text["dpad.keycap"] = "Touches";
                // 其余 key 见 src\Localization.cs 顶部内置词条。
                return text;
            }
        }
    }
}
```

完成。运行 `build.ps1` 会自动递归编译 `src\` 下的 `.cs`；程序启动时 `Loc.LoadExtensions()` 通过反射找到所有非抽象的 `ILanguagePack` 实现并注册它，语言选择行会自动出现第四个按钮。

## 规则和回退

- 项目使用 C# 5 编译器（.NET Framework 4.x 的 `csc.exe`），请使用 `{ get { return ...; } }` 写法，不要用 `=>` 表达式体成员或 C# 6+ 语法。
- `Code` 和 `NativeName` 不能为空；重复的 `Code`（不区分大小写）会被忽略。代码只允许用字母、数字、`-`，建议使用语言自身的短名称作为 `NativeName`。
- `Strings` 中只写已经翻译的词条即可。任何缺失的 key、或没有注册的值，都会自动显示内置 **English**，所以部分翻译的语言包也可以安全预览；等全部翻译完再提交。
- 内置的三个语言可用旧代码/别名加载（`zh-hans`、`zh-cn`、`chs`、`zh-hant`、`zh-tw`、`zh-hk`、`cht`、`en`、`en-us` 等）。新语言按 `Code` 或 `NativeName` 匹配。
- 设置保存的是 `Code`；如果修改 `Code`，旧设置会回到简体中文，请提前在 PR 里说明或保留旧代码兼容别名。
- 语言行每行最多三项，多出的语言自动换行，设置窗口高度自动增加；名字过长会用省略号缩写。左侧地球图标和主页面“设置”按钮上的地球图标是固定的语言入口，不需要语言包提供图片。
- 若要新增的语言需要英文之外的专门的 `HudText` 间隔/缩写规则，可扩展 `HudLayout.cs` 的 `HudText`；通常不需要，留空即可回退英文。

## 常见词条

内置词条全部位于 [src/Localization.cs](../src/Localization.cs) 顶部的 `Strings` 字典。建议优先翻译：设置入口、选择手柄/正在编辑提示、显示屏幕、手柄布局、方向键形态、颜色（基础色/按下色）、透明度、位置、界面与偏好、语言/主题、卸载警告、等待连接与许可。

与新版功能最相关、容易漏掉的 key：

| key | English | 说明 |
| --- | --- | --- |
| `controller.selectHint` | Choose a HUD to edit | 手柄列表右侧提示 |
| `controller.editing` | Editing · {0} | 当前 HUD 操作栏 |
| `controller.showLabel` | Show | 当前 HUD 显示开关旁 |
| `controller.rename` | Rename | 当前 HUD 操作栏按钮 |
| `cal.calibrate` | Calibrate | 当前 HUD 操作栏按钮 |
| `section.dpad` | D-pad | 方向键形态行 |
| `dpad.chevron` | Chevrons | 折线形态 |
| `dpad.pentagon` | Pentagon | 五边形形态 |
| `dpad.keycap` | Keycaps | 键帽形态 |
| `uninstall.confirm` | Uninstall…permanently delete… | 安装版卸载警告，**必须明确说明删除全部本地数据且无法恢复** |
| `uninstall.portable` | This is the portable edition… | 便携版卸载警告 |
| `uninstall.deleteFailed` | Some local data could not be deleted… | 删除失败提示，`{0}` 是路径与错误 |
| `trail.label` / `trail.off` / `trail.unit` | Stick trail / Off / s | 摇杆轨迹滑块及秒数单位 |
| `prefs.shortcuts` / `prefs.shortcutsHint` | Global shortcuts / Show · Size · Opacity | 偏好页快捷键入口卡片 |
| `hotkey.*` | Custom shortcuts, action titles/hints, conflict, unavailable… | 快捷键编辑器、注册失败提示；新增快捷键动作时一并补词条 |

## 提交语言包

1. 只提交你实际翻译好的词条，空字符串不是回退，会显示空白；不确定时请直接不写这个 key。
2. 请自行确认语言名称用该语言自己的写法，并在 Windows 上实际打开设置 → 界面与偏好 → 语言，检查前三页和卸载警告没有截断或乱码。
3. 不需要上传 GitHub 的商业授权、无需改动版本号；语言包和源码一样遵循仓库的 LICENSE。

## 安装器的语言

PadHalo 主程序和 Inno Setup 安装器是两套独立的语言资源：

- 主程序语言包由本页的 `ILanguagePack` 自动加载。
- 安装器的 `ShowLanguageDialog=yes` 已经设置为**先询问语言**（语言选择在欢迎页之前）。如果要让未来重新打包的安装器也包含新语言，还需要在 `installer\PadHalo.iss` 的 `[Languages]` 增加 Inno Setup 对应的 `.isl`，并在 `[CustomMessages]` 增加该语言的安装器消息；未提供的语言不会自动出现在安装向导。
- 按当前项目要求，修改主程序语言包或安装器脚本时不需要急着打包安装包；发布时再运行 `build-installer.ps1`。
