using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Necromancer;

/// <summary>
/// A rival necromancer wanders the overworld with a legion of his own (crimson shadows). Now and then he
/// finds you and walks up under a truce. Press E to parley: accept his alliance and his whole legion, him
/// included, fights beside you for a while (RivalAllyTime) before he takes it back. Or strike him or any of his
/// shadows and it is war: slay him and you tear his best shadows (RivalSteal) from him, his legion collapses into
/// bodies, and his own body can be reaped for a named shade. Ignore him and he wanders off. Every meeting he
/// comes back stronger; after he dies a new rival takes his place in time.
/// In battle he keeps his distance and casts: a fan of three hex bolts, Raise Dead (he raises the bodies around
/// him, yours to reap included, into his legion), Soul Drain (a ring at your feet that heals him for each one
/// caught), and he blinks away when you crowd him.
/// </summary>
public class RivalBand
{
    public Enemy Leader;
    public readonly List<Enemy> Members = new();
    public readonly List<EnemyKind> Roster = new();   // the legion he came with: the shadows you can steal
    public bool Truce = true;
    public float Age;
    public Interactable Talk;
    public string Name;
    public int Level;
    public IEnumerable<Enemy> Alive => Members.Where(m => GodotObject.IsInstanceValid(m) && !m.Dead);

    /// <summary>A rough measure of how strong a kind of shadow is (for picking his best).</summary>
    public static float Strength(EnemyKind k)
    {
        var d = Enemy.DefOf(k);
        return d.Hp * d.Damage;
    }
}

public partial class RunState
{
    public float RivalTimer = Balance.C.RivalFirst;
    public int RivalMeets, RivalSlain;
    public string RivalName;
    public float RivalAllyLeft;

    static readonly string[] RivalNames =
    {
        "Morvane the Gravecaller", "Sythe the Pale", "Orlok Bonewright", "Velka of the Barrows", "Grimmald the Hungry", "Ishara Ashveil",
    };

    /// <summary>The rival's name (a new one after you kill him). Its own random, so the run's dice stay the same.</summary>
    public string EnsureRivalName() => RivalName ??= RivalNames[new Random(Seed * 31 + RivalSlain * 977).Next(RivalNames.Length)];

    /// <summary>The hunt after this one brings a party of heroes.</summary>
    public bool PartyDue => HuntsDone >= Balance.C.PartyFrom && (HuntsDone - Balance.C.PartyFrom) % Balance.C.PartyEvery == 0;
    public int PartySize => HuntsDone >= Balance.C.PartyThreeFrom ? 3 : 2;
}

public partial class Area
{
    /// <summary>One of the rival's shadows, risen at a spot (crimson, his).</summary>
    public Enemy SpawnBandMember(RivalBand b, EnemyKind kind, Vector2 at, int level)
    {
        var e = SpawnEnemy(kind, at, level, null, x => x.Band = b);
        b.Members.Add(e);
        if (!b.Truce) e.Alert(Player, Player.Position);
        return e;
    }
}

public partial class Main
{
    public RivalBand ActiveRival;

    static readonly EnemyKind[][] RivalTiers =
    {
        new[] { EnemyKind.Skeleton, EnemyKind.SkelArcher, EnemyKind.Wolf, EnemyKind.Ghost },
        new[] { EnemyKind.Mummy, EnemyKind.Cultist, EnemyKind.Knight },
        new[] { EnemyKind.Yeti, EnemyKind.MagmaGolem, EnemyKind.Automaton },
    };

    public void RivalTick(float dt)
    {
        if (Player == null || Player.Dead || Current == null) return;
        var B = Balance.C;
        if (Run.RivalAllyLeft > 0 && (Run.RivalAllyLeft -= dt) <= 0)
            Hud.Banner($"{Run.RivalName ?? "The rival"}'s legion goes back to him. \"Until we meet again.\"", 3f);
        var b = ActiveRival;
        if (b != null)
        {
            if (!IsInstanceValid(b.Leader) || b.Leader.Dead)
            {
                // Left behind (he despawned far away): he turns up again later.
                EndRival(b, B.RivalBetween * 0.5f);
                return;
            }
            b.Age += dt;
            if (b.Talk != null && IsInstanceValid(b.Talk)) b.Talk.Position = b.Leader.Position;
            if (b.Truce)
            {
                // He walks up to you and waits, his legion at his heels.
                var toMe = Player.Position - b.Leader.Position;
                b.Leader.Home = toMe.Length() > 60 ? Player.Position - toMe.Normalized() * 44 : b.Leader.Position;
                int i = 0;
                foreach (var m in b.Alive) m.Home = b.Leader.Position + Vector2.FromAngle(i++ * 1.3f + 2f) * (16 + i % 3 * 7);
                if (b.Age > B.RivalLeaveAfter)
                {
                    Hud.Banner($"{b.Name} loses patience and wanders off with his legion", 2.5f);
                    foreach (var m in b.Alive.ToList()) Current.Despawn(m);
                    Current.Despawn(b.Leader);
                    Run.RivalMeets++;
                    EndRival(b, B.RivalBetween);
                }
            }
            return;
        }
        if (ActiveHunter != null || Current.CurrentStructure != null || WorldGen.IsPocket(Area.ToTile(Player.Position))) return;
        Run.RivalTimer -= dt;
        if (Run.RivalTimer <= 0) SpawnRival();
    }

    void EndRival(RivalBand b, float next)
    {
        if (b.Talk != null && IsInstanceValid(b.Talk)) { Current.Interactables.Remove(b.Talk); b.Talk.QueueFree(); }
        b.Talk = null;
        if (ActiveRival == b) ActiveRival = null;
        Run.RivalTimer = next;
    }

    /// <summary>The rival finds you: he and his legion appear a little way off and walk up under a truce.</summary>
    public RivalBand SpawnRival()
    {
        var B = Balance.C;
        var w = Current;
        int meets = Run.RivalMeets;
        var b = new RivalBand { Name = Run.EnsureRivalName(), Level = Run.Level + Math.Min(3, meets) };
        var pt = Area.ToTile(Player.Position);
        var at = Vector2.Zero;
        for (int i = 0; i < 30 && at == Vector2.Zero; i++)
        {
            var c = w.RandomWalkableNear(Player.Position, 170, 230);
            if (c != Player.Position && w.PathExists(Area.ToTile(c), pt, 40)) at = c;
        }
        if (at == Vector2.Zero) at = w.RandomWalkableNear(Player.Position, 90, 150);
        b.Leader = w.SpawnEnemy(EnemyKind.Rival, at, b.Level, null, e => { e.Band = b; e.HeroName = b.Name; });
        // His legion: the weakest kinds at first, sturdier ones as he (and you) grow.
        var rng = new Random(Run.Seed + meets * 101 + Run.RivalSlain * 7);
        int tiers = 1 + (b.Level >= 8 || meets >= 1 ? 1 : 0) + (b.Level >= 14 || meets >= 2 ? 1 : 0);
        int n = Math.Min(B.RivalBandMax, B.RivalBandBase + B.RivalBandPerMeet * meets);
        for (int i = 0; i < n; i++)
        {
            var tier = RivalTiers[i < tiers ? i : rng.Next(tiers)];
            b.Roster.Add(tier[rng.Next(tier.Length)]);
        }
        int k = 0;
        foreach (var kind in b.Roster)
            w.SpawnBandMember(b, kind, w.RandomWalkableNear(at, 10, 34), Math.Max(1, b.Level - 1 - (k++ % 2)));
        b.Talk = w.AddInteractable(at, "", _ => Parley(b));
        b.Talk.Dynamic = () => b.Truce ? $"Parley with {b.Name}" : "";
        ActiveRival = b;
        Run.RivalTimer = 0;
        Hud.Banner(meets == 0 ? $"Another necromancer, {b.Name}, approaches with a legion of his own. Press E to parley"
                              : $"{b.Name} returns with a stronger legion. Press E to parley", 3.5f);
        return b;
    }

    void Parley(RivalBand b)
    {
        if (!b.Truce || ActiveRival != b) return;
        var B = Balance.C;
        string line = Run.RivalMeets == 0 ? "Another shepherd of the dead? The wilds are wide enough for two. For now."
                                          : "We meet again, little grave-robber. My offer stands.";
        Hud.ShowDialogue($"{b.Name}: {line}\n[E] ally with him: his legion of {b.Alive.Count() + 1} fights beside you for {B.RivalAllyTime:0} s.\nOr strike him: slay him and his {B.RivalSteal} best shadows are yours.",
            () => RivalAlly(b));
    }

    /// <summary>The alliance: every shadow of his, and he himself, fights for you for RivalAllyTime seconds.</summary>
    public void RivalAlly(RivalBand b)
    {
        if (!b.Truce || ActiveRival != b || !IsInstanceValid(b.Leader)) return;
        var B = Balance.C;
        var w = Current;
        int n = 0;
        foreach (var e in b.Alive.Append(b.Leader).ToList())
        {
            var shade = new Shade { Kind = e.Kind, Level = e.Level, Risen = true, Summoned = true, Lent = true, Name = e.Kind == EnemyKind.Rival ? b.Name : null };
            var pos = e.Position;
            w.Despawn(e);
            var m = w.SpawnMinion(pos, shade);
            m.Lifetime = B.RivalAllyTime;
            w.SpawnEffect(pos, 0.7f, new Color(1f, 0.4f, 0.45f));
            n++;
        }
        Run.RivalAllyLeft = B.RivalAllyTime;
        Run.RivalMeets++;
        EndRival(b, B.RivalBetween + B.RivalAllyTime);
        Hud.Banner($"{b.Name}: Then let us feast together. His legion of {n} marches with you for {B.RivalAllyTime:0} s", 3.5f);
    }

    /// <summary>You struck the rival or one of his shadows: the truce is over.</summary>
    public void RivalWar(RivalBand b)
    {
        if (!b.Truce) return;
        b.Truce = false;
        if (b.Talk != null && IsInstanceValid(b.Talk)) { Current.Interactables.Remove(b.Talk); b.Talk.QueueFree(); }
        b.Talk = null;
        Hud.HideDialogue();
        foreach (var e in b.Alive.Append(b.Leader).Where(e => IsInstanceValid(e) && !e.Dead).ToList()) e.Alert(Player, Player.Position);
        Hud.Banner($"{b.Name}: So be it! Your shadows will be mine!", 3f);
    }

    /// <summary>The rival is dead: his best shadows become yours and his legion falls apart.</summary>
    public void OnRivalSlain(Enemy e)
    {
        var b = e.Band;
        if (b == null) return;
        var B = Balance.C;
        var stolen = new List<string>();
        foreach (var kind in b.Roster.Distinct().OrderByDescending(RivalBand.Strength).Take(B.RivalSteal))
        {
            if (Run.StorageFull) break;
            var s = Run.NewShade(kind, b.Level - 1);
            Run.AddShade(s);
            stolen.Add(Hud.KindName(kind));
        }
        foreach (var m in b.Alive.ToList())
        {
            var dying = m;
            Callable.From(() => { if (IsInstanceValid(dying) && !dying.Dead) Current?.DamageEnemy(dying, 99999, DmgSource.Explosion); }).CallDeferred();
        }
        for (int i = 0; i < 8; i++) Current.SpawnPickup(PickupKind.Coin, e.Position, 5);
        Current.SpawnEffect(e.Position, 2.4f, new Color(1f, 0.35f, 0.4f));
        Run.RivalSlain++;
        Run.RivalMeets = 0;
        Run.RivalName = null;   // someone new will take his place
        EndRival(b, B.RivalBetween * 1.5f);
        Hud.Banner(stolen.Count > 0 ? $"{b.Name} falls! You tear {stolen.Count} shadows from his grasp: {string.Join(", ", stolen)}. Reap his body too"
                                    : $"{b.Name} falls! Your storage is full, so his shadows slip away. Reap his body", 4.5f);
    }
}

public partial class Enemy
{
    /// <summary>The rival necromancer's band this creature belongs to (him included), if any.</summary>
    public RivalBand Band;
    float _rvBolt = 1.2f, _rvRaise = 5f, _rvDrain = 7f, _rvBlink = 3f, _rvT;
    int _rvMove = -1;
    public readonly HashSet<string> RivalMovesUsed = new();   // for the autotest

    static readonly Color RivalRed = new(1f, 0.35f, 0.4f);
    static readonly string[] RivalMoveNames = { "Hex Bolts", "Raise Dead", "Soul Drain" };

    /// <summary>Under the truce: walk to where he wants to stand, and wait there.</summary>
    Vector2 TruceWalk(float dt)
    {
        if (Position.DistanceTo(Home) < 6) return Vector2.Zero;
        return _brain.Toward(Home, dt) * 0.8f;
    }

    Vector2 RivalAi(float dt)
    {
        var to = _target.Position - Position;
        float dist = to.Length();
        var dir = dist > 0.01f ? to / dist : Vector2.Right;
        _rvBolt -= dt; _rvRaise -= dt; _rvDrain -= dt; _rvBlink -= dt;
        if (_rvMove >= 0)
        {
            _mode = Mode.Windup;   // red pulse, standing still
            Pose = _rvMove == 1 ? 5 : 4;
            if ((_rvT -= dt) > 0) return Vector2.Zero;
            RivalCast(_rvMove);
            _rvMove = -1;
            Pose = -1;
            _mode = Mode.Recover;
            _modeTime = 0.3f;
            return Vector2.Zero;
        }
        if (_mode == Mode.Recover && _modeTime > 0) return Vector2.Zero;
        _mode = Mode.Chase;
        if (!TargetVisible) return _brain.Toward(_lastSeen, dt);
        int crowd = Area.Minions.Count(m => m.Position.DistanceTo(Position) < 28) + (Area.Player.Position.DistanceTo(Position) < 28 ? 1 : 0);
        if (crowd >= 2 && _rvBlink <= 0) { RivalBlink(); return Vector2.Zero; }
        int alive = Band?.Alive.Count() ?? 0;
        int cap = Math.Min(10, (Band?.Roster.Count ?? 4) + 2);
        if (_rvRaise <= 0 && alive < cap) StartRival(1, T(0.9f), 10f);
        else if (_rvDrain <= 0 && dist < 170) StartRival(2, T(1.0f), 9f);
        else if (_rvBolt <= 0 && dist < 230) StartRival(0, Def.Windup, Def.Cooldown * (0.9f + (float)Area.Rng.NextDouble() * 0.2f));
        if (_rvMove >= 0) return Vector2.Zero;
        if (dist > 150) return _brain.Toward(_target.Position, dt);
        if (dist < 85)
        {
            var away = (-dir + dir.Orthogonal() * _strafe * 0.5f).Normalized();
            if (!Nav.WalkLine(Area, Position, Position + away * 16)) { _strafe = -_strafe; away = dir.Orthogonal() * _strafe; }
            return away;
        }
        _strafeTimer -= dt;
        if (_strafeTimer <= 0) { _strafeTimer = 1f + (float)Area.Rng.NextDouble() * 1.5f; _strafe = -_strafe; }
        return dir.Orthogonal() * _strafe * 0.6f;
    }

    void StartRival(int move, float windup, float cooldown)
    {
        _rvMove = move;
        _rvT = windup;
        SpecialMoves++;
        RivalMovesUsed.Add(RivalMoveNames[move]);
        if (move == 0) _rvBolt = cooldown;
        else if (move == 1)
        {
            _rvRaise = cooldown;
            Area.FloatText(Position + new Vector2(0, -16), "Rise!", RivalRed);
        }
        else
        {
            _rvDrain = cooldown;
            var at = _target.Position + (_target is CharacterBody2D cb ? cb.Velocity * 0.25f : Vector2.Zero);
            float r = 26, dmg = Damage * 1.3f;
            Area.Telegraph(at, r, windup, () =>
            {
                if (Dead || !IsInstanceValid(this)) return;
                int caught = Area.Minions.Count(m => m.Position.DistanceTo(at) < r + 4) + (Area.Player.Position.DistanceTo(at) < r + 4 ? 1 : 0);
                Area.SpawnEffect(at, 1.6f, RivalRed);
                Area.HurtArea(at, r, dmg);
                if (caught > 0)
                {
                    float heal = MaxHp * 0.04f * Math.Min(3, caught);
                    Hp = Math.Min(MaxHp, Hp + heal);
                    Area.FloatText(Position, $"+{heal:0}", RivalRed);
                }
            }, RivalRed);
        }
    }

    void RivalCast(int move)
    {
        if (move == 0 && TargetVisible)
        {
            var aim = Lead(_target, 150).Normalized();
            for (int i = -1; i <= 1; i++)
                Area.SpawnProjectile(Position + new Vector2(0, -8), aim.Rotated(i * 0.22f) * 150, Damage, false, sprite: "hexbolt", glow: RivalRed);
        }
        else if (move == 1 && Band != null)
        {
            // Raise Dead: the bodies around him rise into his legion; with none, he calls skeletons from the ground.
            var bodies = Area.Corpses.Where(c => !c.Permanent && !Balance.C.IsUnique(c.Kind) && Balance.C.IsReapable(c.Kind) && c.Position.DistanceTo(Position) < 150)
                .OrderBy(c => c.Position.DistanceTo(Position)).Take(2).ToList();
            foreach (var c in bodies)
            {
                Area.Corpses.Remove(c);
                Area.SpawnBandMember(Band, c.Kind, c.Position, Math.Max(1, Level - 1));
                Area.SpawnEffect(c.Position, 1f, RivalRed);
                c.QueueFree();
            }
            for (int i = bodies.Count; i < 2; i++)
            {
                var at = Area.RandomWalkableNear(Position, 16, 40);
                Area.SpawnBandMember(Band, EnemyKind.Skeleton, at, Math.Max(1, Level - 2));
                Area.SpawnEffect(at, 1f, RivalRed);
            }
        }
    }

    /// <summary>Crowded: he vanishes and reappears a little way off, away from you.</summary>
    void RivalBlink()
    {
        _rvBlink = 5f;
        var best = Position;
        float far = -1;
        for (int i = 0; i < 6; i++)
        {
            var c = Area.RandomWalkableNear(Position, 60, 100);
            float d = c.DistanceTo(Area.Player.Position);
            if (d > far) { far = d; best = c; }
        }
        Area.SpawnEffect(Position, 1.1f, RivalRed);
        Position = best;
        Area.SpawnEffect(Position, 1.1f, RivalRed);
        RivalMovesUsed.Add("Blink");
        SpecialMoves++;
    }
}
