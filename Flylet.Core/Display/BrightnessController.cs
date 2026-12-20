using System;
using System.Management;
using System.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using Flylet.Core.Interop;

namespace Flylet.Core.Display
{
    public abstract class BrightnessController : ObservableObject, IDisposable
    {
        #region Properties

        private DisplayMonitor associatedDisplayMonitor;

        public DisplayMonitor AssociatedDisplayMonitor
        {
            get => associatedDisplayMonitor;
            internal set => SetProperty(ref associatedDisplayMonitor, value);
        }

        private double minimum = 0.0;

        public double Minimum
        {
            get => minimum;
            protected set => SetProperty(ref minimum, value);
        }

        private double maximum = 100.0;

        public double Maximum
        {
            get => maximum;
            protected set => SetProperty(ref maximum, value);
        }

        private double brightness = 0.0;

        public double Brightness
        {
            get => brightness;
            set
            {
                value = Math.Min(Math.Max(minimum, value), maximum);
                if (SetProperty(ref brightness, value))
                {
                    SetBrightness(value);
                }
            }
        }

        #endregion

        public BrightnessController()
        {
            Brightness = GetBrightness();
        }

        internal abstract double GetBrightness();

        internal abstract void SetBrightness(double value);

        internal void UpdateBrightness(double value)
        {
            value = Math.Min(Math.Max(minimum, value), maximum);
            SetProperty(ref brightness, value, nameof(Brightness));
        }

        protected virtual void Dispose(bool disposing)
        {
        }

        ~BrightnessController()
        {
            Dispose(false);
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }
    }

    public class MockBrightnessController : BrightnessController
    {
        internal override double GetBrightness()
        {
            return new Random().NextDouble() * 100.0;
        }

        internal override void SetBrightness(double value)
        {
        }
    }

    public class BuiltInDisplayBrightnessController : BrightnessController
    {
        internal BuiltInDisplayBrightnessController(byte[] levels)
        {
            (Minimum, Maximum) = BrightnessLevels.GetRange(levels);
        }

        internal override double GetBrightness()
        {
#if FAKE_LAPTOP
            if (FakeLaptopPanel.IsOn)
                return FakeLaptopPanel.Brightness;
#endif

            try
            {
                // using: the early return used to skip the Dispose calls
                var s = new ManagementScope("root\\WMI");
                var q = new SelectQuery("WmiMonitorBrightness");
                using var mos = new ManagementObjectSearcher(s, q);
                using var moc = mos.Get();

                foreach (var managementBaseObject in moc)
                {
                    return Convert.ToDouble(managementBaseObject.GetPropertyValue("CurrentBrightness"));
                }
            }
            catch { }

            return 0.0;
        }

        internal override void SetBrightness(double value)
        {
#if FAKE_LAPTOP
            if (FakeLaptopPanel.IsOn)
            {
                FakeLaptopPanel.Brightness = Math.Truncate(value);
                return;
            }
#endif

            try
            {
                var s = new ManagementScope("root\\WMI");
                var q = new SelectQuery("WmiMonitorBrightnessMethods");
                var mos = new ManagementObjectSearcher(s, q);
                var moc = mos.Get();

                foreach (var managementBaseObject in moc)
                {
                    var o = (ManagementObject)managementBaseObject;
                    o.InvokeMethod("WmiSetBrightness", new object[]
                    {
                        uint.MaxValue,
                        (int)Math.Truncate(value)
                    });
                }

                moc.Dispose();
                mos.Dispose();
            }
            catch { }
        }
    }

    public class ExternalDisplayBrightnessController : BrightnessController
    {
        private IntPtr hPhysicalMonitor;
        private double currentValue;

        internal ExternalDisplayBrightnessController(MonitorInfo info, DisplayMonitor displayMonitor)
        {
            Maximum = info.MaxValue;
            Minimum = info.MinValue;
            currentValue = info.CurrentValue;
            hPhysicalMonitor = info.Handle;
            Brightness = currentValue;

            AssociatedDisplayMonitor = displayMonitor;
        }

        internal override double GetBrightness()
        {
            return currentValue;
        }

        internal override void SetBrightness(double value)
        {
            Interlocked.Increment(ref setVersion);

            if (NativeMethods.SetMonitorBrightness(hPhysicalMonitor, (uint)Math.Truncate(value)))
            {
                currentValue = value;
            }
        }

        // Bumped on every set, so a slow DDC/CI read that started before the user moved the
        // slider doesn't snap the slider back to the old value.
        private int setVersion;

        /// <summary>
        /// Reads the monitor's brightness over DDC/CI, so changes made outside Flylet (monitor buttons,
        /// other apps) show up. Takes tens of milliseconds per monitor, so run it off the UI thread.
        /// </summary>
        internal bool TryReadBrightness(out double value, out int version)
        {
            version = Volatile.Read(ref setVersion);
            value = 0;

            uint minValue = 0, newValue = 0, maxValue = 0;
            if (disposedValue || !NativeMethods.GetMonitorBrightness(hPhysicalMonitor, ref minValue, ref newValue, ref maxValue))
                return false;

            value = newValue;
            return true;
        }

        internal void ApplyReadBrightness(double value, int version)
        {
            if (disposedValue || version != Volatile.Read(ref setVersion))
                return;

            currentValue = value;
            UpdateBrightness(value);
        }

        private bool disposedValue;

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);

            if (!disposedValue)
            {
                AssociatedDisplayMonitor = null;
                NativeMethods.DestroyPhysicalMonitor(hPhysicalMonitor);

                disposedValue = true;
            }
        }
    }

    internal class MonitorInfo
    {
        public uint MinValue { get; set; }
        public uint MaxValue { get; set; }
        public IntPtr Handle { get; set; }
        public uint CurrentValue { get; set; }
    }
}
