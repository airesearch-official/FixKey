using CommunityToolkit.Mvvm.ComponentModel;
using FixKey.Core;

namespace FixKey.ViewModels;

internal sealed class MenuItemViewModel(int number, string label, ActionChoice? choice) : ObservableObject
{
    public int Number { get; } = number;
    public string Label { get; } = label;
    internal ActionChoice? Choice { get; } = choice;
    public bool Selected { get => field; set => SetProperty(ref field, value); }
}

internal sealed class ActionMenuViewModel : ObservableObject
{
    private readonly MenuItemViewModel[] rows =
    [
        new(1, "Fix Grammar & Spelling", new(RewriteAction.Grammar)),
        new(2, "Make Natural & Clear", new(RewriteAction.Natural)),
        new(3, "Professional Tone", new(RewriteAction.Professional)),
        new(4, "Shorten & Summarize", new(RewriteAction.Shorten)),
        new(5, "Custom Presets", null),
        new(6, "Translate to Natural English", new(RewriteAction.Custom,
            "Translate into fluent, natural English. Keep the original meaning and tone.")),
        new(7, "Rewrite as Concise Bullet Points", new(RewriteAction.Custom,
            "Rewrite as concise bullet points, one per line. Keep the core facts and order."))
    ];

    public ActionMenuViewModel() => rows[0].Selected = true;
    public bool Expanded { get; private set; }
    public IEnumerable<MenuItemViewModel> Items => rows.Take(Count);
    internal int Index { get; private set; }
    internal int Count => Expanded ? 7 : 5;

    internal void Move(int delta) => Select((Index + Count + delta) % Count);

    internal void Select(int index)
    {
        if (index < 0 || index >= Count || index == Index) return;
        rows[Index].Selected = false;
        Index = index;
        rows[Index].Selected = true;
    }

    internal ActionChoice? Choose(int index)
    {
        if (index < 0 || index >= Count) return null;
        if (rows[index].Choice is { } choice) return choice;
        Expanded = !Expanded;
        Select(Expanded ? 5 : 4);
        OnPropertyChanged(nameof(Expanded));
        OnPropertyChanged(nameof(Items));
        return null;
    }
}
