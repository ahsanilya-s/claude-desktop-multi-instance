using System;
using System.Collections.Generic;

namespace Twinstance.Core;

/// <summary>What a brief is made from.</summary>
internal sealed class BriefInput
{
    public Conversation Item = null!;
    public Story Story = null!;

    /// <summary>The name of the Claude that did the work, and the project folder of the one that reads.</summary>
    public string Owner = "", Folder = "";
    public bool SameAccount, SameProject = true;

    /// <summary>The Claude it was held in is open now, so it can still be at work.</summary>
    public bool Open;

    /// <summary>The reader cannot ask Twinstance for more, as in Cowork.</summary>
    public bool Alone;
    public List<Note> Notes = new();
    public List<Job> Jobs = new();

    /// <summary>Lines about other conversations in this project, and what this work itself went on from.</summary>
    public List<string> Others = new(), Before = new();

    /// <summary>A line on how it was chosen, if that is not plain.</summary>
    public string Note = "";
    public DateTime NowUtc = DateTime.UtcNow;
    public int Tokens = Brief.Usual;
}
