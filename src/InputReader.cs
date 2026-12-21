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

    internal sealed class InputReader
    {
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

        private const uint ERROR_SUCCESS = 0;

        [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
        private static extern uint XInputGetState14(uint userIndex, out XInputState state);

        [DllImport("xinput1_3.dll", EntryPoint = "XInputGetState")]
        private static extern uint XInputGetState13(uint userIndex, out XInputState state);

        private readonly bool _demo;
        private int _api;

        public InputReader(bool demo)
        {
            _demo = demo;
            _api = 4;
        }

        public PadState Read()
        {
            if (_demo)
            {
                return HudRenderer.CreateDemoState();
            }

            for (uint slot = 0; slot < 4; slot++)
            {
                XInputState native;
                uint result = ReadNative(slot, out native);
                if (result == ERROR_SUCCESS)
                {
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
                    return state;
                }
            }

            PadState none = new PadState();
            none.Connected = false;
            return none;
        }

        private uint ReadNative(uint slot, out XInputState state)
        {
            if (_api == 4)
            {
                try
                {
                    return XInputGetState14(slot, out state);
                }
                catch (DllNotFoundException)
                {
                    _api = 3;
                }
                catch (EntryPointNotFoundException)
                {
                    _api = 3;
                }
            }

            if (_api == 3)
            {
                try
                {
                    return XInputGetState13(slot, out state);
                }
                catch (DllNotFoundException)
                {
                    _api = 0;
                }
                catch (EntryPointNotFoundException)
                {
                    _api = 0;
                }
            }

            state = new XInputState();
            return 0xFFFFFFFF;
        }
    }
}
