using Godot;
using TriangleBrawl.Core.Model;

namespace TriangleBrawl.Game.Application;

public sealed partial class BattleSessionSmokeTest : Node
{
    public override void _Ready()
    {
        try
        {
            VerifyInitialStateAndCardPlay();
            VerifyFocus();
            VerifyDriftEnemyTurn();
            VerifyOverloadDischargeAndShieldIntent();
            GD.Print("M2 battle session smoke test: PASS");
            GetTree().Quit(0);
        }
        catch (Exception exception)
        {
            GD.PushError($"M2 battle session smoke test: FAIL\n{exception}");
            GetTree().Quit(1);
        }
    }

    private static void VerifyInitialStateAndCardPlay()
    {
        var session = new BattleSession(seed: 11);
        var initial = session.Snapshot;
        Ensure(initial.Hand.Length == 5, "Initial hand must contain five cards.");
        Ensure(initial.Energy == 3, "Initial energy must be 3 PE.");
        Ensure(initial.FocusRemaining == 5, "Initial focus must be 5 degrees.");
        Ensure(initial.Rules.Phase == TurnPhase.PlayerAction, "Battle must start in player action phase.");

        var card = initial.Hand.First();
        var definition = session.GetCardDefinition(card);
        var selection = definition.Id switch
        {
            "non_euclidean_shield" => null,
            "topology_rebuild" => new TargetSelection(AngleId.A, AngleId.B),
            "directed_squeeze" => new TargetSelection(AngleId.A, AngleId.B),
            _ => new TargetSelection(AngleId.A),
        };
        var preview = session.PreviewCard(card, selection);
        Ensure(preview.IsValid, $"First card preview must be valid: {preview.Message}");
        Ensure(session.PlayCard(card, selection), "First card must be playable.");
        Ensure(session.Snapshot.Hand.Length == 4, "Played card must leave the hand.");
        Ensure(session.Snapshot.Energy == 3 - definition.Cost, "Played card must consume its PE cost.");
    }

    private static void VerifyFocus()
    {
        var session = new BattleSession(seed: 12);
        Ensure(session.UseFocus(AngleId.A, AngleId.B, 5), "Focus transfer must succeed.");
        var snapshot = session.Snapshot;
        Ensure(snapshot.Rules.Player.Angles == new TriangleAngles(55, 65, 60), "Focus must transfer angles conservatively.");
        Ensure(snapshot.FocusRemaining == 0, "Focus allowance must be consumed.");
    }

    private static void VerifyDriftEnemyTurn()
    {
        var session = new BattleSession(EnemyKind.DriftTriangle, 13);
        Ensure(session.EndTurn(), "Player must be able to end the turn.");
        var snapshot = session.Snapshot;
        Ensure(snapshot.TurnNumber == 2, "Enemy action must advance to turn two.");
        Ensure(snapshot.Rules.Phase == TurnPhase.PlayerAction, "Enemy action must return control to player.");
        Ensure(snapshot.Rules.Player.Angles == new TriangleAngles(66, 57, 57), "Drift enemy must execute its declared conserved attack.");
    }

    private static void VerifyOverloadDischargeAndShieldIntent()
    {
        var session = new BattleSession(EnemyKind.UnstableTriangle, 14);
        Ensure(session.EndTurn(), "Unstable enemy first turn must execute.");
        var overloaded = session.Snapshot;
        Ensure(overloaded.Rules.Player.Overload == 10, "Unstable enemy must apply 10 degrees of overload.");
        Ensure(overloaded.Rules.Player.Pressure.Contains(AngleId.A), "Overloaded angle must be pressure-locked.");

        Ensure(session.EndTurn(), "Ending the overloaded player turn must request discharge.");
        Ensure(session.Snapshot.Rules.PendingDecision is DischargeRequest, "Player discharge request must be visible.");
        Ensure(session.SubmitPlayerDischarge(new DischargeAllocation(0, 5, 5)), "Legal discharge must succeed.");
        var shielded = session.Snapshot;
        Ensure(shielded.TurnNumber == 3, "Second enemy intent must finish and advance the turn.");
        Ensure(shielded.Rules.Enemy.StructuralShield == 6, "Unstable enemy shield intent must target itself.");
    }

    private static void Ensure(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}

