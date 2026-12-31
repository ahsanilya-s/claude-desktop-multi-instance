using System;
using System.Collections.Generic;

namespace Twinstance.Core;

/// <summary>
/// What a conversation sends when the person asked for shared work. It is made from Claude's own variables
/// and the person's words.
/// </summary>
internal sealed class WorkRequest
{
    /// <summary>"say" for words, "panel" for the figures behind the panel in Claude.</summary>
    public string Kind = "say", Say = "", Folder = "", Conversation = "", File = "", Account = "", Org = "";

    /// <summary>How long the asking side can wait for the person, in seconds.</summary>
    public int Patience = 90;

    public string Write() => new System.Web.Script.Serialization.JavaScriptSerializer
    {
        MaxJsonLength = int.MaxValue
    }.Serialize(new Dictionary<string, object>
    {
        ["kind"] = Kind,
        ["say"] = Say,
        ["folder"] = Folder,
        ["conversation"] = Conversation,
        ["file"] = File,
        ["account"] = Account,
        ["org"] = Org,
        ["patience"] = Patience
    });

    public static WorkRequest? Read(string text) => Json.ParseObject(text) is { } m
        ? new WorkRequest
        {
            Kind = m.Text("kind", "say"),
            Say = m.Text("say"),
            Folder = m.Text("folder"),
            Conversation = m.Text("conversation"),
            File = m.Text("file"),
            Account = m.Text("account"),
            Org = m.Text("org"),
            Patience = (int)Math.Max(1, Math.Min(600, m.Number("patience") ?? 90)),
        }
        : null;
}
