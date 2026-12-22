using System;
using System.Runtime.InteropServices;

namespace PadHalo
{
    internal struct PadState
    {
        public bool Connected;
        public uint Packet;
        public ushort Buttons;
        public byte LeftTrigger;
        public byte RightTrigger;
        public short LeftX;
        public short LeftY;
        public short RightX;
        public short RightY;

        public bool Down(ushort mask)
        {
            return Connected && (Buttons & mask) != 0;
        }
    }

    internal static class PadButtons
    {
        public const ushort DPadUp = 0x0001;
        public const ushort DPadDown = 0x0002;
        public const ushort DPadLeft = 0x0004;
        public const ushort DPadRight = 0x0008;
        public const ushort Start = 0x0010;
        public const ushort Back = 0x0020;
        public const ushort LeftThumb = 0x0040;
        public const ushort RightThumb = 0x0080;
        public const ushort LeftShoulder = 0x0100;
        public const ushort RightShoulder = 0x0200;
        public const ushort A = 0x1000;
        public const ushort B = 0x2000;
        public const ushort X = 0x4000;
        public const ushort Y = 0x8000;
    }

    /// <summary>
    /// Reads all controllers exposed by Windows:
    ///   slots 0-3  XInput (Xbox and XInput-mode third-party pads),
    ///   slots 4-19 the legacy Windows joystick API (generic DirectInput/HID pads).
    /// The legacy devices are the fallback for off-brand controllers whose
    /// proprietary PC mode does not advertise an XInput interface.
    /// </summary>
    internal sealed class InputReader
    {
        public const int XInputCapacity = 4;
        public const int LegacyCapacity = 16;
        public const int Capacity = XInputCapacity + LegacyCapacity;
        public const int LegacySlotBase = XInputCapacity;

        [StructLayout(LayoutKind.Sequential)]
        private struct XInputGamepad
        {
            public ushort Buttons;
            public byte LeftTrigger;
            public byte RightTrigger;
            public short LeftThumbX;
            public short LeftThumbY;
            public short RightThumbX;
            public short RightThumbY;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct XInputState
        {
            public uint PacketNumber;
            public XInputGamepad Gamepad;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct JoyInfoEx
        {
            public uint Size;
            public uint Flags;
            public uint X;
            public uint Y;
            public uint Z;
            public uint R;
            public uint U;
            public uint V;
            public uint Buttons;
            public uint ButtonNumber;
            public uint PointOfView;
            public uint Reserved1;
            public uint Reserved2;
        }

        internal sealed class JoyCaps
        {
            public int Id;
            public string Name;
            public ushort VendorId;
            public ushort ProductId;
            public uint XMin;
            public uint XMax;
            public uint YMin;
            public uint YMax;
            public uint ZMin;
            public uint ZMax;
            public uint RMin;
            public uint RMax;
            public uint UMin;
            public uint UMax;
            public uint VMin;
            public uint VMax;
            public uint ButtonCount;
            public uint Caps;
            public uint Axes;
            public bool IsPlayStation;

            public bool HasZ { get { return (Caps & 0x0001) != 0; } }
            public bool HasR { get { return (Caps & 0x0002) != 0; } }
            public bool HasU { get { return (Caps & 0x0004) != 0; } }
            public bool HasV { get { return (Caps & 0x0008) != 0; } }
        }

        private const uint ERROR_SUCCESS = 0;
        private const uint JOY_RETURNALL = 0x000000FF;

        [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
        private static extern uint XInputGetState14(uint userIndex, out XInputState state);

        [DllImport("xinput1_3.dll", EntryPoint = "XInputGetState")]
        private static extern uint XInputGetState13(uint userIndex, out XInputState state);

        [DllImport("xinput1_2.dll", EntryPoint = "XInputGetState")]
        private static extern uint XInputGetState12(uint userIndex, out XInputState state);

        [DllImport("xinput1_1.dll", EntryPoint = "XInputGetState")]
        private static extern uint XInputGetState11(uint userIndex, out XInputState state);

        [DllImport("xinput9_1_0.dll", EntryPoint = "XInputGetState")]
        private static extern uint XInputGetState910(uint userIndex, out XInputState state);

        [DllImport("winmm.dll")]
        private static extern uint joyGetNumDevs();

        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        private static extern uint joyGetDevCapsW(UIntPtr id, IntPtr caps, uint size);

        [DllImport("winmm.dll")]
        private static extern uint joyGetPosEx(uint id, ref JoyInfoEx info);

        private readonly bool _demo;
        private int _api;
        private readonly JoyCaps[] _joyCaps = new JoyCaps[LegacyCapacity];
        private int _joyScanCountdown;
        private bool _joyScanUnavailable;
        private readonly string[] _xinputNames = new string[XInputCapacity];
        private readonly ushort[] _xinputVendors = new ushort[XInputCapacity];
        private readonly ushort[] _xinputProducts = new ushort[XInputCapacity];
        private int _xinputMask = -1;

        public InputReader(bool demo)
        {
            _demo = demo;
            _api = 4;
            if (!_demo) ScanLegacyDevices();
        }

        public PadState Read()
        {
            PadState[] states = ReadAll();
            for (int slot = 0; slot < states.Length; slot++)
            {
                if (states[slot].Connected) return states[slot];
            }
            PadState none = new PadState();
            none.Connected = false;
            return none;
        }

        /// <summary>Snapshot of every supported controller; the array index is the profile slot.</summary>
        public PadState[] ReadAll()
        {
            PadState[] states = new PadState[Capacity];
            if (_demo)
            {
                states[0] = HudRenderer.CreateDemoState();
                PadState second = new PadState();
                second.Connected = true;
                second.Buttons = (ushort)(PadButtons.B | PadButtons.RightShoulder | PadButtons.Start);
                second.LeftTrigger = 28;
                second.RightTrigger = 206;
                second.LeftX = 21200;
                second.LeftY = -13800;
                second.RightX = -17600;
                second.RightY = 8200;
                states[1] = second;
                return states;
            }

            int connectedMask = 0;
            for (int slot = 0; slot < XInputCapacity; slot++)
            {
                XInputState native;
                uint result = ReadNative((uint)slot, out native);
                if (result == ERROR_SUCCESS)
                {
                    connectedMask |= 1 << slot;
                    PadState state = new PadState();
                    state.Connected = true;
                    state.Packet = native.PacketNumber;
                    state.Buttons = native.Gamepad.Buttons;
                    state.LeftTrigger = native.Gamepad.LeftTrigger;
                    state.RightTrigger = native.Gamepad.RightTrigger;
                    state.LeftX = native.Gamepad.LeftThumbX;
                    state.LeftY = native.Gamepad.LeftThumbY;
                    state.RightX = native.Gamepad.RightThumbX;
                    state.RightY = native.Gamepad.RightThumbY;
                    states[slot] = state;
                }
            }
            RefreshXInputMetadata(connectedMask);

            if (!_joyScanUnavailable)
            {
                if (--_joyScanCountdown <= 0) ScanLegacyDevices();
                for (int id = 0; id < LegacyCapacity; id++)
                {
                    JoyCaps caps = _joyCaps[id];
                    if (caps == null) continue;
                    JoyInfoEx info = new JoyInfoEx();
                    info.Size = (uint)Marshal.SizeOf(typeof(JoyInfoEx));
                    info.Flags = JOY_RETURNALL;
                    uint result;
                    try { result = joyGetPosEx((uint)id, ref info); }
                    catch { _joyScanUnavailable = true; break; }
                    if (result != ERROR_SUCCESS) continue;
                    states[LegacySlotBase + id] = MapLegacy(caps, ref info);
                }
            }
            return states;
        }

        public bool IsLegacySlot(int slot)
        {
            return slot >= LegacySlotBase && slot < Capacity;
        }

        public string GetModelName(int slot)
        {
            if (slot < 0 || slot >= Capacity) return string.Empty;
            if (slot < XInputCapacity) return _xinputNames[slot] ?? string.Empty;
            JoyCaps caps = _joyCaps[slot - LegacySlotBase];
            return caps == null ? string.Empty : (caps.Name ?? string.Empty);
        }

        public ushort GetVendorId(int slot)
        {
            if (slot < 0 || slot >= Capacity) return 0;
            if (slot < XInputCapacity) return _xinputVendors[slot];
            JoyCaps caps = _joyCaps[slot - LegacySlotBase];
            return caps == null ? (ushort)0 : caps.VendorId;
        }

        public ushort GetProductId(int slot)
        {
            if (slot < 0 || slot >= Capacity) return 0;
            if (slot < XInputCapacity) return _xinputProducts[slot];
            JoyCaps caps = _joyCaps[slot - LegacySlotBase];
            return caps == null ? (ushort)0 : caps.ProductId;
        }

        public HudLayoutPreset RecommendPreset(int slot)
        {
            return ControllerModels.Recommend(GetModelName(slot), GetVendorId(slot), GetProductId(slot),
                IsLegacySlot(slot));
        }

        private void RefreshXInputMetadata(int connectedMask)
        {
            if (_xinputMask == connectedMask) return;
            _xinputMask = connectedMask;
            for (int i = 0; i < XInputCapacity; i++)
            {
                _xinputNames[i] = null;
                _xinputVendors[i] = 0;
                _xinputProducts[i] = 0;
            }
            if (connectedMask == 0) return;
            PnpControllerRecord[] records = ControllerModels.QueryXInputControllers();
            int connected = 0;
            for (int i = 0; i < XInputCapacity; i++)
            {
                if ((connectedMask & (1 << i)) != 0) connected++;
            }
            // Windows does not publish the XInput slot on a PnP record. Only
            // assign a model when the counts agree; otherwise keep the neutral
            // HUDn name rather than risk showing the wrong brand.
            if (records.Length != connected) return;
            int record = 0;
            for (int slot = 0; slot < XInputCapacity; slot++)
            {
                if ((connectedMask & (1 << slot)) == 0) continue;
                PnpControllerRecord item = records[record++];
                _xinputNames[slot] = item.Name;
                _xinputVendors[slot] = item.VendorId;
                _xinputProducts[slot] = item.ProductId;
            }
        }

        private uint ReadNative(uint slot, out XInputState state)
        {
            while (_api > 0)
            {
                try
                {
                    if (_api == 4) return XInputGetState14(slot, out state);
                    if (_api == 3) return XInputGetState13(slot, out state);
                    if (_api == 2) return XInputGetState12(slot, out state);
                    if (_api == 1) return XInputGetState11(slot, out state);
                    return XInputGetState910(slot, out state);
                }
                catch (DllNotFoundException)
                {
                    _api--;
                }
                catch (EntryPointNotFoundException)
                {
                    _api--;
                }
            }
            state = new XInputState();
            return 0xFFFFFFFF;
        }

        private void ScanLegacyDevices()
        {
            _joyScanCountdown = 60;
            if (_joyScanUnavailable)
            {
                for (int i = 0; i < LegacyCapacity; i++) _joyCaps[i] = null;
                return;
            }
            JoyCaps[] found = new JoyCaps[LegacyCapacity];
            IntPtr buffer = IntPtr.Zero;
            try
            {
                buffer = Marshal.AllocHGlobal(4096);
                uint count = joyGetNumDevs();
                if (count > LegacyCapacity) count = LegacyCapacity;
                for (uint id = 0; id < count; id++)
                {
                    uint result;
                    try { result = joyGetDevCapsW((UIntPtr)id, buffer, 4096); }
                    catch { _joyScanUnavailable = true; break; }
                    if (result != 0) continue;
                    JoyCaps caps = new JoyCaps();
                    caps.Id = (int)id;
                    caps.VendorId = unchecked((ushort)Marshal.ReadInt16(buffer, 0));
                    caps.ProductId = unchecked((ushort)Marshal.ReadInt16(buffer, 2));
                    caps.Name = ControllerModels.FriendlyName(Marshal.PtrToStringUni(IntPtr.Add(buffer, 4), 32));
                    caps.XMin = ReadUInt(buffer, 68);
                    caps.XMax = ReadUInt(buffer, 72);
                    caps.YMin = ReadUInt(buffer, 76);
                    caps.YMax = ReadUInt(buffer, 80);
                    caps.ZMin = ReadUInt(buffer, 84);
                    caps.ZMax = ReadUInt(buffer, 88);
                    caps.ButtonCount = ReadUInt(buffer, 92);
                    caps.RMin = ReadUInt(buffer, 104);
                    caps.RMax = ReadUInt(buffer, 108);
                    caps.UMin = ReadUInt(buffer, 112);
                    caps.UMax = ReadUInt(buffer, 116);
                    caps.VMin = ReadUInt(buffer, 120);
                    caps.VMax = ReadUInt(buffer, 124);
                    caps.Caps = ReadUInt(buffer, 128);
                    caps.Axes = ReadUInt(buffer, 136);
                    caps.IsPlayStation = ControllerModels.Recommend(caps.Name, caps.VendorId, caps.ProductId, true)
                        == HudLayoutPreset.PlayStation;
                    if (string.IsNullOrEmpty(caps.Name)) caps.Name = ControllerModels.GenericName();
                    found[id] = caps;
                }
            }
            catch (Exception ex)
            {
                _joyScanUnavailable = true;
                AppLog.Write("Legacy controller probe failed: " + ex.Message);
            }
            finally
            {
                if (buffer != IntPtr.Zero) Marshal.FreeHGlobal(buffer);
            }
            for (int i = 0; i < LegacyCapacity; i++) _joyCaps[i] = found[i];
        }

        private static uint ReadUInt(IntPtr buffer, int offset)
        {
            return unchecked((uint)Marshal.ReadInt32(buffer, offset));
        }

        internal static PadState MapLegacy(JoyCaps caps, ref JoyInfoEx info)
        {
            PadState state = new PadState();
            state.Connected = true;
            state.Packet = info.Buttons;
            state.LeftX = AxisToShort(info.X, caps.XMin, caps.XMax, false);
            state.LeftY = AxisToShort(info.Y, caps.YMin, caps.YMax, true);

            if (caps.HasZ && caps.HasR)
            {
                state.RightX = AxisToShort(info.Z, caps.ZMin, caps.ZMax, false);
                state.RightY = AxisToShort(info.R, caps.RMin, caps.RMax, true);
            }
            else if (caps.HasU && caps.HasV)
            {
                state.RightX = AxisToShort(info.U, caps.UMin, caps.UMax, false);
                state.RightY = AxisToShort(info.V, caps.VMin, caps.VMax, true);
            }
            else if (caps.HasZ)
            {
                state.RightX = AxisToShort(info.Z, caps.ZMin, caps.ZMax, false);
            }

            ushort buttons = MapLegacyButtons(info.Buttons, caps.IsPlayStation);
            // DirectInput gamepads normally expose LT/RT as digital buttons 7/8.
            // Their full travel is therefore drawn as either released or full;
            // XInput pads keep reporting true analog trigger values.
            state.LeftTrigger = (info.Buttons & 0x0040) != 0 ? (byte)255 : (byte)0;
            state.RightTrigger = (info.Buttons & 0x0080) != 0 ? (byte)255 : (byte)0;
            uint pov = info.PointOfView & 0xFFFF;
            if (pov != 0xFFFF)
            {
                int angle = (int)(pov % 36000);
                if (angle >= 31500 || angle <= 4500) buttons |= PadButtons.DPadUp;
                if (angle >= 4500 && angle <= 13500) buttons |= PadButtons.DPadRight;
                if (angle >= 13500 && angle <= 22500) buttons |= PadButtons.DPadDown;
                if (angle >= 22500 && angle <= 31500) buttons |= PadButtons.DPadLeft;
            }
            state.Buttons = buttons;
            return state;
        }

        internal static ushort MapLegacyButtons(uint raw, bool playStation)
        {
            ushort buttons = 0;
            if (raw == 0) return buttons;
            bool b0 = (raw & 0x0001) != 0;
            bool b1 = (raw & 0x0002) != 0;
            bool b2 = (raw & 0x0004) != 0;
            bool b3 = (raw & 0x0008) != 0;
            bool b4 = (raw & 0x0010) != 0;
            bool b5 = (raw & 0x0020) != 0;
            bool b6 = (raw & 0x0040) != 0;
            bool b7 = (raw & 0x0080) != 0;
            bool b8 = (raw & 0x0100) != 0;
            bool b9 = (raw & 0x0200) != 0;
            bool b10 = (raw & 0x0400) != 0;
            bool b11 = (raw & 0x0800) != 0;
            if (playStation)
            {
                // DirectInput PlayStation order: square, cross, circle, triangle.
                if (b0) buttons |= PadButtons.X;
                if (b1) buttons |= PadButtons.A;
                if (b2) buttons |= PadButtons.B;
                if (b3) buttons |= PadButtons.Y;
            }
            else
            {
                if (b0) buttons |= PadButtons.A;
                if (b1) buttons |= PadButtons.B;
                if (b2) buttons |= PadButtons.X;
                if (b3) buttons |= PadButtons.Y;
            }
            if (b4) buttons |= PadButtons.LeftShoulder;
            if (b5) buttons |= PadButtons.RightShoulder;
            if (b8) buttons |= PadButtons.Back;
            if (b9) buttons |= PadButtons.Start;
            if (b10) buttons |= PadButtons.LeftThumb;
            if (b11) buttons |= PadButtons.RightThumb;
            return buttons;
        }

        private static short AxisToShort(uint raw, uint min, uint max, bool invert)
        {
            if (max <= min) return 0;
            double middle = ((double)min + max) * 0.5;
            double half = ((double)max - min) * 0.5;
            double value = ((double)raw - middle) / half;
            if (invert) value = -value;
            if (value > 1.0) value = 1.0;
            if (value < -1.0) value = -1.0;
            return value >= 0.0 ? (short)Math.Round(value * 32767.0) : (short)Math.Round(value * 32768.0);
        }
    }
}
