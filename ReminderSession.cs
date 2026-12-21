using System;

namespace RestReminder
{
    // Time values passed to this class come from the same monotonic stopwatch.
    internal sealed class ReminderSession
    {
        internal const int CountdownSeconds = 60;
        internal const int SnoozeMinutes = 10;
        internal enum Result { Waiting, Show, Hibernate, Skip }

        private TimeSpan lastTick;
        private TimeSpan deadline = TimeSpan.FromSeconds(CountdownSeconds);
        private bool snoozed;
        private bool finished;

        internal double SecondsLeft => Math.Max(0, (deadline - lastTick).TotalSeconds);
        internal bool IsSnoozed => snoozed;

        // Ignore late launches, including manually running the task in the daytime.
        internal static bool IsOnTime(DateTime localTime) => localTime.Hour == 23 && localTime.Minute < 5;

        internal void Snooze(TimeSpan now)
        {
            if (finished || snoozed) return;
            lastTick = now;
            snoozed = true;
            deadline = now + TimeSpan.FromMinutes(SnoozeMinutes);
        }

        internal Result Tick(TimeSpan now)
        {
            if (finished) return Result.Waiting;
            // A missed stretch of ticks can mean standby or a frozen UI. Never
            // hibernate immediately when the user regains control of the desktop.
            if (now - lastTick > TimeSpan.FromSeconds(15))
            {
                finished = true;
                return Result.Skip;
            }

            lastTick = now;
            if (now < deadline) return Result.Waiting;
            if (snoozed)
            {
                snoozed = false;
                deadline = now + TimeSpan.FromSeconds(CountdownSeconds);
                return Result.Show;
            }

            finished = true;
            return Result.Hibernate;
        }
    }
}
