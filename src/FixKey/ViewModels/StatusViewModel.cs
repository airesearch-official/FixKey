using FixKey.Core;

namespace FixKey.ViewModels;

internal sealed class StatusViewModel(ActionChoice choice)
{
    public string Label { get; } = choice.Action switch
    {
        RewriteAction.Grammar => "Fixing...",
        RewriteAction.Shorten => "Shortening...",
        _ => "Rewriting..."
    };
}
