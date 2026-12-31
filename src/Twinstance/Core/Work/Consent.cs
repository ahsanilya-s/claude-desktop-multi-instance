using System.Collections.Generic;
using System.Threading;

namespace Twinstance.Core;

internal enum Reach { Conversation, Project, Everything }

/// <summary>A permission the person is asked for, in a window of Twinstance. Only a click there can give it.</summary>
internal sealed class Consent
{
    public string Owner = "", Project = "";
    public Conversation? Item;

    /// <summary>Who would read. Empty if the person still has to choose one of <see cref="Readers"/>.</summary>
    public string Reader = "";
    public List<string> Readers = new();

    /// <summary>The owner's side asked (share), not the reader's (continue).</summary>
    public bool Offered;
    public Reach Reach = Reach.Project;
    public bool BothWays;

    /// <summary>The person said "only": then they are told who else may read it.</summary>
    public bool Only;

    /// <summary>
    /// The conversations that wait for the answer. If each of them has asked something else meanwhile, the
    /// question is taken back. Also if the sharing it offers was stopped.
    /// </summary>
    public readonly HashSet<string> From = new();
    public readonly CancellationTokenSource Gone = new();
    public bool Stopped;

    /// <summary>
    /// What a click on Allow gives. A conversation without a folder has no project, and that must never turn
    /// into all projects.
    /// </summary>
    public Reach Given => Reach == Reach.Project && Project.Length == 0 ? Reach.Conversation : Reach;
    public string Key => $"{Owner}|{Reader}|{string.Join(",", Readers)}|{Project}|{Item?.Id}|{Offered}|{Reach}";
}
