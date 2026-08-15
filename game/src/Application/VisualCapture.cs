using Godot;
using TriangleBrawl.Core.Model;
using TriangleBrawl.Core.Realtime;
using TriangleBrawl.Game.Shooter;

namespace TriangleBrawl.Game.Application;

public sealed partial class VisualCapture : Node
{
    public override async void _Ready()
    {
        try
        {
            var mode=OS.GetEnvironment("TRIANGLE_CAPTURE_MODE");
            if(string.IsNullOrWhiteSpace(mode)) mode=OS.GetCmdlineUserArgs().FirstOrDefault() ?? "map";
            var sandbox=GD.Load<PackedScene>("res://scenes/shooter_sandbox.tscn")!.Instantiate<ShooterSandbox>(); AddChild(sandbox);
            await Delay(.25);
            switch(mode)
            {
                case "event": sandbox.Run.SelectNode("floor_1"); await Enter(sandbox); CollapseAll(sandbox); await Done(sandbox); sandbox.Run.SelectChoice("euclid_axiom"); sandbox.Run.SelectNode("floor_2"); await Enter(sandbox); CollapseAll(sandbox); await Done(sandbox); sandbox.Run.SelectChoice("noneuclid_core"); sandbox.Run.SelectNode("floor_3_event"); await Delay(.35); break;
                case "elite": await ReachElite(sandbox); await Enter(sandbox); await Delay(.8); break;
                case "boss": await ReachBoss(sandbox); await Enter(sandbox); var boss=sandbox.Director.Enemy!; boss.Structure.ApplyHit(new StructureHit(AngleId.A,StructureHitKind.Conserved,HitPrecision.Vertex,70000,-35000,0)); await Delay(.5); break;
                case "victory": await ReachBoss(sandbox); await Enter(sandbox); CollapseAll(sandbox); await Done(sandbox); await Delay(.25); break;
                case "combat": sandbox.Run.SelectNode("floor_1"); await Enter(sandbox); await Delay(.8); break;
                case "vfx_hit": sandbox.Run.SelectNode("floor_1"); await Enter(sandbox); await CaptureHit(sandbox, TheoremSchool.Euclid, false); break;
                case "vfx_overload": sandbox.Run.SelectNode("floor_1"); await Enter(sandbox); await CaptureHit(sandbox, TheoremSchool.NonEuclid, true); break;
                case "vfx_fractal": sandbox.Run.SelectNode("floor_1"); await Enter(sandbox); await CaptureHit(sandbox, TheoremSchool.Fractal, false, true); break;
                case "vfx_dodge": sandbox.Run.SelectNode("floor_1"); await Enter(sandbox); var body=sandbox.Player.GetChildren().OfType<TriangleBody2D>().Single(); sandbox.GetNode<CombatVfxLayer>("CombatVfxLayer").Dodge(sandbox.Player.GlobalPosition,Vector2.Right,body.Vertices); await Delay(.07); break;
                case "vfx_collapse": sandbox.Run.SelectNode("floor_1"); await Enter(sandbox); var target=sandbox.Director.Enemy!; var targetBox=target.GetChildren().OfType<StructureHitbox>().Single(h=>h.Vertex==AngleId.A); var p=sandbox.GetNode<ProjectilePool>("ProjectilePool"); p.Fire(targetBox.GlobalPosition-Vector2.Right*90,Vector2.Right,new ProjectileSpec(CombatFaction.Player,StructureHitKind.Overload,220000,0,0,SchoolTag:TheoremSchool.NonEuclid)); await Delay(.13); break;
                case "merged_hit": sandbox.Run.SelectNode("floor_1"); await Enter(sandbox); await CaptureMergedHit(sandbox); break;
                case "euclid_transfer": sandbox.Run.SelectNode("floor_1"); await Enter(sandbox); await CaptureHit(sandbox,TheoremSchool.Euclid,false); break;
                case "noneuclid_transfer": sandbox.Run.SelectNode("floor_1"); await Enter(sandbox); await CapturePressureTransfer(sandbox); break;
                case "fractal_scale": sandbox.Run.State.Build.ApplyCard("fractal_seed"); sandbox.Run.State.Build.ApplyCard("fractal_similarity"); sandbox.Run.SelectNode("floor_1"); await Enter(sandbox); var build=sandbox.Run.State.Build; build.ReportHit(HitPrecision.Vertex,AngleId.A,false); build.ReportHit(HitPrecision.Vertex,AngleId.B,false); build.ReportHit(HitPrecision.Vertex,AngleId.C,false); await Delay(.12); break;
                case "colossus_telegraph": await ReachElite(sandbox); await Enter(sandbox); await WaitUntil(()=>sandbox.Director.Enemy!.TelegraphProgress is >.16f and <.34f); break;
                case "boss_link_rewind": await ReachBoss(sandbox); await Enter(sandbox); var splitBoss=sandbox.Director.Enemy!; splitBoss.Structure.ApplyHit(new StructureHit(AngleId.A,StructureHitKind.Conserved,HitPrecision.Vertex,70000,-35000,0)); await Delay(.1); var support=sandbox.GetChildren().OfType<EnemyController>().First(e=>e.Definition.Archetype==EnemyArchetype.Support); support.Structure.ApplyHit(new StructureHit(AngleId.A,StructureHitKind.Overload,HitPrecision.Vertex,220000,0,0)); await Delay(.08); break;
                case "dense_bullets": sandbox.Run.SelectNode("floor_1"); await Enter(sandbox); var densePool=sandbox.GetNode<ProjectilePool>("ProjectilePool"); for(var i=0;i<176;i++){var y=110+(i%22)*30; densePool.Fire(new Vector2(150+(i/22)*70,y),Vector2.Right,new ProjectileSpec(CombatFaction.Enemy,StructureHitKind.Conserved,1000,-500,0,SpeedScale:.22f));} await Delay(.25); break;
                case "telegraph_cleanup": await ReachFloorTwo(sandbox); var unstable=sandbox.Director.Enemies.Single(e=>e.Definition.Archetype==EnemyArchetype.Unstable); var telegraphs=sandbox.GetNode<TelegraphVfxLayer>("TelegraphVfxLayer"); await WaitUntil(()=>telegraphs.VisibleTelegraphs.Any(t=>t.SourceId==unstable.GetInstanceId())); unstable.Structure.ApplyHit(new StructureHit(AngleId.A,StructureHitKind.Overload,HitPrecision.Vertex,220000,0,0)); await Delay(.08); break;
                case "multi_enemy_telegraph": await ReachFloorTwo(sandbox); var multiLayer=sandbox.GetNode<TelegraphVfxLayer>("TelegraphVfxLayer"); await WaitUntil(()=>multiLayer.VisibleTelegraphs.Count>0); await Delay(.04); break;
                case "active_empty": sandbox.Run.SelectNode("floor_1"); await Enter(sandbox); await Delay(.12); break;
                case "active_equipped": EquipActives(sandbox); sandbox.Run.SelectNode("floor_1"); await Enter(sandbox); await Delay(.12); break;
                case "active_cooldown": EquipActives(sandbox); sandbox.Run.SelectNode("floor_1"); await Enter(sandbox); sandbox.ActiveTheorems.TryActivate(ActiveSlot.E); await Delay(.16); break;
                case "active_bisector": EquipActives(sandbox); sandbox.Run.SelectNode("floor_1"); await Enter(sandbox); var bisectorTarget=sandbox.Director.Enemy!; DisplayServer.WarpMouse((Vector2I)bisectorTarget.GlobalPosition); sandbox.ActiveTheorems.TryActivate(ActiveSlot.Q); await Delay(.14); break;
                case "active_riemann": EquipActives(sandbox); sandbox.Run.SelectNode("floor_1"); await Enter(sandbox); DisplayServer.WarpMouse(new Vector2I(920,420)); sandbox.ActiveTheorems.TryActivate(ActiveSlot.E); await Delay(.16); break;
                case "active_similarity": EquipActives(sandbox,similarity:true); sandbox.Run.SelectNode("floor_1"); await Enter(sandbox); sandbox.ActiveTheorems.TryActivate(ActiveSlot.E); var similarityPool=sandbox.GetNode<ProjectilePool>("ProjectilePool"); similarityPool.Fire(sandbox.Player.GlobalPosition+Vector2.Right*48,Vector2.Right,new ProjectileSpec(CombatFaction.Player,StructureHitKind.Conserved,4000,-2000,0,SchoolTag:TheoremSchool.Fractal,SimilarityEchoCount:2,SimilarityEchoScale:.4f)); await Delay(.2); break;
                case "rift_trail": sandbox.Run.SelectNode("floor_1"); await Enter(sandbox); var rift=new RiftTrail2D { Start=new Vector2(300,500),End=new Vector2(760,350),Enemies=()=>sandbox.Director.Enemies,ZIndex=1 }; sandbox.AddChild(rift); await Delay(.1); break;
                case "reward_synergy": sandbox.Run.State.Build.TryUpgradeSchool(TheoremSchool.Euclid); sandbox.Run.State.Build.TryUpgradeSchool(TheoremSchool.NonEuclid); sandbox.GetNode<RewardOverlay>("RewardOverlay").ShowRewards([TheoremBuild.Definitions["synergy_hyperbolic"],TheoremBuild.Definitions["active_bisector"],TheoremBuild.Definitions["noneuclid_measure"]]); await Delay(.35); break;
                case "active_replacement": EquipActives(sandbox); sandbox.Run.State.Build.TryUpgradeSchool(TheoremSchool.Fractal); sandbox.GetNode<RewardOverlay>("RewardOverlay").ShowActiveReplacement("active_similarity",sandbox.Run.State.Build); await Delay(.35); break;
                case "dense_active_effects": EquipActives(sandbox); sandbox.Run.SelectNode("floor_1"); await Enter(sandbox); for(var i=0;i<2;i++){var field=new CurvatureField2D { GlobalPosition=new Vector2(760+i*230,360+i*120),ZIndex=1 }; sandbox.AddChild(field); sandbox.GetNode<ProjectilePool>("ProjectilePool").RegisterCurvatureField(field);} sandbox.AddChild(new RiftTrail2D {Start=new Vector2(270,520),End=new Vector2(980,300),Enemies=()=>sandbox.Director.Enemies,ZIndex=1}); var effectPool=sandbox.GetNode<ProjectilePool>("ProjectilePool"); for(var i=0;i<34;i++){var angle=-.32f+i*.019f;effectPool.Fire(new Vector2(350,470),Vector2.Right.Rotated(angle),new ProjectileSpec(CombatFaction.Player,StructureHitKind.Conserved,4000,-2000,0,SchoolTag:i%2==0?TheoremSchool.Fractal:TheoremSchool.Euclid,SpeedScale:.45f));} await Delay(.24); break;
                case "s7_bisector": EquipActives(sandbox); sandbox.Run.SelectNode("floor_1"); await Enter(sandbox); DisplayServer.WarpMouse(new Vector2I(1180,440)); sandbox.ActiveTheorems.TryActivate(ActiveSlot.Q); await Delay(.22); break;
                case "s7_riemann": EquipActives(sandbox); sandbox.Run.SelectNode("floor_1"); await Enter(sandbox); DisplayServer.WarpMouse(new Vector2I(920,430)); sandbox.ActiveTheorems.TryActivate(ActiveSlot.E); var curvePool=sandbox.GetNode<ProjectilePool>("ProjectilePool"); curvePool.Fire(sandbox.Player.GlobalPosition+Vector2.Right*48,Vector2.Right,new ProjectileSpec(CombatFaction.Player,StructureHitKind.Conserved,4000,-2000,0,SchoolTag:TheoremSchool.Euclid,SpeedScale:.55f)); await Delay(.25); break;
                case "s7_similarity": EquipActives(sandbox,true); sandbox.Run.SelectNode("floor_1"); await Enter(sandbox); sandbox.ActiveTheorems.TryActivate(ActiveSlot.E); await Delay(.12); break;
                case "s7_relic_trigger": sandbox.Run.State.Relics.Add("relic_noneuclid_shard"); sandbox.Run.SelectNode("floor_1"); await Enter(sandbox); sandbox.Player.Structure.ApplyHit(new StructureHit(AngleId.A,StructureHitKind.Overload,HitPrecision.Vertex,190000,0,0)); await Delay(.18); break;
            }
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            var image=GetViewport().GetTexture().GetImage(); var size=GetWindow().Size;
            if(image.GetWidth()!=size.X || image.GetHeight()!=size.Y) image.Resize(size.X,size.Y,Image.Interpolation.Nearest);
            var path=Path.Combine(ProjectSettings.GlobalizePath("res://../artifacts"),$"{mode}_{size.X}x{size.Y}.png"); image.SavePng(path);
            GetTree().Quit(0);
        }
        catch(Exception ex) { GD.PushError(ex.ToString()); GetTree().Quit(1); }
    }

    private async System.Threading.Tasks.Task ReachElite(ShooterSandbox s) { s.Run.SelectNode("floor_1"); await Enter(s); CollapseAll(s); await Done(s); s.Run.SelectChoice("euclid_axiom"); s.Run.SelectNode("floor_2"); await Enter(s); CollapseAll(s); await Done(s); s.Run.SelectChoice("noneuclid_core"); s.Run.SelectNode("floor_3_event"); await Delay(.05); s.Run.SelectChoice("event_fractal"); s.Run.SelectNode("floor_4"); }
    private async System.Threading.Tasks.Task ReachFloorTwo(ShooterSandbox s) { s.Run.SelectNode("floor_1"); await Enter(s); CollapseAll(s); await Done(s); s.Run.SelectChoice("euclid_axiom"); s.Run.SelectNode("floor_2"); await Enter(s); }
    private async System.Threading.Tasks.Task ReachBoss(ShooterSandbox s) { await ReachElite(s); await Enter(s); CollapseAll(s); await Done(s); s.Run.SelectChoice("fractal_similarity"); s.Run.SelectNode("floor_5"); await Delay(.05); s.Run.SelectChoice("rest_shield"); s.Run.SelectNode("floor_6"); }
    private async System.Threading.Tasks.Task Enter(ShooterSandbox s) { while(s.Director.Phase!=RoomPhase.Combat) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame); }
    private async System.Threading.Tasks.Task Done(ShooterSandbox s) { while(s.Director.Phase!=RoomPhase.Complete) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame); }
    private static void CollapseAll(ShooterSandbox s) { foreach(var e in s.Director.Enemies) e.Structure.ApplyHit(new StructureHit(AngleId.A,StructureHitKind.Overload,HitPrecision.Vertex,220000,0,0)); }
    private async System.Threading.Tasks.Task Delay(double seconds) => await ToSignal(GetTree().CreateTimer(seconds),SceneTreeTimer.SignalName.Timeout);
    private async System.Threading.Tasks.Task WaitUntil(Func<bool> condition) { for(var i=0;i<600&&!condition();i++) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame); if(!condition()) throw new InvalidOperationException("Capture state timed out."); }

    private async System.Threading.Tasks.Task CaptureMergedHit(ShooterSandbox sandbox)
    {
        var enemy=sandbox.Director.Enemy!; enemy.SetPhysicsProcess(false);
        var vertex=enemy.GetChildren().OfType<StructureHitbox>().Single(h=>h.Vertex==AngleId.B);
        var pool=sandbox.GetNode<ProjectilePool>("ProjectilePool");
        var spec=new ProjectileSpec(CombatFaction.Player,StructureHitKind.Conserved,4000,-2000,0,SchoolTag:TheoremSchool.Euclid);
        pool.Fire(vertex.GlobalPosition-Vector2.Right*75,Vector2.Right,spec); await Delay(.045);
        pool.Fire(vertex.GlobalPosition-Vector2.Right*75,Vector2.Right,spec); await Delay(.07);
    }

    private async System.Threading.Tasks.Task CapturePressureTransfer(ShooterSandbox sandbox)
    {
        var enemy=sandbox.Director.Enemy!; enemy.SetPhysicsProcess(false);
        var vertex=enemy.GetChildren().OfType<StructureHitbox>().Single(h=>h.Vertex==AngleId.B);
        sandbox.GetNode<ProjectilePool>("ProjectilePool").Fire(vertex.GlobalPosition-Vector2.Right*85,Vector2.Right,
            new ProjectileSpec(CombatFaction.Player,StructureHitKind.Overload,8000,0,60,SchoolTag:TheoremSchool.NonEuclid,PressureTransferRatio:.25f));
        await Delay(.11);
    }

    private async System.Threading.Tasks.Task CaptureHit(ShooterSandbox sandbox, TheoremSchool school, bool overload, bool split=false)
    {
        var enemy=sandbox.Director.Enemy!; enemy.SetPhysicsProcess(false);
        var vertex=enemy.GetChildren().OfType<StructureHitbox>().Single(h=>h.Vertex==AngleId.B);
        var direction=(vertex.GlobalPosition-(vertex.GlobalPosition-Vector2.Right*110)).Normalized();
        sandbox.GetNode<ProjectilePool>("ProjectilePool").Fire(vertex.GlobalPosition-Vector2.Right*110,direction,
            new ProjectileSpec(CombatFaction.Player,overload?StructureHitKind.Overload:StructureHitKind.Conserved,
                overload?7000:4000,overload?0:-2000,overload?90:0,SchoolTag:school,SplitOnHit:split,SplitCount:3));
        await Delay(.13);
    }

    private static void EquipActives(ShooterSandbox sandbox,bool similarity=false)
    {
        var build=sandbox.Run.State.Build;
        build.TryUpgradeSchool(TheoremSchool.Euclid);
        build.TryUpgradeSchool(similarity?TheoremSchool.Fractal:TheoremSchool.NonEuclid);
        build.ApplyCard("active_bisector");
        build.ApplyCard(similarity?"active_similarity":"active_riemann");
    }
}
