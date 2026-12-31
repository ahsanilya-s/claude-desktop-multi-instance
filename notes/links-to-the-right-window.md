# Send a sign-in link to the right window when an app runs twice

Windows gives every link of a type, such as `app://`, to one program. If the app runs twice, a sign-in in the browser ends in the
wrong window. A small program in between can decide, as long as it asks when it does not know.

| | |
| --- | --- |
| What it solves | You sign in to the second copy, and the first one gets the account |
| Works with | Windows 10 and 11, every link type that an app registers |
| Code | [LinkRouter.cs](../src/Twinstance/Core/LinkRouter.cs) |
| Tested | Windows 11 build 26300: automated tests, and one complete sign-in with a real account |
| Updated | 31 December 2026 |

## The problem

"Continue in the app" in a browser opens a link such as `app://login?code=…`. Windows starts the one program that is registered for
`app:`. Its command names no data folder, so the link always reaches the first copy, and the second one waits for a sign-in that
never comes.

## What does not work

- **Changing the app's registration.** It belongs to the app, and its next update writes it again.
- **Setting the default yourself.** Windows protects that choice. Its guide says the choice
  [should be the person's](https://learn.microsoft.com/en-us/windows/win32/shell/default-programs).
- **Sending the link to the window used last.** Mostly right is not enough: one mistake signs an account in to the wrong window.

## What works

**1. Be a candidate.** These keys for the current user make the program appear in Windows Settings as a choice for the link type:

```text
HKCU\Software\Classes\MyTool.Link                         URL Protocol = ""
HKCU\Software\Classes\MyTool.Link\shell\open\command      "C:\Tools\my.exe" link "%1"
HKCU\Software\MyTool\Capabilities                         ApplicationName, ApplicationDescription
HKCU\Software\MyTool\Capabilities\UrlAssociations         app = MyTool.Link
HKCU\Software\RegisteredApplications                      MyTool = Software\MyTool\Capabilities
```

**2. Let the person choose.** `ms-settings:defaultapps?registeredAppUser=MyTool` opens
[the right page](https://learn.microsoft.com/en-us/windows/uwp/launch-resume/launch-default-apps-settings) on Windows 11; on
Windows 10 the person searches for it. Until then everything works as before.

**3. Decide by evidence, else ask.** For a sign-in link:

1. the copy the person opened to sign in, in the last ten minutes, and only while it is still signed out
2. else the only open copy that is signed out
3. else a small window with the question

**4. Hand it over once.** The folder goes first and the link last. Electron does not start if anything stands after a
link (measured): it guards against [links that bring their own switches](https://www.electronjs.org/blog/protocol-handler-fix).

## A link comes from anywhere

Every web page can open a link of your type, so it is input from a stranger that ends on a command line. Allow only the
characters a link needs, and refuse double quotes, spaces, backslashes and control characters:

```csharp
Regex.IsMatch(link, @"\Aapp:(//)?[A-Za-z0-9][A-Za-z0-9\-._~:/?#\[\]@!$&'()*+,;=%]*\z")
```

Note `\A` and `\z`: with `^` and `$` a line break at the end gets through.

A sign-in link can hold a code that opens the account. Do not write it to a log, do not keep it, and do not try twice.

## How it was tested

The rules are one function without side effects: copies, what is open, what is signed out, the time. So each case is one line of a
test. An independent review still found one that was missing: within the ten minutes, a link could go to a copy that had already
signed in.

## Limits

- The choice in Windows Settings is one more step. Offer a way without it, such as a code by e-mail.
- If your program is removed, Windows asks the person again. When you uninstall, delete your **value** `MyTool` in
  `RegisteredApplications` and never that key: every program on the PC has its entry there. Then delete `Software\Classes\MyTool.Link`
  and `Software\MyTool`.

## Take along

Where a wrong guess costs the person something, count how often you know, not how often you are right. And write the rule so that it
can be tested without a browser, a window or an account.
