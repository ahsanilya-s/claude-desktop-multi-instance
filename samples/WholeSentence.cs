using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Samples;

/// <summary>What a sentence about permission asks for.</summary>
public sealed class Wish
{
    public bool Share;
    public string What = "";
    public string Who = "";
    public override string ToString() => $"{(Share ? "share" : "stop")} {What} / {Who}";
}

/// <summary>
/// Understands a sentence about permission to its last word, or not at all. Looking for known words is not enough where
/// a mistake gives something away: "with everyone except Ben" holds the words "with everyone".
/// The note: notes/sentences-that-give-permission.md
/// </summary>
public sealed class WholeSentence
{
    private static readonly string[] Fillers = { "please", "now", "the", "my", "project", "account" };
    private readonly string[] projects, people;

    /// <summary>The names as people write them, such as "Claude 2". Two names must not have the same words.</summary>
    public WholeSentence(string[] projects, string[] people)
    {
        this.projects = projects;
        this.people = people;
    }

    /// <summary>The wish, or a question for the person. Never a guess.</summary>
    public (Wish? Wish, string Question) Read(string sentence)
    {
        if (sentence.Contains("?")) return (null, "Is that a question, or do you want it done?");
        var words = Words(sentence);

        // Every part takes its own words away. What is left at the end was not understood.
        bool Take(params string[] all)
        {
            if (all.Length == 0 || !words.Take(all.Length).SequenceEqual(all)) return false;
            words.RemoveRange(0, all.Length);
            return true;
        }

        // "Claude 2" before "Claude", or the 2 would be left over.
        string? One(IEnumerable<string> known) =>
            known.OrderByDescending(k => Words(k).Count).FirstOrDefault(k => Take(Words(k).ToArray()));

        var wish = new Wish { Share = Take("share") || Take("show") };
        if (!wish.Share && !Take("stop", "sharing") && !Take("stop", "showing"))
            return (null, "Do you want to share something, or to stop sharing it?");
        if (One(projects.Append("everything")) is not { } what) return (null, "Which project?");
        if (!Take("with") && !Take("to") || One(people.Append("everyone")) is not { } who) return (null, "With whom?");
        if (words.Count > 0) return (null, $"I did not understand \"{string.Join(" ", words)}\", so nothing was changed.");
        wish.What = what;
        wish.Who = who;
        return (wish, "");
    }

    private static List<string> Words(string text) => Regex.Matches(text.ToLowerInvariant(), @"[\w']+")
        .Cast<Match>()
        .Select(m => m.Value)
        .Where(w => !Fillers.Contains(w))
        .ToList();

    /// <summary>The way that looks safe and is not: it finds known words and does not see the others.</summary>
    public Wish? Guess(string sentence)
    {
        var text = sentence.ToLowerInvariant();
        int At(string name) => text.IndexOf(name, StringComparison.OrdinalIgnoreCase);
        var what = projects.Append("everything").FirstOrDefault(p => At(p) >= 0);
        var who = people.Append("everyone").OrderBy(p => (uint)At(p)).First();
        return what == null || At(who) < 0
            ? null
            : new Wish { Share = !text.Contains("stop"), What = what, Who = who };
    }

    public static void Check()
    {
        var reader = new WholeSentence(new[] { "Invoices", "Website" }, new[] { "Ada", "Ben", "Claude", "Claude 2" });
        void Means(string sentence, string? wish) => Program.Expect(
            reader.Read(sentence).Wish?.ToString() == wish,
            $"\"{sentence}\" to mean {wish ?? "nothing"}, not {reader.Read(sentence).Wish}");
        Means("Please share the invoices with Ada", "share Invoices / Ada");
        Means("Share the invoices with claude 2", "share Invoices / Claude 2");
        Means("Stop sharing my website with everyone.", "stop Website / everyone");
        Means("Share everything with everyone except Ben", null);
        Means("Share the invoices with Ada until Friday", null);
        Means("Do not share the invoices with Ada", null);
        Means("Share the invoices with Claude 21", null);
        Means("Share the invoices with", null);
        Means("Share the invoices with Ada?", null);

        // The other way gives Ben, and then Ada, what the person wanted to keep from them.
        Program.Expect(reader.Guess("Share everything with everyone except Ben") is { Share: true, Who: "everyone" }, "a wrong guess");
        Program.Expect(reader.Guess("Do not share the invoices with Ada") is { Share: true }, "another wrong guess");
    }
}
