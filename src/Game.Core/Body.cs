using System.Numerics;

namespace Game.Core;

/// <summary>One part of a big body seen from above: an oblong on the floor, turned by its own angle, that turns with the body.</summary>
public readonly struct Box
{
    /// <summary>The middle, half the size and the two sides of the oblong, in the body's own space: x to its side, y where it looks.</summary>
    public readonly Vector2 Middle, Half, Side, Front;

    /// <param name="row">Middle to the side, middle to the front, width, length and turn in degrees, as bosses.json writes it.</param>
    public Box(float[] row)
    {
        (Middle, Half) = (new Vector2(row[0], row[1]), new Vector2(row[2], row[3]) / 2);
        (float sin, float cos) = DetMath.SinCos(row[4] * MathF.PI / 180);
        (Side, Front) = (new Vector2(cos, sin), new Vector2(-sin, cos));
    }

    public Vector2 Corner(int index) => Middle + Side * (Half.X * (index is 0 or 3 ? -1 : 1)) + Front * (Half.Y * (index < 2 ? -1 : 1));
}

/// <summary>Where a body stands and what it is made of: one circle or, for the big ones, boxes that turn with it. The same shape takes the blows and hurts to touch.</summary>
public readonly struct Body
{
    public readonly Vector2 Position;
    /// <summary>The circle; with boxes, only the distance from its middle to where others aim at.</summary>
    public readonly float Radius;
    private readonly Box[]? _boxes;
    private readonly float _scale;
    private readonly Vector2 _side, _front;

    public Body(Vector2 position, float radius) => (Position, Radius) = (position, radius);

    public Body(Vector2 position, float radius, Box[] boxes, float scale, float yaw) : this(position, radius)
    {
        if (boxes.Length == 0) return;
        (_boxes, _scale) = (boxes, scale);
        (float sin, float cos) = DetMath.SinCos(yaw);
        (_side, _front) = (new Vector2(cos, -sin), new Vector2(sin, cos));
    }

    public bool Boxed => _boxes is not null;

    /// <summary>From the middle to its farthest corner.</summary>
    public float Extent => Most(corner => DetMath.Length(corner));

    /// <summary>How far it reaches to each side of where it looks.</summary>
    public float Wide => Most(corner => MathF.Abs(corner.X));
    /// <summary>How far it reaches ahead.</summary>
    public float Long => Most(corner => corner.Y);

    private float Most(Func<Vector2, float> of)
    {
        if (_boxes is null) return Radius;
        float most = 0;
        foreach (Box box in _boxes) for (int i = 0; i < 4; i++) most = MathF.Max(most, of(box.Corner(i)));
        return most * _scale;
    }

    private Vector2 Own(Vector2 way) => new Vector2(Vector2.Dot(way, _side), Vector2.Dot(way, _front)) / _scale;

    /// <summary>A place in the body's own space, on the map.</summary>
    public Vector2 Out(Vector2 own) => Position + (_side * own.X + _front * own.Y) * _scale;

    /// <summary>How far a place is from the edge of the body; 0 inside boxes, below 0 inside the circle.</summary>
    public float Gap(Vector2 place)
    {
        if (_boxes is null) return DetMath.Distance(place, Position) - Radius;
        Vector2 own = Own(place - Position);
        float least = float.MaxValue;
        foreach (Box box in _boxes)
        {
            Vector2 to = own - box.Middle, over = new(MathF.Abs(Vector2.Dot(to, box.Side)) - box.Half.X, MathF.Abs(Vector2.Dot(to, box.Front)) - box.Half.Y);
            least = MathF.Min(least, Vector2.Max(over, Vector2.Zero).LengthSquared());
        }
        return DetMath.Sqrt(least) * _scale;
    }

    /// <summary>How far it is for those who aim or reach by distance: to its middle or, with boxes, as if its nearest side were that of a circle.</summary>
    public float Far(Vector2 place) => _boxes is null ? DetMath.Distance(place, Position) : Gap(place) + Radius;

    public float FarSquared(Vector2 place)
    {
        if (_boxes is null) return Vector2.DistanceSquared(place, Position);
        float far = Far(place);
        return far * far;
    }

    public bool Touches(Vector2 place, float radius) => _boxes is null
        ? Vector2.DistanceSquared(place, Position) <= (radius + Radius) * (radius + Radius)
        : Gap(place) <= radius;

    /// <summary>How far its farthest part is.</summary>
    public float Rim(Vector2 place)
    {
        if (_boxes is null) return DetMath.Distance(place, Position) + Radius;
        float most = 0;
        foreach (Box box in _boxes) for (int i = 0; i < 4; i++) most = MathF.Max(most, Vector2.DistanceSquared(place, Out(box.Corner(i))));
        return DetMath.Sqrt(most);
    }

    /// <summary>Whether a straight ray this wide to each side crosses it.</summary>
    public bool Crossed(Vector2 from, Vector2 way, float length, float half)
    {
        Vector2 to = Position - from;
        if (_boxes is null)
        {
            float along = Vector2.Dot(to, way);
            return along > 0 && along < length && DetMath.Length(to - way * along) < Radius + half;
        }
        Vector2 start = Own(-to), run = Own(way * length);
        foreach (Box box in _boxes)
        {
            Vector2 at = start - box.Middle, room = box.Half + new Vector2(half / _scale);
            float enter = 0, leave = 1;
            if (Slab(Vector2.Dot(at, box.Side), Vector2.Dot(run, box.Side), room.X, ref enter, ref leave) &&
                Slab(Vector2.Dot(at, box.Front), Vector2.Dot(run, box.Front), room.Y, ref enter, ref leave)) return true;
        }
        return false;
    }

    /// <summary>Cuts the part of a line that lies between two walls; false when nothing is left.</summary>
    private static bool Slab(float at, float run, float half, ref float enter, ref float leave)
    {
        if (MathF.Abs(run) < 1e-6f) return MathF.Abs(at) <= half;
        float a = (-half - at) / run, b = (half - at) / run;
        enter = MathF.Max(enter, MathF.Min(a, b));
        leave = MathF.Min(leave, MathF.Max(a, b));
        return enter <= leave;
    }
}
