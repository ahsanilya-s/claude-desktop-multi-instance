using System;
using System.IO;

namespace Twinstance.Tests;

/// <summary>
/// Made-up cases next to a simple model of what is right. A few of each run with all the other tests. They
/// find what no list
/// of examples has, so run many after a change to the brief, the permissions or the reading of sentences:
/// Twinstance.Tests.exe --random briefs|news|sharing|sentences SEED MANY [--long | --slips] [--only N]
/// A fault is printed with its number, such as #7/12. "--random briefs 7 1000 --only 12" shows that
/// conversation and its brief.
/// </summary>
public static class RandomTests
{
    public static void Made_up_conversations_are_told_right() =>
        None(RandomBriefs.Run(1, 15, false) + RandomBriefs.Run(2, 10, true));

    public static void A_second_look_tells_all_that_is_new() =>
        None(RandomNews.Run(1, 20, false) + RandomNews.Run(2, 10, true));

    public static void Sharing_by_three_accounts_stays_right() => None(RandomSharing.Run(1, 2, 25));

    public static void Known_sentences_do_what_they_say() =>
        None(RandomSentences.Run(1, 25, false) + RandomSentences.Run(2, 15, true));

    private static void None(int wrong) => Check.Equal(0, wrong, "wrong ones, listed above");

    /// <param name="longer">Very long texts, or for sentences typing mistakes.</param>
    /// <param name="only">Only this one of the made-up conversations, and all of it is shown.</param>
    internal static int Many(string which, int seed, int many, bool longer, int only)
    {
        Directory.CreateDirectory(
            Runner.Root = Path.Combine(Path.GetTempPath(), "TwinstanceTests", Guid.NewGuid().ToString("N")));
        var root = Runner.Root;
        var wrong = which switch
        {
            "briefs" => RandomBriefs.Run(seed, many, longer, only),
            "news" => RandomNews.Run(seed, many, longer),
            "sharing" => RandomSharing.Run(seed, many, 25),
            "sentences" => RandomSentences.Run(seed, many, longer),
            _ => throw new ArgumentException("Use briefs, news, sharing or sentences.")
        };
        try { Directory.Delete(root, true); } catch (IOException) { }
        return wrong == 0 ? 0 : 1;
    }
}
