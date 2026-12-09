using System;
using Godot;

namespace Necromancer;

/// <summary>
/// The cracks on a fortress's weak wall section, so you can see where a boss's shadow could break in.
/// A zigzag fissure runs down the stones (wide in the middle, hairline at the ends) with short branches, a
/// couple of bricks have broken out, and chips of mortar lie at the foot of the wall. Removed when the wall
/// comes down.
/// </summary>
public partial class WallCracks : Node2D
{
    public Vector2I SizeTiles = new(2, 2);
    public int Seed;

    static readonly Color Seam = new(0.04f, 0.03f, 0.06f, 0.95f);
    static readonly Color Shade = new(0.1f, 0.09f, 0.13f, 0.6f);
    static readonly Color Lip = new(0.72f, 0.7f, 0.8f, 0.32f);

    public override void _Draw()
    {
        var rng = new Random(Seed);
        int w = SizeTiles.X * Tiles.Size, h = SizeTiles.Y * Tiles.Size;
        int fissures = SizeTiles.X >= 3 ? 2 : 1;
        for (int f = 0; f < fissures; f++)
        {
            // The main fissure: top to bottom in short zigzag runs.
            float x = w * (fissures == 1 ? 0.5f : 0.3f + f * 0.4f) + rng.Next(-3, 4);
            var p = new Vector2(x, 0);
            int dir = rng.Next(2) == 0 ? -1 : 1;
            while (p.Y < h - 1)
            {
                int run = rng.Next(3, 7);
                dir = -dir;
                for (int s = 0; s < run && p.Y < h - 1; s++)
                {
                    p += new Vector2(dir * (rng.NextDouble() < 0.6 ? 1 : 0), 1);
                    p.X = Mathf.Clamp(p.X, 2, w - 3);
                    float mid = 1 - Mathf.Abs(p.Y / h - 0.5f) * 2;   // 1 in the middle, 0 at the ends
                    Seam1(p, mid > 0.35f ? 2 : 1);
                }
                if (rng.NextDouble() < 0.45) Branch(rng, p, rng.Next(2) == 0 ? -1 : 1, rng.Next(5, 11), w, h);
            }
        }
        // A couple of bricks broken out of the face.
        for (int i = 0; i < 1 + SizeTiles.X / 2; i++)
        {
            var at = new Vector2(rng.Next(2, w - 7), rng.Next(3, h - 6));
            DrawRect(new Rect2(at, new Vector2(5, 3)), Seam);
            DrawRect(new Rect2(at + new Vector2(0, 3), new Vector2(5, 1)), Lip);       // lit lower lip
            DrawRect(new Rect2(at + new Vector2(5, 0), new Vector2(1, 3)), Lip);
            DrawRect(new Rect2(at + new Vector2(-1, -1), new Vector2(6, 1)), Shade);   // shadow over the top
        }
        // Chips of mortar fallen at the foot of the wall.
        for (int i = 0; i < 3 + SizeTiles.X; i++)
        {
            var at = new Vector2(rng.Next(1, w - 2), h + rng.Next(0, 3));
            DrawRect(new Rect2(at, new Vector2(rng.Next(1, 3), 1)), Shade);
            DrawRect(new Rect2(at + new Vector2(0, -1), Vector2.One), Lip);
        }
    }

    void Seam1(Vector2 p, int width)
    {
        DrawRect(new Rect2(p, new Vector2(width, 1)), Seam);
        DrawRect(new Rect2(p + new Vector2(width, 0), Vector2.One), Lip);    // the pale chipped edge, lit from the left
        DrawRect(new Rect2(p + new Vector2(-1, 0), Vector2.One), Shade);
    }

    void Branch(Random rng, Vector2 p, int side, int len, int w, int h)
    {
        for (int s = 0; s < len; s++)
        {
            p += new Vector2(side, rng.NextDouble() < 0.45 ? 1 : 0);
            if (p.X < 1 || p.X >= w - 1 || p.Y >= h - 1) return;
            Seam1(p, 1);
        }
    }
}
