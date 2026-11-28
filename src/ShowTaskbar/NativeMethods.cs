using System;
using System.Runtime.InteropServices;

namespace ShowTaskbar
{
    internal static class NativeMethods
    {
        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool SetProp(IntPtr hWnd, string lpString, IntPtr hData);
    }
}
