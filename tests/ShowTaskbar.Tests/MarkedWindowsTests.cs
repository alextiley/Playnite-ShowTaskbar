using System;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using NUnit.Framework;

namespace ShowTaskbar.Tests
{
    [TestFixture, Apartment(ApartmentState.STA)]
    public class MarkedWindowsTests
    {
        private const string PropertyName = "NonRudeHWND";

        private Window _window;

        [SetUp]
        public void CreateWindow()
        {
            _window = new Window();   // never shown
        }

        [TearDown]
        public void CloseWindow()
        {
            _window.Close();
        }

        [Test]
        public void Add_lists_handle()
        {
            var hwnd = new WindowInteropHelper(_window).EnsureHandle();
            RevealFix.Apply(_window);
            var marked = new MarkedWindows();

            marked.Add(_window);

            Assert.That(marked.Handles, Is.EqualTo(new[] { hwnd }));
        }

        [Test]
        public void Add_twice_lists_handle_once()
        {
            var hwnd = new WindowInteropHelper(_window).EnsureHandle();
            RevealFix.Apply(_window);
            var marked = new MarkedWindows();

            marked.Add(_window);
            marked.Add(_window);

            Assert.That(marked.Handles, Is.EqualTo(new[] { hwnd }));
        }

        [Test]
        public void Close_removes_property_and_entry()
        {
            var hwnd = new WindowInteropHelper(_window).EnsureHandle();
            RevealFix.Apply(_window);
            var marked = new MarkedWindows();
            marked.Add(_window);

            // Subscribed after MarkedWindows, so it runs after its handler while the HWND is still valid.
            var propertyInClosed = (IntPtr)(-1);
            var countInClosed = -1;
            _window.Closed += (s, e) =>
            {
                propertyInClosed = TestNativeMethods.GetProp(hwnd, PropertyName);
                countInClosed = marked.Handles.Count;
            };

            _window.Close();

            Assert.That(propertyInClosed, Is.EqualTo(IntPtr.Zero));
            Assert.That(countInClosed, Is.EqualTo(0));
        }
    }
}
