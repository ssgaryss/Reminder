using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Threading;
using Microsoft.Win32;

namespace RestReminder
{
    // One popup at a time. Previews never delay a real reminder.
    internal sealed class ReminderSession : IDisposable
    {
        private static readonly string[] Activities = { "起来站一站", "起来走一走", "伸个懒腰，放松一下" };
        private readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        private readonly ReminderClock clock = new ReminderClock();
        private readonly Queue<ReminderItem> pending = new Queue<ReminderItem>();
        private readonly Action changed;
        private readonly Func<DesktopBubble?> getPet;
        private ActivityToast? open;
        private ReminderItem? showing;
        private int activityIndex, previewIndex;
        private DateTime lastCheck;
        private bool locked, suspended, disconnected, disposed;

        internal ReminderSession(Action changed, Func<DesktopBubble?> getPet)
        {
            this.changed = changed;
            this.getPet = getPet;
            timer.Tick += Tick;
            SystemEvents.PowerModeChanged += PowerChanged;
            SystemEvents.SessionSwitch += SessionChanged;
            lastCheck = DateTime.Now;
            timer.Start();
        }

        internal DateTime? NextDue(ReminderItem item) => clock.NextDue(item);

        internal void AttachPet(DesktopBubble pet) => open?.Presentation?.Attach(pet);

        internal void Sync(List<ReminderItem> items)
        {
            clock.Sync(items, DateTime.Now);
            var active = pending.Where(items.Contains).ToList();
            pending.Clear();
            foreach (var item in active) pending.Enqueue(item);
            if (showing != null && !items.Contains(showing)) open?.Close();
        }

        private void Tick(object? sender, EventArgs e)
        {
            var now = DateTime.Now;
            if (now < lastCheck || now - lastCheck > TimeSpan.FromMinutes(2))
            {
                Reset(now);
                return;
            }
            lastCheck = now;
            var due = clock.Tick(now);
            if (due.Count == 0) return;
            foreach (var item in due)
                if (!pending.Contains(item)) pending.Enqueue(item);
            changed();
            if (open?.IsPreview == true) open.Close();
            PresentNext();
        }

        internal void Preview(ReminderItem item)
        {
            if (open?.IsPreview == false) return;
            open?.Close();
            Present(item, true);
        }

        private void PresentNext()
        {
            if (!disposed && timer.IsEnabled && open == null && pending.Count > 0)
                Present(pending.Dequeue(), false);
        }

        private void Present(ReminderItem item, bool preview)
        {
            string title = item.Title;
            if (item.RotateActivity)
                title = Activities[(preview ? previewIndex++ : activityIndex) % Activities.Length];
            var popup = new ActivityToast(title, item.ScheduleText, preview, getPet(), bedtime: item.Id == "bedtime");
            open = popup;
            showing = item;
            popup.Closed += (_, _) =>
            {
                open = null;
                showing = null;
                if (!preview && !disposed)
                {
                    if (popup.Snoozed)
                    {
                        clock.Snooze(item, DateTime.Now);
                        changed();
                    }
                    else if (item.RotateActivity) activityIndex++;
                }
                PresentNext();
            };
            popup.Show();
        }

        private void PowerChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode != PowerModes.StatusChange)
                OnStateChange(() => suspended = e.Mode == PowerModes.Suspend);
        }

        private void SessionChanged(object sender, SessionSwitchEventArgs e)
        {
            switch (e.Reason)
            {
                case SessionSwitchReason.SessionLock: OnStateChange(() => locked = true); break;
                case SessionSwitchReason.SessionUnlock: OnStateChange(() => locked = false); break;
                case SessionSwitchReason.ConsoleDisconnect:
                case SessionSwitchReason.RemoteDisconnect: OnStateChange(() => disconnected = true); break;
                case SessionSwitchReason.ConsoleConnect:
                case SessionSwitchReason.RemoteConnect: OnStateChange(() => disconnected = false); break;
            }
        }

        private void OnStateChange(Action update)
        {
            timer.Dispatcher.BeginInvoke(DispatcherPriority.Send, new Action(() =>
            {
                if (disposed) return;
                update();
                timer.IsEnabled = !locked && !suspended && !disconnected;
                Reset(DateTime.Now);
            }));
        }

        private void Reset(DateTime now)
        {
            pending.Clear();
            open?.Close();
            lastCheck = now;
            clock.Reset(now);
            changed();
        }

        public void Dispose()
        {
            disposed = true;
            timer.Stop();
            timer.Tick -= Tick;
            SystemEvents.PowerModeChanged -= PowerChanged;
            SystemEvents.SessionSwitch -= SessionChanged;
            open?.Close();
        }
    }
}
