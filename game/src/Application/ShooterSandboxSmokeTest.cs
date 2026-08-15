using Godot;
using TriangleBrawl.Core.Model;
using TriangleBrawl.Core.Realtime;
using TriangleBrawl.Game.Shooter;

namespace TriangleBrawl.Game.Application;

public sealed partial class ShooterSandboxSmokeTest : Node
{
    public override async void _Ready()
    {
        try
        {
            VerifyTheorems();
            VerifyS6Data();
            VerifyS7RelicAndActiveContracts();
            var sandbox = GD.Load<PackedScene>("res://scenes/shooter_sandbox.tscn")!.Instantiate<ShooterSandbox>();
            AddChild(sandbox); await Frames(5);
            var vfx = sandbox.GetNode<CombatVfxLayer>("CombatVfxLayer");
            await VerifySettingsFallback();
            var stressSpec = new ProjectileSpec(CombatFaction.Player, StructureHitKind.Conserved, 4000, -2000, 0);
            for (var index = 0; index < 260; index++)
                vfx.Muzzle(new Vector2(100 + index % 20, 100), Vector2.Right, stressSpec);
            Ensure(vfx.ActiveEffectCount <= 192, "The VFX pool must remain inside its fixed budget.");
            var simulatedProjectiles = 160;
            vfx.ActiveProjectileCount = () => simulatedProjectiles;
            for(var frame=0;frame<11;frame++) vfx.UpdateLoadTier();
            Ensure(vfx.LoadTier != VfxLoadTier.Dense, "VFX load tier must use the 12-frame stability window.");
            vfx.UpdateLoadTier();
            Ensure(vfx.LoadTier == VfxLoadTier.Dense, "160 projectiles must select the dense VFX tier.");
            var projectilePool = sandbox.GetNode<ProjectilePool>("ProjectilePool");
            var allocated = 0;
            for (var index = 0; index < ProjectilePool.PrewarmCount + 4; index++)
            {
                if (projectilePool.Fire(new Vector2(80 + index % 12, 80), Vector2.Up, stressSpec) is not null) allocated++;
            }
            Ensure(allocated == ProjectilePool.PrewarmCount, "Projectile exhaustion must degrade without over-allocation.");
            projectilePool.ClearAll();
            vfx.ActiveProjectileCount = () => projectilePool.ActiveCount;
            Ensure(sandbox.Run.State.Available.SetEquals(["floor_1"]), "Only floor one may be selected initially.");

            sandbox.Run.SelectNode("floor_1"); await EnterCombat(sandbox); await VerifySpatialHit(sandbox);
            await ClearRoom(sandbox); sandbox.Run.SelectChoice("euclid_axiom");
            Ensure(sandbox.Run.State.Build[TheoremSchool.Euclid] == 1, "Floor one reward must persist.");

            sandbox.Run.SelectNode("floor_2"); await EnterCombat(sandbox);
            Ensure(sandbox.Director.Enemies.Count == 2, "Floor two must be a multi-enemy fight.");
            await VerifyTelegraphAnchoring(sandbox);
            await ClearRoom(sandbox); sandbox.Run.SelectChoice("noneuclid_core");

            Ensure(sandbox.Run.State.Available.SetEquals(["floor_3_combat", "floor_3_event"]), "Floor three must expose exactly two branches.");
            sandbox.Run.SelectNode("floor_3_event"); await Frames(2); sandbox.Run.SelectChoice("event_fractal");
            Ensure(sandbox.Run.State.PendingProjectileSpeedScale == .9f, "Event risk must persist to the next room.");

            sandbox.Run.SelectNode("floor_4"); await EnterCombat(sandbox);
            Ensure(sandbox.Director.Enemy!.Definition.Archetype == EnemyArchetype.Colossus, "Floor four must spawn the colossus.");
            Ensure(sandbox.Director.Enemy.Structure.State.StructuralShield == 18000, "Colossus must start shielded.");
            await ClearRoom(sandbox); sandbox.Run.SelectChoice("fractal_similarity");
            Ensure(sandbox.Run.State.TruthMarks == 1, "Elite victory must award one truth mark.");

            sandbox.Run.SelectNode("floor_5"); await Frames(2); sandbox.Run.SelectChoice("rest_shield");
            sandbox.Run.SelectNode("floor_6"); await EnterCombat(sandbox);
            Ensure(sandbox.Player.Structure.State.StructuralShield == 12000, "Rest shield must apply to the boss room.");
            await VerifyResolvedShieldHit(sandbox);
            var boss = sandbox.Director.Enemy!;
            boss.Structure.ApplyHit(new StructureHit(AngleId.A, StructureHitKind.Conserved, HitPrecision.Vertex, 70000, -35000, 0));
            await Frames(3);
            var supports = sandbox.GetChildren().OfType<EnemyController>().Where(e => e.Definition.Archetype == EnemyArchetype.Support).ToArray();
            Ensure(supports.Length == 2 && boss.Structure.IncomingEffectScale == .3f, "Boss split must create two supports and 70% mitigation.");
            Ensure(vfx.ActiveBossLinkCount == 2, "Boss split must create two readable support links.");
            Collapse(boss); await Frames(2);
            Ensure(!boss.Structure.State.IsCollapsed, "Boss must not bypass living support nodes.");
            foreach (var support in supports) Collapse(support); await Frames(3);
            Ensure(vfx.ActiveBossLinkCount == 2, "Collapsed support links must rewind before removal.");
            await Frames(14);
            Ensure(vfx.ActiveBossLinkCount == 0, "Rewound support links must be cleaned up.");
            Ensure(boss.Structure.IncomingEffectScale == 1.25f, "Destroying supports must expose the boss for three seconds.");
            Collapse(boss); await WaitUntil(() => sandbox.Run.State.Result == RunResult.Victory);
            Ensure(sandbox.Run.State.Result == RunResult.Victory, "The six-floor run must end in victory.");
            File.WriteAllText(ProjectSettings.GlobalizePath("res://../artifacts/s3_smoke_pass.txt"), "S3 six-floor tower smoke test: PASS");
            GD.Print("S3 six-floor tower smoke test: PASS"); GetTree().Quit(0);
        }
        catch (Exception ex) { GD.PushError($"S3 smoke test: FAIL\n{ex}"); GetTree().Quit(1); }
    }

    private async System.Threading.Tasks.Task EnterCombat(ShooterSandbox s) => await WaitUntil(() => s.Director.Phase == RoomPhase.Combat);
    private async System.Threading.Tasks.Task ClearRoom(ShooterSandbox s) { foreach(var e in s.Director.Enemies) Collapse(e); await WaitUntil(() => s.Director.Phase == RoomPhase.Complete); }
    private static void Collapse(EnemyController e) => e.Structure.ApplyHit(new StructureHit(AngleId.A,StructureHitKind.Overload,HitPrecision.Vertex,220000,0,0));
    private async System.Threading.Tasks.Task WaitUntil(Func<bool> condition) { for(var i=0;i<600 && !condition();i++) await Frames(1); Ensure(condition(),"Timed out waiting for game state."); }
    private async System.Threading.Tasks.Task Frames(int count) { for(var i=0;i<count;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame); }
    private static void Ensure(bool value,string message) { if(!value) throw new InvalidOperationException(message); }

    private static void VerifyTheorems()
    {
        var build=new TheoremBuild(); Ensure(build.GetRewards().Count==3,"Three theorem schools must be offered.");
        var deterministicA=build.GetRewards(92821,2,false).Select(card=>card.Id).ToArray();
        var deterministicB=build.GetRewards(92821,2,false).Select(card=>card.Id).ToArray();
        Ensure(deterministicA.SequenceEqual(deterministicB),"The same seed and floor must produce identical theorem rewards.");
        Ensure(build.ApplyCard("euclid_1") && build.ApplyCard("euclid_2"),"A school must upgrade by level.");
        Ensure(build.GetRewards().Any(c=>c.Id=="euclid_3"),"Rewards must retain the next legal school upgrade.");
        Ensure(build.ApplyCard("active_bisector") && build[ActiveSlot.Q]=="active_bisector","The first active theorem must auto-equip to Q.");
        build.TryUpgradeSchool(TheoremSchool.NonEuclid);
        Ensure(build.ApplyCard("active_riemann") && build[ActiveSlot.E]=="active_riemann","The second active theorem must auto-equip to E.");
        build.TryUpgradeSchool(TheoremSchool.Fractal);
        Ensure(build.ApplyCard("active_similarity"),"A third active theorem must be ownable before replacement.");
        Ensure(build.EquipActive(ActiveSlot.Q,"active_similarity") && build[ActiveSlot.E]=="active_riemann",
            "Replacing Q must preserve the equipped E theorem.");

        var reachability=new TheoremBuild();
        foreach(var school in new[]{TheoremSchool.Euclid,TheoremSchool.NonEuclid,TheoremSchool.Fractal})
            for(var level=0;level<TheoremBuild.MaxLevel;level++) Ensure(reachability.TryUpgradeSchool(school),"All schools must reach level three.");
        foreach(var card in TheoremBuild.Definitions.Values.Where(card=>card.Type!=TheoremCardType.SchoolUpgrade))
            Ensure(reachability.ApplyCard(card.Id),$"Theorem card {card.Id} must be reachable from a legal build.");
    }

    private static void VerifyS6Data()
    {
        var first = new RunState(92821);
        var second = new RunState(92821);
        Ensure(first.Graph.Nodes.Count >= 16, "S6 graph must provide the expanded short tower.");
        Ensure(first.Graph.Nodes.Keys.SequenceEqual(second.Graph.Nodes.Keys), "Same seed must generate the same node IDs.");
        Ensure(first.Graph.Nodes.Values.Any(node => node.Type == TowerNodeType.Shop) && first.Graph.Nodes.Values.Any(node => node.Type == TowerNodeType.Chest), "S6 graph must include shop and chest nodes.");
        Ensure(first.SpendProofCoins(1) == false, "A run cannot spend proof coins below zero.");
        first.GrantProofCoins(105);
        Ensure(first.SpendProofCoins(105) && first.ProofCoins == 0, "Proof coin spending must be bounded and deterministic.");
        var relic = RelicBuild.Definitions.Keys.First();
        Ensure(first.Relics.Add(relic) && !first.Relics.Add(relic), "Relics must be unique per run.");
        Ensure(RelicRewardGenerator.Get(first.Seed, 8, first.Relics).Count <= 3, "Chest rewards must be a deterministic maximum of three.");
    }

    private static void VerifyS7RelicAndActiveContracts()
    {
        var build = new RelicBuild();
        Ensure(build.Add("relic_fractal_prism") && build.Has("relic_fractal_prism"), "Fractal prism must be ownable.");
        Ensure(!build.Add("relic_fractal_prism"), "Relic ownership must remain unique.");
        var graph = RunGraph.Generate(7123);
        Ensure(graph.Nodes.Values.Any(node => node.Type == TowerNodeType.Shop) && graph.Nodes.Values.Any(node => node.Type == TowerNodeType.Chest), "S7 capture graph must retain shop and chest nodes.");
        var rewards = RelicRewardGenerator.Get(7123, 8, build);
        Ensure(rewards.Select(relic => relic.Id).Distinct().Count() == rewards.Count, "Relic reward choices must not duplicate IDs.");
    }

    private async System.Threading.Tasks.Task VerifySpatialHit(ShooterSandbox s)
    {
        var vertices=s.Player.GetChildren().OfType<StructureHitbox>().Where(h=>h.Vertex.HasValue).ToArray();
        Ensure(vertices.Length==3,"Player must retain three vertex hitboxes.");
        var pool=s.GetNode<ProjectilePool>("ProjectilePool");
        foreach(var v in vertices) Ensure(pool.FindNearestVertex(s.Player.Structure,v.GlobalPosition)==v.Vertex,"Spatial hit assignment must resolve nearest vertex.");
        await Frames(1);
    }

    private async System.Threading.Tasks.Task VerifyResolvedShieldHit(ShooterSandbox s)
    {
        var pool=s.GetNode<ProjectilePool>("ProjectilePool");
        var vertex=s.Player.GetChildren().OfType<StructureHitbox>().Single(h=>h.Vertex==AngleId.A);
        var shieldBefore=s.Player.Structure.State.StructuralShield;
        pool.Fire(vertex.GlobalPosition+Vector2.Right*60,Vector2.Left,
            new ProjectileSpec(CombatFaction.Enemy,StructureHitKind.Overload,4000,0,0,SchoolTag:TheoremSchool.NonEuclid));
        await WaitUntil(()=>pool.LastResolvedHit.HasValue);
        var resolved=pool.LastResolvedHit!.Value;
        Ensure(resolved.ShieldAbsorbed==4000 && resolved.DeltaA==0,"Shielded hits must display resolved absorption and zero angle change.");
        Ensure(s.Player.Structure.State.StructuralShield==shieldBefore-4000,"Resolved VFX must match the actual shield state.");
        var labels=s.GetNode<FloatingDeltaLayer>("FloatingDeltaLayer");
        labels.Report(resolved); labels.Report(resolved);
        Ensure(labels.ActiveLabelCount==1,"Same-sign hits on one vertex must reuse one floating label.");
    }

    private async System.Threading.Tasks.Task VerifyTelegraphAnchoring(ShooterSandbox s)
    {
        var layer=s.GetNode<TelegraphVfxLayer>("TelegraphVfxLayer");
        var unstable=s.Director.Enemies.Single(e=>e.Definition.Archetype==EnemyArchetype.Unstable);
        await WaitUntil(()=>layer.VisibleTelegraphs.Any(t=>t.SourceId==unstable.GetInstanceId()));
        var state=layer.VisibleTelegraphs.Single(t=>t.SourceId==unstable.GetInstanceId());
        Ensure(state.Origin.DistanceTo(unstable.GlobalPosition)<.01f,
            "Telegraph origin must remain anchored to its source enemy in world space.");
        Collapse(unstable);
        await Frames(2);
        Ensure(layer.VisibleTelegraphs.All(t=>t.SourceId!=unstable.GetInstanceId()),
            "A source collapsed during telegraph must remove its warning on the next frame.");
    }

    private static async System.Threading.Tasks.Task VerifySettingsFallback()
    {
        var path="user://s4_1_corrupt_test.cfg";
        using(var file=Godot.FileAccess.Open(path,Godot.FileAccess.ModeFlags.Write)) file.StoreString("[effects]\nreduced=12\ndensity=44\n");
        var settings=GameSettings.Load(path);
        Ensure(!settings.ReducedEffects && settings.EffectDensity==EffectDensityLevel.Medium,
            "Corrupt settings must safely return defaults.");
        settings.SetReducedEffects(true);
        settings.SetEffectDensity(EffectDensityLevel.High);
        var persisted=GameSettings.Load(path);
        Ensure(persisted.ReducedEffects && persisted.EffectDensity==EffectDensityLevel.High,
            "Effect preferences must persist across settings instances.");
        DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(path));
        await System.Threading.Tasks.Task.CompletedTask;
    }
}
