using Godot;

namespace TriangleBrawl.Game.Shooter;

public sealed partial class RunDirector : Node
{
    private string _choiceContext = "";
    private string? _pendingActiveId;
    public RoomDirector Room { get; set; } = null!;
    public RewardOverlay Overlay { get; set; } = null!;
    public TowerMapOverlay Map { get; set; } = null!;
    public RunState State { get; private set; } = new();
    public int Floor => State.Floor;

    public override void _Ready()
    {
        Map.NodeSelected += SelectNode; Overlay.ChoiceSelected += SelectChoice;
        Room.RoomCleared += OnRoomCleared; Room.PlayerDefeated += OnPlayerDefeated;
        Room.Build = State.Build; Room.Player.Weapon.Build = State.Build;
        Map.ShowMap(State);
    }

    public void SelectNode(string id)
    {
        if (!State.SelectNode(id)) return;
        Map.HideMap(); var node = State.Graph.Nodes[id]; Room.Floor = node.Floor;
        if (node.EncounterId is not null) Room.StartEncounter(EncounterCatalog.Get(node.EncounterId), State.ConsumeRoomModifiers());
        else if (node.Type == TowerNodeType.Event) ShowEvent();
        else if (node.Type == TowerNodeType.Shop) ShowShop();
        else if (node.Type == TowerNodeType.Chest) ShowChest();
        else ShowRest();
    }

    private void OnRoomCleared()
    {
        var node = State.Graph.Nodes[State.CurrentNodeId!];
        if (node.Type == TowerNodeType.Boss) { State.Result=RunResult.Victory; Overlay.ShowEnd(true,State); return; }
        if (node.Type == TowerNodeType.Elite) { State.TruthMarks++; State.GrantProofCoins(50); }
        else State.GrantProofCoins(24);
        _choiceContext = "reward"; Overlay.ShowRewards(State.Build.GetRewards(State.Seed, node.Floor, node.Type == TowerNodeType.Elite));
    }

    private void OnPlayerDefeated() { State.Result=RunResult.Defeat; Overlay.ShowEnd(false,State); }
    private void ShowEvent()
    {
        _choiceContext="event"; Overlay.ShowChoices("平行线交汇", [
            new("event_euclid","欧氏证明","欧氏守恒提升 1 级\n代价：下一战射速 -8%",new("#55DCD5")),
            new("event_noneuclid","非欧捷径","非欧过载提升 1 级\n代价：下一战初始过载 +6°",new("#F2B84B")),
            new("event_fractal","分形抄本","分形递归提升 1 级\n代价：下一战弹速 -10%",new("#C9A7FF"))]);
    }
    private void ShowRest()
    {
        _choiceContext="rest"; Overlay.ShowChoices("公理休整", [
            new("rest_euclid","演绎：欧氏","欧氏守恒提升 1 级",new("#55DCD5")),
            new("rest_shield","校准","Boss 战获得 12° 结构护盾",new("#8FD9C7")),
            new("rest_rebuild","重构","清除负面修饰\n首次专注返还 50% 冷却",new("#D6A8FF"))]);
    }

    private void ShowShop() { _choiceContext="shop"; Overlay.ShowChoices("证明集市", [
        new("shop_relic","购买遗物 · 105","从本层确定性库存取得一件未持有遗物",new Color("#E6EEF0")),
        new("shop_theorem","购买定理 · 48","从当前合法定理中选择一项",new Color("#55DCD5")),
        new("shop_calibrate","结构校准 · 35","下一场获得 8° 结构护盾并清除负面修饰",new Color("#8FD9C7")),
        new("leave_shop","离开商店","保留证明币，继续选择下一节点",new Color("#8B98A4"))]); }

    private void ShowChest() { _choiceContext="chest"; Overlay.ShowChoices("定理宝箱",
        RelicRewardGenerator.Get(State.Seed,State.Floor,State.Relics).Select(relic =>
            new OverlayChoice("relic:"+relic.Id,relic.Name,relic.Description,RelicColor(relic.Rarity))).ToArray()); }

    public void SelectChoice(string id)
    {
        if (id=="restart") { Overlay.HideOverlay(); State=new RunState(); RebindBuild(); Map.ShowMap(State); return; }
        if (id is "replace_active_q" or "replace_active_e" or "discard_active")
        {
            ResolveActiveReplacement(id);
            return;
        }
        if (id.StartsWith("relic:",StringComparison.Ordinal))
        {
            if (State.Relics.Add(id[6..])) { Overlay.ConfirmChoice(id,true); Overlay.HideOverlay(); State.CompleteCurrentNode(); Map.ShowMap(State); }
            return;
        }
        if (_choiceContext=="shop")
        {
            if (id=="leave_shop") { Overlay.HideOverlay(); State.CompleteCurrentNode(); Map.ShowMap(State); return; }
            if (id=="shop_relic" && State.SpendProofCoins(105))
            {
                var relic=RelicRewardGenerator.Get(State.Seed,State.Floor,State.Relics).FirstOrDefault();
                if (relic is not null) { State.Relics.Add(relic.Id); Overlay.ConfirmChoice("shop_relic",true); Overlay.HideOverlay(); State.CompleteCurrentNode(); Map.ShowMap(State); }
                return;
            }
            if (id=="shop_calibrate" && State.SpendProofCoins(35)) { State.PendingShield=8; Overlay.HideOverlay(); State.CompleteCurrentNode(); Map.ShowMap(State); return; }
            if (id=="shop_theorem" && State.SpendProofCoins(48)) { _choiceContext="reward"; Overlay.ShowRewards(State.Build.GetRewards(State.Seed,State.Floor,false)); return; }
            return;
        }
        if (_choiceContext=="reward" && TheoremBuild.Definitions.TryGetValue(id,out var reward)
            && reward.Type==TheoremCardType.Active && State.Build[ActiveSlot.Q] is not null && State.Build[ActiveSlot.E] is not null)
        {
            _pendingActiveId=id;
            Overlay.ShowActiveReplacement(id,State.Build);
            return;
        }
        var accepted = id switch {
            "event_euclid" => Upgrade(TheoremSchool.Euclid, fire:.92f), "event_noneuclid" => Upgrade(TheoremSchool.NonEuclid, overload:6),
            "event_fractal" => Upgrade(TheoremSchool.Fractal, speed:.9f), "rest_euclid" => Upgrade(TheoremSchool.Euclid),
            "rest_shield" => SetShield(), "rest_rebuild" => Rebuild(), _ => State.Build.ApplyCard(id) };
        if (!accepted) return;
        Overlay.HideOverlay(); State.CompleteCurrentNode(); Map.ShowMap(State);
    }

    private bool Upgrade(TheoremSchool school,float fire=1f,float speed=1f,int overload=0) { if(!State.Build.TryUpgradeSchool(school)) return false; State.PendingFireRateScale=fire; State.PendingProjectileSpeedScale=speed; State.PendingInitialOverload=overload; return true; }
    private bool SetShield() { State.PendingShield=12; return true; }
    private bool Rebuild() { State.PendingFireRateScale=1; State.PendingProjectileSpeedScale=1; State.PendingInitialOverload=0; State.PendingFocusHalfRefund=true; return true; }

    private static Color RelicColor(RelicRarity rarity) => rarity switch
    {
        RelicRarity.Boss => new Color("#F2B84B"), RelicRarity.Rare => new Color("#D6A8FF"), _ => new Color("#E6EEF0"),
    };

    private void ResolveActiveReplacement(string choice)
    {
        if (_pendingActiveId is null) return;
        var accepted=choice=="discard_active";
        if(!accepted)
        {
            var slot=choice=="replace_active_q"?ActiveSlot.Q:ActiveSlot.E;
            accepted=State.Build.ApplyCard(_pendingActiveId) && State.Build.EquipActive(slot,_pendingActiveId);
        }
        if(!accepted) return;
        _pendingActiveId=null;
        Overlay.HideOverlay(); State.CompleteCurrentNode(); Map.ShowMap(State);
    }

    private void RebindBuild()
    {
        Room.Build=State.Build;
        Room.Player.Weapon.Build=State.Build;
        if(Room.ActiveTheorems is not null) Room.ActiveTheorems.Build=State.Build;
        if(Room.Relics is not null) Room.Relics.Build=State.Relics;
    }
}
