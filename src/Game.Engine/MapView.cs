using System.Numerics;
using Game.Core;
using Game.Core.Systems;
using Raylib_cs;

namespace Game.Engine;

// The map of the run, dark at first and filled in by walking: small in a corner, or large. North is always up.
public sealed partial class GameApp
{
    private Exploration _explored = null!;
    private bool _mapOpen; // large, with the run going on behind it
    private Texture2D _mapPicture;
    private (Exploration?, int, Content?) _mapPainted;
    private readonly Color[] _mapColors = new Color[Map.Size * Map.Size];

    // What the map tells apart, in the order of the list beside it.
    private static readonly StructureKind[] MapKinds = [StructureKind.Portal, StructureKind.Node, StructureKind.Backup, StructureKind.Guardian, StructureKind.Upload,
        StructureKind.Mining, StructureKind.Sync, StructureKind.Download, StructureKind.Quarantine, StructureKind.Pirate, StructureKind.Zip, StructureKind.Copier,
        StructureKind.Contact, StructureKind.Npc];

    // What is on the map now, for the list: a structure, or one of these.
    private const StructureKind HeroMark = (StructureKind)254, BossMark = (StructureKind)255;
    private readonly List<StructureKind> _found = [];

    /// <summary>Its side in virtual pixels; 0 when the person turned it off.</summary>
    private int MinimapSize => _profile.MapSize is > 0 and < 4 ? _content.Minimap.Sizes[_profile.MapSize - 1] : 0;

    /// <summary>Under the buttons on the right, or beside them where the window is low.</summary>
    private Rectangle MinimapArea => _view.Wide ? new(_view.Width - 30 - MinimapSize, 6, MinimapSize, MinimapSize) : new(_view.Width - 4 - MinimapSize, 75, MinimapSize, MinimapSize);

    private bool MinimapShown(Simulation sim) => MinimapSize > 0 && !_mapOpen && !sim.AnyDecision;

    /// <summary>Notes where everybody is. Call after steps of the simulation.</summary>
    private void Explore(Simulation sim)
    {
        foreach (PlayerState p in sim.Players) _explored.Follow(p.Index, p.Position, _content.Minimap.Sight);
    }

    /// <summary>
    /// The map during the run. A finger that opens it also needs the hand that plays, so the run waits; with a mouse or the
    /// keyboard it goes on, and so it does in co-op, where the others are playing.
    /// </summary>
    private void DrawMinimap(Simulation sim, int y)
    {
        if (sim.AnyDecision) return; // the cards need the room
        bool key = Raylib.IsKeyPressed(KeyboardKey.M);
        if (_mapOpen)
        {
            Rectangle large = OpenMapArea(y);
            DrawMap(sim, large, _content.Minimap.OpenOpacity, false);
            if (!_ui.Hit((int)large.X, (int)large.Y, (int)large.Width, (int)large.Height) && !key) return;
            Play("back");
            _mapOpen = false;
            return;
        }
        bool tapped = false;
        if (MinimapSize > 0)
        {
            Rectangle small = MinimapArea;
            DrawMap(sim, small, _content.Minimap.Opacity, true);
            if (!_platform.Touch) _font.Draw("M", small.X + 2, small.Y + small.Height - 11, Ui.Bright);
            tapped = _ui.Hit((int)small.X, (int)small.Y, (int)small.Width, (int)small.Height);
        }
        if (!tapped && !key) return;
        Play("tap");
        if (tapped && _input.Touched && !InCoop && _content.Minimap.TouchPauses != 0) _scene = Scene.Map;
        else _mapOpen = true;
    }

    /// <summary>The large map over the run: on the left of a wide window, so that the hero stays in sight.</summary>
    private Rectangle OpenMapArea(int y)
    {
        int bottom = _profile.FpsCorner == 3 ? 22 : 6;
        if (_debug) bottom += 34;
        int top = Math.Max(_view.Wide ? 36 : 75, y + 2);
        int side = _view.Wide ? Math.Min(_view.Height - bottom - top, _view.Width / 2 - 24) : Math.Min(_view.Height * 3 / 5 - top, _view.Width - 16);
        return new(_view.Wide ? 6 : 8, top, Math.Max(side, 80), Math.Max(side, 80));
    }

    /// <summary>The large map with the run stopped, and the names of what was found.</summary>
    private void DrawMapScreen()
    {
        if (_sim is not { } sim) { _scene = Scene.Title; return; }
        DrawWorld(sim, 1);
        int w = _view.Width, h = _view.Height, row = 12;
        bool wide = _view.Wide;
        Raylib.DrawRectangle(0, 0, w, h, Ui.Panel with { A = 200 });
        int side = wide ? Math.Min(h - 16, w - 180) : Math.Min(w - 16, h - 50 - 8 * row), left = wide ? 8 : (w - side) / 2, top = wide ? (h - side) / 2 : 34;
        DrawMap(sim, new(left, top, side, side), 1, false);

        int x = wide ? left + side + 12 : 12, y = wide ? 12 : 8, width = w - x - 12, mid = wide ? x + width / 2 : w / 2;
        _font.Center(sim.Area.Name, mid, y, Ui.Gold);
        _font.Center($"{_content.Text("explored")} {(int)(_explored.Share * 100)}%", mid, y + 12, Ui.Bright);
        y = wide ? y + 32 : top + side + 8;
        int bottom = h - (wide ? 26 : 18), rows = Math.Max(1, (bottom - y) / row);
        for (int i = 0; i < Math.Min(_found.Count, rows * 2); i++)
        {
            var at = new Vector2(x + 4 + i / rows * (width / 2), y + 5 + i % rows * row);
            MarkOnMap(_found[i], at, LargeMark, sim);
            string name = _found[i] switch
            {
                HeroMark => "map_Hero",
                BossMark => "map_Boss",
                StructureKind.Node or StructureKind.Backup or StructureKind.Guardian => "objective",
                _ => "map_" + _found[i],
            };
            _font.Draw(_content.Text(name), at.X + 8, at.Y - 5, Ui.Bright);
        }
        _font.Center(_content.Text("mapClose"), mid, h - 14, Ui.Soft);
        if (!_ui.Hit(0, 0, w, h) && !Raylib.IsKeyPressed(KeyboardKey.M)) return;
        Play("back");
        _scene = Scene.Play;
        _clock.Reset();
    }

    /// <summary>Paints the ground that was seen. Only when something changed, which is far from every frame.</summary>
    private void PaintMap(Simulation sim)
    {
        if (_mapPainted == (_explored, _explored.Version, _content)) return;
        _mapPainted = (_explored, _explored.Version, _content);
        Color dark = Shade(_content.Minimap.Dark), floor = Shade(_theme.MapFloor), wall = Shade(_theme.MapWall), ground = Shade(_theme.MapGround);
        for (int y = 0; y < Map.Size; y++)
            for (int x = 0; x < Map.Size; x++)
            {
                Color color = dark;
                if (_explored.Seen(x, y))
                {
                    color = sim.Map[x, y] switch { Tile.Cable => wall, Tile.Floor => floor, _ => ground };
                    bool edge = !Known(x - 1, y) || !Known(x + 1, y) || !Known(x, y - 1) || !Known(x, y + 1);
                    if (edge) color = Raylib.ColorLerp(dark, color, _content.Minimap.Edge);
                }
                _mapColors[y * Map.Size + x] = color;
            }
        if (_mapPicture.Id == 0)
        {
            Image blank = Raylib.GenImageColor(Map.Size, Map.Size, Color.Black);
            _mapPicture = Raylib.LoadTextureFromImage(blank);
            Raylib.UnloadImage(blank);
            Raylib.SetTextureFilter(_mapPicture, TextureFilter.Point);
        }
        Raylib.UpdateTexture(_mapPicture, _mapColors);

        // Beyond the border there is nothing to find.
        bool Known(int x, int y) => x < 0 || y < 0 || x >= Map.Size || y >= Map.Size || _explored.Seen(x, y);
    }

    private const float LargeMark = 1.9f;

    /// <summary>The map with what was found on it, which is noted in <see cref="_found"/>.</summary>
    private void DrawMap(Simulation sim, Rectangle area, float opacity, bool small)
    {
        PaintMap(sim);
        byte alpha = (byte)(opacity * 255);
        Raylib.DrawRectangleRec(new Rectangle(area.X - 1, area.Y - 1, area.Width + 2, area.Height + 2), Ui.Border with { A = alpha });
        Raylib.DrawTexturePro(_mapPicture, new Rectangle(0, 0, Map.Size, Map.Size), area, Vector2.Zero, 0, Color.White with { A = alpha });

        float unit = small ? 1 : LargeMark;
        _found.Clear();
        _found.Add(HeroMark);
        foreach (StructureKind kind in MapKinds)
            foreach (Structure s in sim.Map.Structures)
                if (s.Kind == kind && !s.Used && _explored.Seen(s.Position)) Put(kind, s.Position);
        foreach (Arch.Core.Entity entity in sim.Bosses)
            if (sim.World.IsAlive(entity) && sim.World.Get<Position>(entity).Value is var place && _explored.Seen(place)) Put(BossMark, place);
        foreach (PlayerState friend in sim.Players)
            if (friend.Index != sim.Local) Spot(On(friend.Position), 12, 1.9f * unit, PlayerColors[friend.Index]);
        MarkOnMap(HeroMark, On(_looks[sim.Local].Shown), unit, sim);

        Vector2 On(Vector2 place) => new(area.X + Math.Clamp(place.X / Map.Pixels, 0, 1) * area.Width, area.Y + Math.Clamp(place.Y / Map.Pixels, 0, 1) * area.Height);
        void Put(StructureKind kind, Vector2 place)
        {
            if (!_found.Contains(kind)) _found.Add(kind);
            MarkOnMap(kind, On(place), unit, sim);
        }
    }

    /// <summary>Towers are squares, people and things to buy or open are diamonds, the portal and the objectives are large and round. The hero points where the camera looks.</summary>
    private void MarkOnMap(StructureKind kind, Vector2 at, float unit, Simulation sim)
    {
        if (kind == BossMark) { Spot(at, 12, (2.4f + 0.5f * MathF.Sin((float)_now * 6)) * unit, Danger); return; }
        if (kind == HeroMark)
        {
            Vector2 way = ChaseView ? -ChaseBack : sim.Player.Facing;
            Arrow(4 * unit, Color.Black);
            Arrow(2.7f * unit, Color.White);
            return;
            void Arrow(float size, Color color)
            {
                Vector2 side = new Vector2(way.Y, -way.X) * size * 0.75f, back = at - way * size * 0.7f;
                Raylib.DrawTriangle(at + way * size, back + side, back - side, color);
            }
        }
        bool goal = kind is StructureKind.Portal or StructureKind.Node or StructureKind.Backup or StructureKind.Guardian;
        Spot(at, goal ? 12 : 4, (goal ? 2.1f : 1.8f) * unit, StructureColor(kind), StructureSystem.IsTower(kind) ? 45 : 0);
    }

    private static void Spot(Vector2 at, int sides, float size, Color color, float turn = 0)
    {
        Raylib.DrawPoly(at, sides, size + 0.8f, turn, Color.Black);
        Raylib.DrawPoly(at, sides, size, turn, color);
    }

    /// <summary>Where the words under the clock are centred: beside the small map when they are as low as it is.</summary>
    private int MessageMiddle(Simulation sim, int y) =>
        !_view.Wide && MinimapShown(sim) && y + 12 > MinimapArea.Y ? (int)(MinimapArea.X - 4) / 2 : _view.Width / 2;

    /// <summary>A mark of the screen's edge that would lie on the small map goes to its side.</summary>
    private Vector2 BesideMinimap(Simulation sim, Vector2 at)
    {
        Rectangle map = MinimapArea;
        const int room = 6;
        if (!MinimapShown(sim) || at.X < map.X - room || at.X > map.X + map.Width + room || at.Y < map.Y - room || at.Y > map.Y + map.Height + room) return at;
        return _view.Wide ? at with { Y = map.Y + map.Height + room } : at with { X = map.X - room };
    }
}
