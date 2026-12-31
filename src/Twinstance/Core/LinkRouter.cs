using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Twinstance.Core;

public enum LinkKind { SignIn, Connector, Other }

/// <summary>
/// Where a link should go. Target is null when the user has to choose; Suggested is then the likely answer.
/// </summary>
public sealed class LinkDecision
{
    public Instance? Target;
    public Instance? Suggested;
    public string Reason = "";
}

/// <summary>
/// Sends claude: links to the right instance. Windows hands every such link to one program; without a router that is
/// the normal Claude. The user turns this on in Windows Settings. The app never changes that choice itself.
/// Links can hold a sign-in code, so they are passed on once and never stored, logged or sent anywhere.
/// </summary>
public sealed class LinkRouter
{
    public const string ProgId = "Twinstance.Link";
    public const string AppName = "Twinstance";
    public static readonly TimeSpan ArmedFor = TimeSpan.FromMinutes(10);

    /// <summary>The longest link Claude takes on Windows, by its own documentation.</summary>
    internal const int Longest = 25500;
    private const string Capabilities = @"Software\Twinstance\Capabilities";

    private readonly RegistryKey root;
    public LinkRouter() : this(Registry.CurrentUser) { }

    internal LinkRouter(RegistryKey root)
    {
        this.root = root;
    }

    /// <summary>
    /// Accepts only a plain claude: link. Quotes, spaces, backslashes and control characters are refused, so a web page
    /// cannot smuggle extra switches onto Claude's command line.
    /// </summary>
    public static bool IsSafe(string? link, int longest = 8192) =>
        link != null
        && link.Length <= longest
        && Regex.IsMatch(
            link,
            @"\Aclaude:(//)?[A-Za-z0-9][A-Za-z0-9\-._~:/?#\[\]@!$&'()*+,;=%]*\z",
            RegexOptions.IgnoreCase);

    public static LinkKind Kind(string link)
    {
        var path = Regex.Replace(link, @"^claude:(//)?", "", RegexOptions.IgnoreCase);
        path = path.Split('?', '#')[0].ToLowerInvariant();
        if (path.Contains("mcp-auth-callback") || path.Contains("connector")) return LinkKind.Connector;
        return Regex.IsMatch(
            path,
            @"(^|/)(login|magic-link|sso-callback|oauth|auth|verify)(/|$)|google-auth|apple-auth|microsoft-auth")
            ? LinkKind.SignIn
            : LinkKind.Other;
    }

    /// <summary>
    /// A sign-in link goes to the instance the user is signing in to. If there is any doubt the user is asked: a guess
    /// could put an account in the wrong Claude.
    /// </summary>
    public static LinkDecision Decide(
        LinkKind kind,
        IReadOnlyList<Instance> all,
        IReadOnlyCollection<string> open,
        IReadOnlyCollection<string> signedOut,
        string? armedId,
        DateTime armedUtc,
        string? lastUsedId,
        DateTime nowUtc)
    {
        var running = all.Where(i => open.Contains(i.Id)).ToList();
        if (kind == LinkKind.SignIn)
        {
            var armed = nowUtc - armedUtc <= ArmedFor && nowUtc >= armedUtc
                ? all.FirstOrDefault(i => i.Id == armedId && signedOut.Contains(i.Id))
                : null;
            if (armed != null)
                return new LinkDecision { Target = armed, Reason = "sign-in was started for it" };
            var waiting = running.Where(i => signedOut.Contains(i.Id)).ToList();
            return waiting.Count == 1
                ? new LinkDecision { Target = waiting[0], Reason = "the only open one that is signed out" }
                : new LinkDecision
                {
                    Suggested = waiting.FirstOrDefault() ?? all.FirstOrDefault(i => i.Id == lastUsedId),
                    Reason = "ask"
                };
        }
        if (all.Count == 1) return new LinkDecision { Target = all[0], Reason = "the only one" };
        if (running.Count == 1) return new LinkDecision { Target = running[0], Reason = "the only open one" };
        return new LinkDecision
        {
            Suggested = running.FirstOrDefault(i => i.Id == lastUsedId) ?? running.FirstOrDefault() ?? all[0],
            Reason = "ask"
        };
    }

    /// <summary>Adds the app to the choices Windows offers for claude: links. This does not select it.</summary>
    public void Register(string exe)
    {
        using (var key = root.CreateSubKey(@"Software\Classes\" + ProgId))
        {
            key.SetValue("", "Claude link");
            key.SetValue("URL Protocol", "");
            using var icon = key.CreateSubKey("DefaultIcon");
            icon.SetValue("", $"\"{exe}\",0");
            using var command = key.CreateSubKey(@"shell\open\command");
            command.SetValue("", $"\"{exe}\" link \"%1\"");
        }
        using (var key = root.CreateSubKey(Capabilities))
        {
            key.SetValue("ApplicationName", AppName);
            key.SetValue(
                "ApplicationDescription",
                "Opens Claude links, such as sign-in links, in the Claude window you choose.");
            key.SetValue("ApplicationIcon", $"\"{exe}\",0");
            using var urls = key.CreateSubKey("UrlAssociations");
            urls.SetValue("claude", ProgId);
        }
        using (var key = root.CreateSubKey(@"Software\RegisteredApplications"))
            key.SetValue(AppName, Capabilities);
        Native.AssociationsChanged();
    }

    public void Unregister()
    {
        using (var key = root.OpenSubKey(@"Software\RegisteredApplications", true))
            key?.DeleteValue(AppName, false);
        root.DeleteSubKeyTree(@"Software\Classes\" + ProgId, false);
        root.DeleteSubKeyTree(@"Software\Twinstance", false);
        Native.AssociationsChanged();
    }

    public bool IsRegistered
    {
        get
        {
            using var key = root.OpenSubKey(@"Software\RegisteredApplications");
            return key?.GetValue(AppName) != null;
        }
    }

    public static bool IsDefault =>
        string.Equals(Native.DefaultHandler("claude"), ProgId, StringComparison.OrdinalIgnoreCase);

    public const string SettingsPage = "ms-settings:defaultapps?registeredAppUser=" + AppName;
}
