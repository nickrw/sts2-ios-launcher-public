using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Nodes;

namespace STS2Mobile.GameHost;

internal static partial class PortraitProof
{
    /// <summary>
    /// Taps End Turn and waits for the next hand: End Turn comes back under the spot the tap left the emulated mouse on,
    /// and must come back without its explanation over it. A new press on the same spot still shows the explanation.
    /// </summary>
    private static async Task RunEndTurnTipAsync(SceneTree tree, NGame game, bool portrait)
    {
        ClearNextStepFile();
        if (portrait) await EnsurePortraitAsync(tree, game);
        else await EnsureLandscapeAsync(tree, game);
        object player = await StartProofRunAsync(tree, game, 0, false, false, false);
        await EnterEncounterAsync(Sts2, tree, player, "NIBBITS_NORMAL", 42UL);
        DismissFtues(tree, Sts2);
        await TrimHandToAsync(Sts2, player, ["STRIKE_IRONCLAD", "BASH", "DEFEND_IRONCLAD", "DEFEND_IRONCLAD"]);
        await SetPlayerEnergyAsync(Sts2, player, 0m);
        await WaitFramesAsync(tree, 60);

        var steps = new List<string>();
        string prefix = portrait ? "end-turn-tip-portrait" : "end-turn-tip";
        object state = Call(StaticProp(GameType("MegaCrit.Sts2.Core.Combat.CombatManager"), "Instance")!, "DebugOnlyGetState")!;
        int Round() => Convert.ToInt32(Prop(state, "RoundNumber"));
        IEnumerable<Control> Visible(string name) => Descendants(tree.Root).OfType<Control>()
            .Where(c => c.GetType().Name == name && !c.IsQueuedForDeletion() && c.IsVisibleInTree());
        Control endTurn = Visible("NEndTurnButton").Single();
        bool HasTip() => Visible("NHoverTipSet").Any(c => Field(c, "_owner") as Control == endTurn);

        int round = Round();
        Vector2 end = CentreOf(endTurn);
        await TapAsync(tree, end);
        for (int i = 0; i < 600 && (Round() <= round || HandHolders(tree).Count < 4 || Prop(endTurn, "IsEnabled") is not true); i++)
            await WaitFramesAsync(tree, 1);
        await WaitFramesAsync(tree, 40);
        int dealt = HandHolders(tree).Count;
        bool tip = HasTip();
        await TouchStepAsync(tree, prefix + "-next-hand", $"round={Round()} expected={round + 1} dealt={dealt} tip={tip}", steps);
        if (Round() != round + 1 || dealt < 4 || tip)
            throw new InvalidOperationException($"After End Turn: round={Round()} expected={round + 1} dealt={dealt} tip={tip}.");

        SendTouch(tree, end, true);
        await WaitFramesAsync(tree, 8);
        tip = HasTip();
        await TouchStepAsync(tree, prefix + "-press-again", $"tip={tip}", steps);
        SendTouch(tree, end + new Vector2(-300f, -220f), false);
        if (!tip) throw new InvalidOperationException("A new press on End Turn did not show its explanation.");
        GD.Print("End Turn tip results: " + string.Join(" | ", steps));
    }
}
