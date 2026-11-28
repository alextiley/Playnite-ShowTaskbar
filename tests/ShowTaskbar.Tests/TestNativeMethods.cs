using System;
using System.Runtime.InteropServices;

namespace ShowTaskbar.Tests
{
    internal static class TestNativeMethods
    {
        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        internal static extern IntPtr GetProp(IntPtr hWnd, string lpString);
    }
}
