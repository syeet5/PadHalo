using System;
using System.Windows.Forms;

namespace PadHalo
{
    /// <summary>
    /// Owns the hidden window that receives WM_HOTKEY. Registration is
    /// intentionally driven by ShortcutCatalog, so adding actions or changing
    /// the editor never requires touching the Win32 plumbing.
    /// </summary>
    internal sealed class GlobalHotkeyManager : IDisposable
    {
        private const int HotkeyIdBase = 0x5048;
        private readonly HotkeyMessageWindow _window;
        private readonly bool[] _registered = new bool[ShortcutSettings.Count];
        private bool _disposed;

        public event Action<ShortcutAction> Pressed;

        public GlobalHotkeyManager()
        {
            _window = new HotkeyMessageWindow();
            _window.HotkeyPressed += OnHotkeyMessage;
            // Force handle creation now; the window is never shown.
            IntPtr unused = _window.Handle;
            GC.KeepAlive(unused);
        }

        public bool[] Apply(ShortcutSettings settings)
        {
            return Apply(settings, true);
        }

        public bool[] Apply(ShortcutSettings settings, bool enabled)
        {
            if (_disposed) return new bool[ShortcutSettings.Count];
            UnregisterAll();
            if (!enabled)
            {
                AppLog.Write("Global hotkeys disabled by preference; no keys registered.");
                return (bool[])_registered.Clone();
            }
            ShortcutAction[] actions = ShortcutCatalog.Actions;
            for (int i = 0; i < actions.Length; i++)
            {
                ShortcutAction action = actions[i];
                ShortcutBinding binding = settings == null ? null : settings.Get(action);
                if (binding == null || !binding.IsSet) continue;
                bool ok = NativeMethods.RegisterHotKey(_window.Handle, HotkeyIdBase + (int)action,
                    binding.Modifiers | NativeMethods.MOD_NOREPEAT, binding.VirtualKey);
                _registered[(int)action] = ok;
                AppLog.Write("Hotkey " + action + " (" + ShortcutCatalog.Format(binding) + "): " +
                    (ok ? "registered" : "unavailable (reserved by another app or duplicate)"));
            }
            return (bool[])_registered.Clone();
        }

        /// <summary>Temporarily releases all keys while the shortcut editor is recording.</summary>
        public void Suspend()
        {
            UnregisterAll();
        }

        private void UnregisterAll()
        {
            if (_window == null || !_window.IsHandleCreated) return;
            for (int i = 0; i < _registered.Length; i++)
            {
                if (_registered[i]) NativeMethods.UnregisterHotKey(_window.Handle, HotkeyIdBase + i);
                _registered[i] = false;
            }
        }

        private void OnHotkeyMessage(int id)
        {
            int index = id - HotkeyIdBase;
            if (index < 0 || index >= ShortcutSettings.Count) return;
            Action<ShortcutAction> handler = Pressed;
            if (handler != null) handler((ShortcutAction)index);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            UnregisterAll();
            if (_window != null) _window.Dispose();
        }

        private sealed class HotkeyMessageWindow : Form
        {
            public event Action<int> HotkeyPressed;

            public HotkeyMessageWindow()
            {
                ShowInTaskbar = false;
                FormBorderStyle = FormBorderStyle.None;
                StartPosition = FormStartPosition.Manual;
                Location = new System.Drawing.Point(-32000, -32000);
                Size = new System.Drawing.Size(1, 1);
                Text = "PadHalo hotkeys";
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == NativeMethods.WM_HOTKEY)
                {
                    Action<int> handler = HotkeyPressed;
                    if (handler != null) handler(m.WParam.ToInt32());
                    return;
                }
                base.WndProc(ref m);
            }
        }
    }
}
