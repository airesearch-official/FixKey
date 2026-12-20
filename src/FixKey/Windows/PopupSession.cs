using FixKey.Core;
using FixKey.Views;
using FixKey.Settings;

namespace FixKey.Windows;

// Windows live on the message-pumping STA with the hotkey listener. No modal dispatcher loop.
internal sealed class PopupSession(TargetWindow target, Point anchor, Preset[] presets) : IRewriteUi
{
    public async Task<ActionChoice?> ChooseAsync(CancellationToken token)
    {
        var menu = new ActionMenu(anchor, presets);
        ActionChoice? choice;
        try
        {
            menu.Place();
            token.ThrowIfCancellationRequested();
            target.Verify();
            menu.Show();
            menu.Place();
            target.Verify();
            using var input = new MenuInputScope(menu, target.Window);
            Diagnostics.Log("MENU", "opened without activation");
            choice = await menu.Result.WaitAsync(token);
        }
        finally { menu.Close(); }

        if (choice == null) return null;
        token.ThrowIfCancellationRequested();
        target.Verify();
        Diagnostics.Log("MENU", $"action={choice.Action} target verified");
        return choice;
    }

    public IDisposable ShowStatus(ActionChoice choice)
    {
        target.Verify();
        var pill = new StatusPill(choice);
        try
        {
            pill.ShowAt(anchor);
            target.Verify();
            return pill;
        }
        catch
        {
            pill.Dispose();
            throw;
        }
    }
}
