using System;
using System.Diagnostics;
using System.Management;

namespace Flylet.Core.Utilities
{
    public class BrightnessWatcher
    {
        private readonly ManagementEventWatcher watcher;

        public event EventHandler<BrightnessChangedEventArgs> Changed;

        public BrightnessWatcher()
        {
            try
            {
                var scope = new ManagementScope("root\\WMI");
                var query = new WqlEventQuery("SELECT * FROM WmiMonitorBrightnessEvent");
                watcher = new ManagementEventWatcher(scope, query);
                watcher.EventArrived += new EventArrivedEventHandler(HandleEvent);
            }
            catch (Exception managementException)
            {
                Debug.WriteLine($"{nameof(BrightnessWatcher)}: " + managementException.Message);
            }
        }

        public void Start()
        {
            try
            {
                watcher.Start();
            }
            catch (Exception managementException)
            {
                Debug.WriteLine($"{nameof(BrightnessWatcher)}: " + managementException.Message);
            }
        }

        public void Stop()
        {
            try
            {
                watcher.Stop();
            }
            catch (Exception managementException)
            {
                Debug.WriteLine($"{nameof(BrightnessWatcher)}: " + managementException.Message);
            }
        }

        private void HandleEvent(object sender, EventArrivedEventArgs e)
        {
            // Runs on a WMI thread: an exception here (odd event data, a handler that throws) would end Flylet
            try
            {
                if (!int.TryParse(e.NewEvent.Properties["Brightness"].Value?.ToString(), out int value))
                    return;

                Changed?.Invoke(this, new BrightnessChangedEventArgs(value));
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"{nameof(BrightnessWatcher)}: {ex.Message}");
            }
        }
    }

    public class BrightnessChangedEventArgs : EventArgs
    {
        public BrightnessChangedEventArgs(int newValue)
        {
            NewValue = newValue;
        }

        public int NewValue { get; set; }
    }
}
