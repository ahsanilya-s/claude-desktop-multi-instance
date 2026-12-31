using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Twinstance.Core;

namespace Twinstance.Tests;

/// <summary>Shared work between accounts, with made-up conversations in the layout Claude uses.</summary>
public static partial class WorkTests
{
    private static readonly JavaScriptSerializer Js = new() { MaxJsonLength = int.MaxValue };
    internal const string A = "aaaaaaaa-0000/org-aaaa", B = "bbbbbbbb-0000/org-bbbb", C = "cccccccc-0000/org-cccc";

    /// <summary>Writes a conversation file line by line, as Claude Code does.</summary>
    internal sealed class Talk
    {
        private readonly StringBuilder lines = new();
        private int id;
        public DateTime At;
        public string Folder;

        public Talk(string folder, DateTime start)
        {
            Folder = folder;
            At = start;
        }

        public Talk Raw(object line)
        {
            lines.Append(Js.Serialize(line)).Append('\n');
            return this;
        }

        private string Next(double minutes = 1)
        {
            At = At.AddMinutes(minutes);
            return At.ToString("yyyy-MM-ddTHH:mm:ss.fffZ");
        }

        public Talk Person(string text) => Raw(new
        {
            type = "user",
            message = new { role = "user", content = text },
            origin = new { kind = "human" },
            timestamp = Next(),
            cwd = Folder,
            gitBranch = "main"
        });

        public Talk Claude(string text, string stop = "end_turn") => Raw(new
        {
            type = "assistant",
            message = new
            {
                id = "msg_" + ++id,
                model = "claude-opus-5-6",
                content = new[] { new { type = "text", text } },
                stop_reason = stop,
                usage = new { input_tokens = 10, cache_read_input_tokens = 90000, output_tokens = 500 }
            },
            timestamp = Next(),
            cwd = Folder
        });

        public Talk Tool(string name, object input, string result = "ok", bool failed = false, object? more = null)
        {
            var use = "toolu_" + ++id;
            Raw(new
            {
                type = "assistant",
                message = new
                {
                    id = "msg_" + id,
                    model = "claude-opus-5-6",
                    content = new[] { new { type = "tool_use", id = use, name, input } },
                    stop_reason = "tool_use"
                },
                timestamp = Next(0.2)
            });
            return Raw(new
            {
                type = "user",
                message = new
                {
                    role = "user",
                    content = new[]
                    {
                        new { type = "tool_result", tool_use_id = use, content = result, is_error = failed }
                    }
                },
                toolUseResult = more ?? new { stdout = result },
                timestamp = Next(0.2)
            });
        }

        public Talk Limit(DateTime reset) => Raw(new
        {
            type = "assistant",
            message = new
            {
                id = "x",
                model = "<synthetic>",
                content = new[] { new { type = "text", text = "You have reached your limit" } }
            },
            isApiErrorMessage = true,
            error = "rate_limit",
            apiErrorParams = new { rate_limit_info = new { status = "rejected", resetsAt = Json.ToUnix(reset) } },
            timestamp = Next()
        });

        public Talk Summary(string text) =>
            Raw(new
            {
                type = "system",
                subtype = "compact_boundary",
                compactMetadata = new { preTokens = 180000, postTokens = 9000, cumulativeDroppedTokens = 171000 },
                timestamp = Next(0)
            })
                .Raw(new
                {
                    type = "user",
                    isCompactSummary = true,
                    message = new
                    {
                        role = "user",
                        content = "This session is being continued from a previous conversation.\n\nSummary:\n"
                            + text
                            + "\n\nIf you need specific details from before compaction, read the transcript."
                    },
                    timestamp = Next(0)
                });

        public Talk Open(string text)
        {
            lines.Append(text);
            return this;
        }

        public Talk Esc() => Raw(new
        {
            type = "user",
            message = new
            {
                role = "user",
                content = new[] { new { type = "text", text = "[Request interrupted by user]" } }
            },
            timestamp = Next()
        });

        /// <summary>A request to Twinstance as it is typed. Claude Code adds a line with the skill's text.</summary>
        public Talk Slash(string words) =>
            Person(
                "<command-message>twinstance</command-message>\n"
                    + "<command-name>/twinstance</command-name>\n"
                    + $"<command-args>{words}</command-args>")
                .Raw(new
                {
                    type = "user",
                    isMeta = true,
                    message = new { role = "user", content = "Request to Twinstance: " + words },
                    timestamp = Next(0)
                });

        /// <summary>Sent while Claude was still at work.</summary>
        public Talk Also(string text) => Raw(new
        {
            type = "attachment",
            attachment = new { type = "queued_command", prompt = text, origin = new { kind = "human" } },
            timestamp = Next()
        });

        /// <summary>Something that goes on in the background, and its end.</summary>
        public Talk Away(string job, string description) => Tool(
            "Bash",
            new { command = "x", description, run_in_background = true },
            "Command running in background with ID: " + job,
            false,
            new { stdout = "", backgroundTaskId = job });

        public Talk Back(string job, string status = "completed") => Raw(new
        {
            type = "user",
            message = new
            {
                role = "user",
                content = $"<task-notification>\n<task-id>{job}</task-id>\n"
                    + $"<status>{status}</status>\n"
                    + "<summary>x</summary>\n</task-notification>"
            },
            origin = new { kind = "task-notification" },
            timestamp = Next()
        });

        /// <summary>A message of another conversation.</summary>
        public Talk Peer(string text, string name = "Release") => Raw(new
        {
            type = "user",
            isMeta = true,
            turnOrigin = "peer",
            message = new { role = "user", content = "Another session sent: " + text },
            origin = new { kind = "peer", from = "x", name, body = text },
            timestamp = Next()
        });

        public override string ToString() => lines.ToString();
    }

    /// <summary>Two Claudes with an account each, and conversations in their folders.</summary>
    internal sealed class Pc
    {
        public readonly AppEnv Env = AppEnv.Sandbox(Runner.Root);
        public readonly List<InstanceState> States = new();
        public readonly WorkDesk Desk;
        public readonly string Project;
        private int count;

        public Pc(string first = A, string second = B, string third = "")
        {
            Project = Folder("Shop");
            Directory.CreateDirectory(Path.Combine(Project, ".git"));
            foreach (var (n, key, mail) in new[]
                {
                    (1, first, "ann@example.com"),
                    (2, second, "work@example.com"),
                    (3, third, "client@example.com")
                }.Where(x => x.Item2.Length > 0))
            {
                var i = new Instance
                {
                    Id = n == 1 ? "main" : "i" + n,
                    Number = n,
                    DataDir = n == 1 ? "" : Path.Combine(Env.ClaudeDataRoot, "twinstance-" + n),
                    CodeDir = n == 1 ? "" : Path.Combine(Env.Profile, ".claude-twinstance-" + n)
                };
                var dir = n == 1 ? Path.Combine(Env.ClaudeDataRoot, AppEnv.ClaudeFamily) : i.DataDir;
                Check.Write(Path.Combine(dir, "config.json"), "{}");
                States.Add(new InstanceState
                {
                    Instance = i,
                    Pid = 100 + n,
                    Folder = dir,
                    Account = new Account { Id = key.Split('/')[0], Org = key.Split('/')[1], SignedIn = true },
                    Email = mail
                });
            }
            Desk = new WorkDesk(Env, new InstanceStore(Env), new UsageReader(Env), () => States);
        }

        /// <summary>The same for the Claudes of a whole app, for its windows.</summary>
        public Pc(Hub hub)
        {
            Project = Folder("Shop");
            States = hub.States;
            Desk = hub.Work;
            foreach (var s in States)
            {
                s.Folder = s.Instance.IsMain
                    ? Path.Combine(Env.ClaudeDataRoot, AppEnv.ClaudeFamily)
                    : s.Instance.DataDir;
                Check.Write(Path.Combine(s.Folder, "config.json"), "{}");
            }
        }

        public string Folder(string name)
        {
            var dir = Path.Combine(Runner.Root, "work", name);
            Directory.CreateDirectory(dir);
            return dir;
        }

        /// <summary>Puts a conversation of an account into a Claude, and returns its code.</summary>
        public string Add(
            int claude,
            string owner,
            string title,
            Talk talk,
            bool archived = false,
            string? folder = null)
        {
            var id = $"{++count:x5}{Guid.NewGuid():N}".Substring(0, 24);
            var file = Guid.NewGuid().ToString();
            var s = States[claude - 1];
            var at = talk.At;
            Check.Write(
                Path.Combine(s.Folder, "claude-code-sessions", owner.Replace('/', '\\'), $"local_{id}.json"),
                Js.Serialize(new
                {
                    sessionId = "local_" + id,
                    cliSessionId = file,
                    cwd = folder ?? talk.Folder,
                    title,
                    createdAt = Json.ToUnix(at.AddHours(-1)) * 1000,
                    lastActivityAt = Json.ToUnix(at) * 1000,
                    isArchived = archived,
                    completedTurns = 2
                }));
            var path = Check.Write(
                Path.Combine(
                    s.Instance.CodeDir.Length > 0 ? s.Instance.CodeDir : Env.SharedCodeDir,
                    "projects",
                    "p",
                    file + ".jsonl"),
                talk.ToString());
            File.SetLastWriteTimeUtc(path, at);
            return id.Substring(0, 5);
        }

        public string FileOf(string code) => Desk.List.FileOf(Desk.All().First(c => c.Code == code))!;

        /// <summary>Asks as a conversation of an account would.</summary>
        public string Say(string words, string key = B, string from = "", string? folder = null, int patience = 5) =>
            Desk.AnswerAsync(new WorkRequest
            {
                Say = words,
                Folder = folder ?? Project,
                Account = key.Split('/')[0],
                Org = key.Contains("/") ? key.Split('/')[1] : "",
                Conversation = from.Length > 0 ? from : "local_new-" + key.Split('-')[0],
                Patience = patience
            })
                .GetAwaiter()
                .GetResult();

        public int Asked;
        public Consent? Question;

        public void Reply(bool yes, Reach? reach = null, string? reader = null, bool both = false) => Desk.Ask = q =>
        {
            Asked++;
            Question = q;
            if (reach != null) q.Reach = reach.Value;
            if (reader != null) q.Reader = reader;
            q.BothWays = both;
            return Task.FromResult(yes);
        };
    }

    /// <summary>
    /// Files Claude edits below the temporary folder do not count as project files, so these are named
    /// elsewhere.
    /// </summary>
    private const string Code = @"C:\code\Shop";

    private static Talk Shop(string folder, DateTime? start = null) =>
        new Talk(folder, start ?? DateTime.UtcNow.AddHours(-3))
            .Person("Build the checkout page for the shop. Prices are in rupees and tax is shown on its own line.")
            .Claude("I'll look at the code first.", "tool_use")
            .Tool("Bash", new { command = "npm test", description = "Run the tests" }, "Tests: 12 passed")
            .Tool("Edit", new { file_path = Code + @"\src\checkout.ts" })
            .Claude("The checkout page is ready.\n\nAll 12 tests pass.")
            .Tool(
                "AskUserQuestion",
                new { questions = new object[0] },
                "",
                false,
                new { answers = new Dictionary<string, object> { ["Which payment provider?"] = "JazzCash" } })
            .Claude("JazzCash it is.")
            .Person("Now add the refund form, with a reason field.")
            .Claude("Starting with the form.", "tool_use")
            .Tool("Edit", new { file_path = Code + @"\src\refund.ts" })
            .Tool("Bash", new { command = "npm test", description = "Run the tests again" }, "1 failed", true);

    /// <summary>The brief of a conversation in C:\p, as another account gets it.</summary>
    private static string Of(Talk t, bool open = false) => Brief.Make(new BriefInput
    {
        Item = new Conversation { Id = "local_12345678", Title = "T", Root = @"C:\p" },
        Story = Told(t),
        Owner = "Claude 1",
        Folder = @"C:\p",
        Open = open
    });

    private static Story Told(Talk t) =>
        new StoryReader(Check.Write(Path.Combine(Runner.Root, Guid.NewGuid() + ".jsonl"), t.ToString())).Read();

    private static Talk Ago(double hours) => new(@"C:\p", DateTime.UtcNow.AddHours(-hours));
}
