using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Twinstance.Core;

internal enum Act
{
    Continue,
    List,
    Status,
    Read,
    Find,
    Share,
    Stop,
    Note,
    Notes,
    Forget,
    Add,
    Tasks,
    Take,
    Done,
    Drop,
    Help,
    Unclear
}

/// <summary>
/// What the words of a request ask for. Who may read what is only changed by a sentence that is understood to its
/// last word: "with Claude 2, but not the project" must not become "with Claude 2". Whatever is left over goes back
/// to Claude, which does understand free words and asks again in the exact ones.
/// </summary>
internal sealed class Meaning
{
    public Act Act;

    /// <summary>
    /// The words after the request's own: a title, what to look for, the text of a note, the result of a
    /// task.
    /// </summary>
    public string Rest = "";

    /// <summary>For sharing: what, and with whom, in the person's words. Empty if they did not say.</summary>
    public string What = "", Who = "";

    /// <summary>A task or a note. 0 if no number was said.</summary>
    public int Number;

    /// <summary>Only work of another account can be meant: "give me the work of Claude 1".</summary>
    public bool Others;

    /// <summary>The words speak of sharing or of permission. "Stop the server" does not.</summary>
    public bool Plain;

    /// <summary>The name stands where a thing could stand as well: "show work this project".</summary>
    public bool Direct;

    /// <summary>"Only Claude 2": who else may read it has to be told.</summary>
    public bool Only;

    /// <summary>
    /// The words may have said how much is meant, but not in a way that is understood. Then it is the
    /// project, as if they had not.
    /// </summary>
    public bool Wide;

    /// <summary>
    /// A reason that was left out of the reading. If it names an account, the reading does not count.
    /// </summary>
    public string Why = "";

    /// <summary>The whole request on one line, without the polite words around it.</summary>
    public string Text = "";

    /// <summary>The words mean the side that asks, and nothing else.</summary>
    public static bool IsMe(string words) => Fits(words, $"^{Me}$");

    /// <summary>"Stop it for me", "end me": whose sharing that is, nobody can tell.</summary>
    public static bool HasMe(string words) =>
        Fits(words, @"\b(?:me|us|myself|ourselves)\b|(?<!\b(?:of|by) )\bthis (?:account|claude|instance|side)\b(?!'s)");

    /// <summary>
    /// "Stop all tasks", "end this chat": without a word about sharing, only the shortest forms can mean it. With an
    /// account in them they can mean a little more.
    /// </summary>
    public static bool Short(string text, string what, bool named) =>
        Fits(what, @"^(?:|(?:it |this )?all|everything|anything|(?:in |for )?both(?: ways| directions| sides)?)$")
        || ((named || !Fits(text, @"^end\b")) && Fits(what, "^(?:it|this|that|here)$"))
        || (!Fits(text, @"^end\b") && Fits(what, "^(?:this |the )?(?:project|conversation)$"));

    /// <summary>What a request in a conversation file was about, where the names in it can not be looked up.</summary>
    public static Act Kind(string words) =>
        Kind1(words) is var kind && kind == Act.Unclear && Slips.Mended(words) is var right && right != words
            ? Kind1(right)
            : kind;

    private static Act Kind1(string words) =>
        Of(words).First() is var m
            && m.Who.Length > 0
            && !Fits(m.Who, @"\b(?:claude|accounts?|instances?|others?|everyone|everybody|anyone|anybody)\b|\d|@")
            && !Fits(words, @"^\W*(?:share|stop|revoke|unshare|allow)\b")
            ? Act.Unclear
            : m.Act;

    private const string Doing =
        "(?:make|build|add|fix|create|write|change|remove|delete|update|implement|start|continue|go on|carry "
            + "on|rename|move|test|run|check|look|show|use|set|put|try|do|let'?s|let us|(?:can|could|would) you)";

    /// <summary>
    /// Whether a request to Twinstance also asks for something else: "done 2, and now make the login page".
    /// </summary>
    public static bool Else(string words)
    {
        var text = Regex.Replace(
            Words.OneLine(words),
            @"[\s,.!]*(?:please|pls|thanks|thank you)?[\s.!]*$",
            "",
            RegexOptions.IgnoreCase | RegexOptions.RightToLeft);
        var kind = Kind(words);
        if (text.Length == 0) return false;

        // A note, a task and a result are free text. Only words such as "now make" begin something else there.
        if (kind is Act.Note or Act.Add or Act.Done or Act.Find)
        {
            return Fits(
                text,
                @"(?:[.;,!?]\s+(?:and |so |ok(?:ay)?,? |please )*|\band )"
                    + $@"(?:now|then|next|after that|afterwards)\b[\s,:]+(?:please |also |then |now )*{Doing}\b")
                || (kind == Act.Done && Fits(text, $@"[.;!?]\s+(?:please |also )*{Doing}\b"));
        }
        return Fits(
            text,
            $@"[.;!?]\s+\S|(?:,|\band\b|\bthen\b)\s+(?:and |then |now |next |also |please )*{Doing}\b|"
                + @"\b(?:and|then) now\b");
    }

    /// <summary>
    /// Whether free words only ask to share or to stop sharing. They have to say so plainly: "remove the old page"
    /// has the same form as "remove Claude 2", and a request that is taken for a word about sharing is missing in the
    /// brief.
    /// </summary>
    public static bool OnlyShares(string words)
    {
        if (words.Length > 200
            || HasLimit(words)
            || !Fits(
                words,
                @"\b(?:un)?shar(?:e|ing)\b|\b(?:access|permissions?)\b|\bclaude[\s-]*#?\d|"
                    + @"\b(?:other|another|first|second|third|my|every|all|the) (?:\w+ )?"
                    + @"(?:claudes?|accounts?|instances?)\b|\b(?:account|instance) #?\d|@")
            || Else(words))
        {
            return false;
        }
        var m = Of(words).First();
        return m.Act is Act.Share or Act.Stop
            && !Fits(
                m.What,
                @"\b(?:and|then) (?:also |then |please )*(?:share|stop|end|give|show|send|let|allow|hand|revoke)\b")
            && Regex.Split(m.Who, @",|&|\band\b", RegexOptions.IgnoreCase)
                .All(who => who.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length <= 4);
    }

    /// <summary>"Let Claude 2 know that we are done" gives nothing to read; "know what we did" does.</summary>
    private const string Know = @"know about|know(?= what\b(?! (?:to|is wrong|went wrong)\b)|"
        + @" (?:everything|all)\b(?! (?:is|are|was|were|has|have|works?|needs?)\b))";

    private const string Bare = "(?:read(?:ing)?(?:[ -]only)? |full )?(?:access|permission)",
        May = $"(?:(?:the|a|an|some) )?{Bare}",
        See = $"(?:read|see|view|access|open|use|{Know}|have|look at|look into|continue(?: "
            + "with)?|go on with|carry on with|work on|pick up|take over|finish|complete)",
        Reading = "(?:read|see|view|access|open|us|continu|finish)ing",
        Seeing = $"(?:have {May}(?: to(?: {See})?)?|{See})";

    private const string Me = "(?:me|us|myself|this (?:account|claude|instance|side))",
        Here = "this (?:conversation|chat|session|thread|convo)",
        Rights = "(?:sharing|access|permissions?|rights?)",
        Not = "(?:(?:i )?(?:do not|don'?t|never|no longer)(?: want to)?)";

    private const string Begin = @"(?!(?:with|for|from|of|to|and|but|or|any ?more|any longer|at all|again|now)\b)",
        What0 = $"(?<what>{Begin}.+?)",
        What1 = $@"(?<what>{Begin}(?:(?!\b(?:sharing|access|permissions?|rights?)\b).)+?)";

    /// <summary>"Show Claude 2 this project": first the name, then what, which has to begin like a thing.</summary>
    private const string Both =
        @"(?!(?:me|us|myself|ourselves|it|this|that|these|those|everything|what|all|both|each|any|every)"
            + @" (?:this|these|that|my|our|the|all|everything|it|what)\b)(?<who>.+?)"
            + @" (?<that>(?:(?:this|these|that|my|our|the|all|everything|it|what)\b|[""\u201C]|"
            + @"(?=\S*\d)[0-9a-z]{5,}(?= |$)).*?)";

    private const string More = "(?: any ?more| any longer| at all| again| now)*",
        Again = "(?: again| only| alone)*",
        For = "(?: for (?:me|us))?";

    private const string Quit = "(?:stop|end|quit)",
        Take = "(?:remove|revoke|withdraw|cancel|end|stop|take back|take "
            + "away|take|delete|undo|deny|disable|(?:turn|switch) off)",
        Drop = "(?:stop|end|revoke|unshare)";

    /// <summary>"The access I gave to Claude 2".</summary>
    private const string Gave =
        "(?: (?:that |which )?(?:i|we)(?:'ve| have| had)? (?:gave|given|granted|allowed|shared|made|set up|opened))";

    /// <summary>At the end of a wish to stop these words are a reason, and no condition.</summary>
    private const string Needless = @"[,;.:]*(?: -)? (?:because |since |as )?(?:(?:it|this|that|"
        + @"(?:the |its )?(?:access|permission|sharing|work))"
        + @"(?:(?:'s| is| are) (?:not|no longer)|(?: is|are)n't) (?:needed|necessary|required|used|in use)|"
        + @"(?:i|we|it|they) (?:do not|don'?t|does not|doesn'?t|no longer) needs? (?:it|this|that)|"
        + @"(?:it|this|that|the work)(?:'s| is) (?:done|finished|ready|over))(?: there| here)?"
        + @"(?: any ?more| any longer| now)?$|\s*[,;.:(-]\s*(?:not|no longer) needed(?: any ?more)?\)?$";

    /// <summary>
    /// "Except", "until", "for two hours": Twinstance knows no such limits, so a sentence with one is not
    /// understood.
    /// </summary>
    private static readonly Regex Limit = new(
        @"\b(?:except|excluding|excepting|but|without|unless|until|till|if|when|while|not|never|no|nothing|"
            + @"other than|apart from|besides|rather|instead|maybe|temporarily|once|"
            + @"only (?:for|if|until|when|the next)|(?:the )?next \w+|"
            + @"(?:for )?(?:an?|one|two|three|a few|\d+) (?:sec|min|hour|day|week|month)\w*|tomorrow|tonight)\b|n't\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static bool HasLimit(string words) => Limit.IsMatch(words);

    /// <summary>
    /// The words speak of giving or taking a permission. If they are not understood, they must not be taken
    /// for a title.
    /// </summary>
    public static bool Speaks(string words) => Fits(
        words,
        $@"\b(?:shar(?:e|es|ed|ing)|unshare|{Rights}|let|allow\w*|permit\w*|grant\w*|revoke\w*|authori[sz]e\w*|"
            + @"give|show|send|hand|stop)\b");

    /// <summary>
    /// A reason at the end changes nothing: "so it can continue". One that names an account can say with whom, and
    /// "since Monday" is a limit. For sharing it can say how much: "so it can read this conversation". Then no more
    /// than that is meant.
    /// </summary>
    private static IEnumerable<(string Line, string Why, List<string> Much)> WithoutReasons(string line)
    {
        // The last one goes first, as there can be several: "to continue the login page, because my limit is reached".
        var whys = "";
        var much = new List<string>();
        var open = true;
        for (var n = 0; n < 4; n++)
        {
            if (Find(
                line,
                @"^(?<all>.{6,}),? (?:so(?! far\b)(?: that)?|because|"
                    + @"since(?= (?:it|he|she|they|we|i|my|the|this|that|there|you)\b)|in order to|"
                    + @"(?<to>to)(?= (?:continue|go on|carry on|work|finish|help|take over|pick up|read|see)\b)) (?<why>.+)$") is not { Success: true } m)
            {
                yield break;
            }

            // "Share with Claude 2 to continue" has a reason. "Allow Claude 2 to read the docs" and "access
            // to read the docs" say how much.
            if (m.Groups["to"].Success
                && !Fits(
                    m.Groups["all"].Value,
                    $@"^(?:share|give|hand|pass|send|transfer|show|open|make|offer)\b(?!.*\b{Rights}$)"))
            {
                yield break;
            }

            // "Only" at its end narrows nothing that is not said before it. A code is no number of anything.
            var why = Regex.Replace(m.Groups["why"].Value, " only$", "", RegexOptions.IgnoreCase);
            if (HasLimit(why)
                || Fits(
                    why,
                    @"\b(?:only|just|claude|accounts?|instances?|everyone|everybody|anyone|anybody|others?)\b|"
                        + @"@|(?<![\w-])(?![0-9a-f]{5,}(?![\w-]))\S*\d"))
            {
                yield break;
            }
            var one = Fits(why, @"\b(?:conversations?|chats?|sessions?|threads?|convos?)\b");
            if (Find(
                why,
                $@"\b{See} (?<what>(?!(?:it|this|that|with|on|there|here|from|for|in|again)$).+?)"
                    + $@"(?: again| there)?{For}$") is { Success: true } what)
            {
                much.Insert(0, what.Groups["what"].Value);
            }
            else if (one)
            {
                much.Insert(0, "this conversation");
            }
            open &= !one;
            whys = why + " " + whys;
            line = m.Groups["all"].Value.TrimEnd(',', ' ');
            yield return (line, whys, open ? much.Concat(new[] { "" }).ToList() : much.ToList());
        }
    }

    /// <summary>
    /// The sentences that share, stop sharing, or ask for another account's work. Each has to fit from the
    /// first to the last word.
    /// </summary>
    private static readonly (Act Act, Regex Form)[] Forms = new (Act, string)[]
    {
        // Towards this account: that is asking for work, not giving it. "This conversation" is what is given,
        // unless it is said to get access itself.
        (
            Act.Continue,
            "(?:share|send|open|give|hand(?: over)?|pass(?: on)?|transfer|make) "
                + "(?<rest>(?:(?!\\b(?:with|access|permissions?|rights?)\\b).)+?)(?: "
                + $"available| visible| accessible| readable)?(?: over| on)? (?:with|to) {Me}(?: again)?"),
        (Act.Continue, $"share with {Me}(?<rest>)"),
        (
            Act.Continue,
            "(?:open|get|bring|fetch) (?<rest>(?:(?!\\b(?:with|to|for|access|permissions?|rights?)\\b).)+?) for "
                + "(?:me|us)(?: again)?"),
        (Act.Continue, $"(?:give|send|hand|pass|get|bring|fetch) {Me} (?<rest>(?!(?:to|for|with|{May})\\b).+?)(?: again)?"),
        (
            Act.Continue,
            $"(?:give|grant|let|allow|permit|enable) {Me}(?: to)? "
                + $"(?:{May} to (?:{See} )?|{Seeing} )(?<rest>(?!.*\\b(?:with|to) (?:(?:my|the|our) )?(?:\\S+ "
                + ")?(?:claude|account|instance)\\b(?!'s)).+?)(?: again)?"),
        (
            Act.Continue,
            $"(?:give|grant|let|allow|permit|enable) {Here}(?: to)? "
                + $"(?:{May} to (?:{See} )?|{Seeing} )(?<rest>(?!(?:with|by|in|from)\\b).+?)(?: again)?"),

        (Act.Share, $"share(?: now| again)*(?: {What0})?(?: now| again)*(?: with (?<who>.+?))?{Again}{For}"),
        (Act.Share, $"share(?: {What0})? to (?<who>.+?){Again}{For}"),
        (Act.Share, $"share with (?<who>.+?) (?:for|on|in|about) {What0}{Again}{For}"),
        (
            Act.Share,
            $"share(?: {What0})?,? so(?: that)? (?<who>.+?) (?:can|may|could|is able to) {See}(?: "
                + $"it| this| that)?(?: here| there)?{Again}{For}"),
        (
            Act.Share,
            $"(?:send|open|show|give|hand(?: over)?|pass(?: on)?|transfer) {What0}(?: over| on)? "
                + $"(?:with|to|for) (?<who>.+?){Again}{For}"),
        (Act.Share, $"(?:show|give|send|hand|pass|offer)(?: over)? {Both}{Again}{For}"),
        (Act.Share, $"(?:hand|pass|open|transfer)(?: over| on| up)? (?:to|for) (?<who>.+?){Again}{For}"),
        (
            Act.Share,
            $"(?:give|grant|allow|add|enable|set up) {May}(?: to (?:{See} )?{What0})? "
                + $"(?:to|for) (?<who>.+?){Again}{For}"),
        // "Add" is also how a task begins, so here the words have to name an account.
        (
            Act.Share,
            "(?:add|invite|connect|include|link) (?<who>(?:(?:the|my|our) )?(?:[\\w.-]+ "
                + ")?(?:claude|account|instance)(?![a-z]).*?|\\S+@\\S+)(?: "
                + $"(?:to|into|in|with|on) {What0})?{Again}{For}"),
        (Act.Share, $"(?:give|grant|allow) (?<who>.+?) {May}(?: (?:to|for|on)(?: {See})?(?: {What0})?)?{Again}{For}"),
        (Act.Share, $"(?:let|allow|permit|enable|authori[sz]e) (?<who>.+?)(?: to)? {Seeing}(?: {What0})?{Again}{For}"),
        (Act.Share, $"(?:allow|permit|authori[sz]e) (?<who>.+?){Again}{For}"),
        (Act.Share, $"make {What0} (?:available|visible|readable|accessible) (?:to|for) (?<who>.+?){Again}{For}"),
        (Act.Share, $"(?<who>.+?) (?:may|can|should|shall|is allowed to)(?: now| also)? {Seeing}(?: {What0})?{Again}{For}"),
        (
            Act.Share,
            $"i(?:'d like| would like| want| need) (?<who>.+?) to(?: be able to)? {Seeing}(?: "
                + $"{What0})?{Again}{For}"),

        // These four can also be said of other things: "stop the server".
        (Act.Stop, $"(?<any>{Drop})(?: (?:the |all |any )?{Rights})?(?: {What1})?{More}"),
        (Act.Stop, $"(?<any>{Drop})(?: (?:the |all |any )?{Rights})?(?: {What1})?{More} with (?<who>.+?){More}{For}"),
        (
            Act.Stop,
            $"(?<any>{Drop})(?: (?:the |all |any )?{Rights})?(?: {What1})? "
                + $"(?:for|from|of|to) (?<who>.+?){More}{For}"),
        (
            Act.Stop,
            $"(?<any>{Drop})(?: (?:the |all |any )?{Rights})? with (?<who>.+?) (?:for|in|on|about) {What1}{More}"
                + For),
        (Act.Stop, $"(?:cancel|withdraw|disable|undo|quit)(?: the)? sharing(?: {What1})?{More}"),
        (Act.Stop, $"(?:cancel|withdraw|disable|undo|quit)(?: the)? sharing(?: {What1})? with (?<who>.+?){More}{For}"),
        (Act.Stop, $"{Take} (?:the |all |any )?{Rights}{Gave}?(?: (?:to|of|for) {What0})?{More}"),
        (
            Act.Stop,
            $"{Take} (?:the |all |any )?{Rights}{Gave}?(?: (?:to|of|for) {What0})? "
                + $"(?:with|for|from|of|to) (?<who>.+?){More}{For}"),
        (Act.Stop, $"(?:take|get) (?:the |all |any )?{Rights}(?: to {What0})? (?:away|back) from (?<who>.+?){More}{For}"),
        (
            Act.Stop,
            $"{Take} (?:the |all |any )?{Rights}{Gave}? (?:for|of|from|by|to) (?<who>.+?) (?:to|for|in|on)(?: "
                + $"{See})? {What0}{More}{For}"),
        (
            Act.Stop,
            $"{Take} (?:the |all |any )?{Rights}{Gave} (?<who>.+?)(?: (?:to|for|in|on)(?: {See})? "
                + $"{What0})?{More}{For}"),
        (Act.Stop, $"(?:turn|switch) (?:the |all )?{Rights}(?: (?:with|for|of|to) (?<who>.+?))? off{More}{For}"),
        (Act.Stop, $"(?:turn|switch) (?:the |all )?{Rights} off (?:with|for|to) (?<who>.+?){More}{For}"),
        (Act.Stop, $"(?:turn|switch) (?<who>.+?)(?:'s?)? {Rights} off{More}{For}"),
        (Act.Stop, $"(?:make|keep|set) {What0} private(?: again)?(?: from (?<who>.+?))?{More}{For}"),
        (
            Act.Stop,
            $"(?:nobody|no ?one)(?: else)? (?:should|may|must|shall)(?: be (?:able|allowed) to)? {Seeing}(?: "
                + $"{What0})?{More}{For}"),
        (
            Act.Stop,
            $"{Take} (?<who>.+?)(?:'s?)? (?:read |full )?{Rights}(?: away| back)?(?: (?:to|for|in|on)(?: {See})? "
                + $"{What0})?(?: away| back)?{More}{For}"),
        (
            Act.Stop,
            "(?:remove|block|ban|disallow|exclude|lock out|kick out|unshare|revoke) (?<who>.+?)(?: "
                + $"(?:from|for) {What0})?{More}{For}"),
        (Act.Stop, $"(?:lock|kick|shut) (?<who>.+?) out(?: of {What0})?{More}{For}"),
        (Act.Stop, $"hide {What0} from (?<who>.+?){More}{For}"),
        (Act.Stop, $"{Not} (?:share|show|send|open|give)(?: {What0})?{More}"),
        (Act.Stop, $"{Not} (?:share|show|send|open|give)(?: {What0})?{More} (?:with|to|for) (?<who>.+?){More}{For}"),
        (Act.Stop, $"{Not} (?:give|grant|allow) (?<who>.+?) {May}(?: to(?: {See})?(?: {What0})?)?{More}{For}"),
        (Act.Stop, $"{Not} (?:show|give|send|hand|pass) {Both}{More}{For}"),
        (Act.Stop, $"{Not} (?:let|allow|permit) (?<who>.+?)(?: to)? {Seeing}(?: {What0})?{More}{For}"),
        (
            Act.Stop,
            $"i (?:do not|don'?t|never|no longer) want (?<who>.+?) to(?: be able to)? {Seeing}(?: "
                + $"{What0})?{More}{For}"),
        (
            Act.Stop,
            $"(?:(?:stop|prevent|block) (?<who>.+?) (?:from )?|keep (?<who>.+?) from ){Reading}(?: "
                + $"{What0})?{More}{For}"), // "keep Claude 2 reading this" is the opposite
        (Act.Stop, $"{Quit} (?:letting|allowing|permitting) (?<who>.+?)(?: to)? {Seeing}(?: {What0})?{More}{For}"),
        (Act.Stop, $"{Quit} (?:giving|granting|allowing) (?<who>.+?) {May}(?: to(?: {See})?(?: {What0})?)?{More}{For}"),
        (Act.Stop, $"{Quit} (?:showing|giving|sending|handing|passing) {Both}{More}{For}"),
        (Act.Stop, $"{Quit} (?:showing|giving|sending|handing|passing|opening) {What0} (?:to|with) (?<who>.+?){More}{For}"),
        // "Claude 2 can't read this" is left out: it can be a complaint.
        (
            Act.Stop,
            "(?<who>.+?) (?:(?:should|may|must|shall)(?: ?n'?t| not| no longer| never)|is(?: "
                + $"?n'?t| not| no longer) allowed to)(?: any ?more)? {Seeing}(?: {What0})?{More}{For}"),
    }
        .SelectMany(f => new[]
        {
            (f.Item1, f.Item2.Replace($"(?<who>.+?) {May}", $"(?<who>.+? a) {Bare}")),
            f
        }.Distinct()) // "give Client A access": first as a name, then as "a access"
        .Select(f => (
            f.Item1,
            new Regex(
                "^" + f.Item2 + "$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
                TimeSpan.FromSeconds(1))))
        .ToArray();

    /// <summary>
    /// What can follow "let me" when it is only polite. "Let me read" is not: that asks for something.
    /// </summary>
    private const string Wanting =
        @"(?= (?:share|unshare|stop|end|quit|revoke|give|grant|authori[sz]e|hand|pass|send|show|offer|open|"
            + @"transfer|remove|withdraw|cancel|disable|deny|undo|take|prevent|keep|exclude|ban|lock|kick|shut|"
            + @"block|hide|allow|let|permit|make|continue|resume|proceed|carry on|go on|pick up|take over|finish|"
            + @"note|add|list|find|search)\b)";

    private static readonly Regex Polite = new(
        @"^(?:(?:please|pls|kindly|ok(?:ay)?|now|hey|hi|hello|well|yes|just|only|and|also|then|"
            + @"go (?:ahead )?and|go(?: ahead)?(?=,? (?:share|unshare|stop|give|let|show|allow|revoke|remove|send|"
            + @"grant|hand|open|end|take)\b)|do(?= share\b)|(?<ask>can|could|would|will) you(?: please)?|"
            + $@"i(?: want| need| wish| would like|'d like)(?: you)? to|let'?s|(?:let|help) (?:me|us){Wanting}|"
            + $@"(?:allow|help) (?:me|us) to{Wanting})[,:]?\s+)+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>
    /// "My limit is reached, share this with Claude 2": before the wish it is only the reason for it, and no
    /// condition.
    /// </summary>
    private const string Reason = @"^\W*(?:(?:because|since|as|now that|so|ok|okay|well|oh|hey|hi|hello|please)[\s,]+)*"
        + @"(?:(?:my|the|this|our) (?:\w+ )?limits? (?:is|was|are|has been|got)"
        + @" (?:just |almost |nearly |about to be |soon )?(?:reached|hit|over|up|used up|exhausted|full|gone)|"
        + @"i(?:'ve| have| am|'m)? (?:just |almost |nearly )?(?:hit|reached|at|out of|reaching|hitting)"
        + @"(?: my| the| its)? (?:\w+ )?(?:limits?|usage|tokens))(?: (?:here|now|today|again|in this account))*"
        + @"[\s,.;:!-]+(?:(?:so|and|then|now) )*(?=\w)";

    private static bool Fits(string text, string form) =>
        Regex.IsMatch(text, form, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static Match Find(string text, string form) =>
        Regex.Match(text, form, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>"Let me see who can read this", "show me what is shared".</summary>
    private static bool Asks(string line) => Fits(
        line,
        @"^(?:let (?:me|us) (?:see|know|check)|(?:show|tell)(?: me| us)?|see|check|find out)"
            + @" (?:(?:who|whose|whether|if|which (?:accounts?|claudes?|one))"
            + @"\b.*\b(?:read|sees?|access|shar\w+|allowed|permi\w+|uses?|works?|working|active|open|here)\b|"
            + @"what(?:'s| is| has been)? shared\b|(?:the )?(?:sharing|permissions?)(?: status| list)?$)");

    /// <summary>
    /// What the words can mean, the likeliest first. The names and titles in them are not looked up here: a reading
    /// counts only if the account and the work it names exist. The last one always stands.
    /// </summary>
    public static IEnumerable<Meaning> Of(string words)
    {
        var text = words.Replace('\u2019', '\'').Replace('\u2018', '\'').Trim().TrimStart('/', '"', ' ');
        if (text.Length <= 400) text = Regex.Replace(text, Reason, "", RegexOptions.IgnoreCase);
        var polite = Polite.Match(text);
        text = text.Substring(polite.Length).Trim();
        if (text.Length == 0)
        {
            yield return new Meaning { Act = Act.Continue };
            yield break;
        }
        var line = Words.OneLine(text);

        // "can you share this?" is no question
        if (polite.Groups["ask"].Success) line = line.TrimEnd('?', ' ');
        if (line.Length <= 400)
        {
            line = Regex.Replace(
                line,
                @"(?:[\s,]+(?:please|pls|plz|thx|thanks(?: a lot| so much| very much)?|"
                    + @"thank you(?: so much| very much)?|now|right now|right away|at once|immediately|from now on|"
                    + @"as well|too))*[\s.!]*$",
                "",
                RegexOptions.IgnoreCase);
        }
        var plain =
            Fits(line, $@"\b(?:shar\w*|unshare|{Rights}|{Reading}|read|see|view|allow\w*|permit\w*|revoke|disallow)\b");
        if (line.Length > 0 && line.Length <= 200 && !line.EndsWith("?", StringComparison.Ordinal))
        {
            if (Numbered(line, Words.OneLine(text)) is { } counted)
            {
                yield return counted;
                yield break;
            }
            if (Asks(line))
            {
                yield return new Meaning { Act = Act.Status };
                yield break;
            }
            var only = Fits(words, @"\b(?:only|alone)\b");

            Meaning Is(Act act, Match m, string bare) => new()
            {
                Act = act,
                Only = only,
                Rest = m.Groups["rest"].Value.Trim(),
                What = (m.Groups["that"].Success ? m.Groups["that"] : m.Groups["what"]).Value.Trim(),
                Who = m.Groups["who"].Value.Trim(),
                Others = act == Act.Continue,
                Plain = plain || !m.Groups["any"].Success,
                Direct = m.Groups["that"].Success,
                Text = bare
            };

            foreach (var (act, form) in Forms)
            {
                if (form.Match(line) is { Success: true } m
                    && !(act == Act.Continue && Fits(m.Groups["rest"].Value, Things)))
                {
                    yield return Is(act, m, line);
                }
            }
            if (Find(line, Needless) is { Success: true, Index: > 3 } end)
            {
                foreach (var (act, form) in Forms)
                {
                    if (act == Act.Stop && form.Match(line.Substring(0, end.Index)) is { Success: true } m)
                        yield return Is(act, m, line.Substring(0, end.Index));
                }
            }
            foreach (var (left, why, much) in WithoutReasons(line))
            {
                foreach (var (act, form) in Forms)
                {
                    if (form.Match(left) is { Success: true } m
                        && !(act == Act.Continue && Fits(m.Groups["rest"].Value, Things)))
                    {
                        foreach (var what in act == Act.Share ? much : new List<string> { "" })
                        {
                            var one = Is(act, m, left);
                            one.Why = why;
                            one.Wide = what.Length == 0 && act == Act.Share && much.Count > 1;
                            if (what.Length > 0)
                            {
                                if (one.What.Length > 0
                                    && !Fits(one.What, "^(?:it|this|that|(?:this|my|the|our) work)$")
                                    && !string.Equals(one.What, what, StringComparison.OrdinalIgnoreCase))
                                {
                                    continue;
                                }
                                one.What = what;
                            }
                            yield return one;
                        }
                    }
                }
            }
        }
        yield return First(text, line);
    }

    private const string Things = @"^(?:(?:me|us) )?(?:the |a |an |my |all |all the |your )?"
        + @"(?<thing>tasks?|todos?|notes?|status|list|overview|help|conversations|work|accounts)(?: here)?$";

    private const string Task = @"(?: the)? ?(?:task|job|no\.?|number|#)*\s*#?";

    /// <summary>
    /// Requests that name a task or a note by its number, right after the verb or after the word "task".
    /// </summary>
    private static Meaning? Numbered(string line, string full)
    {
        Meaning? Is(Act act, string form) =>
            Find(line, form) is { Success: true } m && int.TryParse(m.Groups["n"].Value, out var n)
                ? new Meaning { Act = act, Number = n, Rest = m.Groups["rest"].Value.Trim() }
                : null;

        return Done(line, full)
            ?? Is(
                Act.Take,
                $@"^(?:(?:take|claim|pick)(?: on| over| up)?{Task}|(?:do|start|begin|work on)(?: the)? task #?)"
                    + @"(?<n>\d{1,6})$")
            ?? Is(Act.Drop, $@"^(?:drop|free|release|give back){Task}(?<n>\d{{1,6}})$")
            ?? Is(Act.Forget, @"^(?:forget|(?:remove|delete|drop)(?: the)? note)(?: the)?(?: note)? ?#?(?<n>\d{1,6})$");
    }

    /// <summary>
    /// "Done 2 RESULT", "mark 2 as done", "task 2 is finished", "done, 3 tests added for task 2". The mark cannot be
    /// taken back, so where the number is not plain, or there is a condition, no task is meant: the number stays 0.
    /// </summary>
    /// <param name="full">The same with its last words, such as "now", which can belong to the result.</param>
    private static Meaning? Done(string line, string full)
    {
        const string N = @"#?(?<n>\d{1,6})(?!\d)", Is = "(?:done|finished|completed?)";
        var none = new Meaning { Act = Act.Done };

        // to work on it, or to mark it?
        if (Fits(line, $@"^(?:complete|finish|resolve){Task}\d{{1,6}}$")) return none;
        var named =
            Regex.Matches(
                line,
                @"\b(?:tasks?|todos?) ?#?(?<n>\d{1,6})\b(?:(?:\s*,\s*|\s+and\s+|\s*[&+]\s*)+#?(?<n>\d{1,6})"
                    + @"\b(?!\s+(?!(?:and|are|is|were|as|now|too|both|done|finished|completed)\b)\p{L}))*",
                RegexOptions.IgnoreCase)
                .Cast<Match>()
                .ToList();
        var other = named.SelectMany(x => x.Groups["n"].Captures.Cast<Capture>())
            .Select(c => c.Value)
            .Distinct()
            .ToList();
        var m =
            new[]
            {
                $"^(?:done|finished|completed)(?: with)?{Task}{N}(?<tail>.*)$",
                $"^mark(?: the)? (?:task )?{N} (?:as |to )?{Is}\\b(?<tail>.*)$",
                $"^(?:tick off|check off|close)(?: the)? (?:task )?{N}(?<tail>$|\\s*[:,.;-].*$)",
                $"^task {N}(?: (?:is|was|has been))?(?: now)? (?:ready|{Is})\\b(?<tail>.*)$"
            }
                .Select(f => Find(line, f))
                .FirstOrDefault(x => x.Success);
        if (m == null)
        {
            // What stands after the word "task" is the number.
            if (!Fits(line, @"^(?:done|finished|completed)\b") || other.Count == 0) return null;
            return other.Count > 1
                || Fits(
                    line.Substring(0, named[0].Index),
                    @"\b(?:not|except|but|without|never|no|nothing|until|unless|if|when)\b|n't\b")
                ? none
                : new Meaning
                {
                    Act = Act.Done,
                    Number = int.Parse(other[0]),
                    Rest = Regex.Replace(full, @"^\w+[\s:,.;-]*", "")
                };
        }
        var n = m.Groups["n"].Value;
        var tail = m.Groups["tail"].Value;
        var told = Fits(tail, @"^\s*[:.;]|^\s+-\s"); // "done 2: RESULT" leaves no doubt
        if (tail.Length > 0 && !Fits(tail, @"^[\s:,.;-]")) return null;
        if (!told
            && (Fits(
                tail,
                @"^\s*(?:,|&|\+|-|and\b|or\b|to\b)\s*(?:and )?(?:task )?"
                    + @"#?\d{1,6}(?=\s*(?:$|[:;,.&+]|(?:and|are|is|as|done|finished|completed|both|too)\b))|"
                    + @"^\s+of\b|^[\s,]*(?:if|unless|until|till|when|once|except|almost|nearly|partly|half|not)\b")
                || (other.Any(o => o != n) && Regex.IsMatch(tail, @"^\s+\p{Ll}[\p{L}-]*s\b"))))
        {
            return none;
        }
        return new Meaning
        {
            Act = Act.Done,
            Number = int.Parse(n),
            Rest = tail.Trim().Length == 0
                ? ""
                : Regex.Replace(full.Substring(m.Groups["tail"].Index), @"^[\s:,.;-]+", "").Trim()
        };
    }

    /// <summary>What the first word says, for everything that is no plain sentence about sharing.</summary>
    private static Meaning First(string text, string line)
    {
        static Meaning Is(Act act, string rest = "") => new() { Act = act, Rest = rest.Trim() };
        var verb = Find(text, @"^([\p{L}][\p{L}'-]*)\s*[:,]?\s*");
        var word = verb.Groups[1].Value.ToLowerInvariant();
        var rest = verb.Success ? text.Substring(verb.Length).Trim() : text;
        string After(string form) => text.Substring(Find(text, form).Length).Trim();
        if (Find(line, @"^(?:show|give|get|list|tell)?\b\s*" + Things.TrimStart('^')) is { Success: true } t)
        {
            return Is(
                t.Groups["thing"].Value.ToLowerInvariant() switch
                {
                    "task" or "tasks" or "todo" or "todos" => Act.Tasks,
                    "note" or "notes" => Act.Notes,
                    "status" or "accounts" => Act.Status,
                    "help" => Act.Help,
                    _ => Act.List
                });
        }
        const string On = @"^(?:continue|resume|proceed|carry on|go on|go ahead|go|keep (?:going|on|working|at it)|"
            + @"pick (?:it |this |that )?up|pick|take (?:it |this |that )?(?:over|up)|switch|move|finish|complete)"
            + @"\b\s*[:,]?\s*";
        switch (word)
        {
            case "go" when !Fits(line, @"^go(?:$| (?:on|ahead|back|with|for|to|over|forward|through|into)\b)"):
                break; // "go aehad and give Claude 2 this"
            case "continue":
            case "resume":
            case "proceed":
            case "go":
            case "carry":
            case "pick":
            case "switch":
            case "move":
            case "finish":
            case "complete":
                if (!Fits(line, @"^\w+(?: \w+)? (?:the )?(?:tasks? #?\d|sharing\b)"))
                    return Is(Act.Continue, After(On));
                break;
            case "keep":
                if (line.Length == 4 || Fits(line, On))
                    return Is(Act.Continue, line.Length == 4 ? "" : After(On));
                if (Fits(line, "^keep in mind "))
                    return Is(Act.Note, After(@"^keep in mind(?: that)?\b\s*[:,]?\s*"));
                break;
            case "take":
                if (Fits(line, On)) return Is(Act.Continue, After(On));
                if (!Fits(line, $@"\b{Rights}\b")) return Is(Act.Take);
                break;
            case "claim": return Is(Act.Take);
            case "done":
            case "finished":
            case "completed":
                return Is(Act.Done);
            case "drop":
            case "free":
            case "release":
                return Is(Act.Drop);
            case "forget": return Is(Act.Forget);
            case "list": return Is(Act.List);
            case "status":
            case "who":
            case "whose":
                return Is(Act.Status);
            // "Show" and "open" can also give: with an account behind them that is not whose work it is, they
            // are no look at something.
            case "show":
                if (rest.Length == 0) return Is(Act.List);
                var show = Is(Act.Read, Regex.Replace(rest, @"^(?:me|us)\s+", "", RegexOptions.IgnoreCase));
                show.Direct = true;
                return show;
            case "open":
                var open = Is(Act.Read, rest);
                open.Direct = true;
                return open;
            case "read": return Is(Act.Read, rest);
            case "look":
                return Fits(rest, "^(?:for|up)\\b")
                    ? Is(Act.Find, Regex.Replace(rest, @"^\w+\s*", ""))
                    : Is(Act.Read, Regex.Replace(rest, @"^(?:at|into)\s+", "", RegexOptions.IgnoreCase));
            case "find":
            case "search":
                return Is(Act.Find, Regex.Replace(rest, @"^for\s+", "", RegexOptions.IgnoreCase));
            case "note":
            case "remember":
                return rest.Length == 0 || Fits(rest, @"^#?\d+$")
                    ? Is(Act.Notes)
                    : Is(Act.Note, Regex.Replace(rest, @"^that\s+", "", RegexOptions.IgnoreCase));
            case "notes": return Is(Act.Notes);
            case "task": return Fits(rest, @"^#?\d+\b") ? Is(Act.Tasks) : Is(Act.Add, rest);
            case "tasks":
            case "todo":
            case "todos":
                return Is(Act.Tasks);
            case "add":
            case "new":
                rest = Regex.Replace(
                    rest,
                    @"^(?:a |an |the )?(?:new )?(?:task|todo)s?\b\s*[:,]?\s*",
                    "",
                    RegexOptions.IgnoreCase);
                if (Find(rest, @"^(?:a |the )?(?:new )?note\b\s*[:,]?\s*(?:that\s+)?") is { Success: true } note)
                    return Is(Act.Note, rest.Substring(note.Length));
                return Fits(
                    rest,
                    @"^(?:(?:the|my|our) )?(?:other )?(?:claude|account|instance)"
                        + @"(?:$|[\s-]*#?\d| (?:to|for|with|in)\b)|^\S+@\S+|"
                        + $@"^{May} (?:for|to) .*(?:\b(?:claude|account|instance)\b|@)")
                    ? Is(Act.Unclear)
                    : Is(Act.Add, rest);
            case "help": return Is(Act.Help);
        }
        if (Fits(line, @"\b(?:shar(?:e|ed|ing)|read|see|access|permission|allowed)\b")
            && (line.EndsWith("?", StringComparison.Ordinal)
                || Fits(line, @"^(?:can|may|is|are|does|has|have|why|which|what|how|with)\b")))
        {
            return Is(Act.Status);
        }
        if (Fits(
            line,
            @"^(?:the |my |all )*(?:last |latest |newest |recent )?"
                + @"(?:work|project|conversation|chat|session|stuff) (?:of|from|by|in) |"
                + @"^what .+ (?:was|were|did|has|had|is)\b|^\S+(?: \S+){0,3}'s (?:last |latest |newest )?"
                + @"(?:work|project|conversation|chat|session|stuff)\b")
            && !Fits(
                line,
                @"\b(?:not|never|no longer)\b|n't\b|^(?:share|send|open|show|give|hand|pass|transfer|stop|end|"
                    + @"revoke|unshare|remove|cancel|block|hide)\b"))
        {
            return Is(Act.Continue, text);
        }
        return Is(Act.Unclear, text);
    }
}
