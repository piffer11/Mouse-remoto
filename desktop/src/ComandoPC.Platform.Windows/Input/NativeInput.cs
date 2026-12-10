using System.Runtime.InteropServices;

namespace ComandoPC.Platform.Windows.Input;

/// <summary>Declarações Win32 para SendInput.</summary>
internal static class NativeInput
{
    public const uint InputMouse = 0;
    public const uint InputKeyboard = 1;

    public const uint MouseeventfMove = 0x0001;
    public const uint MouseeventfLeftDown = 0x0002;
    public const uint MouseeventfLeftUp = 0x0004;
    public const uint MouseeventfRightDown = 0x0008;
    public const uint MouseeventfRightUp = 0x0010;
    public const uint MouseeventfMiddleDown = 0x0020;
    public const uint MouseeventfMiddleUp = 0x0040;
    public const uint MouseeventfWheel = 0x0800;
    public const uint MouseeventfHWheel = 0x1000;

    public const uint KeyeventfExtendedKey = 0x0001;
    public const uint KeyeventfKeyUp = 0x0002;
    public const uint KeyeventfUnicode = 0x0004;

    public const uint MapvkVkToVsc = 0;

    [StructLayout(LayoutKind.Sequential)]
    public struct Input
    {
        public uint Type;
        public InputUnion U;
    }

    [StructLayout(LayoutKind.Explicit)]
    public struct InputUnion
    {
        [FieldOffset(0)] public MouseInput Mouse;
        [FieldOffset(0)] public KeybdInput Keyboard;
        [FieldOffset(0)] public HardwareInput Hardware;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MouseInput
    {
        public int Dx;
        public int Dy;
        public uint MouseData;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct KeybdInput
    {
        public ushort Vk;
        public ushort Scan;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct HardwareInput
    {
        public uint Msg;
        public ushort ParamL;
        public ushort ParamH;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Point
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll", SetLastError = true)]
    public static extern uint SendInput(uint nInputs, Input[] pInputs, int cbSize);

    [DllImport("user32.dll")]
    public static extern uint MapVirtualKey(uint uCode, uint uMapType);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool GetCursorPos(out Point lpPoint);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern short VkKeyScanEx(char ch, IntPtr dwhkl);

    [DllImport("user32.dll")]
    public static extern IntPtr GetKeyboardLayout(uint idThread);

    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    public static Input Mouse(uint flags, int dx = 0, int dy = 0, int data = 0) => new()
    {
        Type = InputMouse,
        U = new InputUnion { Mouse = new MouseInput { Dx = dx, Dy = dy, MouseData = unchecked((uint)data), Flags = flags } },
    };

    public static Input Key(ushort vk, bool up, bool extended) => new()
    {
        Type = InputKeyboard,
        U = new InputUnion
        {
            Keyboard = new KeybdInput
            {
                Vk = vk,
                Scan = (ushort)MapVirtualKey(vk, MapvkVkToVsc),
                Flags = (up ? KeyeventfKeyUp : 0) | (extended ? KeyeventfExtendedKey : 0),
            },
        },
    };

    public static Input Unicode(char c, bool up) => new()
    {
        Type = InputKeyboard,
        U = new InputUnion { Keyboard = new KeybdInput { Vk = 0, Scan = c, Flags = KeyeventfUnicode | (up ? KeyeventfKeyUp : 0) } },
    };
}
