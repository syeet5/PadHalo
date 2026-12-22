using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Forms;

namespace PadHalo
{
    internal enum ShortcutAction
    {
        ToggleHud = 0,
        SizeUp = 1,
        SizeDown = 2,
        OpacityUp = 3,
        OpacityDown = 4
    }

    /// <summary>
    /// One customizable global hotkey. Modifiers use the Win32 MOD_* bits;
    /// VirtualKey is zero for an intentionally unassigned action.
    /// </summary>
    internal sealed class ShortcutBinding
    {
        public uint Modifiers;
        public uint VirtualKey;

        public ShortcutBinding()
        {
        }

        public ShortcutBinding(uint modifiers, uint virtualKey)
        {
            Modifiers = modifiers;
            VirtualKey = virtualKey;
        }

        public bool IsSet
        {
            get { return VirtualKey != 0; }
        }

        public ShortcutBinding Clone()
        {
            return new ShortcutBinding(Modifiers, VirtualKey);
        }

        public bool SameAs(ShortcutBinding other)
        {
            if (other == null) return VirtualKey == 0;
            return Modifiers == other.Modifiers && VirtualKey == other.VirtualKey;
        }
    }

    /// <summary>
    /// Global shortcut table. Add a new ShortcutAction and one entry here to
    /// extend it without touching the registration loop or settings serializer.
    /// </summary>
    internal sealed class ShortcutSettings
    {
        public const int Count = 5;
        private readonly ShortcutBinding[] _items = new ShortcutBinding[Count];

        public ShortcutSettings()
        {
            ShortcutBinding[] defaults = ShortcutCatalog.Defaults();
            for (int i = 0; i < Count; i++) _items[i] = defaults[i].Clone();
        }

        public ShortcutBinding Get(ShortcutAction action)
        {
            return _items[(int)action];
        }

        public void Set(ShortcutAction action, ShortcutBinding binding)
        {
            _items[(int)action] = binding != null ? binding.Clone() : new ShortcutBinding();
        }

        public void CopyFrom(ShortcutSettings source)
        {
            if (source == null) return;
            for (int i = 0; i < Count; i++) _items[i] = source._items[i].Clone();
        }

        public ShortcutSettings Clone()
        {
            ShortcutSettings copy = new ShortcutSettings();
            copy.CopyFrom(this);
            return copy;
        }

        public ShortcutBinding[] ToArray()
        {
            ShortcutBinding[] copy = new ShortcutBinding[Count];
            for (int i = 0; i < Count; i++) copy[i] = _items[i].Clone();
            return copy;
        }
    }

    internal static class ShortcutCatalog
    {
        private const uint ModAlt = 0x0001;
        private const uint ModControl = 0x0002;
        private const uint ModShift = 0x0004;
        private const uint ModWin = 0x0008;
        private const uint AllModifiers = ModAlt | ModControl | ModShift | ModWin;

        public static readonly ShortcutAction[] Actions =
        {
            ShortcutAction.ToggleHud, ShortcutAction.SizeUp, ShortcutAction.SizeDown,
            ShortcutAction.OpacityUp, ShortcutAction.OpacityDown
        };

        private static ShortcutBinding CtrlAlt(uint key)
        {
            return new ShortcutBinding(ModControl | ModAlt, key);
        }

        public static ShortcutBinding[] Defaults()
        {
            return new ShortcutBinding[]
            {
                CtrlAlt((uint)Keys.H),
                CtrlAlt((uint)Keys.Oemplus),
                CtrlAlt((uint)Keys.OemMinus),
                CtrlAlt((uint)Keys.PageUp),
                CtrlAlt((uint)Keys.PageDown)
            };
        }

        public static string TitleKey(ShortcutAction action)
        {
            switch (action)
            {
                case ShortcutAction.ToggleHud: return "hotkey.toggle.title";
                case ShortcutAction.SizeUp: return "hotkey.sizeUp.title";
                case ShortcutAction.SizeDown: return "hotkey.sizeDown.title";
                case ShortcutAction.OpacityUp: return "hotkey.opacityUp.title";
                default: return "hotkey.opacityDown.title";
            }
        }

        public static string HintKey(ShortcutAction action)
        {
            switch (action)
            {
                case ShortcutAction.ToggleHud: return "hotkey.toggle.hint";
                case ShortcutAction.SizeUp: return "hotkey.sizeUp.hint";
                case ShortcutAction.SizeDown: return "hotkey.sizeDown.hint";
                case ShortcutAction.OpacityUp: return "hotkey.opacityUp.hint";
                default: return "hotkey.opacityDown.hint";
            }
        }

        public static string Format(ShortcutBinding binding)
        {
            if (binding == null || !binding.IsSet) return Loc.T("hotkey.unbound");
            List<string> parts = new List<string>();
            if ((binding.Modifiers & ModControl) != 0) parts.Add("Ctrl");
            if ((binding.Modifiers & ModAlt) != 0) parts.Add("Alt");
            if ((binding.Modifiers & ModShift) != 0) parts.Add("Shift");
            if ((binding.Modifiers & ModWin) != 0) parts.Add("Win");
            parts.Add(KeyName(binding.VirtualKey));
            return string.Join(" + ", parts.ToArray());
        }

        private static string KeyName(uint code)
        {
            Keys key = (Keys)code;
            if (key >= Keys.D0 && key <= Keys.D9) return ((char)('0' + (key - Keys.D0))).ToString();
            if (key >= Keys.NumPad0 && key <= Keys.NumPad9) return "Num" + (key - Keys.NumPad0);
            if (key >= Keys.F1 && key <= Keys.F24) return key.ToString();
            switch (key)
            {
                case Keys.Oemplus: return "=";
                case Keys.OemMinus: return "-";
                case Keys.Oemcomma: return ",";
                case Keys.OemPeriod: return ".";
                case Keys.OemQuestion: return "/";
                case Keys.Oem1: return ";";
                case Keys.Oem7: return "'";
                case Keys.Oemtilde: return "`";
                case Keys.OemOpenBrackets: return "[";
                case Keys.OemCloseBrackets: return "]";
                case Keys.OemPipe: return "\\";
                case Keys.PageUp: return "PageUp";
                case Keys.PageDown: return "PageDown";
                case Keys.Capital: return "CapsLock";
                case Keys.Back: return "Backspace";
                case Keys.Return: return "Enter";
                case Keys.Escape: return "Esc";
                default: return key.ToString();
            }
        }

        public static uint NativeModifiers(Keys modifiers)
        {
            uint value = 0;
            if ((modifiers & Keys.Control) != 0) value |= ModControl;
            if ((modifiers & Keys.Alt) != 0) value |= ModAlt;
            if ((modifiers & Keys.Shift) != 0) value |= ModShift;
            return value & AllModifiers;
        }

        public static bool IsModifierKey(Keys key)
        {
            return key == Keys.ControlKey || key == Keys.LControlKey || key == Keys.RControlKey ||
                   key == Keys.Menu || key == Keys.LMenu || key == Keys.RMenu ||
                   key == Keys.ShiftKey || key == Keys.LShiftKey || key == Keys.RShiftKey ||
                   key == Keys.LWin || key == Keys.RWin;
        }

        public static bool HasRegisterableModifier(uint modifiers)
        {
            // Ctrl, Alt or Win keeps a normal typing key from being swallowed
            // globally. Shift-only and bare keys are intentionally rejected.
            return (modifiers & (ModControl | ModAlt | ModWin)) != 0;
        }

        public static bool IsValidCombination(uint modifiers, uint virtualKey)
        {
            if (virtualKey == 0) return true;
            if (HasRegisterableModifier(modifiers)) return true;
            // Bare function keys are also safe as opt-in global shortcuts.
            return virtualKey >= (uint)Keys.F1 && virtualKey <= (uint)Keys.F24;
        }

        public static ShortcutBinding FromStorage(string text)
        {
            if (string.IsNullOrEmpty(text)) return new ShortcutBinding();
            string[] parts = text.Split(',');
            uint mods;
            uint key;
            if (parts.Length != 2 ||
                !uint.TryParse(parts[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out mods) ||
                !uint.TryParse(parts[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out key))
            {
                return new ShortcutBinding();
            }
            if ((mods & ~AllModifiers) != 0 || key > 255) return new ShortcutBinding();
            return new ShortcutBinding(mods, key);
        }

        public static string ToStorage(ShortcutBinding binding)
        {
            if (binding == null) return "0,0";
            return (binding.Modifiers & AllModifiers).ToString(CultureInfo.InvariantCulture) + "," +
                   binding.VirtualKey.ToString(CultureInfo.InvariantCulture);
        }
    }
}
