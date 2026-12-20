using Microsoft.Win32;

namespace FixKey.Windows;

// Only accessed on the engine dispatcher. Unlock and resume may arrive in either order.
internal sealed class SessionGuard(Action<string> cancel, Action renew)
{
    private bool locked, disconnected, suspended;
    internal bool Blocked => locked || disconnected || suspended;
    internal long Generation { get; private set; }

    internal void SessionChanged(SessionSwitchReason reason)
    {
        switch (reason)
        {
            case SessionSwitchReason.SessionLock: locked = true; break;
            case SessionSwitchReason.SessionUnlock: locked = false; break;
            case SessionSwitchReason.ConsoleDisconnect:
            case SessionSwitchReason.RemoteDisconnect: disconnected = true; break;
            case SessionSwitchReason.ConsoleConnect:
            case SessionSwitchReason.RemoteConnect: disconnected = false; break;
            default: return;
        }
        Transition(reason.ToString());
    }

    internal void PowerChanged(PowerModes mode)
    {
        if (mode is not (PowerModes.Suspend or PowerModes.Resume)) return;
        suspended = mode == PowerModes.Suspend;
        Transition(mode.ToString());
    }

    private void Transition(string reason)
    {
        Generation++;
        // Also invalidate stale work on resume in case a suspend notification was missed.
        cancel(reason);
        if (!Blocked) renew();
    }
}
