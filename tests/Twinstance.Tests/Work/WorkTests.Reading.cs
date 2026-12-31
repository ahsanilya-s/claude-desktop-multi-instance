using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Twinstance.Core;

namespace Twinstance.Tests;

// Reading the files Claude wrote.
public static partial class WorkTests
{
    public static void Json_is_read_in_place_and_exactly()
    {
        var text = "{\"a\":\"x\\\"y\\\\\",\"b\":[1,{\"c\":\"\\u00e9\\ud83d\\ude00\"},[]],\"long\":\""
            + new string('z', 5000)
            + "\",\"n\":-12.5,\"t\":true,\"e\":{}}";
        var data = Encoding.UTF8.GetBytes(text);
        var o = new JsonSlice(data, 0, data.Length);
        Check.Equal("x\"y\\", o["a"].Text());
        Check.Equal("é\U0001F600", o["b"].Items().ElementAt(1)["c"].Text());
        Check.Equal(3, o["b"].Items().Count());
        Check.Equal(-12.5, o["n"].Number!.Value);
        Check.True(o["t"].IsTrue && !o["none"].Exists && !o["e"]["x"].Exists, "fields");
        Check.Equal(10, o["long"].Text(10).Length);
        Check.Equal("é", o["b"].Items().ElementAt(1)["c"].Text(2), "no half character");
        for (var cut = 1; cut < data.Length; cut += 7)
        {
            var c = new JsonCursor(data, 0, cut);
            while (c.Next()) { }
            Check.True(!c.Complete, $"a line cut at {cut} is not taken for whole");
        }
    }

    public static void A_conversation_is_told_as_requests_answers_and_files()
    {
        var dir = Path.Combine(Runner.Root, "Shop");
        var file = Check.Write(Path.Combine(Runner.Root, "a.jsonl"), Shop(dir).ToString());
        var reader = new StoryReader(file);
        var s = reader.Read();
        Check.Equal(2, s.Asks.Count);
        Check.True(
            s.Asks[0].Finished
                && s.Asks[0].Answers.Count == 2
                && s.Asks[0].Answers[0].StartsWith("The checkout page is ready"),
            "first is finished, and a later step does not turn its answer into a remark");
        Check.True(!s.Asks[1].Finished && s.Asks[1].Working, "second is not");
        Check.Equal("Starting with the form.", s.Asks[1].Remarks.Single().Text);
        Check.Equal("Which payment provider?|JazzCash", s.Choices.Select(c => c.Question + "|" + c.Answer).Single());
        Check.Equal(2, s.Files.Count);
        Check.True(s.Asks[1].Steps.Last() is { Failed: true, Text: "Run the tests again" }, "the failed step");
        Check.Equal("Tests: 12 passed", s.Asks[0].Steps[0].Output);
        Check.Equal("main", s.Branch);
        File.AppendAllText(file, new Talk(dir, DateTime.UtcNow).Claude("The refund form works.").ToString());
        Check.True(reader.Read().Asks[1].Finished, "a file that grew is read on");
        Check.Equal(2, reader.Read().Asks.Count);
        File.AppendAllText(file, "{\"type\":\"user\",\"message\":{\"content\":\"half a li");
        Check.Equal(2, reader.Read().Asks.Count, "half a line waits");
        File.AppendAllText(file, "ne\"},\"origin\":{\"kind\":\"human\"},\"timestamp\":\"2026-12-30T10:00:00Z\"}\n");
        Check.Equal("half a line", reader.Read().Asks[2].Text);
        File.WriteAllText(file, new Talk(dir, DateTime.UtcNow).Person("Something else").ToString());
        Check.Equal("Something else", reader.Read().Asks.Single().Text, "a file that was written anew is read anew");
    }

    public static void Throwaway_files_are_no_part_of_the_work()
    {
        string Files(string folder, params string[] edited)
        {
            var t = new Talk(folder, DateTime.UtcNow).Person("Go");
            foreach (var f in edited) t.Tool("Write", new { file_path = f });
            return string.Join(
                "|",
                new StoryReader(
                    Check.Write(
                        Path.Combine(Runner.Root, Guid.NewGuid() + ".jsonl"),
                        t.Claude("Done.").ToString())).Read().Files.Keys);
        }

        Check.Equal(
            @"C:\p\a.ts",
            Files(@"C:\p", @"C:\p\a.ts", @"C:\Users\ann\AppData\Local\Temp\x.js", @"C:\Users\ann\.claude\plans\p.md"));
        Check.Equal(
            @"C:\Users\ann\notes.txt",
            Files(@"C:\Users\ann", @"C:\Users\ann\notes.txt", @"C:\Users\ann\AppData\Local\Temp\x.js"),
            "a folder that holds the temporary one");
        Check.Equal(
            @"C:\Users\ann\AppData\Local\Temp\shop\a.ts",
            Files(
                @"C:\Users\ann\AppData\Local\Temp\shop",
                @"C:\Users\ann\AppData\Local\Temp\shop\a.ts",
                @"C:\Users\ann\AppData\Local\Temp\other\b.ts"),
            "a project in the temporary folder");
    }

    public static void Files_are_named_once_and_briefly()
    {
        Check.Equal(
            @"src\{a.ts, b.ts}, readme.md, docs\x.md, /home/p/{q, r}",
            Brief.Folded(
                new List<string> { @"src\a.ts", "readme.md", @"src\b.ts", @"docs\x.md", "/home/p/q", "/home/p/r" },
                500));
        var many = Brief.Folded(Enumerable.Range(1, 400).Select(n => $@"src\part{n % 7}\file{n}.ts").ToList(), 300);
        Check.True(many.Length <= 300 && Regex.IsMatch(many, @" and \d+ more$"), many);
        var pc = new Pc();
        var code = pc.Add(1, A, "Shop checkout", Shop(pc.Project));
        pc.Reply(true);
        var brief = pc.Say("continue");
        Check.True(
            brief.Contains(@"Changed for the unfinished request (1, newest first): C:\code\Shop\src\refund.ts")
                && brief.Contains(@"Changed before that (1, newest first): C:\code\Shop\src\checkout.ts"),
            brief);
        Check.Equal(1, Regex.Matches(brief, "refund\\.ts").Count, "named once");
    }

    public static void Only_the_persons_own_words_count_as_requests()
    {
        var t = new Talk(@"C:\p", DateTime.UtcNow).Person("Real one").Claude("Done.");
        t.Raw(new
        {
            type = "user",
            isMeta = true,
            message = new { content = "meta" },
            timestamp = "2026-12-30T10:00:00Z"
        })
            .Raw(new
            {
                type = "user",
                isSidechain = true,
                message = new { content = "helper" },
                origin = new { kind = "human" },
                timestamp = "2026-12-30T10:00:00Z"
            });
        t.Raw(new
        {
            type = "user",
            message = new { content = "<task-notification>done</task-notification>" },
            timestamp = "2026-12-30T10:00:00Z"
        })
            .Raw(new
            {
                type = "user",
                message = new { content = "from another session" },
                origin = new { kind = "peer" },
                timestamp = "2026-12-30T10:00:00Z"
            });
        t.Raw(new
        {
            type = "user",
            message = new { content = "<command-name>/clear</command-name>" },
            origin = new { kind = "human" },
            timestamp = "2026-12-30T10:00:00Z"
        })
            .Raw(new
            {
                type = "user",
                message = new
                {
                    content = "<command-name>/deploy</command-name><command-args>to staging</command-args>"
                },
                origin = new { kind = "human" },
                timestamp = "2026-12-30T10:01:00Z"
            });
        t.Raw(new
        {
            type = "attachment",
            attachment = new { type = "queued_command", prompt = "also the footer", origin = new { kind = "human" } },
            timestamp = "2026-12-30T10:02:00Z"
        })
            .Raw(new { type = "unknown-kind", x = 1 })
            .Open("not json\n");
        var s = new StoryReader(Check.Write(Path.Combine(Runner.Root, "a.jsonl"), t.ToString())).Read();
        Check.Equal("Real one|/deploy to staging|also the footer", string.Join("|", s.Asks.Select(a => a.Text)));
        Check.True(s.Asks[2].Midway, "sent while Claude was working");
    }

    public static void A_limit_stops_the_work_until_it_goes_on()
    {
        var reset = DateTime.UtcNow.AddHours(2);
        var t = new Talk(@"C:\p", DateTime.UtcNow.AddMinutes(-30))
            .Person("Go")
            .Claude("Working.", "tool_use")
            .Limit(reset);
        var file = Check.Write(Path.Combine(Runner.Root, "a.jsonl"), t.ToString());
        var r = new StoryReader(file);
        var last = r.Read().Last!;
        Check.True(
            last.Stopped.Contains("limit")
                && !last.Finished
                && Math.Abs((last.ResetUtc!.Value - reset).TotalSeconds) < 2,
            "stopped, with the reset");
        File.AppendAllText(file, new Talk(@"C:\p", DateTime.UtcNow).Claude("Finished after all.").ToString());
        Check.True(r.Read().Last!.Finished, "went on");
    }

    public static void Very_long_files_are_read_from_both_ends()
    {
        var t = new Talk(@"C:\p", DateTime.UtcNow.AddDays(-2)).Person("The very first request").Claude("ok");
        for (var n = 0; n < 400; n++) t.Person("Middle " + n + new string('.', 200)).Claude("ok");
        t.Person("The last request").Claude("The last answer");
        var file = Check.Write(Path.Combine(Runner.Root, "a.jsonl"), t.ToString());
        var size = new FileInfo(file).Length;
        var s = new StoryReader(file).Read(size / 20); // the beginning is read too
        Check.True(s.Gap || s.Asks.Count == 402, "says that a part is missing");
        Check.Equal("The very first request", s.Asks[0].Text);
        Check.Equal("The last answer", s.Last!.Answers.Single());
    }

    public static void A_long_file_is_read_whole_if_the_request_is_in_its_middle()
    {
        var t = Ago(30)
            .Person("Write the first draft")
            .Claude("The draft is written.")
            .Person("Delete the draft and start again in Urdu");
        for (var n = 0; n < 900; n++)
            t.Tool("Bash", new { command = "x", description = "Step " + n + new string('.', 100) });
        var file = Check.Write(Path.Combine(Runner.Root, "long.jsonl"), t.ToString());
        var size = new FileInfo(file).Length;
        var s = new StoryReader(file).Read(size / 10);
        Check.True(
            !s.Gap && s.Now.All.Single().Text == "Delete the draft and start again in Urdu",
            "the request that counts is not lost: " + string.Join(" | ", s.Asks.Select(a => a.Text)));

        void More(int from, int to)
        {
            for (var n = from; n < to; n++) t.Person("Later " + n).Claude("ok");
            File.WriteAllText(file, t.ToString());
            s = new StoryReader(file).Read(size / 10);
        }

        More(0, 3);
        Check.True(
            !s.Gap
                && s.Now.Open.Single().Text == "Delete the draft and start again in Urdu"
                && s.Now.Last!.Text == "Later 2",
            "it still stands open after a few questions");
        More(3, 12);
        Check.True(
            s.Gap && s.Now.All.Single().Text == "Later 11",
            "a part is enough if it holds the last requests surely: "
                + string.Join(" | ", s.Now.All.Select(a => a.Text)));
    }

    public static void A_record_that_another_program_holds_is_read_the_next_time()
    {
        var pc = new Pc();
        pc.Add(1, A, "First", new Talk(pc.Project, DateTime.UtcNow.AddHours(-2)).Person("Build it").Claude("Built."));
        var record = pc.Desk.All().Single().Record;
        pc.Add(1, A, "Second", new Talk(pc.Project, DateTime.UtcNow.AddHours(-1)).Person("Test it").Claude("Tested."));
        var second = Directory.GetFiles(Path.GetDirectoryName(record)!.Replace(@"\\?\", ""), "*.json")
            .Single(f => !record.EndsWith(Path.GetFileName(f)));
        using (new FileStream(second, FileMode.Open, FileAccess.Read, FileShare.None))
            Check.Equal(1, pc.Desk.All().Count, "while it is held");
        Check.Equal(2, pc.Desk.All().Count, "and after that");
        File.WriteAllText(second, File.ReadAllText(second).Replace("Second", "Another name"));
        using (new FileStream(second, FileMode.Open, FileAccess.Read, FileShare.None))
            Check.True(pc.Desk.All().Any(c => c.Title == "Second"), "what was known before stays");
        Check.True(pc.Desk.All().Any(c => c.Title == "Another name"), "until it can be read");
    }

    public static void Worktrees_and_folders_inside_belong_to_the_project()
    {
        var env = AppEnv.Sandbox(Runner.Root);
        var p = new Projects(env);

        string D(params string[] parts)
        {
            var d = Path.Combine(new[] { Runner.Root }.Concat(parts).ToArray());
            Directory.CreateDirectory(d);
            return d;
        }

        var main = D("code", "Shop");
        D("code", "Shop", ".git", "worktrees", "fix");
        var tree = D("code", "Shop", ".claude", "worktrees", "fix");
        File.WriteAllText(Path.Combine(tree, ".git"), "gitdir: " + main.Replace('\\', '/') + "/.git/worktrees/fix\n");
        Check.Equal(main, p.Root(tree));
        Check.Equal(main, p.Root(D("code", "Shop", "src", "deep")));
        Check.True(p.Same(tree, main) && !p.Same(main, D("code", "Shop2")), "a longer name is another project");
        Check.True(
            p.Covers(main, tree) && !p.Covers(Path.Combine(main, "src"), main),
            "a permission reaches down, not up");
        Check.True(
            !p.Covers(Runner.Root, main) && !p.Same(env.Desktop, D("Desktop", "x")) && !p.Covers(@"C:\", @"C:\x"),
            "folders that hold everything are nobody's project");
    }

    public static void A_turn_can_end_without_a_word()
    {
        var s = Told(
            Ago(3)
                .Person("Clean up")
                .Claude("Removing the old files, that is all of them.", "tool_use")
                .Tool("Bash", new { command = "x", description = "Remove" })
                .Claude(""));
        Check.True(
            s.Last!.Finished
                && s.Last.Answers.Single().StartsWith("Removing the old files")
                && s.Last.Remarks.Count == 0,
            "the last remark is the answer");
        Check.True(
            !Told(
                Ago(3)
                    .Person("Clean up")
                    .Tool("Bash", new { command = "x", description = "Remove" })
                    .Claude("")).Last!.Finished,
            "nothing was said at all");
    }

    public static void The_same_words_again_are_a_new_request()
    {
        var pc = new Pc();
        pc.Desk.Sharing.Allow(new Grant { Owner = A, Reader = B, Project = pc.Project });
        var at = DateTime.UtcNow.AddHours(-5);

        Talk Start() => new Talk(pc.Project, at = at.AddMinutes(20))
            .Person("Build the page")
            .Tool("Bash", new { command = "x", description = "Build it" });

        // "Continue" was answered in words, asked again, and then the app was closed.
        var code = pc.Add(
            1,
            A,
            "Twice",
            Start()
                .Claude("The page is built.")
                .Person("continue")
                .Claude("With the footer next?")
                .Person("continue")
                .Tool("Bash", new { command = "x", description = "Build the footer" }));
        var text = pc.Say("continue " + code);
        Check.True(
            text.Contains("not finished: the work stops in the middle") && text.Contains("With the footer next?"),
            "the second one counts: " + text);

        // The same request to Twinstance, once while Claude was at work and once after it.
        code = pc.Add(
            1,
            A,
            "Notes",
            Start()
                .Also("/twinstance note Prices are in rupees")
                .Claude("The page is built.")
                .Slash("note Prices are in rupees")
                .Claude("Written down."));
        text = pc.Say("continue " + code);
        Check.True(
            text.Contains("Its last request is finished")
                && text.Contains("The page is built.")
                && !text.Contains("Written down."),
            "it does not belong to the work: " + text);

        // A line that is there twice is one request.
        code = pc.Add(
            1,
            A,
            "Line",
            Start().Claude("The page is built.").Person("Fix the footer").Person("Fix the footer").Claude("Fixed."));
        text = pc.Say("continue " + code);
        Check.True(
            text.Contains("Its last request is finished")
                && System.Text.RegularExpressions.Regex.Matches(text, "> Fix the footer").Count == 1,
            "written twice: " + text);
    }

    public static void Every_conversation_has_a_code_of_its_own()
    {
        var pc = new Pc();

        void Add(string id, string title, int hours, int last) => Check.Write(
            Path.Combine(pc.States[0].Folder, "claude-code-sessions", A.Replace('/', '\\'), $"local_{id}.json"),
            Js.Serialize(new
            {
                sessionId = "local_" + id,
                cliSessionId = Guid.NewGuid().ToString(),
                cwd = pc.Project,
                title,
                createdAt = Json.ToUnix(DateTime.UtcNow.AddHours(-hours)) * 1000,
                lastActivityAt = Json.ToUnix(DateTime.UtcNow.AddHours(-last)) * 1000
            }));

        Add("1a2b3c4d-1111-4111-8111-111111111111", "The old one", 50, 1);
        Add("1a2b3c4d-2222-4222-8222-222222222222", "The new one", 2, 2);
        Add("1a2b3fff-3333-4333-8333-333333333333", "The third one", 9, 8);
        Add("added111-4444-4444-8444-444444444444", "A word", 5, 5);
        string Of(string title) => pc.Desk.All().Single(c => c.Title == title).Code;
        Check.Equal("1a2b3", Of("The old one"), "keeps the short one");
        Check.Equal("1a2b3f", Of("The third one"));
        Check.Equal("1a2b3c", Of("The new one"));
        Check.Equal("added1", Of("A word"), "no word is a code");
        pc.Reply(false);
        foreach (var (words, title) in new[]
        {
            ("1a2b3", "The old one"),
            ("1a2b3c", "The new one"),
            ("1A2B3F", "The third one"),
            ("1a2b3c4d-1111-4111-8111-111111111111", "The old one"),
            ("local_1a2b3c4d-2222-4222-8222-222222222222", "The new one"),
            ("1a2b3fff", "The third one")
        })
        {
            pc.Question = null;
            pc.Say("continue " + words);
            Check.Equal(title, pc.Question?.Item!.Title ?? "", words);
        }
        pc.Question = null;
        var none = pc.Say("continue 99999");
        Check.True(
            pc.Question == null && none.StartsWith("No conversation with the code 99999"),
            "not simply another one: " + none);
    }
}
