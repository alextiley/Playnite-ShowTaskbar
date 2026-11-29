using System;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using NUnit.Framework;

namespace ShowTaskbar.Tests
{
    [TestFixture, Apartment(ApartmentState.STA)]
    public class RevealFixTests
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
        public void Apply_sets_NonRudeHWND_on_window_with_handle()
        {
            var hwnd = new WindowInteropHelper(_window).EnsureHandle();

            RevealFix.Apply(_window);

            Assert.That(TestNativeMethods.GetProp(hwnd, PropertyName), Is.EqualTo((IntPtr)1));
        }

        [Test]
        public void Apply_twice_leaves_property_set()
        {
            var hwnd = new WindowInteropHelper(_window).EnsureHandle();

            RevealFix.Apply(_window);
            RevealFix.Apply(_window);

            Assert.That(TestNativeMethods.GetProp(hwnd, PropertyName), Is.EqualTo((IntPtr)1));
        }

        [Test]
        public void Apply_on_window_without_handle_does_not_throw()
        {
            Assert.DoesNotThrow(() => RevealFix.Apply(_window));

            Assert.That(new WindowInteropHelper(_window).Handle, Is.EqualTo(IntPtr.Zero));
        }

        [Test]
        public void Apply_returns_true_when_property_set()
        {
            new WindowInteropHelper(_window).EnsureHandle();

            Assert.That(RevealFix.Apply(_window), Is.True);
        }

        [Test]
        public void Apply_returns_false_without_handle()
        {
            Assert.That(RevealFix.Apply(_window), Is.False);
        }

        [Test]
        public void Remove_clears_property()
        {
            var hwnd = new WindowInteropHelper(_window).EnsureHandle();
            RevealFix.Apply(_window);

            RevealFix.Remove(hwnd);

            Assert.That(TestNativeMethods.GetProp(hwnd, PropertyName), Is.EqualTo(IntPtr.Zero));
        }

        [Test]
        public void Remove_on_destroyed_window_does_not_throw()
        {
            var hwnd = new WindowInteropHelper(_window).EnsureHandle();
            RevealFix.Apply(_window);
            _window.Close();

            Assert.DoesNotThrow(() => RevealFix.Remove(hwnd));
        }

        [Test]
        public void Remove_on_zero_handle_does_not_throw()
        {
            Assert.DoesNotThrow(() => RevealFix.Remove(IntPtr.Zero));
        }
    }
}
