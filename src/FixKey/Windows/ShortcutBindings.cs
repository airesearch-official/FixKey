using FixKey.Core;
using Shortcut = FixKey.Settings.Shortcut;

namespace FixKey.Windows;

// Reserve every new chord before releasing anything. Swapping two chords only changes the mapping.
internal sealed class ShortcutBindings(Func<int, Shortcut, bool> register, Action<int> release) : IDisposable
{
    private Dictionary<Shortcut, int> active = [];
    private Shortcut instant;
    private int nextId;

    internal bool TryResolve(int id, out bool direct)
    {
        direct = active.TryGetValue(instant, out int value) && id == value;
        return direct || active.ContainsValue(id);
    }

    // Windows has no query for a particular registration. Reacquire each chord
    // separately so a conflict after sleep doesn't disable the other shortcut.
    internal void Renew(Shortcut menu, Shortcut fix, Action<string> warn)
    {
        instant = fix;
        foreach (var chord in new[] { menu, fix })
        {
            if (active.Remove(chord, out int old)) release(old);
            int id = NextId();
            if (register(id, chord)) active.Add(chord, id);
            else warn($"{chord} is unavailable. Choose another shortcut in Settings.");
        }
    }

    private int NextId()
    {
        do { nextId = nextId % 0xBFFF + 1; } while (active.ContainsValue(nextId));
        return nextId;
    }

    internal void Apply(Shortcut menu, Shortcut fix, Action persist)
    {
        if (!menu.Valid || !fix.Valid || menu == fix)
            throw new SessionError("Choose two different shortcuts with at least one modifier each.");
        var next = new Dictionary<Shortcut, int>();
        try
        {
            foreach (var chord in new[] { menu, fix })
            {
                if (!active.TryGetValue(chord, out int id))
                {
                    id = NextId();
                    if (!register(id, chord)) throw new SessionError($"{chord} is unavailable. Choose another shortcut.");
                }
                next.Add(chord, id);
            }
            persist();
        }
        catch
        {
            foreach (var pair in next)
                if (!active.ContainsKey(pair.Key)) release(pair.Value);
            throw;
        }
        foreach (var pair in active)
            if (!next.ContainsKey(pair.Key)) release(pair.Value);
        active = next;
        instant = fix;
    }

    public void Dispose()
    {
        foreach (var id in active.Values) release(id);
        active.Clear();
    }
}
