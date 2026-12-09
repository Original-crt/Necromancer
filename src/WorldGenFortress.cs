using System;
using System.Collections.Generic;
using Godot;

namespace Necromancer;

/// <summary>
/// Fortresses: a village hardened into a stronghold. A ring of ramparts (they stop shots and
/// sight) with an archer stationed on each corner tower, behind battlements you can shoot over, knights and guards in the yard, an armory
/// and a treasury. The gate stays shut: walk in wearing a disguise, or have a dungeon boss's shadow smash
/// one of the weak wall sections.
/// </summary>
public partial class WorldGen
{
    public const int FortressW = 48, FortressH = 40;

    static void BuildFortress(Structure s, Random rng)
    {
        int w = s.Size.X, h = s.Size.Y;
        var L = new Tile?[w, h];
        s.Layout = L;
        s.Name = FortressName(rng);
        int cx = w / 2;
        void Set(int x, int y, Tile t) { if (x >= 0 && y >= 0 && x < w && y < h) L[x, y] = t; }
        void Fill(int x0, int y0, int x1, int y1, Tile t) { for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) Set(x, y, t); }

        const int X0 = 3, Y0 = 3, X1 = 44, Y1 = 36;
        // The yard, then the curtain wall two tiles thick around it.
        Fill(X0, Y0, X1, Y1, Tile.Cobble);
        for (int y = Y0 + 2; y <= Y1 - 2; y++)
            for (int x = X0 + 2; x <= X1 - 2; x++)
                if (rng.NextDouble() < 0.08) Set(x, y, Tile.Dirt);
        Fill(X0, Y0, X1, Y0 + 1, Tile.Rampart);
        Fill(X0, Y1 - 1, X1, Y1, Tile.Rampart);
        Fill(X0, Y0, X0 + 1, Y1, Tile.Rampart);
        Fill(X1 - 1, Y0, X1, Y1, Tile.Rampart);

        // Corner towers: a raised platform behind battlements, where an archer keeps watch. Nobody can climb up,
        // but arrows and bolts fly over the battlements both ways: shoot the archers down.
        foreach (var (tx, ty) in new[] { (X0 - 2, Y0 - 2), (X1 - 3, Y0 - 2), (X0 - 2, Y1 - 3), (X1 - 3, Y1 - 3) })
        {
            Fill(tx, ty, tx + 5, ty + 5, Tile.Battlement);
            Fill(tx + 1, ty + 1, tx + 4, ty + 4, Tile.Cobble);
            s.Towers.Add(s.Origin + new Vector2I(tx + 2, ty + 3));
        }

        // The gate: shut, flanked by banners and braziers. The road ends at it.
        Fill(cx - 2, Y1 - 1, cx + 1, Y1 - 1, Tile.Cobble);
        Fill(cx - 2, Y1, cx + 1, Y1, Tile.Gate);    // a timber gate, barred: it stops shots like the walls
        for (int y = Y1 + 1; y < h; y++) { Set(cx - 1, y, Tile.Dirt); Set(cx, y, Tile.Dirt); }
        s.Door = s.Origin + new Vector2I(cx - 1, Y1 + 1);
        s.Entrance = s.Door + new Vector2I(0, 1);
        s.Arrival = s.Origin + new Vector2I(cx - 1, Y1 - 3);
        s.Props.Add((s.Origin + new Vector2I(cx - 4, Y1 + 1), Obj.Banner));
        s.Props.Add((s.Origin + new Vector2I(cx + 3, Y1 + 1), Obj.Banner));
        s.Props.Add((s.Origin + new Vector2I(cx - 3, Y1 + 2), Obj.Brazier));
        s.Props.Add((s.Origin + new Vector2I(cx + 2, Y1 + 2), Obj.Brazier));

        // Weak sections of wall a dungeon boss could bring down: the middle of the west and east walls, and
        // either side of the gate. The interactable stands just outside each.
        void Weak(Rect2I r, Vector2I outside) { s.Breaches.Add((new Rect2I(s.Origin + r.Position, r.Size), s.Origin + outside)); }
        Weak(new Rect2I(X0, 18, 2, 3), new Vector2I(X0 - 1, 19));
        Weak(new Rect2I(X1 - 1, 18, 2, 3), new Vector2I(X1 + 1, 19));
        Weak(new Rect2I(11, Y1 - 1, 3, 2), new Vector2I(12, Y1 + 1));
        Weak(new Rect2I(34, Y1 - 1, 3, 2), new Vector2I(35, Y1 + 1));

        // Armory, barracks and treasury along the north wall.
        var halls = new (Rect2I r, Obj obj)[]
        {
            (new Rect2I(9, 7, 6, 3), Obj.Blacksmith),
            (new Rect2I(21, 7, 6, 3), Obj.HouseSlate6),
            (new Rect2I(33, 7, 6, 3), Obj.Bank),
        };
        foreach (var (r, obj) in halls)
        {
            for (int x = r.Position.X; x < r.End.X; x++)
            {
                Set(x, r.Position.Y, Tile.Roof);
                Set(x, r.Position.Y + 1, Tile.Roof);
                Set(x, r.Position.Y + 2, Tile.HouseWall);
            }
            int doorX = r.Position.X + r.Size.X / 2;
            Set(doorX, r.Position.Y + 2, Tile.Door);
            s.Props.Add((s.Origin + new Vector2I(r.Position.X, r.Position.Y + 2), obj));
            var front = s.Origin + new Vector2I(doorX, r.Position.Y + 3);
            if (obj == Obj.Blacksmith) s.BlacksmithPos = front;
            else if (obj == Obj.Bank) s.BankPos = front;
            s.VillagerHomes.Add(front + Vector2I.Down);   // where the garrison musters
        }
        s.Props.Add((s.Origin + new Vector2I(16, 9), Obj.Anvil));
        s.Props.Add((s.Origin + new Vector2I(32, 9), Obj.GoldPile));
        foreach (var p in new[] { new Vector2I(8, 14), new Vector2I(39, 14), new Vector2I(8, 28), new Vector2I(39, 28) })
            s.Props.Add((s.Origin + p, Obj.Brazier));
        foreach (var p in new[] { new Vector2I(18, 7), new Vector2I(29, 7) })
            s.Props.Add((s.Origin + p, Obj.Banner));
        foreach (var p in new[] { new Vector2I(6, 22), new Vector2I(7, 22), new Vector2I(40, 22), new Vector2I(41, 23) })
            s.Props.Add((s.Origin + p, rng.Next(2) == 0 ? Obj.Crate : Obj.Barrel));
        s.ElderPos = s.Origin + new Vector2I(cx - 1, 20);   // the yard: where knights drill
    }

    static string FortressName(Random r)
    {
        string[] a = { "Iron", "Grim", "Dawn", "Raven", "Stone", "High", "Ash", "Oath", "Wolf", "Storm" };
        string[] b = { "hold", "watch", "guard", "keep", "wall", "gate", "fort", "spire" };
        return "Fort " + a[r.Next(a.Length)] + b[r.Next(b.Length)];
    }
}
