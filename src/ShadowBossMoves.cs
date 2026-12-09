using System.Linq;
using Godot;

namespace Necromancer;

/// <summary>
/// A boss's shadow fights with that boss's own moves (BossAi), turned on your enemies: the Bone
/// Warden cleaves, raises bone spikes and fires a soul nova, the Brood Mother pounces and spits webs, and so on.
/// Like the hero shades it winds up without a warning marker, and it calls its own kind of allies as before.
/// Shades are never enraged, so every move is open from the start (the Mycelium Mother still only regrows when
/// hurt). The Cinder Lord never summoned, so his shadow does not either.
/// </summary>
public partial class Minion
{
    float _strikeT;   // how long the strike frames still show
    readonly float[] _bossShadeCd = { 1.5f, 3f, 4.5f, 6f };
    /// <summary>Autotest: the names of the boss moves this shade has used.</summary>
    public readonly System.Collections.Generic.HashSet<string> BossMovesUsed = new();

    /// <summary>Which of a style's four moves is its summon (-1: none).</summary>
    static int BossSummonMove(DungeonStyle s) => s switch
    {
        DungeonStyle.IceCave or DungeonStyle.Clockwork or DungeonStyle.Abbey => 3,
        DungeonStyle.Forge => -1,
        _ => 2,
    };

    bool BossShadeMove(Enemy enemy, float dist, Vector2 dir, bool clear, float dmg, float dt)
    {
        var v = Variant;
        var style = v.Style;
        int si = (int)style, summon = BossSummonMove(style);
        for (int i = 0; i < 4; i++) _bossShadeCd[i] -= dt;

        if (summon >= 0 && _moveTimer <= 0 && Summons < B.SummonCap)
        {
            // The boss's call (the warden's skeletons, the pharaoh's scarabs...), on your side now.
            _moveTimer = B.SummonCooldown;
            BossMovesUsed.Add(Enemy.BossMoveNames[si][summon]);
            Summon(v.Summon, Mathf.Min(v.Count, B.SummonCap - Summons));
            return false;
        }
        for (int i = 0; i < 4; i++)
        {
            if (i == summon || _bossShadeCd[i] > 0 || !BossShadeFits(style, i, dist, clear)) continue;
            _bossShadeCd[i] = Enemy.BossMoveCooldowns[si][i] * (0.85f + (float)Area.Rng.NextDouble() * 0.3f);
            BossMovesUsed.Add(Enemy.BossMoveNames[si][i]);
            BossShadeStart(style, i, enemy, dist, dir, dmg);
            return true;
        }
        return false;
    }

    bool BossShadeFits(DungeonStyle s, int i, float dist, bool clear) => (s, i) switch
    {
        (DungeonStyle.Catacomb, 0) => dist < 46,
        (DungeonStyle.Catacomb, 1) => dist < 170 && clear,
        (DungeonStyle.Catacomb, 3) => dist < 90,
        (DungeonStyle.Cave, 0) => dist > 30 && dist < 130 && clear,
        (DungeonStyle.Cave, 1) => dist < 160 && clear,
        (DungeonStyle.Cave, 3) => dist < 110,
        (DungeonStyle.Ruins, 0) => dist < 52,
        (DungeonStyle.Ruins, 1) => dist > 30 && dist < 170 && clear,
        (DungeonStyle.Ruins, 3) => dist < 90,
        (DungeonStyle.IceCave, 0) => dist < 110,
        (DungeonStyle.IceCave, 1) => dist < 170,
        (DungeonStyle.IceCave, 2) => dist < 70,
        (DungeonStyle.Pyramid, 0) => dist < 100,
        (DungeonStyle.Pyramid, 1) => dist < 170,
        (DungeonStyle.Pyramid, 3) => dist > 40 && dist < 200,
        (DungeonStyle.Forge, 0) => dist < 60,
        (DungeonStyle.Forge, 1) => dist < 170,
        (DungeonStyle.Forge, 2) => dist > 24 && dist < 170 && clear,
        (DungeonStyle.Forge, 3) => dist < 90,
        (DungeonStyle.Fungal, 0) => dist < 170,
        (DungeonStyle.Fungal, 1) => dist < 140,
        (DungeonStyle.Fungal, 3) => Hp < MaxHp * 0.5f,
        (DungeonStyle.Clockwork, 0) => dist < 220 && clear,
        (DungeonStyle.Clockwork, 1) => dist < 50,
        (DungeonStyle.Clockwork, 2) => dist < 220 && clear,
        (DungeonStyle.Abbey, 0) => dist > 40 && dist < 200,
        (DungeonStyle.Abbey, 1) => dist < 170,
        (DungeonStyle.Abbey, 2) => dist < 120,
        _ => false,
    };

    void BossShadeStart(DungeonStyle s, int i, Enemy enemy, float dist, Vector2 dir, float dmg)
    {
        var target = enemy.Position;
        Vector2 AimNow() => enemy.Dead ? dir : (enemy.Position - Position).Normalized();
        switch (s, i)
        {
            // the Bone Warden
            case (DungeonStyle.Catacomb, 0):
                Windup(0.5f, () => Smash(Position + AimNow() * 20, 30, dmg * 1.6f, AimNow()));
                break;
            case (DungeonStyle.Catacomb, 1):
                Windup(0.5f, () =>
                {
                    var d = AimNow();
                    for (int k = 0; k < 7; k++) ShadeBurst(Position + d * (24 + k * 20), 14, k * 0.09f, dmg * 1.3f);
                });
                break;
            case (DungeonStyle.Catacomb, 3):
                Windup(0.6f, () => ShadeNova(16, 85, dmg * 0.9f, "holy"));
                break;
            // the Brood Mother
            case (DungeonStyle.Cave, 0):
                Windup(0.4f, () => { if (!enemy.Dead) Charge(Aim(enemy, 300), Mathf.Max(30, ClearRun(Aim(enemy, 300), Mathf.Min(140, dist + 10))), 4.5f, dmg * 1.8f); });
                break;
            case (DungeonStyle.Cave, 1):
                Windup(0.35f, () =>
                {
                    var d = AimNow();
                    for (int k = 0; k < 3; k++)
                        Area.SpawnProjectile(Position + new Vector2(0, -12), d.Rotated((k - 1) * 0.25f) * 150, dmg * 0.7f, true, shadow: true, sprite: "spore", owner: this);
                    ShadeBurst(enemy.Dead ? target : enemy.Position, 22, 0.5f, dmg * 0.7f, slow: 0.45f);
                });
                break;
            case (DungeonStyle.Cave, 3):
                Windup(0.5f, () => { var d = AimNow(); for (int k = -2; k <= 2; k++) ShadeLane(d.Rotated(k * 0.32f), 110, 8, 0.1f, dmg * 1.1f); });
                break;
            // the Drowned Chief
            case (DungeonStyle.Ruins, 0):
                Windup(0.55f, () => Smash(Position, 44, dmg * 1.5f, AimNow()));
                break;
            case (DungeonStyle.Ruins, 1):
                Windup(0.5f, () => ShadeLane(AimNow(), 170, 11, 0.05f, dmg * 1.6f, slow: 0.5f));
                break;
            case (DungeonStyle.Ruins, 3):
                Windup(0.6f, () =>
                {
                    for (int k = 0; k < 6; k++) ShadeBurst(Position + Vector2.FromAngle(k * Mathf.Tau / 6) * 50, 22, 0.15f, dmg * 0.8f, slow: 0.5f);
                    ShadeBurst(enemy.Dead ? target : enemy.Position, 22, 0.25f, dmg, slow: 0.5f);
                });
                break;
            // the Rime Tyrant
            case (DungeonStyle.IceCave, 0):
                Windup(0.5f, () => { var d = AimNow(); for (int k = -1; k <= 1; k++) ShadeLane(d.Rotated(k * 0.28f), 120, 10, 0.05f, dmg * 1.1f, slow: 0.5f); });
                break;
            case (DungeonStyle.IceCave, 1):
                Windup(0.3f, () =>
                {
                    var at = enemy.Dead ? target : enemy.Position;
                    for (int k = 0; k < 7; k++)
                        ShadeBurst(at + (k == 0 ? Vector2.Zero : Vector2.FromAngle(k * 1.3f) * (20 + k * 6)), 14, 0.4f + k * 0.08f, dmg * 1.2f);
                });
                break;
            case (DungeonStyle.IceCave, 2):
                Windup(0.6f, () => { Smash(Position, 52, dmg * 1.7f, AimNow()); ShadeNova(12, 95, dmg * 0.8f, "iceshard"); });
                break;
            // the Sand Pharaoh
            case (DungeonStyle.Pyramid, 0):
                Windup(0.6f, () =>
                {
                    Area.SpawnEffect(Position, 3f, Violet);
                    foreach (var o in Foes(Position, 100)) o.Slow(0.55f, 3f);
                    ShadeNova(18, 70, dmg * 0.8f, "stone");
                });
                break;
            case (DungeonStyle.Pyramid, 1):
                Windup(0.3f, () => ShadeBurst(enemy.Dead ? target : enemy.Position + enemy.Velocity * 0.3f, 30, 0.6f, dmg * 2f, slow: 0.4f));
                break;
            case (DungeonStyle.Pyramid, 3):
                Windup(0.6f, () =>
                {
                    if (enemy.Dead) return;
                    var behind = enemy.Position + (enemy.Position - Position).Normalized() * 24;
                    if (!Area.Walkable(Area.ToTile(behind))) behind = Area.RandomWalkableNear(enemy.Position, 20, 40);
                    Blink(behind);
                    ShadeBurst(enemy.Position, 26, 0.1f, dmg * 1.5f);
                });
                break;
            // the Cinder Lord
            case (DungeonStyle.Forge, 0):
                Windup(0.6f, () => Smash(Position + AimNow() * 14, 40, dmg * 1.8f, AimNow()));
                break;
            case (DungeonStyle.Forge, 1):
                Windup(0.3f, () =>
                {
                    var at = enemy.Dead ? target : enemy.Position;
                    for (int k = 0; k < 4; k++)
                        ShadeBurst(at + (k == 0 ? Vector2.Zero : Vector2.FromAngle(k * Mathf.Tau / 3) * 30), 20, 0.5f + k * 0.12f, dmg * 1.5f);
                });
                break;
            case (DungeonStyle.Forge, 2):
                Windup(0.45f, () => { if (!enemy.Dead) Charge(Aim(enemy, 300), Mathf.Max(40, ClearRun(Aim(enemy, 300), 170)), 4.6f, dmg * 1.6f); });
                break;
            case (DungeonStyle.Forge, 3):
                Windup(0.5f, () => ShadeNova(14, 85, dmg, "fireball"));
                break;
            // the Mycelium Mother
            case (DungeonStyle.Fungal, 0):
                Windup(0.3f, () =>
                {
                    var at = enemy.Dead ? target : enemy.Position;
                    for (int k = 0; k < 6; k++)
                        ShadeBurst(k == 0 ? at : at + Vector2.FromAngle(k * Mathf.Tau / 5) * 34, 18, 0.6f, dmg * 1.1f);
                });
                break;
            case (DungeonStyle.Fungal, 1):
                Windup(0.5f, () => { var d = AimNow(); for (int k = -1; k <= 1; k++) ShadeLane(d.Rotated(k * 0.45f), 140, 8, 0.05f, dmg * 1.3f, slow: 0.6f); });
                break;
            case (DungeonStyle.Fungal, 3):
                Windup(1.5f, () =>
                {
                    float heal = MaxHp * 0.15f;
                    Hp = Mathf.Min(MaxHp, Hp + heal);
                    Area.SpawnEffect(Position, 2f, Violet);
                    Area.FloatText(Position + new Vector2(0, -36), $"+{heal:0}", Violet);
                });
                break;
            // the Brass Colossus
            case (DungeonStyle.Clockwork, 0):
                Windup(0.7f, () => ShadeLane(AimNow(), 230, 13, 0.05f, dmg * 2f));
                break;
            case (DungeonStyle.Clockwork, 1):
                Windup(0.45f, () => Smash(Position + AimNow() * 16, 32, dmg * 2f, AimNow()));
                break;
            case (DungeonStyle.Clockwork, 2):
                Windup(0.3f, () =>
                {
                    for (int k = 0; k < 3; k++)
                        GetTree().CreateTimer(k * 0.18f).Timeout += () =>
                        {
                            if (Dead || !IsInstanceValid(this)) return;
                            var d = enemy.Dead ? dir : Aim(enemy, 190);
                            Area.SpawnProjectile(Position + new Vector2(0, -16), d * 190, dmg * 1.2f, true, shadow: true, sprite: "stone", owner: this);
                        };
                });
                break;
            // the Hollow Abbot
            case (DungeonStyle.Abbey, 0):
                Windup(0.35f, () =>
                {
                    if (enemy.Dead) return;
                    var old = Position;
                    var spot = Area.RandomWalkableNear(enemy.Position, 20, 36);
                    Blink(spot);
                    foreach (var at in new[] { old, (old + spot) / 2, enemy.Position })
                        ShadeBurst(at, 18, 0.3f, dmg * 1.3f);
                });
                break;
            case (DungeonStyle.Abbey, 1):
                Windup(0.3f, () =>
                {
                    for (int k = 0; k < 4; k++)
                        ShadeBurst(enemy.Dead ? target : enemy.Position + enemy.Velocity * (0.25f + k * 0.2f), 18, 0.5f + k * 0.3f, dmg * 1.4f, slow: 0.6f);
                });
                break;
            case (DungeonStyle.Abbey, 2):
                Windup(0.45f, () =>
                {
                    ShadeNova(10, 80, dmg * 0.9f, "hexbolt");
                    if (!enemy.Dead) Area.SpawnProjectile(Position + new Vector2(0, -16), Aim(enemy, 140) * 140, dmg, true, shadow: true, sprite: "hexbolt", owner: this);
                });
                break;
        }
    }

    System.Collections.Generic.IEnumerable<Enemy> Foes(Vector2 at, float r) =>
        Area.Enemies.ToArray().Where(o => !o.Dead && !Area.Peaceful(o) && o.Position.DistanceTo(at) <= r + o.Radius);

    /// <summary>A heavy blow around a point: a slash, a shake and the hit.</summary>
    void Smash(Vector2 at, float r, float dmg, Vector2 dir)
    {
        Area.Entities.AddChild(new SlashFx { Position = (Position + new Vector2(0, -10)).Round(), Dir = dir, Radius = r, Tint = Violet });
        Area.SpawnEffect(at, r / 14f, Violet);
        Area.Game.Hud.Shake();
        HitArea(at, r, dmg);
    }

    /// <summary>A burst on the ground after a delay (bone spikes, icicles, eruptions...), with no warning marker.</summary>
    void ShadeBurst(Vector2 at, float r, float delay, float dmg, float slow = 0)
    {
        void Fire()
        {
            if (Dead || !IsInstanceValid(this)) return;
            Area.SpawnEffect(at, r / 14f, Violet);
            if (slow > 0) foreach (var o in Foes(at, r)) o.Slow(slow, 1.6f);
            HitArea(at, r, dmg);
        }
        if (delay <= 0) Fire();
        else GetTree().CreateTimer(delay).Timeout += Fire;
    }

    /// <summary>A lane out from the shade (a beam, breath, an anchor's throw) that strikes after a delay.</summary>
    void ShadeLane(Vector2 dir, float len, float half, float delay, float dmg, float slow = 0)
    {
        var from = Position;
        GetTree().CreateTimer(delay).Timeout += () =>
        {
            if (Dead || !IsInstanceValid(this)) return;
            for (float a = 16; a < len; a += 28) Area.SpawnEffect(from + dir * a, half / 10f, Violet);
            foreach (var o in Area.Enemies.ToArray())
            {
                if (o.Dead || Area.Peaceful(o)) continue;
                var rel = o.Position - from;
                float along = rel.Dot(dir);
                if (along <= 0 || along >= len || Mathf.Abs(rel.Cross(dir)) >= half + o.Radius) continue;
                if (slow > 0) o.Slow(slow, 1.6f);
                Area.DamageEnemy(o, dmg, DmgSource.Minion, this);
            }
        };
    }

    /// <summary>A ring of shots out from the shade.</summary>
    void ShadeNova(int n, float speed, float dmg, string sprite)
    {
        for (int k = 0; k < n; k++)
            Area.SpawnProjectile(Position + new Vector2(0, -14), Vector2.FromAngle(k * Mathf.Tau / n) * speed, dmg, true, shadow: true, sprite: sprite, owner: this);
    }

    void Blink(Vector2 to)
    {
        Area.SpawnEffect(Position, 2f, Violet);
        Position = to;
        Area.SpawnEffect(Position, 2f, Violet);
    }
}
