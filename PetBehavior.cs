using System;

namespace RestReminder
{
    public enum PetAction { Idle, Jump, Wave, Sleep }

    // The clock and the user's idle time are inputs, so this logic does not need
    // a window, a real mouse or a running timer.
    internal sealed class PetBehavior
    {
        internal static readonly TimeSpan WaveDuration = TimeSpan.FromSeconds(3);
        private static readonly TimeSpan JumpDuration = TimeSpan.FromMilliseconds(1150);
        private static readonly TimeSpan SleepAfter = TimeSpan.FromMinutes(5);
        private PetAction temporary;
        private TimeSpan until;

        internal bool IsTemporary(TimeSpan now) => now < until;

        internal void Trigger(PetAction action, TimeSpan now, bool preview = false)
        {
            temporary = action;
            until = now + (action == PetAction.Jump && !preview ? JumpDuration : WaveDuration);
        }

        internal PetAction Resolve(TimeSpan now, TimeSpan idle)
        {
            if (IsTemporary(now)) return temporary;
            return idle >= SleepAfter ? PetAction.Sleep : PetAction.Idle;
        }

        internal TimeSpan NextCheck(TimeSpan now, TimeSpan idle)
        {
            if (IsTemporary(now)) return until - now;
            // No input can make the pet fall asleep sooner than the remaining
            // idle period. Only poll frequently when it needs to wake up.
            return idle >= SleepAfter ? TimeSpan.FromMilliseconds(250) : SleepAfter - idle;
        }

        internal void Reset() => until = TimeSpan.Zero;
    }
}
