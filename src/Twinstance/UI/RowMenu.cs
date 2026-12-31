using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Twinstance.Core;

namespace Twinstance.UI;

internal static class RowMenu
{
    public static ContextMenu For(App app, Hub hub, InstanceState state, MainWindow window)
    {
        var i = state.Instance;
        var menu = new ContextMenu();

        void Item(string text, Action action, bool enabled = true)
        {
            var m = new MenuItem { Header = text, IsEnabled = enabled };
            m.Click += (_, _) => action();
            menu.Items.Add(m);
        }

        void Line()
        {
            var s = new Separator();
            s.SetResourceReference(Control.BackgroundProperty, "Line");
            menu.Items.Add(s);
        }

        Item(state.Open ? "_Show" : "_Open", () => app.Open(i));
        if (!i.IsMain)
        {
            Item("_Quit", async () => await app.QuitAsync(i), state.Open);
            Item("R_estart", async () => await app.RestartAsync(i), state.Open);
        }
        Line();
        Item(i.IsMain ? "Re_name..." : "Re_name or change colour...", () =>
        {
            if (new EditDialog(hub, i) { Owner = window }.ShowDialog() == true) window.Rebuild();
        });
        Item(i.ReminderUtc == null ? "Set a reset re_minder..." : "Change the reset re_minder...", () =>
        {
            if (new ReminderDialog(hub, i) { Owner = window }.ShowDialog() == true) window.Rebuild();
        });
        if (!i.IsMain)
        {
            if (!state.SignedIn) Item("Sign _in", () => app.Open(i));
            Item("Add a _desktop shortcut", () =>
            {
                if (app.Try(() => hub.Shortcuts.Create(i, true)))
                {
                    window.Say(
                        $"Shortcut for {i.Title} is on your desktop. To pin it, right-click its taskbar button.");
                }
            });
        }
        if (state.SignedIn)
            Item("Its _conversations...", () => app.ShowWork(state.Email.Length > 0 ? state.Email : i.Title));
        Item(
            "Open the data _folder",
            () => app.Try(() => Process.Start(Launcher.Explorer, $"\"{state.Folder}\"")?.Dispose()),
            Directory.Exists(state.Folder));
        if (!i.IsMain)
        {
            Line();
            Item("Remo_ve...", async () =>
            {
                if (new RemoveDialog(app, hub, state) { Owner = window }.ShowDialog() == true)
                {
                    await hub.RefreshAsync();
                    window.Rebuild();
                    window.Say($"{i.Title} was removed.");
                }
            });
        }
        return menu;
    }
}
