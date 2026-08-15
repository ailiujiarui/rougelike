using Godot;
using TriangleBrawl.Core.Model;
using TriangleBrawl.Core.Realtime;

namespace TriangleBrawl.Game.Shooter;

public sealed partial class RelicRuntime : Node
{
    public RelicBuild Build { get; set; } = null!;
    public PlayerController Player { get; set; } = null!;
    public RoomDirector Director { get; set; } = null!;
    public ProjectilePool Pool { get; set; } = null!;
    private bool _overloadRefunded;
    private bool _mobiusUsed;
    private bool _intersectorUsed;
    public event Action<string>? Triggered;
    public override void _Ready() => Player.DashStarted += OnDash;
    public void ResetRoom() { _overloadRefunded=false; _mobiusUsed=false; _intersectorUsed=false; }
    public int FocusDegrees(int baseDegrees) => baseDegrees + (Build.Has("relic_protractor") ? 3 : 0);
    public float BodyHitScale => Build.Has("relic_bent_ruler") ? .85f : .70f;
    public float SplitEffectScale => Build.Has("relic_fractal_prism") ? .55f : .45f;
    public float SplitSpeedScale => Build.Has("relic_fractal_prism") ? .82f : .90f;

    public bool TryInterceptFatalHit(StructureComponent target, AngleId vertex, int targetDelta, int otherDelta)
    {
        if (_intersectorUsed || !Build.Has("relic_parallel_intersector") || target.State.Id != CombatantId.Player || targetDelta <= 0) return false;
        var overflow = target.State.Angles[vertex] + targetDelta - 179000;
        if (overflow <= 0) return false;
        _intersectorUsed = true;
        var safeDelta = targetDelta - overflow;
        var safe = new int[3]; safe[(int)vertex] = safeDelta;
        foreach (var angle in AngleIds.All.Where(angle => angle != vertex)) safe[(int)angle] = otherDelta;
        target.ApplyAngleDeltas(safe[0],safe[1],safe[2],"parallel_intersector");
        var enemy = Director.Enemies.Where(candidate => IsInstanceValid(candidate) && !candidate.Structure.State.IsCollapsed)
            .OrderBy(candidate => candidate.GlobalPosition.DistanceSquaredTo(Player.GetGlobalMousePosition())).FirstOrDefault();
        if (enemy is not null)
        {
            var largest = AngleIds.All.OrderByDescending(angle => enemy.Structure.State.Angles[angle]).ThenBy(angle => angle).First();
            var enemyDeltas = new int[3]; enemyDeltas[(int)largest] = overflow;
            enemy.Structure.ApplyAngleDeltas(enemyDeltas[0],enemyDeltas[1],enemyDeltas[2],"parallel_intersector_transfer",false);
            var fromPosition = target == Player.Structure ? Player.GlobalPosition :
                Director.Enemies.FirstOrDefault(candidate => ReferenceEquals(candidate.Structure,target))?.GlobalPosition ?? Player.GlobalPosition;
            Pool.Vfx.IntersectorTransfer(fromPosition,enemy.GlobalPosition,overflow);
        }
        Pool.Vfx.RelicTrigger(Player.GlobalPosition,new Color("#F2B84B"));
        Triggered?.Invoke("relic_parallel_intersector");
        return true;
    }
    public bool TryRefundOverload()
    {
        if (_overloadRefunded || !Build.Has("relic_noneuclid_shard")) return false;
        _overloadRefunded=true; Player.Weapon.ReduceFireCooldown(2f); Player.ReduceDashCooldown(2f);
        Pool.Vfx.RelicTrigger(Player.GlobalPosition,new Color("#F2B84B")); Triggered?.Invoke("relic_noneuclid_shard"); return true;
    }
    private void OnDash(Vector2 origin, Vector2 direction)
    {
        if (_mobiusUsed || !Build.Has("relic_mobius")) return;
        _mobiusUsed=true;
        Pool.Vfx.MobiusBand(origin,origin-direction*42f); Pool.Vfx.RelicTrigger(origin,new Color("#B9FFF8")); Triggered?.Invoke("relic_mobius");
        Pool.Fire(origin + direction * 12f, -direction, new ProjectileSpec(CombatFaction.Player,StructureHitKind.Conserved,2200,-1100,0,SpeedScale:.72f,SchoolTag:TheoremSchool.Euclid,SplitDepth:1));
    }
}
