using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Necromancer;

/// <summary>
/// Hero parties. From the third hunt on, every third hunt brings a party: the hunter you were warned
/// about plus one companion (two once five heroes are dead), a couple of levels lower, fighting as a team.
/// The hunt ends (and counts once) when the whole party is dead; each of them leaves a body to reap.
/// </summary>
public class HeroParty
{
    public readonly List<Enemy> Members = new();
    public readonly HashSet<string> Combos = new();   // which team moves have been used (autotest)
    public IEnumerable<Enemy> Alive => Members.Where(m => GodotObject.IsInstanceValid(m) && !m.Dead);
}

public partial class RunState
{
    /// <summary>A hero's full title, with a name not already taken.</summary>
    public static string HeroTitle(EnemyKind kind, Random rng, ICollection<string> taken)
    {
        string name = HunterNames[rng.Next(HunterNames.Length)];
        for (int i = 0; i < 20 && taken.Any(t => t.Contains(name)); i++) name = HunterNames[rng.Next(HunterNames.Length)];
        return kind switch
        {
            EnemyKind.Paladin => $"Ser {name} the Paladin",
            EnemyKind.Ranger => $"{name} the Ranger",
            _ => $"{name} the Duelist",
        };
    }
}

public partial class Main
{
    public HeroParty ActiveParty;

    /// <summary>The hunter brings companions: one or two other kinds of hero, a little weaker.</summary>
    HeroParty SpawnCompanions(Enemy leader, HunterInfo info, int level)
    {
        var B = Balance.C;
        var party = new HeroParty();
        party.Members.Add(leader);
        leader.Party = party;
        var rng = new Random(Run.Seed + Run.HuntsDone * 13);
        var kinds = new List<EnemyKind> { EnemyKind.Paladin, EnemyKind.Ranger, EnemyKind.Duelist };
        kinds.Remove(info.Kind);
        if (rng.Next(2) == 0) kinds.Reverse();
        var names = new List<string> { info.Name };
        foreach (var kind in kinds.Take(Run.PartySize - 1))
        {
            var at = Current.RandomWalkableNear(leader.Position, 14, 34);
            var c = Current.SpawnEnemy(kind, at, Math.Max(1, level - B.PartyLevelDrop), null, e => e.Party = party);
            c.Soften(B.PartyHp, 1);
            c.HeroName = RunState.HeroTitle(kind, rng, names);
            names.Add(c.HeroName);
            c.Alert(Player, Player.Position);
            party.Members.Add(c);
        }
        ActiveParty = party;
        return party;
    }
}

public partial class HeroAi
{
    float _combo = float.NaN, _prayCd;
    Enemy _ally;

    HeroParty P => _e.Party;
    IEnumerable<Enemy> Mates => P.Alive.Where(m => m != _e);
    /// <summary>The paladin is winding up a charge (the duelist's cue for a pincer).</summary>
    public bool Charging => _act == Act.Charge && _step == 0;

    /// <summary>Team moves. Returns a move while one is in progress or has just started, otherwise null.</summary>
    (Vector2, float)? PartyTick(float dt)
    {
        if (float.IsNaN(_combo)) _combo = 2.5f + (float)A.Rng.NextDouble() * 3;
        _combo -= dt;
        _prayCd -= dt;
        switch (_act)
        {
            case Act.Aegis:
                Telling = true;
                if (_t > 0) return (Vector2.Zero, 0);
                Telling = false;
                if (_ally != null && GodotObject.IsInstanceValid(_ally) && !_ally.Dead)
                {
                    _ally.GiveAegis(Balance.C.AegisTime);
                    A.FloatText(_ally.Position + new Vector2(0, -10), "Aegis!", Gold);
                    A.SpawnEffect(_ally.Position, 1.2f, Gold);
                }
                End(1f);
                return (Vector2.Zero, 0);
            case Act.Prayer:
                if (_t > 0)
                {
                    if ((int)(_t * 10) % 3 == 0) A.SpawnEffect(Pos + new Vector2(0, -8), 0.6f, Gold);
                    return (Vector2.Zero, 0);
                }
                // Every wound he takes during the prayer spoils it.
                float spoil = Mathf.Max(0, _hpAtPrayer - _e.Hp) * 2;
                foreach (var m in P.Alive.Where(m => m.Position.DistanceTo(Pos) < 110).ToList())
                {
                    float heal = Mathf.Max(0, m.MaxHp * 0.2f - spoil);
                    m.Hp = Mathf.Min(m.MaxHp, m.Hp + heal);
                    if (heal > 0) A.FloatText(m.Position, $"+{heal:0}", Gold);
                }
                End(2f);
                return (Vector2.Zero, 0);
            case Act.Mark:
                Telling = true;
                if (_t > 0) return (Vector2.Zero, 0);
                Telling = false;
                _e.Pose = 3;
                Shoot(_e.Lead(T, 260).Normalized(), 260, 0.6f, "arrow");
                if (T is Player pl) MarkFx.On(pl, 3f);
                var partner = Mates.FirstOrDefault(m => m.Kind == EnemyKind.Duelist) ?? Mates.FirstOrDefault(m => m.Kind == EnemyKind.Paladin);
                partner?.Hero?.FollowMark();
                End(1.6f);
                return (Vector2.Zero, 0);
            case Act.Cover:
                if (_t > 0) return (Vector2.Zero, 0);
                End(2f);
                return (Vector2.Zero, 0);
        }
        if (_act != Act.None || _combo > 0 || !_e.TargetVisible) return null;
        if (!TryCombo()) return null;
        _combo = Balance.C.ComboCooldown * (0.8f + (float)A.Rng.NextDouble() * 0.4f);
        return (Vector2.Zero, 0);
    }

    bool TryCombo()
    {
        switch (_e.Kind)
        {
            case EnemyKind.Paladin:
            {
                var hurt = P.Alive.Count(m => m.Position.DistanceTo(Pos) < 110 && m.Hp < m.MaxHp * 0.6f);
                if (hurt >= 2 && _prayCd <= 0)
                {
                    _prayCd = 15;
                    Begin(Act.Prayer, 1.3f, 3);
                    _hpAtPrayer = _e.Hp;
                    P.Combos.Add("Prayer");
                    A.Game.Hud.Banner($"{_e.DisplayName} prays over the party. Hurt him to spoil it!", 2f);
                    return true;
                }
                var ward = Mates.Where(m => m.AegisLeft <= 0 && m.Position.DistanceTo(Pos) < 150
                                            && (m.Hp < m.MaxHp * 0.75f || A.Minions.Count(x => x.Position.DistanceTo(m.Position) < 32) >= 2))
                    .OrderBy(m => m.Hp / m.MaxHp).FirstOrDefault();
                if (ward == null) return false;
                _ally = ward;
                Begin(Act.Aegis, 0.45f, 3);
                var t = Mark(Pos, 8, 0.45f, null);
                t.Line = ward.Position - Pos;
                P.Combos.Add("Aegis");
                return true;
            }
            case EnemyKind.Ranger:
            {
                var mate = Mates.FirstOrDefault(m => m.Kind is EnemyKind.Duelist or EnemyKind.Paladin && m.Hero != null && !m.Hero.Busy);
                if (mate != null && Pos.DistanceTo(T.Position) < 230 && A.Rng.NextDouble() < 0.6)
                {
                    Begin(Act.Mark, 0.5f);
                    Mark(T.Position, 12, 0.5f, null);
                    A.FloatText(Pos + new Vector2(0, -16), "Marked!", Gold);
                    P.Combos.Add("Mark");
                    return true;
                }
                // Covering fire: arrows on the shadows crowding a companion.
                var pressed = Mates.Select(m => (who: m, near: A.Minions.Where(x => x.Position.DistanceTo(m.Position) < 40).ToList()))
                    .OrderByDescending(p => p.near.Count).FirstOrDefault();
                if (pressed.who == null || pressed.near.Count < 2) return false;
                Begin(Act.Cover, 0.45f);
                foreach (var x in pressed.near.Take(4))
                {
                    var at = x.Position;
                    Mark(at, 16, 0.8f, () =>
                    {
                        if (_e.Dead) return;
                        A.SpawnEffect(at, 1f, Gold);
                        A.HurtArea(at, 16, Dmg * 1.1f, player: false);
                    });
                }
                P.Combos.Add("Cover");
                return true;
            }
            case EnemyKind.Duelist:
            {
                // Pincer: when the paladin charges, the duelist blinks in behind the target.
                if (!Mates.Any(m => m.Kind == EnemyKind.Paladin && m.Hero != null && m.Hero.Charging)) return false;
                P.Combos.Add("Pincer");
                Used.Add("Pincer");
                return StartBlinkBehind();
            }
        }
        return false;
    }

    /// <summary>The ranger marked the necromancer: come in now.</summary>
    public void FollowMark()
    {
        if (Busy || T == null) return;
        if (_e.Kind == EnemyKind.Duelist) StartBlinkBehind();
        else if (_e.Kind == EnemyKind.Paladin && Nav.WalkLine(A, Pos, T.Position, 6)) StartCharge(170);
    }

    bool StartBlinkBehind()
    {
        var behind = T.Position + ToTarget() * 22;
        if (!A.Walkable(Area.ToTile(behind))) behind = T.Position - ToTarget().Orthogonal() * 22;
        _at = behind;
        Begin(Act.Blink, 0.35f);
        Mark(behind, 12, 0.35f, null);
        return true;
    }
}

public partial class Enemy
{
    public HeroParty Party;
    public float AegisLeft;
    internal HeroAi Hero => _hero;
    AegisFx _aegisFx;

    /// <summary>A paladin's Aegis: most of every blow is turned for a while (a golden dome shows it).</summary>
    public void GiveAegis(float seconds)
    {
        AegisLeft = seconds;
        if (_aegisFx != null && IsInstanceValid(_aegisFx)) return;
        _aegisFx = new AegisFx { Owner = this };
        AddChild(_aegisFx);
    }
}

/// <summary>The golden dome over a hero under the Aegis.</summary>
public partial class AegisFx : Node2D
{
    public Enemy Owner;
    float _t;

    public override void _Process(double delta)
    {
        _t += (float)delta;
        if (Owner == null || !IsInstanceValid(Owner) || Owner.AegisLeft <= 0) { QueueFree(); return; }
        QueueRedraw();
    }

    public override void _Draw()
    {
        float r = Owner.Radius + 7;
        float a = Owner.AegisLeft < 1 && (int)(_t * 10) % 2 == 0 ? 0.25f : 0.7f;
        var c = new Color(1f, 0.82f, 0.3f, a);
        DrawArc(new Vector2(0, -7), r + Mathf.Sin(_t * 6), 0, Mathf.Tau, 24, c, 1f);
        DrawArc(new Vector2(0, -7), r - 2, Mathf.Pi * 1.1f, Mathf.Pi * 1.6f, 8, new Color(1f, 0.95f, 0.7f, a), 1f);
    }
}

/// <summary>The ranger's mark over the necromancer's head: a turning golden reticle.</summary>
public partial class MarkFx : Node2D
{
    float _life, _t;

    public static void On(Player p, float seconds)
    {
        foreach (var old in p.GetChildren().OfType<MarkFx>()) old.QueueFree();
        p.AddChild(new MarkFx { _life = seconds, ZIndex = 40 });
    }

    public override void _Process(double delta)
    {
        _t += (float)delta;
        if ((_life -= (float)delta) <= 0) { QueueFree(); return; }
        QueueRedraw();
    }

    public override void _Draw()
    {
        var c = new Color(1f, 0.82f, 0.3f, 0.9f);
        var at = new Vector2(0, -22);
        DrawArc(at, 5, 0, Mathf.Tau, 16, c, 1f);
        for (int i = 0; i < 4; i++)
        {
            var d = Vector2.FromAngle(_t * 2.5f + i * Mathf.Pi / 2);
            DrawLine(at + d * 3, at + d * 7, c, 1f);
        }
    }
}
