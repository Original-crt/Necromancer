using System.Collections.Generic;
using Godot;

namespace Necromancer;

/// <summary>
/// Steering for one walker: heads straight for the goal when the way is clear, otherwise follows an
/// A* path (re-planned when the goal moves), and notices when it is stuck and routes around.
/// </summary>
public class Brain
{
    readonly Area _area;
    readonly CharacterBody2D _body;
    List<Vector2> _path = new();
    int _idx;
    Vector2I _goalTile = new(int.MinValue, 0);
    float _repath, _directCheck, _stuck, _unstick;
    bool _direct;
    Vector2 _lastPos, _sidestep;

    public Brain(Area area, CharacterBody2D body)
    {
        _area = area;
        _body = body;
        _repath = (float)area.Rng.NextDouble() * 0.3f;
    }

    /// <summary>Unit direction to walk this frame to make progress toward the goal.</summary>
    public Vector2 Toward(Vector2 goal, float dt)
    {
        var pos = _body.Position;
        _repath -= dt;
        _directCheck -= dt;
        if (_unstick > 0)
        {
            _unstick -= dt;
            return _sidestep;
        }
        if (_directCheck <= 0)
        {
            _directCheck = 0.15f;
            _direct = pos.DistanceTo(goal) < 220 && Nav.WalkLine(_area, pos, goal);
        }
        if (_direct)
        {
            _path.Clear();
            return Dir(pos, goal);
        }

        var gt = Area.ToTile(goal);
        if (_path.Count == 0 || _repath <= 0 || (gt != _goalTile && _repath < 0.4f))
        {
            _path = Nav.FindPath(_area, Area.ToTile(pos), gt);
            _idx = 0;
            _goalTile = gt;
            _repath = 0.7f + (float)_area.Rng.NextDouble() * 0.3f;
        }
        if (_path.Count == 0) return Dir(pos, goal);
        // Skip ahead to the furthest waypoint we can walk to directly (smooths the grid path).
        for (int look = 0; look < 3 && _idx < _path.Count - 1 && Nav.WalkLine(_area, pos, _path[_idx + 1]); look++) _idx++;
        if (_idx < _path.Count - 1 && pos.DistanceTo(_path[_idx]) < 3) _idx++;
        return Dir(pos, _path[_idx]);
    }

    /// <summary>Call after moving. If the body wanted to move but didn't, re-plan and sidestep.</summary>
    public void AfterMove(bool wantedToMove, float dt)
    {
        var pos = _body.Position;
        if (wantedToMove && pos.DistanceTo(_lastPos) < 0.15f) _stuck += dt;
        else _stuck = 0;
        _lastPos = pos;
        if (_stuck > 0.4f)
        {
            _stuck = 0;
            _repath = 0;
            _directCheck = 0;
            _direct = false;
            var v = _body.Velocity.LengthSquared() > 0.01f ? _body.Velocity.Normalized() : Vector2.Right;
            _sidestep = (_area.Rng.Next(2) == 0 ? v.Orthogonal() : -v.Orthogonal()) * 0.9f - v * 0.3f;
            _unstick = 0.25f;
        }
    }

    public void Reset()
    {
        _path.Clear();
        _repath = 0;
        _directCheck = 0;
    }

    static Vector2 Dir(Vector2 a, Vector2 b)
    {
        var d = b - a;
        return d.LengthSquared() > 0.01f ? d.Normalized() : Vector2.Zero;
    }
}
