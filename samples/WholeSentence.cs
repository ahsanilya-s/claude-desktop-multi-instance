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

    public WholeSentence(string[] projects, string[] people)
    {
        this.projects = projects;
        this.people = people;
    }

    /// <summary>The wish, or a question for the person. Never a guess.</summary>
    public (Wish? Wish, string Question) Read(string sentence)
    {
        var words = Regex.Matches(sentence.ToLowerInvariant(), @"[\w']+").Cast<Match>().Select(m => m.Value).ToList();
        words.RemoveAll(w => Fillers.Contains(w));

        // Every part takes its own words away. What is left at the end was not understood.
        bool Take(params string[] all)
        {
            if (!words.Take(all.Length).SequenceEqual(all)) return false;
            words.RemoveRange(0, all.Length);
            return true;
        }
        string? One(IEnumerable<string> known) => known.FirstOrDefault(k => Take(k));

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

    /// <summary>The way that looks safe and is not: it finds known words and does not see the others.</summary>
    public Wish? Guess(string sentence)
    {
        var text = sentence.ToLowerInvariant();
        var what = projects.Append("everything").FirstOrDefault(text.Contains);
        var who = people.Append("everyone").OrderBy(p => (uint)text.IndexOf(p, StringComparison.Ordinal)).First();
        return what == null || !text.Contains(who)
            ? null
            : new Wish { Share = !text.Contains("stop"), What = what, Who = who };
    }

    public static void Check()
    {
        var reader = new WholeSentence(new[] { "invoices", "website" }, new[] { "ada", "ben" });
        void Means(string sentence, string? wish) => Program.Expect(
            reader.Read(sentence).Wish?.ToString() == wish,
            $"\"{sentence}\" to mean {wish ?? "nothing"}, not {reader.Read(sentence).Wish}");
        Means("Please share the invoices with Ada", "share invoices / ada");
        Means("Stop sharing my website with everyone.", "stop website / everyone");
        Means("Share everything with everyone except Ben", null);
        Means("Share the invoices with Ada until Friday", null);
        Means("Do not share the invoices with Ada", null);
        Means("Share the invoices with", null);

        // The other way gives Ben, or everyone, what the person wanted to keep from them.
        Program.Expect(reader.Guess("Share everything with everyone except Ben") is { Share: true, Who: "everyone" }, "a wrong guess");
        Program.Expect(reader.Guess("Do not share the invoices with Ada") is { Share: true }, "another wrong guess");
    }
}
