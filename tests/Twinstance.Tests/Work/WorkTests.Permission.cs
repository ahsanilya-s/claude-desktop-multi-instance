using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Twinstance.Core;

namespace Twinstance.Tests;

// Who may read what, and that nothing opens by accident.
public static partial class WorkTests
{
    public static void Nothing_is_shared_until_the_person_allows_it()
    {
        var pc = new Pc();
        var code = pc.Add(1, A, "Secret plan for the shop", Shop(pc.Project));
        pc.Reply(false);
        var list = pc.Say("list");
        Check.True(
            list.Contains(code) && list.Contains("not shared") && !list.Contains("Secret"),
            "the title stays hidden: " + list);
        Check.True(!pc.Say("find refund").Contains("reason field"), "search");
        Check.Equal(0, pc.Asked, "looking does not ask");
        var no = pc.Say("continue");
        Check.True(no.Contains("did not allow") && !no.Contains("checkout"), no);
        Check.Equal(1, pc.Asked);
        Check.Equal(0, pc.Desk.Sharing.Grants.Count);
        Check.True(!pc.Say($"read {code} requests").Contains("rupees"), "reading by code asks too");
        Check.Equal(2, pc.Asked);
        pc.Desk.Ask = null;
        Check.True(!pc.Say("continue").Contains("rupees"), "no window, no permission");
        Check.True(!pc.Say("continue", "").Contains("rupees"), "an unknown account gets nothing");
    }

    public static void One_click_and_the_work_goes_on()
    {
        var pc = new Pc();
        var code = pc.Add(1, A, "Shop checkout", Shop(pc.Project));
        pc.Reply(true);
        var brief = pc.Say("continue");
        Check.True(
            pc.Question is { Owner: A, Reader: B, Offered: false } q && q.Project == pc.Project,
            "the question names both sides");
        foreach (var part in new[]
        {
            "Shop checkout", "Claude 1", "rupees", "JazzCash", "refund form, with a reason field", "not finished",
            "refund.ts", "Run the tests again"
        })
        {
            Check.True(brief.Contains(part), part + " is missing in:\n" + brief);
        }
        Check.True(pc.Say("list").Contains("Shop checkout") && pc.Asked == 1, "asked once");
        var turn = pc.Say($"read {code} turn 1");
        Check.True(turn.Contains("All 12 tests pass"), turn);
        Check.True(pc.Say("find \"reason field\"").Contains(code), "search finds it");
        var reads = pc.Desk.Sharing.Readings;
        Check.True(
            reads.Count(r => r.Reader == B && r.Owner == A) == 3 && reads.All(r => r.Tokens > 0),
            "every read is on the list");
        Check.True(
            pc.Say("continue", A, "local_other").Contains("rupees") && pc.Asked == 1,
            "the owner's own account needs no permission");
    }

    public static void Permission_covers_what_was_chosen_and_no_more()
    {
        var pc = new Pc();
        var other = pc.Folder("Diary");
        var start = DateTime.UtcNow;
        string one = pc.Add(1, A, "First", Shop(pc.Project, start.AddHours(-9))),
            two = pc.Add(1, A, "Second", Shop(pc.Project, start.AddHours(-6))),
            far = pc.Add(1, A, "Private diary", Shop(other, start.AddHours(-4)));
        Conversation Of(string code) => pc.Desk.All().First(c => c.Code == code);
        var s = pc.Desk.Sharing;
        bool May(string code) => s.May(B, Of(code));
        pc.Reply(true, Reach.Conversation);
        pc.Say($"continue {one}");
        Check.True(May(one) && !May(two) && !May(far), "one conversation");
        Check.True(!s.May(B, A, pc.Project), "that does not open notes and tasks");
        pc.Reply(true, Reach.Project);
        pc.Say($"continue {two}");
        Check.True(May(two) && !May(far), "one project");
        Check.True(
            !s.May(A, new Conversation { Owner = B, Root = pc.Project, Id = "x" }) && !s.May(C, Of(one)),
            "not the other way round, and nobody else");
        pc.Reply(true, Reach.Everything, null, true);
        pc.Say($"continue {far}");
        Check.True(May(far), "everything");
        Check.True(s.May(A, new Conversation { Owner = B, Root = other, Id = "x" }), "both ways when ticked");
        Check.True(
            pc.Say("stop everything", A).StartsWith("Stopped") && !May(one) && !May(two) && !May(far),
            "taken back");
        var file = Path.Combine(pc.Env.OwnDir, "work", "shared.json");
        foreach (var f in new[] { file, file + ".bak" })
        {
            Check.True(
                !Regex.IsMatch(File.ReadAllText(f), "\"reader\": \"" + B + "\",\\s*\"project\""),
                "no permission is left in " + f);
        }
        Check.True(new Sharing(pc.Env, pc.Desk.List.Projects).Grants.All(g => g.Owner == B), "also after a restart");
    }

    public static void Sharing_and_stopping_work_from_the_owners_side()
    {
        var pc = new Pc();
        var code = pc.Add(1, A, "Shop checkout", Shop(pc.Project));
        pc.Reply(true);
        var said = pc.Say("share with Claude 2", A);
        Check.True(
            said.Contains("Claude 2 may now read") && pc.Question is { Offered: true, Reader: B, Owner: A },
            said);
        Check.True(pc.Say("continue").Contains("rupees") && pc.Asked == 1, "the other side reads at once");
        Check.True(pc.Say("status", A).Contains("Claude 2 may read"), "status tells");
        Check.True(pc.Say("stop with Claude 2", A).StartsWith("Stopped"), "stop");
        pc.Reply(false);
        Check.True(!pc.Say("continue again").Contains("rupees"), "closed again");
        pc.Reply(false);
        Check.True(
            pc.Say("share everything", A).Contains("nothing was shared") && pc.Desk.Sharing.Grants.Count == 0,
            "sharing needs the click as well");
        Check.True(pc.Say("share", "").Contains("could not tell"), "unknown account");
    }

    public static void A_late_click_still_counts()
    {
        var pc = new Pc();
        pc.Add(1, A, "Shop checkout", Shop(pc.Project));
        var click = new TaskCompletionSource<bool>();
        var windows = 0;
        pc.Desk.Ask = _ =>
        {
            windows++;
            return click.Task;
        };
        Check.True(pc.Say("continue", patience: 1).Contains("have not answered"), "says that it waits");
        Check.True(
            pc.Say("continue", patience: 1).Contains("have not answered") && windows == 1,
            "one window, not two");
        Check.True(pc.Say("notes").Contains("No notes"), "other requests are not held up");
        click.SetResult(true);
        for (var n = 0; n < 50 && pc.Desk.Sharing.Grants.Count == 0; n++) Thread.Sleep(20);
        Check.True(pc.Say("continue").Contains("rupees") && windows == 1, "allowed after all");
    }

    public static void A_conversation_asks_one_question_at_a_time()
    {
        var pc = new Pc();
        pc.Add(1, A, "Login page", Shop(pc.Project));
        var me = pc.Desk.All().Single().Id;
        var shown = new List<(Consent Q, TaskCompletionSource<bool> Click)>();

        int Shown()
        {
            lock (shown) return shown.Count;
        }

        // the last moment: a click while the window closes
        pc.Desk.Ask = q =>
        {
            var click = new TaskCompletionSource<bool>();
            q.Gone.Token.Register(() => click.TrySetResult(true));
            lock (shown) shown.Add((q, click));
            return click.Task;
        };
        Check.True(pc.Say("share everything with Claude 2", A, me, patience: 0).Contains("have not answered"), "waits");
        SpinWait.SpinUntil(() => Shown() == 1, 3000);
        var second = Task.Run(() => pc.Say("share this conversation with Claude 2", A, me));
        SpinWait.SpinUntil(() => Shown() == 2, 3000);
        Check.True(
            shown[0].Q.Gone.IsCancellationRequested && !shown[1].Q.Gone.IsCancellationRequested,
            "the window of the first one closes");
        shown[1].Click.SetResult(true);
        Check.True(second.Result.Contains("may now read this conversation"), second.Result);
        Check.Equal(me, pc.Desk.Sharing.Grants.Single().Conversation, "only what was asked last");

        // Two conversations that ask the same share a window. It stays while one of them still waits for it.
        shown.Clear();
        pc.Desk.Sharing.Stop(_ => true);
        var one = Task.Run(() => pc.Say("continue", B, "local_one"));
        var two = Task.Run(() => pc.Say("continue", B, "local_two"));
        SpinWait.SpinUntil(() => Shown() == 1 && shown[0].Q.From.Count == 2, 3000);
        Check.Equal(1, Shown(), "one window for both");
        pc.Say("share with Claude 1", B, "local_one", patience: 0);
        Check.True(!shown[0].Q.Gone.IsCancellationRequested, "the other one still waits");
        shown[0].Click.SetResult(true);
        Check.True(two.Result.Contains("rupees"), two.Result);
    }

    public static void A_conversation_without_a_folder_never_opens_everything()
    {
        var pc = new Pc();
        var s = pc.Desk.Sharing;
        var loose = new Conversation { Id = "local_loose", Owner = A, Title = "Loose" };
        var other = new Conversation { Id = "local_other", Owner = A, Title = "Other", Root = pc.Project };
        foreach (var reach in new[] { Reach.Project, Reach.Conversation })
        {
            s.Stop(_ => true);
            pc.Desk.Allow(new Consent
            {
                Owner = A,
                Reader = B,
                Item = loose,
                Project = "",
                Reach = reach,
                BothWays = true
            });
            Check.True(
                s.May(B, loose) && !s.May(B, other) && !s.May(B, A, pc.Project),
                reach + ": this one and no other");
            Check.True(
                !s.May(A, new Conversation { Id = "local_b", Owner = B, Root = pc.Project }) && s.Grants.Count == 1,
                reach + ": nothing the other way round");
        }
        s.Stop(_ => true);
        pc.Desk.Allow(new Consent
        {
            Owner = A,
            Reader = B,
            Item = other,
            Project = pc.Project,
            Reach = Reach.Conversation,
            BothWays = true
        });
        Check.True(
            s.Grants.Single() is { Conversation: "local_other", Owner: A },
            "one conversation has no other way round");
        s.Stop(_ => true);
        pc.Desk.Allow(new Consent { Owner = A, Reader = B, Project = "", Reach = Reach.Project });
        Check.Equal(0, s.Grants.Count, "nothing to give");
        pc.Desk.Allow(new Consent { Owner = A, Reader = B, Item = loose, Project = "", Reach = Reach.Everything });
        Check.True(s.May(B, other), "everything only when that was chosen");
    }

    public static void An_everyday_name_is_not_taken_for_an_account()
    {
        var pc = new Pc(A, B, C);
        pc.States[1].Instance.Label = "Work";
        pc.States[2].Instance.Label = "Acme office";
        pc.Add(1, A, "Login page", Shop(pc.Project));
        var s = pc.Desk.Sharing;

        void Both()
        {
            s.Stop(_ => true);
            foreach (var reader in new[] { B, C })
                s.Allow(new Grant { Owner = A, Reader = reader, Project = pc.Project });
        }

        foreach (var (say, left) in new[]
        {
            ("stop sharing this work with Claude 3", B),
            ("stop with work", C),
            ("stop with the Acme office", B),
            ("stop with my work account", C),
            ("stop sharing this work with Claude 7", B + C),
            ("stop sharing this work", "")
        })
        {
            Both();
            pc.Say(say, A);
            Check.Equal(left, string.Concat(s.Grants.Select(g => g.Reader).OrderBy(x => x)), say);
        }
        pc.Reply(false);
        s.Stop(_ => true);
        foreach (var (say, reader, reach) in new[]
        {
            ("share this work", "", Reach.Project),
            ("share this work with Claude 3", C, Reach.Project),
            ("share all of this project with Claude 2", B, Reach.Project),
            ("share all with work", B, Reach.Project),
            ("share everything with Claude 2", B, Reach.Everything),
            ("share all projects with Claude 2", B, Reach.Everything),
            ("share everything in this project with Claude 2", B, Reach.Project)
        })
        {
            pc.Question = null;
            pc.Say(say, A);
            Check.True(pc.Question != null, say + " asks");
            Check.Equal(reader, pc.Question!.Reader, say);
            Check.Equal(reach, pc.Question.Reach, say);
        }
        pc.Question = null;
        Check.True(
            pc.Say("share with Claude 7", A).Contains("Claude 7 is not signed in") && pc.Question == null,
            "a Claude that is not there");
        pc.Say("continue the work on the login page");
        Check.Equal(A, pc.Question!.Owner, "the work is not Claude 2 - Work");
    }

    public static void The_window_decides_who_and_what()
    {
        var pc = new Pc(A, B, C);
        var first = pc.Add(1, A, "Login page", Shop(pc.Project, DateTime.UtcNow.AddHours(-5)));
        pc.Reply(false, null, C);
        Check.True(pc.Say("share", A).Contains("did not allow"), "no");
        pc.Reply(true, null, C);
        Check.True(
            pc.Say("share", A).Contains("Claude 3 may now read") && pc.Asked == 2,
            "after a no it asks again, and says who was chosen");
        Check.Equal(C, pc.Desk.Sharing.Grants.Single().Reader);
        Check.True(
            pc.Say("share with Claude 3", A).Contains("may already read") && pc.Asked == 2,
            "no window for what is allowed already");

        // Another conversation becomes the newest while the person decides.
        pc.Desk.Ask = q =>
        {
            pc.Add(1, A, "Something newer", Shop(pc.Project, DateTime.UtcNow));
            return Task.FromResult(true);
        };
        var got = pc.Say("continue");
        Check.True(got.StartsWith("# \"Login page\""), "what was allowed is what is read: " + got.Split('\n')[0]);

        // Two requests wait for one window: both hear what was chosen in it.
        var click = new TaskCompletionSource<bool>();
        var windows = 0;
        pc.Desk.Sharing.Stop(_ => true);
        pc.Desk.Ask = q =>
        {
            windows++;
            q.Reader = B;
            q.Reach = Reach.Everything;
            return click.Task;
        };
        var two = Enumerable.Range(0, 2).Select(n => Task.Run(() => pc.Say("share", A, "local_n" + n))).ToArray();
        Thread.Sleep(150);
        click.SetResult(true);
        foreach (var t in two) Check.True(t.Result.Contains("Claude 2 may now read all work"), t.Result);
        Check.Equal(1, windows);

        // Allowed for another account than the one that asks: it is told so, and not asked about again.
        pc.Desk.Sharing.Stop(_ => true);
        pc.Reply(true, null, C);
        var asked = pc.Asked;
        got = pc.Say($"continue {first}");
        Check.True(got.Contains("still not shared with this account") && pc.Asked == asked + 1, got);
    }

    public static void An_account_that_signed_out_is_hidden()
    {
        var pc = new Pc();
        pc.Add(1, A, "Private plan", Shop(pc.Project));
        var c = pc.Desk.All().Single();
        Check.True(pc.Desk.Shown(c) && pc.Desk.Shown(A, pc.Project), "signed in");
        pc.States[0].Account!.SignedIn = false;
        Check.True(
            !pc.Desk.SignedIn(A) && !pc.Desk.Shown(c) && !pc.Desk.Shown(A, pc.Project),
            "Claude's settings still name the account after a sign-out");
        Check.Equal("Claude 1", pc.Desk.Name(A), "it keeps its name");
        pc.Desk.Sharing.Allow(new Grant { Owner = A, Reader = B, Conversation = c.Id, Project = pc.Project });
        Check.True(
            pc.Desk.Shown(c) && !pc.Desk.Shown(A, pc.Project),
            "shared with an account that is here: the conversation, not the notes");
        pc.States[1].Account!.SignedIn = false;
        Check.True(!pc.Desk.Shown(c), "nobody is here");
    }

    public static void Taking_it_back_leaves_nothing_behind()
    {
        var pc = new Pc();
        var picture = Convert.ToBase64String(new byte[] { 137, 80, 78, 71 });
        var code = pc.Add(
            1,
            A,
            "Shop",
            new Talk(pc.Project, DateTime.UtcNow.AddHours(-2))
                .Raw(new
                {
                    type = "user",
                    origin = new { kind = "human" },
                    message = new
                    {
                        content = new object[]
                        {
                            new { type = "text", text = "Like this" },
                            new
                            {
                                type = "image",
                                source = new { type = "base64", media_type = "image/png", data = picture }
                            }
                        }
                    },
                    timestamp = DateTime.UtcNow.AddHours(-2).ToString("o")
                })
                .Claude("Done."));
        pc.Say("add Write the invoice", A);
        pc.Desk.Sharing.Allow(new Grant { Owner = A, Reader = B, Project = pc.Project });
        var got = pc.Say($"read {code} pictures");
        var file = Regex.Match(got, @"[A-Z]:\\[^\r\n]+\.png").Value;
        Check.True(File.Exists(file), "written out: " + got);
        Check.True(pc.Say("take 1").Contains("is yours"), "taken");
        pc.Desk.CleanUp(TimeSpan.FromDays(7));
        Check.True(File.Exists(file), "a new one stays for a week");
        Check.True(pc.Say("stop", A).StartsWith("Stopped"), "stop");
        Check.True(!File.Exists(file) && !Directory.Exists(Path.GetDirectoryName(file)), "the picture is gone");
        Check.True(pc.Say("tasks").Contains("No tasks"), "a task that it took is the owner's still");
        Check.True(pc.Say("drop 1", A).Contains("free again"), "who can free it");
        pc.Desk.Sharing.Allow(new Grant { Owner = A, Reader = B, Project = pc.Project });
        using (new FileStream(
            Path.Combine(pc.Env.OwnDir, "work", "shared.json"),
            FileMode.Open,
            FileAccess.Read,
            FileShare.None))
        {
            var said = pc.Say("stop", A);
            Check.True(said.Contains("could not save") && said.Contains("Tell the person"), said);
        }
        pc.Say("status", A);
        Check.True(
            pc.Desk.Sharing.Unsaved.Length == 0 && new Sharing(pc.Env, pc.Desk.List.Projects).Grants.Count == 0,
            "written as soon as it can be");
    }

    public static void An_unknown_account_sees_no_tasks()
    {
        Check.True(
            !new Pc().Desk.Sharing.May("", new Conversation()) && !new Pc().Desk.Sharing.May("", "", "C:\\p"),
            "an account that is not known has nothing of its own");
        var pc = new Pc();
        var code = pc.Add(1, A, "Shop", Shop(pc.Project));
        pc.Say("add Secret task", A);
        pc.Say("note Secret note", A);
        Check.True(
            !pc.Say("tasks", "").Contains("Secret")
                && !pc.Say("status", "").Contains("Secret")
                && !pc.Say("notes", "").Contains("Secret"),
            "requests");
        Check.Equal(0, pc.Desk.Sharing.JobsFor("", pc.Project).Count + pc.Desk.Sharing.NotesFor("", pc.Project).Count);
        Check.True(
            !pc.Desk.AnswerAsync(new WorkRequest { Kind = "panel", Folder = pc.Project }).Result.Contains("Secret"),
            "the panel");
        pc.Desk.Sharing.Allow(new Grant { Owner = A, Reader = A });
        pc.Desk.Sharing.Allow(new Grant { Owner = "", Reader = B });
        Check.Equal(0, pc.Desk.Sharing.Grants.Count, "no permission without two accounts");

        // Nor does it get to read anything: nobody could say whom the person would be allowing.
        pc.Reply(true);
        foreach (var say in new[]
        {
            "continue",
            $"continue {code}",
            $"read {code}",
            $"read {code} files",
            $"read {code} last",
            "read the shop",
            "find \"reason\"",
            "list"
        })
        {
            var said = pc.Say(say, "");
            Check.True(
                pc.Asked == 0
                    && !said.Contains("refund.ts")
                    && !said.Contains("reason field")
                    && !said.Contains("JazzCash it is")
                    && !said.Contains("\"Shop\""),
                $"{say}: {said}");
        }
    }

    public static void Readers_can_not_remove_what_is_not_theirs()
    {
        var pc = new Pc();
        pc.Add(1, A, "Shop", Shop(pc.Project));
        pc.Say("note Rupees only", A);
        pc.Say("add Write the invoice", A);
        pc.Desk.Sharing.Allow(new Grant { Owner = A, Reader = B, Project = pc.Project });
        Check.True(
            pc.Say("forget 1").Contains("belongs to Claude 1") && pc.Say("notes", A).Contains("Rupees only"),
            "the note stays");
        pc.Say("take 1");
        Check.True(pc.Say("done 1 by me", A).Contains("is taken by Claude 2"), "who has it says when it is done");
        pc.Say("done 1 It is in invoice.ts");
        Check.True(
            pc.Say("drop 1").Contains("is done") && pc.Say("tasks", A).Contains("It is in invoice.ts"),
            "a finished task keeps its result");
        Check.True(pc.Say("done 1 again", A).Contains("already done"), "once");
        Check.True(pc.Say("forget 1", A).Contains("removed"), "its owner can remove it");
    }

    public static void A_damaged_file_never_opens_more()
    {
        var pc = new Pc();
        var file = Path.Combine(pc.Env.OwnDir, "work", "shared.json");
        Check.Write(
            file,
            $"{{\"grants\":[{{\"owner\":\"{A}\",\"reader\":\"{B}\"}},{{\"owner\":\"{A}\",\"reader\":\"{B}"
                + $"\",\"project\":null,\"conversation\":\"\"}},{{\"reader\":\"{B}"
                + "\",\"project\":\"\",\"conversation\":\"\"}]}");
        Check.Equal(
            0,
            new Sharing(pc.Env, pc.Desk.List.Projects).Grants.Count,
            "a permission without its limits is no permission");
        File.WriteAllText(file, "{\"grants\":[{\"own");
        Check.Equal(0, new Sharing(pc.Env, pc.Desk.List.Projects).Grants.Count);
    }

    public static void A_list_that_is_held_by_another_program_is_not_lost()
    {
        var pc = new Pc();
        pc.Add(1, A, "Secret plan", Shop(pc.Project));
        pc.Say("note Prices are in rupees", A);
        pc.Desk.Sharing.Allow(new Grant { Owner = A, Reader = B, Project = pc.Project });
        var file = Path.Combine(pc.Env.OwnDir, "work", "shared.json");
        var desk = pc.Desk;
        using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            desk = new WorkDesk(pc.Env, new InstanceStore(pc.Env), new UsageReader(pc.Env), () => pc.States);
            Check.True(
                desk.Sharing.Unread.Length > 0 && desk.Sharing.Grants.Count == 0,
                "started while it was held: nothing counts as shared");
            Check.Throws<IOException>(() => desk.Sharing.AddNote(A, pc.Project, "x"), "and nothing is changed");
            var said = desk.AnswerAsync(new WorkRequest
            {
                Say = "share",
                Folder = pc.Project,
                Account = A.Split('/')[0],
                Org = A.Split('/')[1]
            }).Result;
            Check.True(
                said.Contains("cannot read its own list of permissions")
                    && said.Contains("Nothing was read, shared or changed"),
                said);
            Check.True(
                !desk.AnswerAsync(new WorkRequest
                {
                    Kind = "panel",
                    Folder = pc.Project,
                    Account = B.Split('/')[0],
                    Org = B.Split('/')[1]
                }).Result
                    .Contains("Secret"),
                "the panel shows no title");
        }
        Thread.Sleep(350);
        Check.True(
            desk.Sharing.Grants.Count == 1
                && desk.Sharing.Notes.Single().Text == "Prices are in rupees"
                && desk.Sharing.Unread.Length == 0,
            "read as soon as it can be");
        desk.Sharing.AddNote(A, pc.Project, "Second");
        Check.Equal(2, new Sharing(pc.Env, desk.List.Projects).Notes.Count, "and nothing was written over");
    }

    public static void A_damaged_list_is_kept_and_its_last_version_used()
    {
        var pc = new Pc();
        pc.Say("note One", A);
        pc.Desk.Sharing.Allow(new Grant { Owner = A, Reader = B, Project = pc.Project });
        pc.Say("note Two", A);
        var file = Path.Combine(pc.Env.OwnDir, "work", "shared.json");
        var whole = File.ReadAllText(file);
        Sharing Again() => new(pc.Env, pc.Desk.List.Projects);
        File.WriteAllText(file, whole.Substring(0, whole.Length / 2));
        Check.True(Again().Notes.Single().Text == "One" && File.Exists(file + ".damaged"), "the version before it");
        File.WriteAllText(file, whole);
        Check.True(Again() is { Notes.Count: 2, Grants.Count: 1 }, "as it was");

        // One letter less must not turn one project into all of them.
        foreach (var bad in new[]
        {
            Regex.Replace(whole, "(\"project\": \")[^\"]+(\",\\s*\"conversation\")", "$1$2"),
            Regex.Replace(whole, "\"project\": (\"[^\"]+\",\\s*\"conversation\")", "\"projecu\": $1"),
            whole.Replace(@"\\Shop", @"\\Shoq")
        })
        {
            Check.True(bad != whole, "changed");
            File.WriteAllText(file, bad);
            Check.Equal(0, Again().Grants.Count, "a permission that was changed is none");
        }
        File.WriteAllText(file, whole.Replace("\"One\"", "\"\\u00zz\""));
        Again(); // a broken sign must not stop the program
    }

    public static void Accounts_that_took_turns_in_one_window_are_told_apart()
    {
        var pc = new Pc();
        pc.Add(1, C, "Someone else's work", Shop(pc.Project));
        pc.Reply(false);
        var list = pc.Say("list", A);
        Check.True(
            !list.Contains("Someone else") && list.Contains("not shared"),
            "the same window is not the same account: " + list);
        pc.Say("continue", A);
        Check.True(pc.Question is { Owner: C, Reader: A }, "asks for the right owner");
        pc.Desk.Sharing.Allow(new Grant { Owner = C, Reader = A });
        pc.Desk.Sharing.Allow(new Grant { Owner = A, Reader = C });
        pc.Desk.Sharing.AddNote(C, pc.Project, "n");
        pc.Desk.Sharing.Forget("cccccccc-0000");
        Check.True(
            pc.Desk.Sharing.Grants.Count == 0 && pc.Desk.Sharing.Notes.Count == 0,
            "a removed account leaves nothing");
    }
}
