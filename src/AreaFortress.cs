using System;
using System.Linq;
using Godot;

namespace Necromancer;

/// <summary>
/// Fortresses: a garrison of knights, guards and tower archers behind ramparts. The gate opens only
/// to a disguise; otherwise a dungeon boss's shadow can smash a weak section of wall. Kill the whole garrison
/// and the armory and treasury are yours.
/// </summary>
public partial class Area
{
    public static int FortressKnights(Structure s) => B.FortressKnights + s.Level / 5;
    public static int FortressGuards(Structure s) => B.FortressGuards;
    public static int FortressArchers(Structure s) => s.Towers.Count + 2;

    /// <summary>A shade strong enough to bring down a wall: a dungeon boss (or the Dawnblade himself).</summary>
    public Minion WallBreaker => Minions.FirstOrDefault(m => !m.Dead && m.Mega && !m.Shade.Risen && m.Position.DistanceTo(Player.Position) < 200);

    readonly System.Collections.Generic.Dictionary<(Structure, int), WallCracks> _wallCracks = new();
    /// <summary>The cracks drawn on a weak wall section that still stands (null once it is down).</summary>
    public WallCracks CracksOn(Structure s, int idx) => _wallCracks.TryGetValue((s, idx), out var c) && IsInstanceValid(c) ? c : null;

    void PopulateFortress(Structure s)
    {
        // Smashed walls stay smashed.
        for (int i = 0; i < s.Breaches.Count; i++)
            if ((s.Breached & (1 << i)) != 0) Rubble(s.Breaches[i].wall);

        // The gate: a disguise walks you in; from inside you can always slip out.
        var gate = AddInteractable(ToWorld(s.Door), "", _ =>
        {
            if (Conquered(s) || (Run.Disguised && !s.Alarmed))
            {
                Game.Teleport(s.Arrival);
                Game.Hud.Banner(Conquered(s) ? $"{s.Name} is yours" : "The sentries wave you through. Mind the mask", 2.5f);
            }
            else Game.Hud.ShowDialogue(s.Alarmed
                ? "The gate is barred and the archers are watching. Break a wall with a dungeon boss, or come back another way."
                : $"The gate of {s.Name} is shut. Only friends of the crown get in: wear a disguise, or bring a dungeon boss to smash the walls.");
        });
        gate.Dynamic = () => Conquered(s) || (Run.Disguised && !s.Alarmed) ? $"Enter {s.Name}" : $"{s.Name} (level {s.Level}): the gate is shut";
        s.Spawned.Add(gate);
        s.Spawned.Add(AddInteractable(ToWorld(s.Arrival + Vector2I.Down), "Leave through the gate", _ => Game.Teleport(s.Entrance)));

        // Weak wall sections, each a target for a boss's shadow.
        for (int i = 0; i < s.Breaches.Count; i++)
        {
            int idx = i;
            if ((s.Breached & (1 << idx)) != 0) continue;
            var (wall, outside) = s.Breaches[idx];
            var cracks = new WallCracks { Position = ToWorld(wall.Position) - new Vector2(Tiles.Size / 2f, Tiles.Size / 2f), SizeTiles = wall.Size, Seed = HashCode.Combine(wall.Position.X, wall.Position.Y) };
            Entities.AddChild(cracks);
            s.Spawned.Add(cracks);
            _wallCracks[(s, idx)] = cracks;
            var it = AddInteractable(ToWorld(outside), "", self =>
            {
                var brute = WallBreaker;
                if (brute == null) { Game.Hud.ShowDialogue("The mortar here is cracked, but you would need something huge to bring it down. A dungeon boss's shadow, say."); return; }
                self.Enabled = false;
                BreakWall(s, idx, brute);
            });
            it.Dynamic = () => WallBreaker is { } b ? $"Order {b.Called} to smash the wall" : "Cracked wall";
            s.Spawned.Add(it);
        }

        AddFortressShops(s);

        // The garrison. Archers keep to their towers; knights and guards hold the yard.
        var rng = new Random(HashCode.Combine(s.Region.X, s.Region.Y, 78));
        int lvl = s.Level;
        var yard = ToWorld(s.ElderPos);
        for (int i = s.ArchersKilled; i < FortressArchers(s); i++)
        {
            var post = i < s.Towers.Count ? ToWorld(s.Towers[i]) : RandomWalkableNear(ToWorld(s.Arrival), 10, 40, rng);
            var a = SpawnEnemy(EnemyKind.Archer, post, lvl, s);
            a.Stationed = i < s.Towers.Count;
            s.Spawned.Add(a);
        }
        for (int i = s.KnightsKilled; i < FortressKnights(s); i++)
            s.Spawned.Add(SpawnEnemy(EnemyKind.Knight, RandomWalkableNear(yard, 10, 90, rng), lvl, s));
        for (int i = s.GuardsKilled; i < FortressGuards(s); i++)
        {
            var home = ToWorld(s.VillagerHomes[i % s.VillagerHomes.Count]);
            s.Spawned.Add(SpawnEnemy(Enemy.GuardKindFor(s, i), RandomWalkableNear(home, 4, 40, rng), lvl, s));
        }
    }

    /// <summary>The boss's shadow strides to the wall and brings a section of it down. The garrison takes up arms.</summary>
    public void BreakWall(Structure s, int idx, Minion brute)
    {
        var (wall, outside) = s.Breaches[idx];
        var centre = ToWorld(wall.Position) + (Vector2)wall.Size * Tiles.Size / 2f - new Vector2(Tiles.Size / 2f, Tiles.Size / 2f);
        brute.Position = ToWorld(outside) + (ToWorld(outside) - centre).Normalized() * 14;
        brute.AbilityUses++;
        SpawnEffect(centre, 2.4f, new Color(0.7f, 0.45f, 1f));
        Game.Hud.Shake();
        GetTree().CreateTimer(0.5f).Timeout += () =>
        {
            if (!s.Active) return;
            s.Breached |= 1 << idx;
            Rubble(wall);
            if (_wallCracks.Remove((s, idx), out var cracks) && IsInstanceValid(cracks)) cracks.QueueFree();
            SpawnEffect(centre, 3.4f, new Color(0.85f, 0.8f, 0.7f));
            Burst.Spawn(Entities, centre, new Color(0.75f, 0.7f, 0.6f), 30, 90, 0.8f, up: true, tex: Atmosphere.Dot);
            Game.Hud.Shake();
            RaiseAlarm(s, $"{brute.Called} smashes through the wall of {s.Name}! The garrison takes up arms");
        };
    }

    void Rubble(Rect2I wall)
    {
        for (int y = wall.Position.Y; y < wall.End.Y; y++)
            for (int x = wall.Position.X; x < wall.End.X; x++)
                SetTile(new Vector2I(x, y), Tile.Dirt);
    }

    /// <summary>The armory and the treasury: only once the whole garrison is dead.</summary>
    void AddFortressShops(Structure s)
    {
        string Left() => $"{HumansLeft(s)} of the garrison still stand";
        var armory = AddInteractable(ToWorld(s.BlacksmithPos), "", _ =>
        {
            if (s.SmithLooted) { Game.Hud.ShowDialogue("The racks are bare."); return; }
            if (!Conquered(s)) { Game.Hud.ShowDialogue($"The armory is locked and guarded. Kill the whole garrison of {s.Name} first ({Left()})."); return; }
            s.SmithLooted = true;
            var rng = new Random(HashCode.Combine(s.Region.X, s.Region.Y, 32));
            var item = ItemGen.Roll(rng, Math.Max(s.Level, Run.Level), Rarity.Rare, 2 + s.Level / 4f);
            SpawnEffect(ToWorld(s.BlacksmithPos), 1.2f, new Color(1f, 0.6f, 0.25f));
            Game.OfferItems("The fortress armory. The best of it is yours", new System.Collections.Generic.List<Item> { item });
        });
        armory.Dynamic = () => s.SmithLooted ? "Armory (looted)" : Conquered(s) ? "Loot the armory" : "Armory (locked)";
        s.Spawned.Add(armory);

        var treasury = AddInteractable(ToWorld(s.BankPos), "", _ =>
        {
            if (s.BankLooted) { Game.Hud.ShowDialogue("The strongboxes lie open and empty."); return; }
            if (!Conquered(s)) { Game.Hud.ShowDialogue($"The treasury is bolted shut. Kill the whole garrison of {s.Name} first ({Left()})."); return; }
            s.BankLooted = true;
            int gold = FortressGold(s);
            Run.Gold += gold;
            SpawnEffect(ToWorld(s.BankPos), 1.6f, new Color(1f, 0.85f, 0.3f));
            FloatText(ToWorld(s.BankPos), $"+{gold} gold", new Color(1f, 0.85f, 0.3f));
            Game.Hud.Banner($"You empty the treasury of {s.Name}: {gold} gold", 2.5f);
        });
        treasury.Dynamic = () => s.BankLooted ? "Treasury (empty)" : Conquered(s) ? "Raid the treasury" : "Treasury (bolted)";
        s.Spawned.Add(treasury);
    }

    public static int FortressGold(Structure s) => B.FortressGoldBase + B.FortressGoldPerLevel * s.Level;
}
