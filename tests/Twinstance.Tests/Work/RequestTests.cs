using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Twinstance.Core;

namespace Twinstance.Tests;

/// <summary>
/// What the words of a request do. Who may read what must follow from the whole sentence: a word that is not understood
/// means that nothing is changed.
/// </summary>
public static class RequestTests
{
    private const string A = WorkTests.A, B = WorkTests.B, C = WorkTests.C;

    /// <summary>Claude 1 asks. The others are called "Work" and "Client A".</summary>
    private static WorkTests.Pc Three()
    {
        var pc = new WorkTests.Pc(A, B, C);
        pc.States[1].Instance.Label = "Work";
        pc.States[2].Instance.Label = "Client A";
        return pc;
    }

    private static WorkTests.Talk Done(string folder, double hoursAgo) =>
        new WorkTests.Talk(folder, DateTime.UtcNow.AddHours(-hoursAgo)).Person("Do it").Claude("Done.");

    private static string Id(WorkTests.Pc pc, string code) => pc.Desk.All().First(c => c.Code == code).Id;

    private static string Readers(WorkTests.Pc pc, string owner = A) => string.Concat(
        pc.Desk.Sharing.Grants
            .Where(g => g.Owner == owner)
            .Select(g => g.Reader == A ? "1" : g.Reader == B ? "2" : "3")
            .Distinct()
            .OrderBy(x => x));

    public static void Sharing_follows_the_whole_sentence()
    {
        var pc = Three();
        var login = pc.Add(1, A, "Login page", Done(pc.Project, 9));
        var me = Id(pc, pc.Add(1, A, "Salaries of the team", Done(pc.Project, 5)));
        pc.Add(2, B, "Search is slow", Done(pc.Project, 3));
        pc.Reply(false);

        void Asks(string say, string reader, Reach reach, string title = "Salaries of the team")
        {
            pc.Question = null;
            var said = pc.Say(say, A, me);
            Check.True(pc.Question is { Offered: true, Owner: A }, $"\"{say}\" asks: {said}");
            Check.Equal(reader, pc.Question!.Reader, say);
            Check.Equal(reach, pc.Question.Reach, say);
            Check.Equal(title, pc.Question.Item!.Title, say);
            Check.True(said.Contains("nothing was shared"), said);
        }

        foreach (var say in new[]
        {
            "share with Claude 2", "let Claude 2 read this", "allow Claude 2 to read this",
            "make this available to Claude 2", "send this to Claude 2", "hand this over to Claude 2",
            "hand over to Claude 2", "transfer this to Claude 2", "show this to Claude 2", "open this for Claude 2",
            "give Claude 2 access", "permit Claude 2 to read this project", "I want Claude 2 to read this",
            "Claude 2 may read this", "share everything here with Claude 2",
            "share everything we did here with Claude 2", "share everything in this folder with Claude 2",
            "share everything so far with Claude 2", "share all my work with Claude 2",
            "share our progress with Claude 2", "share with Claude-2", "share with claude2",
            "share with the second Claude", "share this with work@example.com", "share this with my work account",
            "share this with Claude 2's account", "share the work of this account with Claude 2",
            "share Claude 1's work with Claude 2", "share the work from this account with Claude 2",
            "please share this project with Claude 2, thanks", "share this with Claude 2 so it can continue",
            "share this with Claude 2 because my limit is reached", "can you share this with Claude 2?",
            "go ahead and share this with Claude 2", "also share it with Claude 2", "let me share this with Claude 2",
            "help me share this with Claude 2", "allow me to share this with Claude 2",
            "only share this with Claude 2", "share this with Claude 2 again", "share with Claude 2 only",
            "share this with Claude 2 for me", "share to Claude 2", "share this to Claude 2",
            "show Claude 2 this project", "show Claude 2 this", "show Claude 2 my work", "give Claude 2 my work",
            "let me show Claude 2 our project", "share this so Claude 2 can read it",
            "share so that Claude 2 can continue", "let Claude 2 finish this", "let Claude 2 have access to this",
            "give Claude 2 permission to read this", "give Claude 2 access to this account",
            "share this account with Claude 2", "share with Claude 2 so it can finish the tests"
        })
        {
            Asks(say, B, Reach.Project);
        }
        foreach (var say in new[]
        {
            "share this with Client A", "share this work with my client account",
            "give the third Claude access to this", "give Client A access", "give Client A access to this project",
            "grant Client A permission to read this", "give Client A a permission",
            "allow Client A read access to our project"
        })
        {
            Asks(say, C, Reach.Project);
        }
        foreach (var say in new[] { "share", "share this project", "share the work" })
            Asks(say, "", Reach.Project);
        foreach (var say in new[]
        {
            "let Claude 2 see this conversation", "share everything in this conversation with Claude 2",
            "share this chat with Claude 2", "give Claude 2 access to this conversation",
            "give access to this conversation to Claude 2", "give this conversation to Claude 2",
            "hand this conversation over to Claude 2", "pass this conversation on to Claude 2",
            "send this session to Claude 2", "give Claude 2 this conversation", "show Claude 2 this chat",
            "share with Claude 2 for this conversation", "share with Claude 2 so it can read this conversation",
            "share this with Claude 2 so it can read this conversation",
            "share with Claude 2 because I want it to read this chat",
            "share with Claude 2 to continue this conversation",
            "share with Claude 2 because this conversation is too long",
            "share with Claude 2 to continue this conversation only",
            "share with Claude 2 so it can read this conversation here"
        })
        {
            Asks(say, B, Reach.Conversation);
        }
        foreach (var say in new[]
        {
            "share with Claude 2 so it can continue everything here",
            "share with Claude 2 to continue this only",
            "share everything here with Claude 2 because my limit is reached",
            "share with Claude 2 so it can continue with it here"
        })
        {
            Asks(say, B, Reach.Project);
        }
        foreach (var say in new[]
        {
            "share the login page with Claude 2",
            "share everything about the login page with Claude 2",
            $"share {login} with Claude 2",
            $"share conversation {login} with Claude 2",
            $"share code {login} with Claude 2",
            "let Claude 2 read \"Login page\"",
            "share what we did for the login page with Claude 2",
            "show Claude 2 the login page",
            "give Claude 2 the login page",
            "share with Claude 2 so it can continue the login page",
            "share with Claude 2 for the login page",
            $"share with Claude 2 so it can read {login}",
            $"share with Claude 2 to continue {login} because my limit is reached",
            "share with Claude 2 so it can continue the login page only"
        })
        {
            Asks(say, B, Reach.Conversation, "Login page");
        }
        pc.Reply(true);
        Check.True(
            pc.Say("share the login page with Claude 2", A, me)
                .Contains("Claude 2 - Work may now read the conversation \"Login page\"")
                && pc.Say("share this conversation with Claude 2", A, me).Contains("may now read this conversation"),
            "the answer says which one");
        pc.Reply(false);
        foreach (var say in new[]
        {
            "share everything with Claude 2",
            "share all projects with Claude 2",
            "share everything on this PC with Claude 2",
            "show Claude 2 everything",
            "give Claude 2 everything"
        })
        {
            Asks(say, B, Reach.Everything);
        }

        // Whatever else is said about this conversation or this account: work of the other side is never
        // asked for by mistake.
        foreach (var say in new[]
        {
            "give everyone access to this conversation", "share the login page with Claude 2 for this conversation",
            "share the login page with Claude 2 so it can read this conversation",
            "let me open the login page to Claude 2", "let this conversation be read by Claude 2",
            "let this chat continue in Claude 2", "let me stop sharing with Claude 2",
            "revoke Claude 2's access to this conversation", "stop this conversation for Claude 2",
            "let me see who can read this", "show the work this session did"
        })
        {
            pc.Question = null;
            var said = pc.Say(say, A, me);
            Check.True(
                pc.Question is null or { Offered: true },
                $"\"{say}\" does not ask for the work of others: {said}");
            Check.True(!said.Contains("Search is slow"), say + ": " + said);
        }
        foreach (var say in new[]
        {
            "give this conversation access to Claude 2's work",
            "let me read the work of Claude 2",
            "let me have access to the work of Claude 2",
            "share with me",
            "get the work of Claude 2 for me"
        })
        {
            pc.Question = null;
            pc.Say(say, A, me);
            Check.True(pc.Question is { Offered: false, Owner: B, Reader: A }, say + " does");
        }
        foreach (var say in new[]
        {
            "let me see who can read this",
            "show me who can read this",
            "let me know who can read this",
            "show me what is shared",
            "who can read this conversation?",
            "show me the sharing status"
        })
        {
            pc.Question = null;
            var said = pc.Say(say, A, me);
            Check.True(
                pc.Question == null
                    && (said.Contains("Nothing is shared between accounts") || said.Contains("Sharing: ")),
                $"\"{say}\" is a question: {said}");
        }
    }

    /// <summary>What people say in everyday words. Each of these was refused once, or did the opposite.</summary>
    public static void Everyday_words_give_and_end_a_permission()
    {
        var pc = Three();
        pc.Add(1, A, "Login page", Done(pc.Project, 9));
        var code = pc.Add(1, A, "Salaries of the team", Done(pc.Project, 5));
        var me = Id(pc, code);
        pc.Add(2, B, "Search is slow", Done(pc.Project, 3));
        pc.Reply(false);
        var s = pc.Desk.Sharing;

        void Asks(string say, Reach reach)
        {
            pc.Question = null;
            var said = pc.Say(say, A, me);
            Check.True(
                pc.Question is { Offered: true, Owner: A, Reader: B } q
                    && q.Reach == reach
                    && q.Item!.Title == "Salaries of the team",
                $"\"{say}\" asks for {pc.Question?.Reach}: {said}");
        }

        foreach (var say in new[]
        {
            "let Claude 2 have access", "give Claude 2 the permission to read this", "give Claude 2 read-only access",
            "allow Claude 2 to have reading access to this", "share the shop project with Claude 2",
            "let Claude 2 read the shop repo", "share the shop with Claude 2", "share now with Claude 2",
            "share this now with Claude 2", "share every chat with Claude 2", "share each conversation with Claude 2",
            "share all my chats with Claude 2", "share all threads with Claude 2", "add access for Claude 2",
            "invite Claude 2", "invite my work account to this project", "add Claude 2 to this project",
            "connect Claude 2", "add work@example.com", "only Claude 2 should read this",
            "let Claude 2 know what we did here", "let Claude 2 know about this project"
        })
        {
            Asks(say, Reach.Project);
        }
        foreach (var say in new[]
        {
            "share this thread with Claude 2",
            "share this convo with Claude 2",
            "let Claude 2 read this thread"
        })
        {
            Asks(say, Reach.Conversation);
        }

        // None of these gives or ends anything.
        void Both()
        {
            s.Stop(_ => true);
            foreach (var reader in new[] { B, C })
                s.Allow(new Grant { Owner = A, Reader = reader, Project = pc.Project });
            s.Allow(new Grant { Owner = B, Reader = A, Project = pc.Project });
        }

        Both();
        foreach (var say in new[]
        {
            "keep Claude 2 reading this", "let Claude 2 know that we are done", "let Claude 2 know everything is done",
            "let Claude 2 know when it is ready", "let Claude 2 know", "add Claude 2 support to the readme",
            "add Claude 2 to the contact list", "nobody but Claude 2 should read this",
            "share the blog project with Claude 2", "turn off the lights", "turn the server off",
            "make the button private", "stop sharing with Claude 2, if it is not needed any more"
        })
        {
            pc.Question = null;
            var said = pc.Say(say, A, me);
            Check.True(
                pc.Question == null && Readers(pc) + "|" + Readers(pc, B) == "23|1",
                $"\"{say}\" changes nothing: {said}");
        }
        Check.Equal(0, s.Jobs.Count, "and nothing of it became a task");
        foreach (var task in new[]
        {
            "add Another page",
            "add Permission check for the upload",
            "add Access log to the server",
            "add the account page to the menu"
        })
        {
            pc.Say(task, A, me);
            Check.Equal(task.Substring(4), s.Jobs.Last().Text, "a task");
        }

        string After(string say)
        {
            Both();
            pc.Say(say, A, me);
            return Readers(pc) + "|" + Readers(pc, B);
        }

        foreach (var say in new[]
        {
            "I don't want Claude 2 to have access", "Claude 2 should not have access",
            "turn off sharing with Claude 2", "switch off sharing with Claude 2", "turn sharing with Claude 2 off",
            "turn sharing off for Claude 2", "turn off Claude 2's access", "turn Claude 2's access off",
            "don't share any more with Claude 2", "stop sharing any more with Claude 2",
            "remove the access I gave to Claude 2", "remove the access I gave Claude 2",
            "revoke the permission that I have given to Claude 2", "remove the access I gave Claude 2 to this project",
            "stop sharing with Claude 2, it is not needed any more",
            "stop sharing with Claude 2 because it's no longer needed",
            "stop sharing with Claude 2. I don't need it any more", "stop sharing with Claude 2, it is done",
            "keep Claude 2 from reading this", "keep this private from Claude 2",
            "stop sharing the shop project with Claude 2"
        })
        {
            Check.Equal("3|1", After(say), say);
        }
        foreach (var say in new[]
        {
            "stop sharing with my other accounts", "stop sharing with the other accounts", "stop sharing with others",
            "turn off sharing", "make this private", "make this private again", "keep this private",
            "nobody else should read this", "no one may read this any more", "remove the access I gave",
            "stop sharing the shop project"
        })
        {
            Check.Equal("|1", After(say), say);
        }

        // "Only" ends nothing by itself. Who else may read it is said, and how to end that.
        Both();
        var only = pc.Say("only Claude 2 should read this", A, me);
        Check.True(
            only.Contains("Claude 2 - Work may already read")
                && only.Contains("not the only one: Claude 3 - Client A may read this or a part of it too")
                && Readers(pc) == "23",
            only);
        Check.True(!pc.Say("share this with Claude 2", A, me).Contains("only one"), "if they said so");
        pc.Say(Regex.Match(only, "`(stop with [^`]+)`").Groups[1].Value, A, me);
        Check.Equal("2", Readers(pc), "as it was told");
        Check.True(!pc.Say("share only with Claude 2", A, me).Contains("only one"), "now it is");
        s.Stop(_ => true);
        s.Allow(new Grant { Owner = A, Reader = C, Project = pc.Project });
        pc.Reply(true);
        only = pc.Say("share this conversation only with Claude 2", A, me);
        Check.True(
            only.Contains("may now read this conversation") && only.Contains("Claude 3 - Client A may read this"),
            only);
    }

    /// <summary>"Continue this with Claude 2" hands work over. It is no wish to read what Claude 2 did.</summary>
    public static void Continue_with_an_account_says_where()
    {
        var pc = Three();
        var code = pc.Add(1, A, "Salaries of the team", Done(pc.Project, 5));
        var me = Id(pc, code);
        pc.Add(2, B, "Search is slow", Done(pc.Project, 3));
        pc.Reply(false);

        string Said(string say, string from)
        {
            pc.Question = null;
            return pc.Say(say, A, from);
        }

        foreach (var say in new[]
        {
            "continue this with Claude 2", "continue this chat with Claude 2", "finish this with Claude 2",
            "continue here with my work account", "continue this in Claude 2", "continue it on my work account",
            "move this to Claude 2"
        })
        {
            var said = Said(say, me);
            Check.True(
                pc.Question == null
                    && said.Contains(
                        $"In Claude 2 - Work, in the same folder, they type: /twinstance continue {code}."),
                $"{say}: {said}");
        }

        // Without "this" it can be both, unless this conversation has nothing to hand over.
        foreach (var say in new[] { "continue with Claude 2", "continue with my work account" })
        {
            var said = Said(say, me);
            Check.True(
                pc.Question == null
                    && said.Contains("can mean two things")
                    && said.Contains("`continue from Claude 2 - Work`")
                    && said.Contains($"and types: /twinstance continue {code}."),
                $"{say}: {said}");
            Said(say, "local_new");
            Check.True(pc.Question is { Owner: B, Reader: A, Offered: false }, say + " in a new conversation");
        }
        Check.True(
            Said("continue this with Claude 2", "local_new") is var both
                && pc.Question == null
                && both.Contains("can mean two things")
                && both.Contains("and types: /twinstance continue."),
            both);
        foreach (var say in new[]
        {
            "continue from Claude 2 - Work", "continue with Claude 2's work", "continue with the work of Claude 2",
            "continue with what Claude 2 did", "continue Claude 2's work", "continue with the search of Claude 2",
            "continue with my work"
        })
        {
            Said(say, me);
            Check.True(pc.Question is { Owner: B, Reader: A, Offered: false }, say);
        }
    }

    /// <summary>What nobody can tell for sure is said, and not passed over.</summary>
    public static void Which_one_of_several_is_said_when_it_is_not_plain()
    {
        var pc = Three();

        double Yesterday(int hour) =>
            (DateTime.UtcNow - DateTime.Today.AddDays(-1).AddHours(hour).ToUniversalTime()).TotalHours;

        pc.Add(1, A, "Login page", Done(pc.Project, Yesterday(9)));
        pc.Add(1, A, "Salaries of the team", Done(pc.Project, Yesterday(12)));
        pc.Desk.Sharing.Allow(new Grant { Owner = A, Reader = B });
        foreach (var say in new[]
        {
            "continue the second one",
            "continue the last but one",
            "continue the one before",
            "continue the older one",
            "continue Claude 1's work from today",
            "continue the work of last week"
        })
        {
            var said = pc.Say(say, B, "local_" + Guid.NewGuid().ToString("N"));
            Check.True(
                said.StartsWith("# \"Salaries of the team\"")
                    && Regex.IsMatch(
                        said,
                        "Which conversation \"[^\"]+\" means is not plain; this is the newest [^\n"
                            + "]*here. `list` shows the others."),
                $"{say}: {said}");
        }
        foreach (var say in new[]
        {
            "continue",
            "continue Claude 1's work from yesterday",
            "continue the last one",
            "continue the latest work",
            "continue the other one"
        })
        {
            Check.True(!pc.Say(say, B, "local_" + Guid.NewGuid().ToString("N")).Contains("is not plain; this"), say);
        }
        Check.True(
            pc.Say("continue the unfinished one", B, "local_x")
                .Contains("No conversation here was seen to end unfinished; this is the newest."),
            "none was stopped");
        Check.True(
            pc.Say("read the second one", B, "local_x").StartsWith("Which conversation?")
                && pc.Say("read the unfinished one", B, "local_x").StartsWith("Which conversation?"),
            "looking something up is not a guess");
    }

    public static void A_sentence_that_is_not_understood_changes_nothing()
    {
        var pc = Three();
        pc.Add(1, A, "Login page", Done(pc.Project, 9));
        var me = Id(pc, pc.Add(1, A, "Salaries of the team", Done(pc.Project, 5)));
        var search = pc.Add(2, B, "Search is slow", Done(pc.Project, 3));
        pc.Reply(true);
        foreach (var reader in new[] { B, C })
            pc.Desk.Sharing.Allow(new Grant { Owner = A, Reader = reader, Project = pc.Project });
        foreach (var say in new[]
        {
            "share with everyone except Claude 2",
            "share with everyone but Claude 2",
            "share this with Claude 2 but not the login page",
            "share this with Claude 2 for two hours",
            "share this with Claude 2 until tomorrow",
            "share this with Claude 2 if the tests pass",
            "share everything since Monday with Claude 2",
            "share this with Claude 2 and Claude 3",
            "share this with Claude 7",
            "share this with Bob",
            "share this with someone@else.example",
            "share the budget file with Claude 2",
            $"share {search} with Claude 3",
            "share everything from today with Claude 2",
            "share the work of last week with Claude 2",
            "share half of the login page with Claude 2",
            "share version 2 of the login page with Claude 2",
            $"share {search} of Claude 2 with Claude 3",
            "share the login page to Claude 3 claude-2",
            "share Claude 2's work with Claude 3",
            "allow the work",
            "allow access to the work",
            "is this shared with Claude 2?",
            "should I share this with Claude 2?",
            "never mind sharing",
            "stop sharing with everyone except Claude 2",
            "stop sharing with all but Claude 2",
            "stop sharing with Claude 7",
            "stop sharing with Bob",
            "stop sharing the budget file with Claude 2",
            "stop sharing with Claude 2 until tomorrow",
            "stop sharing Claude 2's work",
            "stop sharing everything from work",
            "revoke the login page for this account Claude 3",
            "stop sharing claude-2 the login page",
            "stop the login page this project access to the third account",
            "stop sharing the login page from this account",
            "unshare the login page from Claude 9",
            "don't share the login page from Claude 9",
            "end me",
            "revoke me",
            "end it from me",
            "stop everything to me",
            "stop me this project",
            "end everything with Claude 1",
            "unshare all, Claude 3",
            "unshare all with Claude 1",
            "stop sharing my work for Claude 1",
            "stop sharing from Claude 1",
            "cancel permission for me",
            "remove permission to me",
            "block my work",
            "remove the work",
            "stop sharing the work of today with Claude 2",
            "stop the server",
            "stop working on the login page",
            "stop asking me",
            "remove Bob",
            "block the ads",
            "forget Claude 2",
            "drop Claude 2",
            "Claude 2 can't read this",
            "don't stop",
            "stop all tasks",
            "end this chat",
            "end this session",
            "stop working on this",
            "stop this session",
            "stop this chat",
            "stop work",
            "stop the work",
            "end this",
            "end it",
            "end the project",
            "stop it for me",
            "stop all tasks with Claude 2",
            "stop this session with Claude 2",
            "stop working with Claude 2",
            "stop the access logs",
            "give work this project",
            "stop sharing the login page with Claude 2 for this conversation",
            "revoke to read Bob",
            "stop sharing this project to read and me",
            "revoke access to read the docs",
            "give Claude 2 access to read the docs",
            "give Claude 2 permission to see the budget",
            "block my work from this account",
            "remove my work from me",
            "share the docs so Claude 2 can read it",
            "allow Claude 2 to read the docs",
            "permit Claude 2 to continue the price module so it can go on",
            "authorize Claude 2 to read the budget because my limit is reached",
            "I want Claude 2 to read the docs",
            "show Claude 2 the docs",
            "block the second account number",
            "don't show the second account number so users can read it",
            "share the second account number"
        })
        {
            pc.Question = null;
            var said = pc.Say(say, A, me);
            Check.True(pc.Question == null, $"\"{say}\" opens no window: {said}");
            Check.Equal("23", Readers(pc), $"\"{say}\" changes nothing: {said}");
            if (Regex.IsMatch(say, "except|but|two hours|until|if the"))
            {
                Check.True(
                    said.Contains("Nothing was changed: ")
                        && said.Contains("no exceptions, conditions or time limits")
                        && said.Contains("ask them"),
                    $"{say}: {said}");
            }
        }
        Check.True(
            pc.Say("stop sharing the price module for the first Claude", B, "local_b")
                .Contains("no conversation of this account is called \"the price module\""),
            "the better of two reasons");
        Check.True(
            pc.Say("share this with Bob", A, me).Contains("It knows Claude 2 - Work, Claude 3 - Client A."),
            "says which ones it knows");
    }

    public static void Stopping_follows_the_whole_sentence()
    {
        var pc = Three();
        var login = pc.Add(1, A, "Login page", Done(pc.Project, 9));
        var me = Id(pc, pc.Add(1, A, "Salaries of the team", Done(pc.Project, 5)));
        var s = pc.Desk.Sharing;
        pc.Reply(true);

        string After(string say, string key = A, string from = "")
        {
            s.Stop(_ => true);
            foreach (var reader in new[] { B, C })
                s.Allow(new Grant { Owner = A, Reader = reader, Project = pc.Project });
            s.Allow(new Grant { Owner = B, Reader = A, Project = pc.Project });
            pc.Say(say, key, from.Length > 0 ? from : me);
            return Readers(pc) + "|" + Readers(pc, B);
        }

        foreach (var say in new[]
        {
            "stop with Claude 2", "stop sharing with Claude 2", "end sharing with Claude 2",
            "cancel sharing with Claude 2", "stop Claude 2", "remove Claude 2's access", "remove access for Claude 2",
            "don't share with Claude 2 any more", "do not share this with Claude 2", "no longer share with Claude 2",
            "block Claude 2", "hide this from Claude 2", "hide this from work", "stop sharing with work",
            "unshare from Claude 2", "revoke Claude 2", "withdraw the permission of Claude 2",
            "take back the permission of Claude 2", "take Claude 2's permission away",
            "delete the permission for Claude 2", "disallow Claude 2", "lock out Claude 2", "stop claude-2",
            "stop with the second Claude", "end sharing with work@example.com", "stop sharing with my work account",
            "Claude 2 should no longer read this", "stop Claude 2 from reading this",
            "I don't want Claude 2 to read this", "please stop sharing with Claude 2 now",
            "revoke the salaries for the second Claude", "revoke the login page from my work account",
            "stop sharing the salaries of the team with Claude 2", "unshare my work account",
            "revoke Claude 2's access to this conversation", "stop Claude 2's access to this conversation",
            "end Claude 2's access to this chat", "remove the access of Claude 2 to this conversation",
            "revoke access for Claude 2 to this conversation", "unshare Claude 2 from this conversation",
            "revoke Claude 2 for this conversation", "revoke Claude 2's access to this account",
            "revoke Claude 2's access to me", "let me stop sharing with Claude 2", "stop Claude 2 reading this",
            "stop letting Claude 2 read this", "stop giving Claude 2 access", "stop giving Claude 2 access to this",
            "stop sharing anything with Claude 2", "don't give Claude 2 access", "don't show Claude 2 this project",
            "stop showing Claude 2 my work", "stop showing this to Claude 2",
            "stop sharing with Claude 2 for this conversation", "stop sharing with Claude 2 for me",
            "remove Claude 2 from this project", "stop this for Claude 2", "end it with Claude 2",
            "stop the login page for Claude 2", "stop sharing with Claude 2 because this chat is private",
            "don't let Claude 2 have access to this"
        })
        {
            Check.Equal("3|1", After(say), say);
        }
        foreach (var say in new[]
        {
            "stop", "stop sharing", "stop sharing this", "don't share", "stop sharing with everyone",
            "stop with Claude 2 and Claude 3", "revoke all access", "stop everything", "unshare my work",
            "stop sharing the work of this account", "stop sharing Claude 1's work", "stop it", "stop this",
            "stop it all", "stop this project", "stop this conversation", "end", "end everything",
            "stop sharing this conversation", "let me stop sharing"
        })
        {
            Check.Equal("|1", After(say), say);
        }
        foreach (var (say, left) in new[] { ("stop both", "|"), ("stop both ways with Claude 2", "3|") })
            Check.Equal(left, After(say), say);
        foreach (var say in new[]
        {
            "stop sharing Claude 1's work with me",
            "stop sharing the work of Claude 1 with this account",
            "stop letting me read Claude 1's work",
            "don't let this account read Claude 1's work"
        })
        {
            Check.Equal("3|1", After(say, B, "local_b"), "said on the other side: " + say);
        }

        // One conversation cannot be taken out of a permission for its project, so that one ends too.
        Check.Equal("|1", After("stop sharing the login page"));
        s.Stop(_ => true);
        foreach (var c in pc.Desk.All())
            s.Allow(new Grant { Owner = A, Reader = B, Conversation = c.Id, Project = c.Root, Title = c.Title });
        pc.Say("stop sharing the login page with Claude 2", A, me);
        Check.Equal("Salaries of the team", s.Grants.Single().Title, "only that one");
        s.Stop(_ => true);
        s.Allow(new Grant { Owner = A, Reader = B });
        var all = pc.Say("stop sharing the login page with Claude 2", A, me);
        Check.True(
            s.Grants.Count == 0
                && all.Contains(
                    "The permission was not only for \"Login page\" but for all projects and ended as a whole"),
            "a wider one ends, and that is said: " + all);
        s.Allow(new Grant { Owner = A, Reader = B, Project = pc.Project });
        all = pc.Say("stop with Claude 2", A, me);
        Check.True(s.Grants.Count == 0 && !all.Contains("as a whole"), all);

        // All of the account is more than this project.
        foreach (var (say, left) in new[]
        {
            ("revoke Claude 2's access to this project", 1),
            ("revoke Claude 2's access to this account", 0),
            ("stop sharing anything with Claude 2", 0)
        })
        {
            s.Stop(_ => true);
            foreach (var place in new[] { pc.Project, pc.Folder("Other") })
                s.Allow(new Grant { Owner = A, Reader = B, Project = place });
            pc.Say(say, A, me);
            Check.Equal(left, s.Grants.Count, say);
        }
    }

    public static void Stopping_closes_the_window_that_would_give_it_again()
    {
        foreach (var (first, then, closes) in new[]
        {
            ("share with Claude 2", "stop sharing with Claude 2", true),
            ("share this conversation with Claude 2", "stop", true),
            ("share with Claude 2", "stop with Claude 3", false),
            ("share this conversation with Claude 2", "stop sharing the login page with Claude 2", false)
        })
        {
            Runner.Fresh();
            var pc = Three();
            pc.Add(1, A, "Login page", Done(pc.Project, 9));
            var me = Id(pc, pc.Add(1, A, "Salaries of the team", Done(pc.Project, 5)));
            Consent? shown = null;

            // the last moment: a click while the window closes
            pc.Desk.Ask = q =>
            {
                var click = new TaskCompletionSource<bool>();
                q.Gone.Token.Register(() => click.TrySetResult(true));
                shown = q;
                return click.Task;
            };
            var asks = Task.Run(() => pc.Say(first, A, me, patience: closes ? 5 : 1));
            SpinWait.SpinUntil(() => shown != null, 5000);
            var said = pc.Say(then, A, me);
            Check.True(
                shown!.Gone.IsCancellationRequested == closes
                    && said.Contains("The window that still asked the person about it was closed.") == closes,
                $"{first}, {then}: {said}");
            Check.Equal(closes, asks.Result.Contains("Sharing was stopped while the question was open"), asks.Result);
            Check.Equal(0, pc.Desk.Sharing.Grants.Count, "nothing is given");
        }
    }

    public static void A_title_is_known_by_all_its_words()
    {
        var pc = Three();
        var me = Id(pc, pc.Add(1, A, "Salaries of the team", Done(pc.Project, 5)));
        var old = pc.Add(1, A, "Login page", Done(pc.Project, 9));
        var phone = pc.Add(1, A, "Login page for phones", Done(pc.Project, 4));
        pc.Add(1, A, "Claude 2 does not start", Done(pc.Project, 8));
        pc.Add(1, A, "Fix the import without a mail", Done(pc.Project, 7));
        var first = pc.Add(1, A, "Search is slow", Done(pc.Project, 30));
        var second = pc.Add(1, A, "Search is slow", Done(pc.Project, 6));
        pc.Reply(false);

        string Asked(string what)
        {
            pc.Question = null;
            var said = pc.Say($"share {what} with Claude 3", A, me);
            return pc.Question is { Reach: Reach.Conversation } q ? q.Item!.Title : said;
        }

        foreach (var (what, title) in new[]
        {
            ("the login page", "Login page"),
            ("the login page for phones", "Login page for phones"),
            ("the page for phones", "Login page for phones"),
            ("\"Claude 2 does not start\"", "Claude 2 does not start"),
            ("the conversation Claude 2 does not start", "Claude 2 does not start"),
            ("fix the import without a mail", "Fix the import without a mail"),
            ("the salaries", "Salaries of the team")
        })
        {
            Check.Equal(title, Asked(what), what);
        }
        var said = Asked("the login");
        Check.True(
            said.Contains($"\"the login\" can be `{phone}` \"Login page for phones\"")
                && said.Contains($"or `{old}` \"Login page\""),
            "the person says which one: " + said);
        said = Asked("the slow search");
        Check.True(
            said.Contains($"`{second}` \"Search is slow\" (6 h ago) or `{first}` \"Search is slow\" (30 h ago)"),
            said);
        foreach (var what in new[] { "the login page of the shop", "the import", "the start of Claude 2" })
        {
            said = Asked(what);
            if (what != "the import")
                Check.True(said.Contains("Nothing was changed"), what + ": " + said);
            else
                Check.Equal("Fix the import without a mail", said);
        }
    }

    public static void What_others_did_is_asked_for_and_nothing_is_given()
    {
        var pc = new WorkTests.Pc();
        pc.Add(
            1,
            A,
            "Login page",
            new WorkTests.Talk(pc.Project, DateTime.UtcNow.AddHours(-9))
                .Person("Make the login page")
                .Claude("The login page works."));
        pc.Add(2, B, "Own login trial", Done(pc.Project, 2));
        pc.Reply(true);
        foreach (var say in new[]
        {
            "share Claude 1's work with me", "share the login page from Claude 1 with me",
            "give me the work of Claude 1", "give this account access to Claude 1", "allow me to read Claude 1",
            "grant me access to the project of Claude 1", "allow this conversation to read Claude 1's work",
            "let me read the work of the other account", "continue from the other account",
            "continue the work of the other Claude", "continue what the other one did",
            "continue the other one's work", "take over from Claude 1", "let Claude 2 read Claude 1"
        })
        {
            pc.Desk.Sharing.Stop(_ => true);
            pc.Question = null;
            var said = pc.Say(say, B, "local_" + Guid.NewGuid().ToString("N"));
            Check.True(pc.Question is { Owner: A, Reader: B, Offered: false }, $"\"{say}\" asks for the work: {said}");
            Check.True(said.StartsWith("# \"Login page\"") && said.Contains("The login page works."), $"{say}: {said}");
            Check.Equal("2|", Readers(pc) + "|" + Readers(pc, B), say);
        }
        pc.Say("continue");
        Check.True(
            pc.Say("continue").StartsWith("Nothing new")
                && pc.Say("share Claude 1's work with me again").StartsWith("# \"Login page\""),
            "again brings all of it");
        pc.Desk.Sharing.Stop(_ => true);
        pc.Question = null;
        var none = pc.Say("give me the work of Claude 7");
        Check.True(pc.Question == null && none.Contains("Nothing was changed") && none.Contains("Claude 7"), none);
    }

    public static void An_address_is_one_name()
    {
        foreach (var (first, second, third, name, owner) in new[]
        {
            ("ahsan@company.example", "ahsan@home.example", "", "ahsan@home.example", B),
            ("me@office.example", "khan@home.example", "alikhan@home.example", "alikhan@home.example", C),
            ("me@office.example", "khan@home.example", "alikhan@home.example", "khan@home.example", B),
            ("me@office.example", "sara@office.example", "sara@home.example", "sara@home.example", C)
        })
        {
            Runner.Fresh();
            var pc = new WorkTests.Pc(A, B, third.Length > 0 ? C : "");
            foreach (var (s, mail) in pc.States.Zip(new[] { first, second, third }, (s, m) => (s, m)))
                s.Email = mail;
            var me = Id(pc, pc.Add(1, A, "Login page", Done(pc.Project, 5)));
            pc.Add(2, B, "Search is slow", Done(pc.Project, 3));
            if (third.Length > 0) pc.Add(3, C, "Of the third", Done(pc.Project, 2));
            pc.Reply(true);
            pc.Say("share with " + name, A, me);
            Check.Equal(owner, pc.Desk.Sharing.Grants.Single().Reader, name);
            pc.Desk.Sharing.Stop(_ => true);
            foreach (var reader in pc.States.Skip(1).Select(s => s.Account!.Key))
                pc.Desk.Sharing.Allow(new Grant { Owner = A, Reader = reader, Project = pc.Project });
            pc.Say("stop sharing with " + name, A, me);
            Check.True(
                pc.Desk.Sharing.Grants.All(g => g.Reader != owner)
                    && pc.Desk.Sharing.Grants.Count == pc.States.Count - 2,
                "stopped for that one only: " + name);
            pc.Reply(false);
            pc.Say($"continue what {name} was doing", A, me);
            Check.Equal(owner, pc.Question!.Owner, "continue from " + name);
        }

        // A name that two accounts have is a question for the person.
        var two = new WorkTests.Pc(A, B, C);
        two.States[1].Email = "sara@office.example";
        two.States[2].Email = "sara@home.example";
        var mine = Id(two, two.Add(1, A, "Login page", Done(two.Project, 5)));
        two.Reply(false);
        two.Say("share this with sara", A, mine);
        Check.True(two.Question is { Reader: "", Readers.Count: 2 }, "the window asks which one");
        foreach (var reader in new[] { B, C })
            two.Desk.Sharing.Allow(new Grant { Owner = A, Reader = reader, Project = two.Project });
        var said = two.Say("stop sharing with sara", A, mine);
        Check.True(said.Contains("sara@office.example) or Claude 3") && two.Desk.Sharing.Grants.Count == 2, said);
    }

    public static void The_words_choose_the_work()
    {
        var pc = Three();
        var now = DateTime.UtcNow;
        pc.States[1].Instance.Label = "Shop";
        pc.Add(1, A, "Shop checkout with refunds", Done(pc.Project, 30));
        pc.Add(2, B, "Search is slow", Done(pc.Project, 20));
        var pay = pc.Add(1, A, "Payment library upgrade", Done(pc.Project, 3));
        pc.Add(1, A, "Lösung für die Übersicht", Done(pc.Project, 50));
        pc.Add(1, A, "決済ページの修正", Done(pc.Project, 60));
        pc.Add(3, C, "My own notes page", Done(pc.Project, 1));
        pc.Add(1, A, "Holiday photo album", Done(pc.Folder("Photos"), 2));
        foreach (var owner in new[] { A, B }) pc.Desk.Sharing.Allow(new Grant { Owner = owner, Reader = C });

        string Got(string say) =>
            Regex.Match(pc.Say(say, C, "local_" + Guid.NewGuid().ToString("N")), "\"([^\"]+)\"").Groups[1].Value;

        foreach (var say in new[]
        {
            "",
            "continue",
            "continue but do not push anything",
            "continue, but use the new colours",
            "continue and run the tests first",
            "continue what I did with Claude 2 days ago",
            "continue where I left off",
            "continue here please and be quick",
            "keep going",
            "carry on with the last thing",
            "the work of Claude 1",
            "continue from claude-1",
            "continue from the first Claude",
            "continue the last one",
            "continue till the end",
            "continue all of it",
            "continue, don't ask",
            "continue and tell me when done",
            "continue as before",
            "continue without asking",
            $"continue {pay}",
            "go on with the payment library",
            "continue \"Payment library upgrade\"",
            "resume the upgrade"
        })
        {
            Check.Equal("Payment library upgrade", Got(say), say);
        }
        foreach (var say in new[]
        {
            "continue the checkout page",
            "continue the refund form",
            "continue the shop checkout",
            "the shop checkout",
            "the checkout page",
            "continue the checkout, it stopped at the limit"
        })
        {
            Check.Equal("Shop checkout with refunds", Got(say), say);
        }
        foreach (var say in new[]
        {
            "continue from Shop",
            "pick up the search work",
            "continue what Claude 2 did",
            "continue the slow search of Claude 2"
        })
        {
            Check.Equal("Search is slow", Got(say), say);
        }

        // A slip in a name counts before the newest is guessed.
        foreach (var say in new[]
        {
            "continue from cluade 2",
            "continue form Claude 2",
            "contineu what the secodn Claude did",
            "take ovre the work of Cluade 2",
            "continue teh serach of Claude 2",
            "continue the saerch"
        })
        {
            Check.Equal("Search is slow", Got(say), say);
        }
        foreach (var say in new[] { "continue the chekout", "continue the shop chekcout" })
        {
            Check.True(
                Got(say) == "Shop checkout with refunds"
                    && pc.Say(say, C, "local_" + Guid.NewGuid().ToString("N")).Contains("This is the closest title to"),
                say);
        }
        Check.Equal("Lösung für die Übersicht", Got("continue die Übersicht"));
        Check.Equal("決済ページの修正", Got("continue 決済ページ"));
        Check.Equal("My own notes page", Got("continue my own notes page"));
        Check.Equal(
            "Holiday photo album",
            Got("continue the holiday photo album"),
            "another folder, if it is plainly meant");

        // What was not found is said, and not passed over.
        var other = pc.Say("continue the invoice template", C, "local_x");
        Check.True(
            other.StartsWith("# \"Payment library upgrade\"")
                && other.Contains("No conversation here is called \"the invoice template\"; this is the newest."),
            other);
        Check.True(
            pc.Say("read the invoice template", C, "local_x").StartsWith("Which conversation?"),
            "looking something up is not a guess");
        Check.True(
            pc.Say("bake a cake", C, "local_x").StartsWith("Twinstance does not know for sure what \"bake a cake\""),
            "nor are free words");
        var there = pc.Say("continue this in Claude 2", C, "local_x");
        Check.True(
            there.Contains("In Claude 2 - Shop, in the same folder, they type: /twinstance continue")
                && pc.Desk.Sharing.Grants.Count == 2,
            there);
    }

    /// <summary>
    /// "The one from yesterday", "the one that hit the limit": the conversations themselves show which one
    /// that is.
    /// </summary>
    public static void The_time_or_the_end_chooses_the_work()
    {
        var pc = Three();
        DateTime Day(int back) => DateTime.Today.AddDays(-back).AddMinutes(1).ToUniversalTime();
        WorkTests.Talk At(int back) => new WorkTests.Talk(pc.Project, Day(back)).Person("Do it");
        var now = DateTime.UtcNow;
        pc.Add(
            2,
            B,
            "Search is slow",
            new WorkTests.Talk(pc.Project, now.AddSeconds(-20)).Person("Do it").Claude("Done."));
        pc.Add(2, B, "Newsletter in Urdu", At(1).Claude("Done."));
        pc.Add(2, B, "Checkout with cards", At(2).Limit(now));
        pc.Add(1, A, "Landing page", At(3).Claude("Done."));
        var weekday = DateTime.Today.AddDays(-3).ToString("dddd", System.Globalization.CultureInfo.InvariantCulture);
        foreach (var owner in new[] { A, B }) pc.Desk.Sharing.Allow(new Grant { Owner = owner, Reader = C });
        string Said(string say) => pc.Say(say, C, "local_" + Guid.NewGuid().ToString("N"));
        foreach (var (title, note, sayings) in new[]
        {
            ("Newsletter in Urdu", "that ended yesterday", new[]
            {
                "continue the one from yesterday",
                "continue what Claude 2 was doing yesterday",
                "continue Claude 2's work from yesterday"
            }),
            ("Landing page", $"that ended on {weekday}", new[]
            {
                $"continue the one from {weekday}",
                $"continue what we did on {weekday.ToLowerInvariant()}"
            }),
            ("Checkout with cards", "", new[]
            {
                "continue the one that hit the limit",
                "continue the unfinished one",
                "continue the one that was stopped",
                "continue the work that is not finished",
                "continue the interrupted chat"
            }),
            ("Search is slow", "", new[] { "continue", "continue the one from today" }),
            ("Search is slow", "is not plain; this is the newest", new[]
            {
                "continue the second one",
                "continue the last but one",
                "continue 2"
            }),
        })
        {
            foreach (var say in sayings)
            {
                var said = Said(say);
                Check.True(
                    said.StartsWith($"# \"{title}\"")
                        && (note.Length > 0 ? said.Contains(note) : !said.Contains("`list` shows the others")),
                    $"{say}: {Words.First(said, 700)}");
            }
        }

        // Nothing was stopped, or nothing ended on that day: that is said.
        pc.Desk.Sharing.Stop(g => g.Owner == B);
        var none = Said("continue the one that hit the limit of Claude 1");
        Check.True(none.StartsWith("# \"Landing page\""), none);
        pc.Add(1, A, "Footer", At(5).Claude("Done."));
        none = Said("continue the unfinished one of Claude 1");
        Check.True(
            none.StartsWith("# \"Landing page\"")
                && none.Contains("No conversation of Claude 1 here was seen to end unfinished; this is the newest."),
            none);
        none = Said("continue Claude 1's work from yesterday");
        Check.True(
            none.StartsWith("# \"Landing page\"")
                && none.Contains("Which conversation \"yesterday\" means is not plain"),
            none);
    }

    /// <summary>A title that only this account has names its own work, wherever the sentence comes from.</summary>
    public static void Own_work_is_known_by_its_title()
    {
        var pc = Three();
        var login = pc.Add(1, A, "Login page", Done(pc.Project, 9));
        var me = Id(pc, pc.Add(1, A, "Salaries of the team", Done(pc.Project, 5)));
        pc.Add(2, B, "Search is slow", Done(pc.Project, 3));
        pc.Reply(false);

        string Said(string say)
        {
            pc.Question = null;
            return pc.Say(say, A, me);
        }

        foreach (var say in new[]
        {
            "open the login page for me",
            "give me the login page",
            "let me see the login page",
            "continue my own chat",
            "continue this account's last chat",
            "continue my last conversation in this account"
        })
        {
            var said = Said(say);
            Check.True(
                pc.Question == null && Regex.IsMatch(said, "^(?:# |Nothing new in )\"Login page\""),
                $"{say}: {Words.First(said, 300)}");
        }
        foreach (var say in new[]
        {
            "give me the search",
            "let me see the search work",
            "continue my other chat",
            "open my other chat",
            "show the other conversation"
        })
        {
            Said(say);
            Check.True(pc.Question is { Owner: B, Offered: false }, say);
        }
        foreach (var say in new[] { "continue the salaries", "continue the salaries of the team" })
        {
            Check.True(
                Said(say) is var said
                    && pc.Question == null
                    && said.Contains("\"Salaries of the team\" is this conversation itself"),
                say);
        }

        // Where it goes on, when the title is of this side.
        foreach (var say in new[]
        {
            "continue the login page in Claude 2",
            "continue the login page with my work account"
        })
        {
            Check.True(
                Said(say) is var said
                    && pc.Question == null
                    && said.Contains(
                        $"In Claude 2 - Work, in the same folder, they type: /twinstance continue {login}."),
                say);
        }
        foreach (var say in new[] { "continue the search with Claude 2", "continue the search of Claude 2" })
        {
            Said(say);
            Check.True(pc.Question is { Owner: B, Offered: false }, say);
        }
    }

    /// <summary>"Go share this" is about sharing. "Go on" and "go back to" are about other work.</summary>
    public static void Go_before_a_wish_is_only_a_word()
    {
        var go = Three();
        var here = go.Add(1, A, "Login page", Done(go.Project, 2));
        go.Add(2, B, "Search is slow", Done(go.Project, 1));
        Consent? asked = null;
        go.Desk.Ask = q =>
        {
            asked = q;
            return Task.FromResult(false);
        };
        var from = "local_" + go.Desk.All().First(c => c.Code == here).Id.Substring(6);
        foreach (var say in new[]
        {
            "go share this with Claude 2",
            "go and share this with Claude 2",
            "go ahead, share this with Claude 2"
        })
        {
            asked = null;
            go.Say(say, A, from);
            Check.True(asked is { Offered: true }, say);
        }
        foreach (var say in new[]
        {
            "go and stop sharing with Claude 2",
            "go aead and give Claude 2 the work here",
            "go stop sharing with Claude 2"
        })
        {
            asked = null;
            var told = go.Say(say, A, from);
            Check.True(asked == null || asked.Offered, say + " is no wish to go on with other work: " + told);
        }
        foreach (var say in new[] { "go on", "go on with search", "go back to Claude 2's work" })
        {
            asked = null;
            go.Say(say, A, from);
            Check.True(asked is { Offered: false }, say);
        }
    }

    /// <summary>
    /// A slip of the finger, a reason before the wish or a thank you after it changes nothing about the wish.
    /// </summary>
    public static void Slips_reasons_and_thanks_do_not_matter()
    {
        var pc = Three();
        var far = pc.Add(1, A, "Start page", Done(pc.Folder("Website"), 30), folder: pc.Folder("Website"));
        pc.Add(1, A, "Login page", Done(pc.Project, 9));
        var me = Id(pc, pc.Add(1, A, "Salaries of the team", Done(pc.Project, 5)));
        pc.Add(2, B, "Search is slow", Done(pc.Project, 3));
        pc.Reply(false);
        var s = pc.Desk.Sharing;

        void Asks(string say, Reach reach, string title = "Salaries of the team")
        {
            pc.Question = null;
            var said = pc.Say(say, A, me);
            Check.True(
                pc.Question is { Offered: true, Owner: A, Reader: B } q && q.Reach == reach && q.Item!.Title == title,
                $"\"{say}\" asks for {pc.Question?.Reach} {pc.Question?.Item?.Title}: {said}");
        }

        foreach (var say in new[]
        {
            "my limit is reached, share with Claude 2", "I hit my limit, share this with Claude 2",
            "I've reached the usage limit so share this with Claude 2",
            "because my limit is reached, share this with Claude 2",
            "my weekly limit is almost reached. Share this with Claude 2", "share wiht Claude 2",
            "shere with Claude 2", "share with cluade 2", "share this porject with calude 2",
            "share this with Claude 2, thx", "share this with Claude 2, thank you very much"
        })
        {
            Asks(say, Reach.Project);
        }
        foreach (var say in new[]
        {
            "share this conversaton with Claude 2",
            "share this converstaion with cluade 2",
            "my limit is reached, share this chat with Claude 2"
        })
        {
            Asks(say, Reach.Conversation);
        }
        foreach (var say in new[]
        {
            "share my last conversation with Claude 2",
            "share the previous chat with Claude 2",
            "share the lgoin page with Claude 2",
            "share \"Loggin page\" with Claude 2",
            "share with Claude 2 so it can continue the login apge"
        })
        {
            Asks(say, Reach.Conversation, "Login page");
        }
        foreach (var say in new[]
        {
            "share this with wokr@example.com", "share this with work@example.cmo", "share this with my wrok account",
            "share this with acc 2", "share this with the secodn account", "gvie Claude 2 acces to this",
            "let Claude 2 raed this", "so my limit is reached. share this with Clade 2"
        })
        {
            Asks(say, Reach.Project);
        }
        Asks("share the website project with Claude 2", Reach.Project, "Start page");
        Check.Equal(pc.Folder("Website"), pc.Question!.Item!.Root, "the project of that folder");

        void Both()
        {
            s.Stop(_ => true);
            foreach (var reader in new[] { B, C })
                s.Allow(new Grant { Owner = A, Reader = reader, Project = pc.Project });
        }

        Both();

        // A condition is no reason, and a real word is no slip.
        foreach (var say in new[]
        {
            "when my limit is reached, share this chat with Claude 2",
            "if my limit is reached, stop sharing with Claude 2", "once I hit my limit, stop sharing with Claude 2",
            "my limit is over 100, stop sharing with Claude 2", "stop staring with Claude 2",
            "stop shaving with Claude 2", "share the clause with Claude 2", "stop sharing with Clara 2"
        })
        {
            pc.Question = null;
            var said = pc.Say(say, A, me);
            Check.True(pc.Question == null && Readers(pc) == "23", $"\"{say}\" changes nothing: {said}");
        }
        Both();
        Check.True(
            pc.Say("stop sharing the lgoin page with Claude 2", A, me).Contains("\"Login page\"") && Readers(pc) == "3",
            "a title with a slip");
        Both();
        pc.Say("stop sharing with clinet a", A, me);
        Check.Equal("2", Readers(pc), "a label with a slip");

        // What the person writes down stays as they wrote it.
        pc.Say("ntoe The clinet wants teh blue shcema", A, me);
        Check.Equal("The clinet wants teh blue shcema", s.Notes.Single().Text);
        pc.Say("add Write teh cluade page", A, me);
        Check.Equal("Write teh cluade page", s.Jobs.Single().Text);
        foreach (var say in new[]
        {
            "stop shareing with cluade 2", "stop sharing wiht Claude 2", "sotp sharing with Claude 2",
            "stop sharing with Claude 2 (not needed)", "stop sharing with Claude 2, thank you so much",
            "stop sharing with Claude 2 right away", "take access away from Claude 2",
            "take the access to this project back from Claude 2", "I hit my limit, stop sharing with Claude 2"
        })
        {
            Both();
            pc.Say(say, A, me);
            Check.Equal("3", Readers(pc), say);
        }
    }

    public static void Numbers_mean_what_they_stand_with()
    {
        var pc = new WorkTests.Pc();
        foreach (var text in new[] { "Write the invoice", "Test the invoice", "Ship it" })
            pc.Say("add " + text);
        pc.Say("note Prices are in rupees");
        pc.Say("note There are 2 servers");
        string Open() => string.Concat(pc.Desk.Sharing.Jobs.Where(j => !j.Done).Select(j => j.Number));
        string Kept() => string.Concat(pc.Desk.Sharing.Notes.Select(n => n.Number));
        Check.True(
            pc.Say("done, 3 tests added for task 2").Contains("Task 2 is marked as done") && Open() == "13",
            "the number after the word task");
        Check.True(
            pc.Say("done 3 It is out").Contains("Task 3")
                && Open() == "1"
                && pc.Desk.Sharing.Jobs.Single(j => j.Number == 3).Result == "It is out",
            "its result");
        foreach (var say in new[]
        {
            "take the first task", "take over the task", "done", "forget the note about the 2 servers",
            "forget Claude 1", "drop it", "done, but not task 1", "mark 1 as not done", "mark 1 as open",
            "done 1 and 3", "done 1, 3", "done tasks 1 and 3", "done 1 if the tests pass", "done 1 except the docs",
            "finished 1 of the tests in task 3", "done 1 tests added for task 3", "close 1 tab", "done 12",
            "finished 1 of the tests", "complete 1", "finish task 1"
        })
        {
            pc.Say(say);
            Check.Equal("1|12", Open() + "|" + Kept(), say);
        }
        Check.True(pc.Say("done 1 and 3").Contains("One at a time"), "says how");
        Check.True(pc.Say("forget the note about the 2 servers").StartsWith("Which note?"), "it asks");
        Check.True(pc.Say("remove note 2").Contains("Note 2 is removed") && Kept() == "1", "by its number");
        Check.True(pc.Say("take task #1").Contains("Task 1 is yours"), "take");
        Check.True(
            pc.Say("note " + new string('x', 1200)).Contains("Only its first 1,000 characters fit"),
            "what is cut is said");
        Check.True(!pc.Say("note " + new string('y', 900)).Contains("fit"), "and only then");

        // The number that is plainly meant counts, whatever other numbers the result has.
        foreach (var (say, number, result) in new[]
        {
            ("done {0} The schema is ready; task 1 can start now", 0, "The schema is ready; task 1 can start now"),
            ("done {0}: 3 tests added for task 1", 0, "3 tests added for task 1"),
            ("done {0} and the tests pass", 0, "and the tests pass"),
            ("task {0} is finished", 0, ""),
            ("task {0} done, task 1 next", 0, "task 1 next"),
            ("mark {0} as done", 0, ""),
            ("finished with task {0}", 0, ""),
            ("done, but the tests of task {0} are slow", -1, "")
        })
        {
            pc.Say("add Another one");
            var n = pc.Desk.Sharing.Jobs.Max(j => j.Number);
            var said = pc.Say(string.Format(say, n));
            var job = pc.Desk.Sharing.Jobs.Single(j => j.Number == n);
            Check.True(
                job.Done == (number == 0) && (number != 0 || job.Result == result),
                $"{say}: {said} / {job.Result}");
        }

        // Two folders in one: seen from above, each task has a number of its own.
        string one = pc.Folder(@"Both\a"), two = pc.Folder(@"Both\b"), top = pc.Folder("Both");
        pc.Say("add Of a", folder: one);
        pc.Say("add Of b", folder: two);
        var all = Regex.Matches(pc.Say("tasks", folder: top), @"Task (\d+): Of")
            .Cast<Match>()
            .Select(m => m.Groups[1].Value)
            .ToList();
        Check.True(all.Count == 2 && all[0] != all[1], string.Join(",", all));
    }

    /// <summary>
    /// In a conversation file the names in a request are not known any more; only what it was about counts.
    /// </summary>
    public static void A_request_in_a_file_is_known_by_its_words()
    {
        foreach (var (say, act) in new[]
        {
            ("", Act.Continue),
            ("continue", Act.Continue),
            ("continue the login page", Act.Continue),
            ("the work of Claude 1", Act.Continue),
            ("give me the work of Claude 1", Act.Continue),
            ("share", Act.Share),
            ("share with Claude 2", Act.Share),
            ("share this with Claude 2 so it can go on", Act.Share),
            ("let Claude 2 read this", Act.Share),
            ("stop", Act.Stop),
            ("stop sharing with work", Act.Stop),
            ("don't share this with Claude 2", Act.Stop),
            ("list", Act.List),
            ("what is shared with whom?", Act.Status),
            ("status", Act.Status),
            ("note Prices are in rupees", Act.Note),
            ("notes", Act.Notes),
            ("forget 2", Act.Forget),
            ("add Write the invoice", Act.Add),
            ("tasks", Act.Tasks),
            ("take 2", Act.Take),
            ("done 2 It is in a.ts", Act.Done),
            ("drop 2", Act.Drop),
            ("read 7b2e0 turn 3", Act.Read),
            ("find \"tax\"", Act.Find),
            ("help", Act.Help),
            ("the login page", Act.Unclear),
            ("block the ads", Act.Unclear),
            ("send the report to the accounting team", Act.Unclear)
        })
        {
            Check.Equal(act, Meaning.Kind(say), say);
        }
        foreach (var say in new[]
        {
            "done 2, and now make the login page", "note Prices are in rupees. Now make the login page.",
            "share with Claude 2, then make the login page", "share with Claude 2 and fix the footer",
            "stop sharing. Build the export", "list, then continue with the footer", "done 2. Fix the footer now",
            "add Write the invoice. Then make the login page"
        })
        {
            Check.True(Meaning.Else(say), say + ": asks for more");
        }
        foreach (var say in new[]
        {
            "share with Claude 2", "share the login page and the footer with Claude 2",
            "share with Claude 2 and Claude 3", "share with Claude 2. Thanks!", "share this with Claude 2, please",
            "note Run the tests first, then the build", "note Use tabs. Prices are in rupees.",
            "done 2 The schema is ready. All tests pass.", "done 2: it now builds",
            "add Write the invoice and send it", "stop with Claude 2", "tasks", "read 7b2e0 turn 3 steps",
            "find \"login and password\""
        })
        {
            Check.True(!Meaning.Else(say), say + ": nothing more");
        }
        foreach (var (say, only) in new[]
        {
            ("share this with Claude 2", true),
            ("please stop sharing", true),
            ("share this with Claude 2 and fix the footer", false),
            ("Fix the footer", false),
            ("Should the footer keep the old address?", false),
            ("let the other Claude read this", true),
            ("stop sharing with Claude 2 and Claude 3", true),
            ("Revoke the access of my work account", true),
            ("share this with Claude 2 - Work", true),
            ("Remove the old login page", false),
            ("Remove the header of the site, but keep the old one", false),
            ("Hide the sidebar from guests", false),
            ("Let users read the docs", false),
            ("Give the button a shadow", false),
            ("Stop the server", false),
            ("Allow guests to see the page", false),
            ("Show the user the total", false),
            ("Remove the access check from the login page and share this with Claude 2", false),
            ("Stop the server and share this with Claude 2", false),
            ("share this with Claude 2 after you fixed the footer", false),
            ("share this with Claude 2 when the tests pass", false)
        })
        {
            Check.Equal(only, Meaning.OnlyShares(say), say);
        }
    }

    public static void Odd_texts_take_no_long_time()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var many = string.Concat(Enumerable.Repeat(", ", 5000));
        var words = string.Concat(Enumerable.Repeat("share with ", 18));
        foreach (var say in new[]
        {
            "stop, " + many + "share",
            "share " + many,
            "share this with Claude 2" + new string(' ', 9000) + "x",
            words,
            words + "Claude 2",
            string.Concat(Enumerable.Repeat("to for with ", 16)),
            "give " + string.Concat(Enumerable.Repeat("access to ", 19)),
            new string('a', 190) + " can see",
            "let me see " + string.Concat(Enumerable.Repeat("the ", 45))
        })
        {
            var at = watch.ElapsedMilliseconds;
            Meaning.Of(say).ToList();
            Meaning.Else(say);
            Check.True(
                watch.ElapsedMilliseconds - at < 1500,
                $"{watch.ElapsedMilliseconds - at} ms for {Words.First(say, 40)}");
        }
    }

    public static void Everyday_words_are_names_only_where_a_name_is_expected()
    {
        var pc = Three();
        pc.Add(3, C, "Invoice template", Done(pc.Project, 9));
        pc.Add(2, B, "Search is slow", Done(pc.Project, 3));
        pc.Reply(false);
        foreach (var (say, owner) in new[]
        {
            ("continue the invoice template of work", C),
            ("continue from work", B),
            ("continue the invoice template", C),
            ("continue with the work of last week", B),
            ("continue the last conversation of Client A only", C),
            ("continue the work of Client A about the invoice", C),
            ("continue from Client A since Monday", C)
        })
        {
            pc.Question = null;
            pc.Say(say, A, "local_x");
            Check.Equal(owner, pc.Question!.Owner, say);
        }
    }

    public static void Another_conversation_is_shared_with_its_own_project()
    {
        var pc = Three();
        var other = pc.Folder("Website");
        var code = pc.Add(1, A, "Landing page", Done(other, 9));
        var me = Id(pc, pc.Add(1, A, "Salaries of the team", Done(pc.Project, 5)));
        pc.Reply(true, Reach.Project);
        var said = pc.Say($"share {code} with Claude 2", A, me);
        var grant = pc.Desk.Sharing.Grants.Single();
        Check.True(
            DataFolders.Same(other, grant.Project) && said.Contains(other),
            "the person chose the project: that of the conversation, not the one it was said in: "
                + $"{grant.Project} / {said}");
    }
}
