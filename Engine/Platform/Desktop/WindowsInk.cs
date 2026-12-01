using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Engine;

/// <summary>
/// Reads pen pressure/tilt on Windows by observing WM_POINTER* messages on raylib's GLFW window, and hands
/// the samples to a <see cref="DesktopPointer"/>. The original window procedure still receives every
/// message, so GLFW keeps generating the normal mouse events (used for UI clicks); this only taps the pen
/// data on the way through. Keep the instance alive as long as the window is open: the window calls into it.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsInk
{
    private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    private readonly DesktopPointer _pointer;
    private readonly IntPtr _hwnd;
    private readonly WndProcDelegate _proc;   // kept alive for the unmanaged callback
    private readonly POINTER_PEN_INFO[] _history = new POINTER_PEN_INFO[64];
    private IntPtr _prevProc;

    private const int GWLP_WNDPROC = -4;
    private const uint WM_POINTERUPDATE = 0x0245;
    private const uint WM_POINTERDOWN = 0x0246;
    private const uint WM_POINTERUP = 0x0247;
    private const uint WM_POINTERENTER = 0x0249;
    private const uint WM_POINTERLEAVE = 0x024A;
    private const uint PT_PEN = 3;
    private const uint POINTER_FLAG_INCONTACT = 0x00000004;
    private const uint PEN_MASK_PRESSURE = 0x00000001;

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINTER_INFO
    {
        public uint pointerType, pointerId, frameId, pointerFlags;
        public IntPtr sourceDevice, hwndTarget;
        public POINT ptPixelLocation, ptHimetricLocation, ptPixelLocationRaw, ptHimetricLocationRaw;
        public uint dwTime, historyCount;
        public int InputData;
        public uint dwKeyStates;
        public ulong PerformanceCount;
        public int ButtonChangeType;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINTER_PEN_INFO
    {
        public POINTER_INFO pointerInfo;
        public uint penFlags, penMask, pressure, rotation;
        public int tiltX, tiltY;
    }

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll", EntryPoint = "CallWindowProcW")]
    private static extern IntPtr CallWindowProc(IntPtr lpPrevWndFunc, IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")] private static extern bool GetPointerType(uint pointerId, out uint pointerType);
    [DllImport("user32.dll")] private static extern bool GetPointerPenInfo(uint pointerId, out POINTER_PEN_INFO penInfo);
    [DllImport("user32.dll")] private static extern bool GetPointerPenInfoHistory(uint pointerId, ref uint entriesCount, [Out] POINTER_PEN_INFO[] penInfo);
    [DllImport("user32.dll")] private static extern bool ScreenToClient(IntPtr hWnd, ref POINT point);

    private WindowsInk(IntPtr hwnd, DesktopPointer pointer)
    {
        _hwnd = hwnd;
        _pointer = pointer;
        _proc = WndProc;
    }

    /// <summary>Starts passing the window's pen input to <paramref name="pointer"/>; null if the window cannot be hooked.</summary>
    public static WindowsInk? Install(IntPtr hwnd, DesktopPointer pointer)
    {
        if (hwnd == IntPtr.Zero) return null;
        var ink = new WindowsInk(hwnd, pointer);
        ink._prevProc = SetWindowLongPtr(hwnd, GWLP_WNDPROC, Marshal.GetFunctionPointerForDelegate(ink._proc));
        return ink._prevProc != IntPtr.Zero ? ink : null;
    }

    private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            switch (msg)
            {
                case WM_POINTERDOWN:
                case WM_POINTERUPDATE:
                case WM_POINTERUP:
                    HandlePointer(wParam, msg);
                    break;
                case WM_POINTERENTER:
                    if (IsPen(wParam)) _pointer.SetPenInRange(true);
                    break;
                case WM_POINTERLEAVE:
                    if (IsPen(wParam)) _pointer.SetPenInRange(false);
                    break;
            }
        }
        catch
        {
            // Never let input plumbing take down the window procedure.
        }

        return CallWindowProc(_prevProc, hWnd, msg, wParam, lParam);
    }

    private static uint PointerId(IntPtr wParam) => (uint)((long)wParam & 0xFFFF);

    private static bool IsPen(IntPtr wParam) => GetPointerType(PointerId(wParam), out uint type) && type == PT_PEN;

    private void HandlePointer(IntPtr wParam, uint msg)
    {
        uint id = PointerId(wParam);
        if (!GetPointerType(id, out uint type) || type != PT_PEN) return;

        uint count = (uint)_history.Length;
        if (msg == WM_POINTERUPDATE && GetPointerPenInfoHistory(id, ref count, _history) && count > 1)
        {
            // Coalesced samples since the last message; deliver oldest first.
            bool newestFirst = _history[0].pointerInfo.PerformanceCount >= _history[count - 1].pointerInfo.PerformanceCount;
            if (newestFirst)
            {
                for (int i = (int)count - 1; i >= 0; i--) Push(in _history[i]);
            }
            else
            {
                for (int i = 0; i < count; i++) Push(in _history[i]);
            }
        }
        else if (GetPointerPenInfo(id, out POINTER_PEN_INFO info))
        {
            Push(in info);
        }
    }

    private void Push(in POINTER_PEN_INFO pen)
    {
        POINT p = pen.pointerInfo.ptPixelLocation;
        ScreenToClient(_hwnd, ref p);
        bool down = (pen.pointerInfo.pointerFlags & POINTER_FLAG_INCONTACT) != 0;
        float pressure = (pen.penMask & PEN_MASK_PRESSURE) != 0 ? pen.pressure / 1024f : (down ? 0.5f : 0f);
        _pointer.PushPen(p.X / Screen.Density, p.Y / Screen.Density, pressure, pen.tiltX, pen.tiltY, down);
    }
}
