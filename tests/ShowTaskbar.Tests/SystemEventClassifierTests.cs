using System;
using NUnit.Framework;

namespace ShowTaskbar.Tests
{
    [TestFixture]
    public class SystemEventClassifierTests
    {
        private const int TaskbarCreated = 0xC0F1;

        [TestCase(0xC0F1, 0, "TaskbarCreated")]
        [TestCase(0x0218, 4, "Suspend")]               // WM_POWERBROADCAST, PBT_APMSUSPEND
        [TestCase(0x0218, 0x12, "ResumeAutomatic")]    // PBT_APMRESUMEAUTOMATIC
        [TestCase(0x0218, 7, "ResumeSuspend")]         // PBT_APMRESUMESUSPEND
        [TestCase(0x0218, 0xA, null)]                  // PBT_POWERSETTINGCHANGE: ignored
        [TestCase(0x007E, 32, "DisplayChange")]        // WM_DISPLAYCHANGE
        [TestCase(0x02E0, 0x00900090, "DpiChanged")]   // WM_DPICHANGED
        [TestCase(0x001A, 0, "SettingChange")]         // WM_SETTINGCHANGE
        [TestCase(0x02B1, 7, "SessionLock")]           // WM_WTSSESSION_CHANGE, WTS_SESSION_LOCK
        [TestCase(0x02B1, 8, "SessionUnlock")]         // WTS_SESSION_UNLOCK
        [TestCase(0x02B1, 5, null)]                    // WTS_SESSION_LOGON: ignored
        [TestCase(0x000F, 0, null)]                    // WM_PAINT
        [TestCase(0x0200, 0, null)]                    // WM_MOUSEMOVE
        public void Classify_maps_message_to_name(int msg, int wParam, string expected)
        {
            Assert.That(SystemEventClassifier.Classify(msg, (IntPtr)wParam, TaskbarCreated), Is.EqualTo(expected));
        }

        [Test]
        public void Classify_does_not_match_WM_NULL_when_registration_failed()
        {
            Assert.That(SystemEventClassifier.Classify(0, IntPtr.Zero, 0), Is.Null);
        }

        [TestCase(1u, true)]    // ABS_AUTOHIDE
        [TestCase(3u, true)]    // ABS_AUTOHIDE | ABS_ALWAYSONTOP
        [TestCase(0u, false)]
        [TestCase(2u, false)]   // ABS_ALWAYSONTOP only
        public void IsAutoHide_reads_autohide_bit(uint state, bool expected)
        {
            Assert.That(SystemEventClassifier.IsAutoHide(state), Is.EqualTo(expected));
        }
    }
}
