using System.Numerics;
using Game.Engine;
using Raylib_cs;

namespace Game.Switch;

/// <summary>Turns raylib's touch points into the pointer events the game already uses on the web.</summary>
internal sealed class TouchInput(GameApp app)
{
    private const int Most = 16;
    private readonly int[] _ids = new int[Most];
    private readonly Vector2[] _last = new Vector2[Most];
    private readonly bool[] _seen = new bool[Most];
    private int _count;

    public void Poll(double now)
    {
        int points = Math.Min(Raylib.GetTouchPointCount(), Most);
        for (int i = 0; i < _count; i++) _seen[i] = false;
        for (int i = 0; i < points; i++)
        {
            int id = Raylib.GetTouchPointId(i);
            Vector2 at = Raylib.GetTouchPosition(i);
            int slot = Find(id);
            if (slot < 0)
            {
                if (_count >= Most) continue;
                slot = _count++;
                _ids[slot] = id;
                _last[slot] = at;
                _seen[slot] = true;
                app.Pointer(0, at.X, at.Y, now, id, false);
            }
            else
            {
                _seen[slot] = true;
                if (at != _last[slot])
                {
                    _last[slot] = at;
                    app.Pointer(1, at.X, at.Y, now, id, false);
                }
            }
        }
        for (int i = _count - 1; i >= 0; i--)
        {
            if (_seen[i]) continue;
            app.Pointer(2, _last[i].X, _last[i].Y, now, _ids[i], false);
            _count--;
            if (i != _count)
            {
                _ids[i] = _ids[_count];
                _last[i] = _last[_count];
                _seen[i] = _seen[_count];
            }
        }
    }

    private int Find(int id)
    {
        for (int i = 0; i < _count; i++) if (_ids[i] == id) return i;
        return -1;
    }
}
