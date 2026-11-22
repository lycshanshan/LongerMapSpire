using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib.Patching;

namespace LongerMapSpire;

public static class ActExpansion
{
    private static readonly Action<RunState, IReadOnlyList<ActModel>> SetActs =
        PrivateAccess.DeclaredSetterDelegate<RunState, Action<RunState, IReadOnlyList<ActModel>>>(nameof(RunState.Acts));

    public static void Append(RunState run, int extraActs)
    {
        if (extraActs == 0)
            return;
        var acts = run.Acts.ToList();
        var rng = new Rng(run.Rng.Seed, "LongerMapSpire.acts");
        for (int index = 3; index < 3 + extraActs; index++)
        {
            var candidates = ModelDb.ActsByIndex[index % 3].Where(a => a.IsUnlocked(run.UnlockState)).ToList();
            acts.Add(rng.NextItem(candidates)!.ToMutable());
        }
        SetActs(run, acts);
    }
}
