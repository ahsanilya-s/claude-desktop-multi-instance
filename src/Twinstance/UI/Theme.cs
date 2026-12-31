using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace Twinstance.UI;

/// <summary>Light, dark and high-contrast colours, following Windows unless the user chose one.</summary>
internal static class Theme
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    public static bool Dark { get; private set; }

    private static readonly (string Key, string Light, string Dark)[] Colours = {
        ("Page", "#F5F6F8", "#191919"),
        ("Surface", "#FFFFFF", "#222222"),
        ("Text", "#111418", "#F2F2F2"),
        ("Muted", "#565B63", "#B0B3B8"),
        ("Line", "#DFE2E6", "#3A3A3A"),
        ("Hover", "#ECEFF3", "#2E2E2E"),
        ("Press", "#DFE4EA", "#3A3A3A"),
        ("Edge", "#858B94", "#8A8E95"),
        ("Accent", "#1D4ED8", "#2F63E0"),
        ("AccentHover", "#1A43BC", "#3B6FEA"),
        ("OnAccent", "#FFFFFF", "#FFFFFF"),
        ("Link", "#1D4ED8", "#8AB4FF"),
        ("Meter", "#2F63E0", "#5B8DF6"),
        ("MeterTrack", "#DBE6FE", "#24365F"),
        ("Warning", "#FBB315", "#FBB315"),
        ("WarningTrack", "#FDEFCB", "#4A3A10"),
        ("WarningSign", "#B45309", "#FBB315"),
        ("Critical", "#DC3C3D", "#DC3C3D"),
        ("CriticalTrack", "#F9DADA", "#542526"),
        ("Select", "#1D4ED8", "#2F63E0"),
        ("OnSelect", "#FFFFFF", "#FFFFFF"),
        ("Good", "#0AAC23", "#0AAC23"),
        ("Weekly", "#B45309", "#E0913A"),
    };

    public static void Apply(Application app, string choice)
    {
        Dark = choice == "dark" || (choice != "light" && WindowsIsDark());
        foreach (var c in Colours) app.Resources[c.Key] = Brush(Dark ? c.Dark : c.Light);
        if (SystemParameters.HighContrast)
        {
            foreach (var key in new[] { "Page", "Surface", "MeterTrack", "WarningTrack", "CriticalTrack" })
                app.Resources[key] = SystemColors.WindowBrush;
            foreach (var key in new[]
            {
                "Text", "Muted", "Line", "Edge", "Warning", "WarningSign", "Critical", "Good", "Meter", "Weekly"
            })
            {
                app.Resources[key] = SystemColors.WindowTextBrush;
            }
            foreach (var key in new[] { "Hover", "Press" }) app.Resources[key] = SystemColors.ControlBrush;
            foreach (var key in new[] { "Accent", "AccentHover", "Select" })
                app.Resources[key] = SystemColors.HighlightBrush;
            app.Resources["OnAccent"] = app.Resources["OnSelect"] = SystemColors.HighlightTextBrush;
            app.Resources["Link"] = SystemColors.HotTrackBrush;
        }
        if (app.Resources.MergedDictionaries.Count == 0)
        {
            app.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri("/Twinstance;component/UI/Styles.xaml", UriKind.Relative)
            });
        }
    }

    public static Brush Brush(string hex)
    {
        var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        b.Freeze();
        return b;
    }

    private static bool WindowsIsDark()
    {
        using var key =
            Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("AppsUseLightTheme") is 0;
    }

    /// <summary>
    /// Applies the Windows "Text size" setting, which WPF ignores, and keeps the window inside the screen.
    /// </summary>
    public static void Fit(Window window, FrameworkElement content)
    {
        using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Accessibility"))
        {
            if (key?.GetValue("TextScaleFactor") is int percent && percent is > 100 and <= 225)
            {
                var k = percent / 100.0;
                content.LayoutTransform = new ScaleTransform(k, k);
                window.Width *= k;
                window.MinWidth *= k;
            }
        }
        var area = SystemParameters.WorkArea;
        window.MinWidth = Math.Min(window.MinWidth, area.Width);
        window.Width = Math.Min(window.Width, area.Width);
        if (!double.IsNaN(window.Height)) window.Height = Math.Min(window.Height, area.Height);
    }

    /// <summary>Changes a text and has screen readers say it.</summary>
    public static void Announce(System.Windows.Controls.TextBlock block, string text)
    {
        block.Text = text;
        System.Windows.Automation.AutomationProperties.SetLiveSetting(
            block,
            System.Windows.Automation.AutomationLiveSetting.Assertive);
        System.Windows.Automation.Peers.UIElementAutomationPeer
            .CreatePeerForElement(block)
            ?.RaiseAutomationEvent(System.Windows.Automation.Peers.AutomationEvents.LiveRegionChanged);
    }

    public static void TitleBar(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        var on = Dark ? 1 : 0;
        if (handle != IntPtr.Zero) DwmSetWindowAttribute(handle, 20, ref on, 4);
    }
}
