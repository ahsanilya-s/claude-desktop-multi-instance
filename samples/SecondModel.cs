using System;
using System.Collections.Generic;
using System.Linq;

namespace Samples;

/// <summary>
/// Tests a class against a second one that does the same in the plainest way. Random steps go to both; where the answers
/// differ, one of them is wrong. The shortest list of steps that shows it is found by leaving steps out.
/// Then the class gets faults on purpose, because a test that has never failed has not shown anything yet.
/// The note: notes/second-simple-model.md
/// </summary>
public static class SecondModel
{
    private const string Everyone = "everyone";

    // One name begins like the other, because real names do.
    private static readonly string[] People = { "Ada", "Ben", "Cem" }, Projects = { "plans", "plans/2026" };

    /// <summary>One step: a project is shared with somebody, or no longer.</summary>
    public sealed class Step
    {
        public bool Share;
        public string Project = "", Who = "";
        public override string ToString() => $"{(Share ? "share" : "stop")} {Project} with {Who}";
    }

    /// <summary>What is tested. It keeps the answer for everyone, and the people for whom it is the other way round.</summary>
    public class Shares
    {
        protected readonly HashSet<string> ForAll = new();
        protected readonly HashSet<(string Project, string Who)> Others = new();

        public virtual void Do(Step s)
        {
            if (s.Who == Everyone)
            {
                if (s.Share) ForAll.Add(s.Project); else ForAll.Remove(s.Project);
                Others.RemoveWhere(o => o.Project == s.Project);
            }
            else if (s.Share == ForAll.Contains(s.Project)) Others.Remove((s.Project, s.Who));
            else Others.Add((s.Project, s.Who));
        }

        public virtual bool May(string who, string project) =>
            ForAll.Contains(project) != Others.Contains((project, who));
    }

    /// <summary>The model: it writes down every step and reads all of them again for each answer. Slow, and plainly right.</summary>
    private static bool Model(IEnumerable<Step> steps, string who, string project)
    {
        var may = false;
        foreach (var s in steps)
            if (s.Project == project && (s.Who == who || s.Who == Everyone)) may = s.Share;
        return may;
    }

    private static bool Differs(Func<Shares> make, List<Step> steps)
    {
        var real = make();
        foreach (var s in steps) real.Do(s);
        return People.Any(w => Projects.Any(p => real.May(w, p) != Model(steps, w, p)));
    }

    /// <summary>The shortest steps found on which the two differ, or null. The same seed gives the same steps.</summary>
    public static List<Step>? Difference(Func<Shares> make, int seed, int rounds = 300, int length = 12)
    {
        var random = new Random(seed);
        for (var round = 0; round < rounds; round++)
        {
            var steps = new List<Step>();
            for (var n = 0; n < length; n++)
            {
                steps.Add(new Step
                {
                    Share = random.Next(2) == 0,
                    Project = Projects[random.Next(Projects.Length)],
                    Who = random.Next(3) == 0 ? Everyone : People[random.Next(People.Length)]
                });
            }
            if (!Differs(make, steps)) continue;
            for (var i = 0; i < steps.Count;)
            {
                var without = steps.Where((_, k) => k != i).ToList();
                if (Differs(make, without))
                {
                    steps = without;
                    i = 0;
                }
                else i++;
            }
            return steps;
        }
        return null;
    }

    private sealed class ForgetsToClear : Shares
    {
        public override void Do(Step s)
        {
            if (s.Who != Everyone) base.Do(s);
            else if (s.Share) ForAll.Add(s.Project);
            else ForAll.Remove(s.Project);
        }
    }

    private sealed class NoExceptions : Shares
    {
        public override bool May(string who, string project) => ForAll.Contains(project) || base.May(who, project);
    }

    /// <summary>A fault that this sample itself had once: "plans/2026" begins like "plans" and is another project.</summary>
    private sealed class LooksAtTheBeginning : Shares
    {
        public override void Do(Step s)
        {
            base.Do(s);
            if (s.Who == Everyone) Others.RemoveWhere(o => o.Project.StartsWith(s.Project, StringComparison.Ordinal));
        }
    }

    public static void Check()
    {
        var difference = Difference(() => new Shares(), 1);
        Program.Expect(difference == null, "no difference, not: " + string.Join("; ", difference ?? new List<Step>()));
        foreach (var make in new Func<Shares>[] { () => new ForgetsToClear(), () => new NoExceptions(), () => new LooksAtTheBeginning() })
        {
            var name = make().GetType().Name;
            var found = Difference(make, 1);
            Program.Expect(found is { Count: <= 3 }, $"the fault {name} to be found, with a short list of steps");
            Console.WriteLine($"     {name}: {string.Join("; ", found!)}");
        }
    }
}
