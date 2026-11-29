using System;

namespace ShowTaskbar
{
    internal static class SystemEventClassifier
    {
        private const int WM_SETTINGCHANGE = 0x001A;
        private const int WM_DISPLAYCHANGE = 0x007E;
        private const int WM_POWERBROADCAST = 0x0218;
        private const int WM_WTSSESSION_CHANGE = 0x02B1;
        private const int WM_DPICHANGED = 0x02E0;

        private const long PBT_APMSUSPEND = 0x4;
        private const long PBT_APMRESUMESUSPEND = 0x7;
        private const long PBT_APMRESUMEAUTOMATIC = 0x12;

        private const long WTS_SESSION_LOCK = 0x7;
        private const long WTS_SESSION_UNLOCK = 0x8;

        private const uint ABS_AUTOHIDE = 0x1;

        public static string Classify(int msg, IntPtr wParam, int taskbarCreatedMsg)
        {
            if (taskbarCreatedMsg != 0 && msg == taskbarCreatedMsg) return "TaskbarCreated";

            switch (msg)
            {
                case WM_POWERBROADCAST:
                    switch (wParam.ToInt64())
                    {
                        case PBT_APMSUSPEND: return "Suspend";
                        case PBT_APMRESUMEAUTOMATIC: return "ResumeAutomatic";
                        case PBT_APMRESUMESUSPEND: return "ResumeSuspend";
                        default: return null;
                    }
                case WM_DISPLAYCHANGE: return "DisplayChange";
                case WM_DPICHANGED: return "DpiChanged";
                case WM_SETTINGCHANGE: return "SettingChange";
                case WM_WTSSESSION_CHANGE:
                    switch (wParam.ToInt64())
                    {
                        case WTS_SESSION_LOCK: return "SessionLock";
                        case WTS_SESSION_UNLOCK: return "SessionUnlock";
                        default: return null;
                    }
                default: return null;
            }
        }

        public static bool IsAutoHide(uint abmState) => (abmState & ABS_AUTOHIDE) != 0;
    }
}
