using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Twinstance.Core;

namespace Twinstance.Tests;

// What the person wants: the request to go on with, behind limits, stops and small words.
public static partial class WorkTests
{
    public static void The_words_choose_the_conversation()
    {
        var pc = new Pc();
        var now = DateTime.UtcNow;
        string login = pc.Add(1, A, "Fix the login page", Shop(pc.Project, now.AddHours(-30))),
            pay = pc.Add(1, A, "Payment report for March", Shop(pc.Project, now.AddHours(-8))),
            own = pc.Add(2, B, "My own experiment", Shop(pc.Project, now.AddHours(-20))),
            old = pc.Add(1, A, "Archived idea", Shop(pc.Project, now.AddHours(-5)), true),
            far = pc.Add(1, A, "Holiday photo album", Shop(pc.Folder("Photos"), now.AddHours(-4)));
        pc.Reply(true, Reach.Everything);

        string Got(string words)
        {
            var t = pc.Say(words + " again");
            return Regex.Match(t, "^# \"([^\"]+)\"").Groups[1].Value;
        }

        Check.Equal("Payment report for March", Got("continue"), "newest, archived ones last");
        Check.Equal("Fix the login page", Got("continue the login page"));
        Check.Equal("Fix the login page", Got($"continue {login}"));
        Check.Equal("My own experiment", Got("continue my own experiment"));
        Check.Equal("Payment report for March", Got("continue from Claude 1"));
        Check.Equal("Payment report for March", Got("continue what ann@example.com was doing"));
        Check.Equal(
            "Holiday photo album",
            Got("continue the holiday photo album"),
            "another folder only when it is clearly meant");
        Check.Equal("Fix the login page", Got("the login page"), "without the word continue");
        Check.True(pc.Say("bake a cake").Contains("does not know"), "nonsense gets help, not a guess");
        Check.True(pc.Say("help").Contains("share"), "help");
        Check.True(
            pc.Say("continue", folder: pc.Folder("Empty")).Contains("No other conversation"),
            "an empty folder says so");
    }

    public static void A_conversation_never_continues_itself()
    {
        var pc = new Pc();
        var own = pc.Add(2, B, "This very conversation", Shop(pc.Project));
        var id = pc.Desk.All().First(c => c.Code == own);
        Check.True(pc.Say("continue", from: id.Id).Contains("No other conversation"), "by Claude Desktop's ID");
        Check.True(
            pc.Desk
                .AnswerAsync(new WorkRequest { Folder = pc.Project, File = id.FileId }).Result
                .Contains("No other conversation"),
            "by the file's ID, and the account is known from Claude's list");
    }

    public static void An_answer_is_not_the_end_while_something_still_runs()
    {
        var t = Ago(3)
            .Person("Make the export faster")
            .Claude("Starting.", "tool_use")
            .Away("b7", "Run the browser tests")
            .Claude("The export is faster. The browser tests still run.");
        var text = Of(t);
        Check.True(
            text.Contains(
                "that was not the end: one thing it had started in the background had not reported back (Run the "
                    + "browser tests, since")
                && text.Contains("look how that ended and finish it")
                && !text.Contains("is finished"),
            text);
        text = Of(t.Back("b7", "failed").Claude("Two browser tests fail on the export page."));
        Check.True(
            text.Contains("Its last request is finished.")
                && text.Contains("Two browser tests fail")
                && text.Contains("The export is faster."),
            "both answers: " + text);
        Check.True(Told(t).Asks[0].Steps[0] is { Failed: true, State: "in the background, failed" }, "how it ended");
        Check.True(
            Of(
                Ago(3)
                    .Person("x")
                    .Away("b1", "Start the server")
                    .Claude("Up.")
                    .Raw(new
                    {
                        type = "attachment",
                        attachment = new
                        {
                            type = "queued_command",
                            commandMode = "task-notification",
                            prompt =
                                "<task-notification><task-id>b1</task-id><status>killed</status></task-notification>"
                        },
                        timestamp = DateTime.UtcNow.AddHours(-2.5).ToString("o")
                    }))
                .Contains("is finished"),
            "an end that came while Claude was at work");
        Check.True(
            Of(
                Ago(3)
                    .Person("x")
                    .Away("b1", "Start the server")
                    .Tool(
                        "TaskStop",
                        new { task_id = "b1" },
                        "ok",
                        false,
                        new { message = "stopped", task_id = "b1", task_type = "local_bash" })
                    .Claude("Stopped it."))
                .Contains("is finished"),
            "what Claude ended itself");
        Check.True(
            Of(Ago(40).Person("x").Away("b1", "Start the server").Claude("Up.").Person("y").Claude("Done."))
                .Contains("had not reported back"),
            "from an earlier request too");
        var old = Ago(60).Person("x").Away("b1", "Start the server").Claude("Up.");
        old.At = DateTime.UtcNow.AddHours(-3);
        Check.True(
            Of(old.Person("y").Claude("Done.")).Contains("is finished"),
            "a server from days before says nothing");
        Check.True(
            Of(
                Ago(3)
                    .Person("Three things")
                    .Tool("TodoWrite", new
                    {
                        todos = new[]
                        {
                            new { content = "One", status = "completed" },
                            new { content = "Two", status = "pending" },
                            new { content = "Three", status = "pending" }
                        }
                    })
                    .Claude("One is done. Shall I go on?"))
                .Contains("2 steps of its plan were open"),
            "open steps");
    }

    public static void What_the_person_stopped_is_not_what_they_want()
    {
        var text = Of(
            Ago(3)
                .Person("Delete the old pictures")
                .Claude("Deleting.", "tool_use")
                .Tool("Bash", new { command = "x", description = "Delete pictures" })
                .Esc());
        Check.True(
            text.Contains("The person stopped Claude in the middle of the last request")
                && text.Contains("## Request that the person stopped")
                && text.Contains("ask whether to go on with it as it was")
                && !text.Contains("is what the person wants done now"),
            text);
        Check.True(
            Of(
                Ago(3)
                    .Person("Delete the old pictures")
                    .Claude("Deleting.", "tool_use")
                    .Esc()
                    .Person("Only those from 2019")
                    .Claude("Good.", "tool_use"))
                .Contains("is what the person wants done now"),
            "a new request after that counts");
    }

    public static void What_was_added_on_the_way_belongs_to_the_request()
    {
        var text = Of(
            Ago(3)
                .Person("Build the export page with all the columns of the report.")
                .Claude("On it.", "tool_use")
                .Tool("Edit", new { file_path = @"C:\p\export.ts" })
                .Tool("Bash", new { command = "x", description = "First check" })
                .Also("Also a button for printing")
                .Claude("Adding the button.", "tool_use")
                .Tool("Edit", new { file_path = @"C:\p\print.ts" }));
        Check.True(
            text.IndexOf("Build the export page") is > 0 and var main
                && text.IndexOf("while Claude was at it:\n> Also a button for printing") > main
                && text.IndexOf("## Request that is not finished") < main
                && text.Contains("First check")
                && text.Contains("export.ts, print.ts") | text.Contains("print.ts, export.ts")
                && !text.Contains("Requests in between"),
            text);
    }

    public static void Work_for_another_conversation_is_not_the_persons()
    {
        var t = Ago(3)
            .Person("Fix the login page")
            .Claude("The login page works.")
            .Peer("Please rebuild the installer")
            .Claude("Building it.", "tool_use")
            .Tool("Bash", new { command = "x", description = "Build the installer" });
        var text = Of(t);
        Check.True(
            text.Contains(
                "Its last request is finished. After that it was at work on a message from another conversation.")
                && text.Contains("## Last request")
                && text.Contains("The login page works.")
                && text.Contains("(Release) \"Please rebuild the installer\"")
                && !text.Contains("is what the person wants done now"),
            text);
        text = Of(
            new Talk(@"C:\p", DateTime.UtcNow.AddHours(-3))
                .Raw(new
                {
                    type = "user",
                    message = new { content = "Move all files to the new server" },
                    origin = new { kind = "peer" },
                    timestamp = DateTime.UtcNow.AddHours(-3).ToString("o")
                })
                .Claude("Moving.", "tool_use")
                .Tool("Bash", new { command = "x", description = "Copy" }));
        Check.True(
            text.Contains("## Task it got from another conversation")
                && text.Contains("came from another conversation, not from the person")
                && !text.Contains("is what the person wants done now"),
            text);
        Check.True(
            Told(
                Ago(3)
                    .Person("x")
                    .Claude("Asking a helper.", "tool_use")
                    .Raw(new
                    {
                        type = "user",
                        isMeta = true,
                        turnOrigin = "peer",
                        message = new { content = "report" },
                        origin = new { kind = "peer", handback = true, body = "report" },
                        timestamp = DateTime.UtcNow.ToString("o")
                    })
                    .Claude("Done.")).Asks.Count == 1,
            "a helper's report belongs to the work");
    }

    private const string Real =
        "Rebuild the invoice export, one PDF for each customer. Never send a mail to a customer while you test.";

    /// <summary>A finished request, and one that Claude is in the middle of.</summary>
    private static Talk Busy(double hours = 3, string folder = @"C:\p") =>
        new Talk(folder, DateTime.UtcNow.AddHours(-hours))
            .Person("Set up the project")
            .Claude("Done.")
            .Person(Real)
            .Claude("I look at the template first.", "tool_use")
            .Tool("Bash", new { command = "x", description = "Create the first PDF" });

    public static void The_work_is_found_behind_limits_stops_and_small_words()
    {
        var reset = DateTime.UtcNow.AddHours(2);
        foreach (var (how, talk, state, part) in new[]
        {
            ("a limit", Busy().Limit(reset), "stopped by a usage limit", ""),
            (
                "continue after a limit",
                Busy().Limit(reset).Person("continue").Claude("On it.", "tool_use"),
                "stops in the middle",
                "After it was stopped by a usage limit, the person said at"),
            (
                "a second limit",
                Busy().Limit(reset).Person("continue").Limit(reset),
                "stopped by a usage limit",
                "> continue"),
            (
                "a word that adds something",
                Busy().Limit(reset).Person("continue, and put the logo on the right").Limit(reset),
                "stopped by a usage limit",
                "> continue, and put the logo on the right"),
            (
                "go on after Esc",
                Busy().Esc().Person("go on").Claude("Going on.", "tool_use"),
                "stops in the middle",
                "After the person had stopped it, they said at"),
            (
                "share after a limit",
                Busy().Limit(reset).Slash("share with Claude 2").Claude("Claude 2 may now read it."),
                "stopped by a usage limit",
                ""),
            (
                "continue and share",
                Busy().Limit(reset).Person("continue").Limit(reset).Slash("share").Claude("Done."),
                "stopped by a usage limit",
                "> continue"),
            ("a note on the way", Busy().Slash("note Prices are in rupees").Claude("Noted."), "stops in the middle", "")
        })
        {
            var text = Of(talk);
            Check.True(
                text.Contains("> " + Real)
                    && text.Contains("## Request that is not finished")
                    && text.Contains("is what the person wants done now"),
                how + " hides the request: " + text);
            Check.True(text.Contains(state) && text.Contains(part), $"{how}: {state} / {part} in {text}");
            Check.True(!text.Contains("/twinstance"), how + ": a request to Twinstance is not the work: " + text);
        }
        var other = Of(Busy().Esc().Person("Leave that. Fix the login page").Claude("Fixed."));
        Check.True(
            other.Contains("Its last request is finished.")
                && Regex.IsMatch(
                    other,
                    @"## Last request [^\n]*\n> Leave that\. Fix the login page\nBefore that, at [^\n]*They "
                        + @"stopped it themself at [^\n]*\n> Rebuild the invoice export"),
            "what they stopped themself is not open: " + other);
        var stopped = Of(Busy().Esc().Slash("share with Claude 2").Claude("Done."));
        Check.True(
            stopped.Contains("## Request that the person stopped")
                && stopped.Contains("> " + Real)
                && !stopped.Contains("is what the person wants done now"),
            "a stop stays one: " + stopped);
    }

    /// <summary>Requests of the app itself that come with nearly every one, and steps that only look.</summary>
    private static Talk List(Talk t) => t.Tool("ToolSearch", new { query = "x" })
        .Tool("mcp__ccd_turn__update_plan", new
        {
            items = new[] { new { content = "Share it", status = "in_progress" } }
        });

    private static Talk Look(Talk t) => t.Tool("Read", new { file_path = @"C:\p\a.ts" })
        .Tool("Read", new { file_path = @"C:\p\b.ts" })
        .Tool("Grep", new { pattern = "x" });

    private static Talk Fix(Talk t, string file = @"C:\p\header.ts") =>
        t.Tool("Edit", new { file_path = file, old_string = "a", new_string = "b" });

    private static Talk Ask(Talk t, string words) =>
        t.Tool("Skill", new { skill = "twinstance", args = words }, "Request to Twinstance: " + words);

    public static void Small_talk_after_a_limit_does_not_finish_the_work()
    {
        var reset = DateTime.UtcNow.AddHours(2);
        foreach (var (how, talk, after) in new[]
        {
            (
                "a question",
                Busy().Limit(reset).Person("How much is left?").Claude("Two of the three parts."),
                "How much is left?"),
            (
                "a question that needs a look",
                Look(Busy().Limit(reset).Person("How much is left?")).Claude("Two of the three parts."),
                "How much is left?"),
            (
                "two questions",
                Busy()
                    .Limit(reset)
                    .Person("How much is left?")
                    .Claude("Two of the three parts.")
                    .Person("And how long will that take?")
                    .Claude("About an hour."),
                "And how long will that take?"),
            (
                "another small thing",
                Fix(Busy().Limit(reset).Person("Fix the typo in the header")).Claude("The typo is fixed."),
                "Fix the typo in the header"),
            ("sharing", List(Busy().Limit(reset).Slash("share with Claude 2")).Claude("Claude 2 may now read it."), ""),
            (
                "sharing in free words",
                List(Ask(List(Busy().Limit(reset).Person("share this with Claude 2")), "share with Claude 2"))
                    .Claude("Claude 2 may now read it."),
                "")
        })
        {
            var text = Of(talk);
            Check.True(
                Regex.IsMatch(
                    text,
                    @"## Request that is not finished [^\n]*\n(?:Claude had said[^\n]*\n)?> Rebuild the invoice export")
                    && !text.Contains("Its last request is finished")
                    && !text.Contains("Nothing is known to be open"),
                how + ": " + text);
            Check.True(text.Contains("stopped by a usage limit at"), how + " does not hide why: " + text);
            if (after.Length > 0)
            {
                Check.True(
                    text.Contains("and nothing says that it was finished after that.")
                        && Regex.IsMatch(
                            text,
                            $@"## Asked after that\n(?:[^\n]*\n)?\d+\. ""[^\n]*{Regex.Escape(after)}"" -> ""[^\n]+")
                        && text.Contains("One request there was cut short"),
                    how + " is told as well: " + text);
            }
            else
            {
                Check.True(!text.Contains("Claude 2 may now read it"), how + " is no work: " + text);
            }
        }
        foreach (var (how, talk) in new[]
        {
            ("they said to go on", Busy().Limit(reset).Person("continue").Claude("The export is done.")),
            ("in other words", Busy().Limit(reset).Person("ok, please finish it now").Claude("The export is done.")),
            (
                "in the middle of a sentence",
                Busy().Limit(reset).Person("The limit is over, you can continue").Claude("The export is done.")),
            ("they said it again", Busy().Limit(reset).Person(Real + " Start now.").Claude("The export is done.")),
            (
                "a question between",
                Busy()
                    .Limit(reset)
                    .Person("How much is left?")
                    .Claude("Two parts.")
                    .Person("Then continue")
                    .Claude("The export is done."))
        })
        {
            var text = Of(talk);
            Check.True(
                text.Contains("Its last request is finished.")
                    && text.Contains("The export is done.")
                    && text.Contains("Rebuild the invoice export"),
                how + ": " + text);
        }

        // Real work on the same files took it up, whatever the words were.
        var same = Fix(Busy(), @"C:\p\export.ts").Limit(reset).Person("Use A4 for the PDF and send me a sample");
        for (var n = 0; n < 5; n++) Fix(same, @"C:\p\export.ts");
        var taken = Of(same.Claude("All customers have a PDF now."));
        Check.True(taken.Contains("Its last request is finished."), taken);

        // The app was closed in the middle: the same, without a word about why.
        var closed = Of(Busy().Person("What does the header show?").Claude("The name."));
        Check.True(closed.Contains("stops in the middle at") && closed.Contains("> " + Real), closed);

        // Both are said: the work that was cut, and what the last answer left open.
        var both = Of(
            Busy().Limit(reset).Person("Run the long check").Away("b1", "Run the long check").Claude("It is running."));
        Check.True(
            both.Contains("one before it was stopped by a usage limit")
                && both.Contains("Also, one thing it had started in the background had not reported back"),
            both);
    }

    /// <summary>
    /// Whoever sees the limit and asks for other work has moved on. What was cut short is told, and the
    /// person is asked about it.
    /// </summary>
    public static void Other_work_after_a_limit_comes_first()
    {
        Talk Steps(Talk t, string what)
        {
            for (var n = 0; n < 6; n++) t.Tool("Bash", new { command = "x", description = what + n });
            return t;
        }

        var limit = Busy().Limit(DateTime.UtcNow.AddHours(-1));
        limit.At = limit.At.AddHours(1);
        const string Ask = "One request there was cut short, as the top says, but the person went on to other things.";
        var text = Of(Steps(limit.Person("Write the price list"), "Price ").Claude("The price list is there."));
        Check.True(
            text.Contains("Its last request is finished. But one before it was stopped by a usage limit at")
                && text.Contains(Ask)
                && text.Contains("ask which they want"),
            text);
        Check.True(
            Regex.IsMatch(
                text,
                @"## Last request [^\n]*\n> Write the price list\nBefore that, at [^\n]*, they had asked "
                    + @"this\. It was stopped by a usage limit at [^\n]*:\n> Rebuild the invoice export")
                && text.Contains("## What came of it\n> The price list is there."),
            "the last one comes first: " + text);

        // A small question after it changes nothing in that. The work before the question is there too.
        text = Of(Steps(Steps(Busy().Limit(DateTime.UtcNow), ""), "").Person("Write the price list"));
        Check.True(!text.Contains(Ask), "it went on with it: " + text);
        limit = Busy().Limit(DateTime.UtcNow.AddHours(-1));
        text = Of(
            Steps(limit.Person("Write the price list"), "Price ")
                .Claude("The price list is there.")
                .Person("Is it in rupees?")
                .Claude("Yes."));
        Check.True(
            text.Contains(Ask)
                && Regex.IsMatch(
                    text,
                    @"## Last work before the last question [^\n]*\n> Write the price list\nWhat came of "
                        + @"it:\n> The price list is there\.")
                && Regex.IsMatch(text, @"## Last request [^\n]*\n(?:Claude had said[^\n]*\n)?> Is it in rupees\?")
                && text.Contains("> Rebuild the invoice export"),
            "all three: " + text);
    }

    /// <summary>
    /// People also write while Claude is at work. That can end the turn, without a word in the file about
    /// why.
    /// </summary>
    public static void A_message_that_came_while_Claude_was_at_work_goes_with_it()
    {
        Talk Steps(Talk t, int count)
        {
            for (var n = 0; n < count; n++) t.Tool("Bash", new { command = "x", description = "Step " + n });
            return t;
        }

        var reset = DateTime.UtcNow.AddHours(2);
        const string Added = "Use the blue theme",
            Both = "The person sent it while Claude was at the one before, so see whether the answer covers both.";

        // Real work after it: Claude had both before it. The brief shows both, and says so.
        var text = Of(Steps(Busy().Person(Added), 6).Claude("The export is there, in blue."));
        Check.True(
            text.Contains("Its last request is finished. " + Both)
                && Regex.IsMatch(
                    text,
                    @"## Last request [^\n]*\n(?:Claude had said[^\n]*\n)?"
                        + @"> Rebuild the invoice export[^\n]*\nSent at [^\n]*, while Claude was at it, and Claude "
                        + @"went on from there:\n> Use the blue theme\n")
                && text.Contains("## What came of it\n> The export is there, in blue."),
            "taken along: " + text);
        text = Of(Steps(Busy().Person(Added), 2).Limit(reset));
        Check.True(
            text.Contains("The last request is not finished: stopped by a usage limit")
                && !text.Contains("One before it")
                && Regex.IsMatch(
                    text,
                    @"## Request that is not finished [^\n]*\n(?:Claude had said[^\n]*\n)?"
                        + @"> Rebuild the invoice export[^\n]*\nSent at [^\n]*\n> Use the blue theme\n"),
            "both are open: " + text);
        text = Of(Steps(Steps(Busy().Person(Added), 2).Person("And make it wide"), 9).Claude("Blue and wide."));
        Check.True(
            text.Contains("Its last request is finished.")
                && text.Contains("> Rebuild the invoice export")
                && text.Contains("> Use the blue theme")
                && text.Contains("> And make it wide"),
            "three of them: " + text);

        // A small question has its answer; the work it broke into is still open.
        foreach (var small in new[]
        {
            Busy().Person("Which theme is it?").Claude("The blue one."),
            Fix(Busy().Person("Fix the typo in the header")).Claude("The typo is fixed.")
        })
        {
            text = Of(small);
            Check.True(
                Regex.IsMatch(
                    text,
                    @"Its last request has an answer, but one before it stops in the middle at [^\n]*, where "
                        + @"the person's next message came in, and nothing says that it was finished after that\.")
                    && Regex.IsMatch(
                        text,
                        @"## Request that is not finished [^\n]*\n(?:Claude had said[^\n]*\n)?"
                            + @"> Rebuild the invoice export")
                    && !text.Contains(Both),
                "still open: " + text);
        }

        // "Continue" says itself what it goes with. Long after the last step, the app was closed or the PC asleep.
        text = Of(Steps(Busy().Person("continue"), 6).Claude("The export is there."));
        Check.True(
            text.Contains("Its last request is finished.")
                && !text.Contains(Both)
                && text.Contains("> Rebuild the invoice export"),
            "continue: " + text);
        var late = Busy();
        late.At = late.At.AddMinutes(20);
        text = Of(Steps(late.Person(Added), 6).Claude("It is blue."));
        Check.True(
            text.Contains("Its last request is finished. But one before it stops in the middle at")
                && !text.Contains("next message came in"),
            "long after it: " + text);

        // Further back it is one line in the list.
        var list = Steps(Busy().Person(Added), 6).Claude("The export is there, in blue.");
        for (var n = 0; n < 3; n++)
            list = Steps(list.Person("Build part " + n), 6).Claude($"Part {n} is there.");
        text = Of(list.Person("Thanks").Claude("Gladly."));
        Check.True(
            text.Contains("Rebuild the invoice export")
                && text.Contains("-> the next one came while Claude was at it")
                && text.Contains("Its last request is finished.")
                && !text.Contains("stops in the middle"),
            "in the list: " + text);
    }

    public static void A_request_with_a_word_to_Twinstance_on_the_way_is_work()
    {
        var reset = DateTime.UtcNow.AddHours(2);
        foreach (var words in new[]
        {
            "status", "list", "notes", "tasks", "note The footer is dark", "done 2", "add Test it",
            "share with Claude 2", "stop", "help"
        })
        {
            var t = Ago(3).Person("Set up the project").Claude("It is set up.").Person("Fix the footer");
            Ask(t, words).Tool("Bash", new { command = "x", description = "Open the footer" }).Limit(reset);
            var text = Of(t);
            Check.True(
                Regex.IsMatch(
                    text,
                    @"## Request that is not finished [^\n]*\n(?:Claude had said[^\n]*\n)?> Fix the footer")
                    && text.Contains("stopped by a usage limit")
                    && Told(t).HasWork,
                words + ": " + text);
        }
        var only = Ago(3).Person("Fix the footer");
        Ask(only, "status").Limit(reset);
        Check.True(Told(only).HasWork, "there is something to go on with");
        var push = Ago(3).Person("Build it").Claude("Built.").Person("Commit it, push it and mark task 2 as done");
        Ask(push.Tool("Bash", new { command = "x", description = "Push" }, "rejected", true), "done 2");
        Check.True(
            Of(push).Contains("> Commit it, push it and mark task 2 as done"),
            "a push that failed is not hidden");

        // New work in the same line as a word to Twinstance.
        foreach (var words in new[]
        {
            "done 2, and now make the login page",
            "note Prices are in rupees. Now make the login page.",
            "share with Claude 2, then make the login page"
        })
        {
            var t = Fix(Busy().Limit(reset).Slash(words), @"C:\p\login.ts")
                .Tool("Bash", new { command = "x", description = "Show the login page" });
            var text = Of(t);
            Check.True(
                Regex.IsMatch(text, @"## Request that is not finished [^\n]*\n> /twinstance [^\n]*make the login page")
                    && text.Contains("One before it was stopped by a usage limit")
                    && text.Contains("> " + Real),
                words + ": " + text);
        }

        // A word to Twinstance in the middle of the work, and on with it.
        var on = Busy().Slash("done 2").Claude("Task 2 is marked as done.");
        for (var n = 0; n < 3; n++) on.Tool("Bash", new { command = "x", description = "Create PDF " + n });
        var more = Of(on.Limit(reset));
        Check.True(more.Contains("> " + Real) && more.Contains("Create PDF 2") && !more.Contains("/twinstance"), more);
    }

    public static void The_last_words_count_before_what_the_person_stopped()
    {
        var t = Ago(3)
            .Person("Set up the project")
            .Claude("Done.")
            .Person("Delete all old customer records from the database")
            .Tool("Bash", new { command = "x", description = "Count the records" })
            .Tool("Bash", new { command = "x", description = "Look at the backup" })
            .Esc()
            .Person("Make the login page")
            .Tool("Bash", new { command = "x", description = "Create the page" });
        var text = Of(t);
        Check.True(
            Regex.IsMatch(
                text,
                @"## Request that is not finished [^\n]*\n> Make the login page\nBefore that, at [^\n]*They "
                    + @"stopped it themself at [^\n]*\n> Delete all old customer records")
                && text.Contains(
                    "What they had stopped themself before it counts only as far as these words refer to it.")
                && !text.Contains("still to be done as well")
                && Regex.IsMatch(
                    text,
                    @"- Create the page[^\n]*\nFor what they had asked before it:\n[\s\S]*Look at the backup"),
            text);

        // Of two long requests the newer one is there in full, and of the older one what fits.
        string Long(string what) => string.Join(
            " ",
            Enumerable.Range(1, 20)
                .Select(n =>
                    $"{n}. {what} point {n} has to be done exactly as written here, with all of its small "
                    + "details, and tested."));

        foreach (var limit in new[] { false, true })
        {
            var two = Ago(3)
                .Person("Set up the project")
                .Claude("Done.")
                .Person(Long("Old"))
                .Tool("Bash", new { command = "x", description = "Begin" });
            two = (limit ? two.Limit(DateTime.UtcNow.AddHours(1)) : two.Esc())
                .Person(Long("New"))
                .Tool("Bash", new { command = "x", description = "Begin again" });
            text = Of(two);
            Check.Equal(20, Regex.Matches(text, "New point").Count, "all of the new one: " + text);
            Check.True(text.Contains("Old point 1 "), "the beginning of the old one");
        }

        // A short correction needs the long request it corrects.
        text = Of(
            Ago(3)
                .Person("Set up the project")
                .Claude("Done.")
                .Person(Long("Old"))
                .Tool("Bash", new { command = "x", description = "Begin" })
                .Esc()
                .Person("no, only the first five")
                .Tool("Bash", new { command = "x", description = "Begin again" }));
        Check.True(text.Contains("> no, only the first five") && Regex.Matches(text, "Old point").Count >= 18, text);

        // After a small last question, the work before it is what matters.
        var last =
            Fix(Ago(3).Person("Set up the project").Claude("Done.").Person("Build the price table with a filter"))
                .Claude("The price table is ready, with a filter for each column.")
                .Person("Is it fast?")
                .Claude("Yes.");
        text = Of(last);
        Check.True(
            text.Contains("> Is it fast?")
                && Regex.IsMatch(
                    text,
                    @"## Last work before the last question [^\n]*\n> Build the price table with a "
                        + @"filter\nWhat came of it:\n> The price table is ready"),
            text);
    }

    /// <summary>A "yes" is for what Claude said last. A test mail is not the mail to all customers.</summary>
    public static void Yes_means_what_Claude_had_said_last()
    {
        var reset = DateTime.UtcNow.AddHours(2);
        const string Open = "one before it was stopped by a usage limit";
        var text = Of(
            Busy()
                .Limit(reset)
                .Person("Why is the test server so slow?")
                .Claude("Its disk is full of old logs.\n\nShall I delete the logs older than a month?")
                .Person("yes")
                .Claude("The old logs are gone. The server is fast again."));
        Check.True(
            text.Contains(Open)
                && Part(text, "Request that is not finished").Contains("> " + Real)
                && !Part(text, "Request that is not finished").Contains("> yes")
                && Part(text, "Asked after that").Contains("\"yes\" -> \"The old logs are gone."),
            "the work is still open: " + text);
        text = Of(
            Busy()
                .Limit(reset)
                .Person("How much is left?")
                .Claude("Two of the three parts.")
                .Person("ok thanks")
                .Claude("You are welcome! Tell me when I shall go on."));
        Check.True(
            text.Contains(Open) && Part(text, "Request that is not finished").Contains("> " + Real),
            "thanks is no order: " + text);
        text = Of(
            Ago(3)
                .Person("Set up the shop")
                .Claude("Done.")
                .Person("Write to all 800 customers that the shop moves on 5 January")
                .Claude("I begin with the list.", "tool_use")
                .Tool("Bash", new { command = "x", description = "Read the list" })
                .Esc()
                .Person("Show me the text first")
                .Claude("Dear customer, we move on 5 January.\n\nShall I send it to you alone as a test?")
                .Person("yes please, do that")
                .Claude("On it.", "tool_use")
                .Limit(reset));
        var now = Part(text, "Request that is not finished");
        Check.True(
            now.Contains("> Shall I send it to you alone as a test?\nTo that the person said:\n> yes please, do that")
                && now.Contains("> Dear customer")
                && !now.Contains("800"),
            "the test mail, and not the 800: " + text);
        Check.True(
            Part(text, "Requests in between").Contains("800 customers")
                && Part(text, "Requests in between").Contains("-> stopped by the person"),
            "that one stays stopped: " + text);

        // If Claude had offered to go on with the work, a "yes" is for that.
        foreach (var offer in new[]
        {
            "Two of the three parts. Shall I go on?",
            "Two of the three parts.\n\nDo you want me to continue with the export now?",
            "Two parts are left. If you want, I can finish the rest today."
        })
        {
            text = Of(
                Busy()
                    .Limit(reset)
                    .Person("How much is left?")
                    .Claude(offer)
                    .Person("yes")
                    .Claude("On it.", "tool_use")
                    .Limit(reset));
            now = Part(text, "Request that is not finished");
            Check.True(
                now.Contains("> " + Real)
                    && Regex.IsMatch(now, "Claude had said: \"[^\n]*\"\nThen the person said, at [^\n]*:\n> yes$")
                    && !text.Contains("One before it"),
                offer + ": " + text);
        }

        // The same after a first part that is finished: the whole order, with its rules.
        const string Order = "Rebuild the invoice export in three parts. Part 1: "
            + "the list with a filter for the month and one for the customer, 50 on a page. Part 2: "
            + "one PDF for each customer with our logo. Part 3: a mail to the customer with the PDF. "
            + "Never send a mail to a real customer while you test, and do not touch the table payments.";
        text = Of(
            Fix(Fix(Fix(Fix(Ago(3).Person("Set up the shop").Claude("Done.").Person(Order)))))
                .Claude("Part 1 is ready: the list with both filters.\n\nShall I go on with part 2?")
                .Person("yes, go on")
                .Claude("On it.", "tool_use")
                .Limit(reset));
        now = Part(text, "Request that is not finished");
        Check.True(
            now.Contains("> " + Order)
                && now.Contains("Shall I go on with part 2?")
                && now.EndsWith("> yes, go on")
                && text.Contains("Part 1 is ready"),
            "the order in full: " + text);
    }

    /// <summary>
    /// "Continue" goes on with the work only where it is said to Claude, and with a name only for the work of
    /// that name.
    /// </summary>
    public static void Continue_inside_a_request_is_no_continue()
    {
        var reset = DateTime.UtcNow.AddHours(2);

        Talk Stopped() => Fix(Ago(4).Person("Make the login page. One link is still missing on it."))
            .Claude("The login page is there.")
            .Person("Delete all old customer records from the database")
            .Tool("Bash", new { command = "x", description = "Count the records" })
            .Esc();

        var text = Of(Stopped().Person("Continue with the login page").Claude("On it.", "tool_use").Limit(reset));
        var now = Part(text, "Request that is not finished");
        Check.True(
            now.Contains("> Make the login page")
                && now.Contains("> Continue with the login page")
                && !now.Contains("Delete all"),
            "the one with that name: " + text);
        Check.True(
            text.Contains("Delete all old customer records from the database\" -> stopped by the person"),
            "stopped stays stopped: " + text);
        text = Of(
            Stopped()
                .Person("The Continue button on the checkout page does nothing, please fix it")
                .Claude("On it.", "tool_use")
                .Limit(reset));
        Check.True(
            Regex.IsMatch(
                Part(text, "Request that is not finished"),
                @"^> The Continue button [^\n]*\nBefore that, at [^\n]*They stopped it themself at [^\n]*\n> Delete all")
                && text.Contains("What they had stopped themself before it counts only"),
            "a request of its own: " + text);
        text = Of(
            Ago(4)
                .Person("Set up")
                .Claude("Done.")
                .Person("Write a cover letter for the job at Siemens, with my work of the last three years")
                .Claude("I read your papers first.", "tool_use")
                .Limit(reset)
                .Person("Make my resume fit on one page")
                .Claude("Your resume now fits on one page."));
        Check.True(
            text.Contains("one before it was stopped by a usage limit")
                && Part(text, "Request that is not finished").Contains("cover letter"),
            "a resume is no order: " + text);
        text = Of(
            Busy().Limit(reset).Person("Continue with the invoice export").Claude("On it.", "tool_use").Limit(reset));
        Check.True(
            Regex.IsMatch(
                Part(text, "Request that is not finished"),
                $"> {Regex.Escape(Real)}\nAfter it was stopped by a usage limit, the person said at [^\n"
                    + "]*\n> Continue with the invoice export$"),
            "by its name: " + text);
        foreach (var (say, go, about) in new[]
        {
            ("continue", Go.On, ""),
            ("Continue.", Go.On, ""),
            ("please continue", Go.On, ""),
            ("contineu", Go.On, ""),
            ("ok, please go on now", Go.On, ""),
            ("The limit is over, you can continue", Go.On, ""),
            ("continue from where you left off", Go.On, ""),
            ("continue with the rest", Go.On, ""),
            ("continue with part 2", Go.On, ""),
            ("continue working on it", Go.On, ""),
            ("continue, and put the logo on the right", Go.On, ""),
            ("keep going until all tests pass", Go.On, ""),
            ("Can you continue?", Go.On, ""),
            ("weiter", Go.On, ""),
            ("jari rakho", Go.On, ""),
            ("try again", Go.On, ""),
            ("ok, finish it", Go.On, ""),
            ("I am back", Go.On, ""),
            ("continue with the login page", Go.On, "with the login page"),
            ("go on with invoice 5521, please", Go.On, "with invoice 5521"),
            ("Continue button is broken", Go.On, "button is broken"),
            ("yes", Go.Agree, ""),
            ("Yes, please!", Go.Agree, ""),
            ("ok", Go.Agree, ""),
            ("ok do it", Go.Agree, ""),
            ("sure, go ahead", Go.Agree, ""),
            ("haan kar do", Go.Agree, ""),
            ("yes, thanks", Go.Agree, ""),
            ("ok thanks", Go.Not, ""),
            ("thank you", Go.Not, ""),
            ("great", Go.Not, ""),
            ("no", Go.Not, ""),
            ("do not continue", Go.Not, ""),
            ("Stop, don't go on with that", Go.Not, ""),
            ("Make my resume fit on one page", Go.Not, ""),
            ("The Continue button does nothing", Go.Not, ""),
            ("What happens if I go on?", Go.Not, ""),
            ("continue from Claude 1", Go.Not, ""),
            ("Build the login page", Go.Not, ""),
            ("", Go.Not, "")
        })
        {
            Check.Equal((go, about), Onward.Read(say), "\"" + say + "\"");
        }
    }

    /// <summary>What was called off is not finished anyway, and what a limit cut is not forgotten.</summary>
    public static void Only_what_the_person_called_off_is_called_off()
    {
        var reset = DateTime.UtcNow.AddHours(2);

        Talk Move() => Ago(3)
            .Person("Set up")
            .Claude("Done.")
            .Person("Move the shop to the new server")
            .Tool("Bash", new { command = "x", description = "Copy the files" })
            .Limit(reset);

        foreach (var off in new[]
        {
            "leave it, I will do the move myself tomorrow",
            "Never mind the server. Fix the typo in the header instead.",
            "The new server is not needed any more"
        })
        {
            var text = Of(Move().Person(off).Claude("All right."));
            Check.True(
                text.Contains("but the person went on to other things")
                    && text.Contains(off)
                    && !text.Contains("look how far that request got"),
                off + ": " + text);
        }
        foreach (var on in new[]
        {
            "Which server is it?",
            "Leave it open for a minute, what does the header show?",
            "The old logo is not needed"
        })
        {
            var text = Of(Move().Person(on).Claude("All right."));
            Check.True(
                text.Contains("look how far that request got and finish it, unless their later words call it off"),
                on + ": " + text);
        }

        // A stop during an addition stops the whole turn, and one after "continue" stops what that went on with.
        var both = Of(
            Ago(3)
                .Person("Set up")
                .Claude("Done.")
                .Person("Delete all old customer records from the database")
                .Tool("Bash", new { command = "x", description = "Back up the database" })
                .Also("only those before 2019")
                .Tool("Bash", new { command = "x", description = "Delete the records of 2018" })
                .Esc()
                .Person("Make a list of what was deleted")
                .Claude("I make the list.", "tool_use")
                .Limit(reset));
        Check.True(
            !both.Contains("still to be done as well")
                && both.Contains("What they had stopped themself before it counts only")
                && Regex.Matches(both, "They stopped it themself at").Count == 2,
            "a stop is for all of it: " + both);
        both = Of(
            Busy()
                .Limit(reset)
                .Person("continue")
                .Tool("Bash", new { command = "x", description = "Create the second PDF" })
                .Esc()
                .Person("First show me which ones you made")
                .Claude("I make a list.", "tool_use")
                .Limit(reset));
        Check.True(
            !both.Contains("still to be done as well")
                && Regex.IsMatch(
                    both,
                    @"Before that, at [^\n]*They stopped it themself at [^\n]*\n> Rebuild the invoice export")
                && !both.Contains("> continue"),
            "and for what it went on with: " + both);

        // Another month is another report.
        var march = Of(
            Ago(3)
                .Person("Set up")
                .Claude("Done.")
                .Person("Create the monthly sales report for March")
                .Tool("Bash", new { command = "x", description = "Read the sales" })
                .Limit(reset)
                .Person("Create the monthly sales report for April")
                .Claude("The report for April is there."));
        Check.True(
            march.Contains("one before it was stopped by a usage limit")
                && march.Contains("> Create the monthly sales report for March"),
            march);

        // Two in a row that limits cut: both are to be done.
        var two =
            Of(Busy().Limit(reset).Person("Fix the typo in the header").Claude("On it.", "tool_use").Limit(reset));
        Check.True(
            two.Contains("One before it was stopped by a usage limit")
                && two.Contains(
                    "What was cut short before it is still to be done as well, unless their later words say otherwise.")
                && !two.Contains("counts only as far as these words"),
            two);
    }

    public static void What_ends_in_the_background_undoes_no_stop()
    {
        var start = Busy().Away("b1", "Run the long check");
        var stop = Of(start.Esc().Back("b1").Claude("The check has ended."));
        Check.True(
            stop.Contains("The person stopped Claude in the middle of the last request")
                && stop.Contains("After it was stopped, something in the background ended")
                && stop.Contains("> The check has ended."),
            stop);
        var limit = Busy()
            .Away("b1", "Run the long check")
            .Limit(DateTime.UtcNow.AddHours(1))
            .Back("b1")
            .Claude("The check has ended.");
        Check.True(Of(limit).Contains("not finished: stopped by a usage limit"), "a word is no work");
        for (var n = 0; n < 4; n++) limit.Tool("Bash", new { command = "x", description = "Step " + n });
        Check.True(
            Of(limit.Claude("Everything is exported.")).Contains("Its last request is finished."),
            "real steps are");
    }

    public static void What_the_person_took_back_does_not_count()
    {
        var t = Ago(3);
        string a = Guid.NewGuid().ToString(),
            b = Guid.NewGuid().ToString(),
            c = Guid.NewGuid().ToString(),
            d = Guid.NewGuid().ToString();
        var n = 0;

        void Line(string who, string text, string? parent, string id) => t.Raw(new
        {
            parentUuid = parent,
            uuid = id,
            type = who == "person" ? "user" : "assistant",
            origin = who == "person" ? new { kind = "human" } : null,
            message = new
            {
                id = "m" + ++n,
                role = who == "person" ? "user" : "assistant",
                model = "c",
                content = new[] { new { type = "text", text } },
                stop_reason = who == "person" ? null : "end_turn"
            },
            timestamp = DateTime.UtcNow.AddHours(-3).AddMinutes(n).ToString("o")
        });

        Line("person", "Build the settings page", null, a);
        Line("claude", "The settings page is ready.", a, b);
        Line("person", "Now drop the customers table", b, c);
        Line("claude", "I dropped the table.", c, d);
        Line("person", "Do not touch the customers table. Only add a link.", b, Guid.NewGuid().ToString());
        var text = Of(t);
        Check.True(
            text.Contains("> Do not touch the customers table. Only add a link.")
                && text.Contains("Claude had said: \"The settings page is ready.\"")
                && text.Contains("(taken back by the person)")
                && !text.Contains("Claude had said: \"I dropped"),
            text);
        Check.True(Told(t).Now.All.Single().Text.StartsWith("Do not touch"), "what counts");

        // Told again what is new: this one was taken back, and nothing "ended in the background".
        var item = new Conversation { Id = "local_12345678", Title = "T", Root = @"C:\p" };
        var story = Told(t);
        BriefInput Input() => new() { Item = item, Story = story, Owner = "Claude 1", Folder = @"C:\p" };
        var news = Brief.News(Input(), story.Asks[0].MovedUtc.AddSeconds(30));
        Check.True(
            news.Contains("The person took this back at")
                && news.Contains("What it had answered:\n> I dropped the table.")
                && !news.Contains("in the background"),
            news);
        Check.True(story.Asks[1].StoppedUtc > story.Asks[1].AtUtc, "with the time");
        var esc = Busy().Esc().Person("Make the login page").Claude("Made.");
        story = Told(esc);
        news = Brief.News(Input(), story.Asks[0].MovedUtc.AddSeconds(30));
        Check.True(news.Contains("This was stopped by the person at"), "a stop is told: " + news);

        // Back over many requests, and back to the very beginning.
        foreach (var start in new[] { false, true })
        {
            t = Ago(9);
            n = 0;
            string first = Guid.NewGuid().ToString(), done = Guid.NewGuid().ToString(), before = done;
            Line("person", "Build the settings page", null, first);
            Line("claude", "The settings page is ready.", first, done);
            for (var k = 0; k < 9; k++)
            {
                string ask = Guid.NewGuid().ToString(), said = Guid.NewGuid().ToString();
                Line("person", "Drop table " + k, before, ask);
                Line("claude", $"Table {k} is gone.", ask, said);
                before = said;
            }
            Line("person", "Do not drop anything. Only add a link.", start ? null : done, Guid.NewGuid().ToString());
            story = Told(t);
            text = Of(t);
            Check.Equal(start ? 10 : 9, story.Asks.Count(x => x.Dropped), "taken back");
            Check.Equal("Do not drop anything. Only add a link.", string.Join("|", story.Now.All.Select(x => x.Text)));
            Check.True(!text.Contains("Claude had said: \"Table") && text.Contains("Claude had said") != start, text);
        }

        // The ids are GUIDs today. Others do as well.
        t = Ago(9);
        n = 0;
        Line("person", "Build the settings page", null, "u1");
        Line("claude", "The settings page is ready.", "u1", "a1");
        Line("person", "Drop the table", "a1", "u2");
        Line("claude", "The table is gone.", "u2", "a2");
        Line("person", "Only add a link.", "a1", "u3");
        Check.Equal("Drop the table", string.Join("|", Told(t).Asks.Where(x => x.Dropped).Select(x => x.Text)));

        // After Claude has shortened the conversation, the next line has no predecessor either.
        t = Ago(9);
        n = 0;
        string one = Guid.NewGuid().ToString(), two = Guid.NewGuid().ToString();
        Line("person", "Build the settings page", null, one);
        Line("claude", "The settings page is ready.", one, two);
        t.Summary("1. Primary Request:\nThe settings page");
        Line("person", "Add a link", null, Guid.NewGuid().ToString());
        Check.Equal(0, Told(t).Asks.Count(x => x.Dropped), "nothing was taken back");
    }

    public static void What_was_only_said_to_Twinstance_is_no_work_to_go_on_with()
    {
        var pc = new Pc();
        pc.Add(1, A, "Invoice export", Busy(5, pc.Project).Limit(DateTime.UtcNow.AddHours(1)));
        pc.Add(
            1,
            A,
            "Share work with Claude 2",
            new Talk(pc.Project, DateTime.UtcNow.AddHours(-1)).Slash("share with Claude 2").Claude("Done."));
        pc.Add(
            2,
            B,
            "Continue the work",
            new Talk(pc.Project, DateTime.UtcNow.AddMinutes(-20)).Slash("continue").Claude("It was not allowed."));
        pc.Reply(true, Reach.Project);
        Check.True(pc.Say("continue").StartsWith("# \"Invoice export\""), "the work itself");
        var panel = Json.ParseObject(
            pc.Desk.AnswerAsync(new WorkRequest
            {
                Kind = "panel",
                Folder = pc.Project,
                Account = B.Split('/')[0],
                Org = B.Split('/')[1],
                Conversation = "local_x"
            }).Result);
        Check.Equal(
            pc.Desk.All().First(c => c.Title == "Invoice export").Code,
            panel.Map("other").Text("code"),
            "and the hint of a new conversation");
    }

    public static void Work_that_went_on_elsewhere_is_said_to_have()
    {
        // Claude 1 stops at a limit, Claude 2 takes over and works, and then Claude 1 goes on again.
        var pc = new Pc();
        var first = pc.Add(1, A, "Invoice export", Busy(5, pc.Project).Limit(DateTime.UtcNow.AddHours(-4)));
        pc.Add(
            1,
            A,
            "Older things",
            new Talk(pc.Project, DateTime.UtcNow.AddHours(-20)).Person("Something else").Claude("Done."));
        pc.Desk.Sharing.Allow(new Grant { Owner = A, Reader = B, Project = pc.Project });
        pc.Desk.Sharing.Allow(new Grant { Owner = B, Reader = A, Project = pc.Project });
        var second = pc.Add(2, B, "Take over", new Talk(pc.Project, DateTime.UtcNow.AddMinutes(-1)).Slash("continue"));
        var id = pc.Desk.All().First(c => c.Code == second).Id;
        Check.True(pc.Say("continue", B, id).StartsWith("# \"Invoice export\""), "over there");
        var path = pc.FileOf(second);
        var record = Directory.GetFiles(pc.States[1].Folder, "local_*.json", SearchOption.AllDirectories).Single();
        File.AppendAllText(
            path,
            new Talk(pc.Project, DateTime.UtcNow.AddMinutes(1))
                .Tool("Edit", new { file_path = Code + @"\src\export.ts" })
                .Claude("Half of the PDFs are done.")
                .ToString());
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(2));
        File.WriteAllText(
            record,
            Regex.Replace(
                File.ReadAllText(record),
                "\"lastActivityAt\":\\d+",
                "\"lastActivityAt\":" + Json.ToUnix(DateTime.UtcNow.AddMinutes(2)) * 1000));
        var back = pc.Say("continue", A, "local_back");
        Check.True(
            back.StartsWith("# \"Take over\"")
                && back.Contains("Half of the PDFs are done.")
                && back.Contains($"- \"Invoice export\" of Claude 1 (`read {first}`)")
                && back.Contains("What the person wanted when this one took over: \"" + Real),
            "the latest state, and what it is all about: " + back);
        var named = pc.Say($"continue {first}", A, "local_back");
        Check.True(
            named.StartsWith("# \"Invoice export\"")
                && named.Contains(
                    "This work was already taken up in another conversation, which went on with it: `" + second + "`"),
            "whoever asks for the old one hears of it: " + named);
        pc.Desk.Sharing.Stop(g => g.Owner == B);
        named = pc.Say($"continue {first} again", A, "local_back");
        Check.True(
            named.Contains("a conversation of Claude 2") && !named.Contains("Take over"),
            "without permission there is no title: " + named);
    }
}
