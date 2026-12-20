using System.Windows.Controls;
using System.Windows.Interop;
using FixKey.Settings;
using FixKey.Themes;
using FixKey.ViewModels;
using FixKey.Views;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace FixKey.Tests;

[TestClass]
public class SettingsWindowTests
{
    [STATestMethod]
    public void MaskedEditsAndTabsKeepDraftSeparate()
    {
        var saved = new AppSettings { Provider = "aistudio", StudioKey = "synthetic", StudioModel = "my-custom-id" };
        var window = new SettingsWindow(saved, _ => Task.CompletedTask, null, false, () => { });
        try
        {
            new WindowInteropHelper(window).EnsureHandle();
            var root = (System.Windows.FrameworkElement)window.Content;
            root.Measure(new System.Windows.Size(760, 710));
            root.Arrange(new System.Windows.Rect(0, 0, 760, 710));
            root.UpdateLayout();
            window.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            var vm = (SettingsViewModel)window.DataContext;
            var provider = (ComboBox)window.FindName("Provider");
            var key = (PasswordBox)window.FindName("StudioKey");
            Assert.AreEqual("", key.Password);
            Assert.AreEqual(saved.StudioKey, vm.Build(key.Password, "").StudioKey);
            key.Password = "unsaved";
            Assert.AreEqual(4, provider.Items.Count);
            provider.SetCurrentValue(ComboBox.SelectedIndexProperty, 2);
            Assert.AreEqual("openai", vm.Draft.Provider);
            provider.SetCurrentValue(ComboBox.SelectedIndexProperty, 0);
            var tabs = (TabControl)window.FindName("Tabs");
            foreach (int i in new[] { 1, 2, 3, 0 }) tabs.SelectedIndex = i;
            Assert.AreEqual("unsaved", vm.Build(key.Password, "").StudioKey);
            Assert.AreEqual("my-custom-id", vm.Draft.StudioModel);
            Assert.AreEqual("synthetic", saved.StudioKey);
        }
        finally { window.Close(); }
    }

    [STATestMethod]
    public void SaveStaysOpenAndRebasesSecretsUntilCloseOrQuit()
    {
        bool quit = false, closed = false;
        var saved = new AppSettings { Provider = "aistudio", StudioKey = "before" };
        var window = new SettingsWindow(saved, s => { saved = s; return Task.CompletedTask; }, null, false, () => quit = true);
        window.Closed += (_, _) => closed = true;
        new WindowInteropHelper(window).EnsureHandle();
        void Click(string name) => ((Button)window.FindName(name)).RaiseEvent(new System.Windows.RoutedEventArgs(Button.ClickEvent));
        var vm = (SettingsViewModel)window.DataContext;
        var key = (PasswordBox)window.FindName("StudioKey");
        key.Password = "after";
        Click("SaveButton");
        Assert.IsFalse(closed);
        Assert.AreEqual("✓ Settings saved", vm.Message);
        Assert.AreEqual("", key.Password);
        Click("SaveButton");
        Assert.AreEqual("after", saved.StudioKey);
        vm.ClearConfirmation();
        Assert.AreEqual("", vm.Message);
        vm.Report("failure", true);
        vm.ClearConfirmation();
        Assert.AreEqual("failure", vm.Message);
        vm.Draft.Startup = true;
        Click("CloseButton");
        Assert.IsFalse(saved.Startup);
        Assert.IsTrue(closed);
        Assert.IsFalse(quit);
        window = new SettingsWindow(saved, _ => Task.CompletedTask, null, false, () => quit = true);
        Click("QuitButton");
        Assert.IsTrue(quit);
        window.Close();
    }

    [STATestMethod]
    public void PaletteChangesAcrossAllThreeWindows()
    {
        var settings = new SettingsWindow(new(), _ => Task.CompletedTask, null, false, () => { });
        var menu = new ActionMenu(default);
        using var pill = new StatusPill(new(Core.RewriteAction.Grammar));
        try
        {
            ThemeService.Select("Light");
            var light = settings.FindResource("Surface").ToString();
            Assert.AreEqual(light, menu.FindResource("Surface").ToString());
            Assert.AreEqual(light, pill.FindResource("Surface").ToString());
            ThemeService.Select("Dark");
            var dark = settings.FindResource("Surface").ToString();
            if (!System.Windows.SystemParameters.HighContrast) Assert.AreNotEqual(light, dark);
            Assert.AreEqual(dark, menu.FindResource("Surface").ToString());
            Assert.AreEqual(dark, pill.FindResource("Surface").ToString());
        }
        finally
        {
            ThemeService.Select("System");
            settings.Close();
            menu.Close();
        }
    }
}
