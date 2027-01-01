using System.Numerics;
using Game.Core;
using Raylib_cs;

namespace Game.Engine;

// The pieces that every menu is made of, taken from the pause: one sheet with a frame, sections in small coloured letters,
// thin lines between them and a row of buttons at its foot. How to use them is in docs/DESIGN_SYSTEM.md.
public sealed partial class GameApp
{
    /// <summary>Where things go on the sheet of a menu. Foot is the top of the row of buttons, and Bottom the last pixel for everything else.</summary>
    private readonly record struct Sheet(int Left, int Right, int Top, int Bottom, int Foot)
    {
        public int Width => Right - Left;
        public int Height => Bottom - Top;
        public int Middle => (Left + Right) / 2;
    }

    private const int TitleGap = 12, SectionGap = 9;

    /// <summary>The buttons at the foot: tall enough for a finger, or low where a mouse or a controller chooses.</summary>
    private int FootHeight => _platform.Compact ? 20 : 24;
    private Sheet _sheet;

    /// <summary>The sheet of this window. The pause has the same measures.</summary>
    private Sheet Measure()
    {
        int side = _view.Wide ? 16 : 14, title = _view.Wide ? 16 : _view.Height < 360 ? 14 : 30, foot = _view.Height - 20 - FootHeight;
        // On a large screen the sheet stops growing and stays in the middle, so that nothing ends up far from the rest.
        Graphics g = _content.Graphics;
        if (_view.Wide && _platform.Compact)
        {
            side = Math.Max(side, (_view.Width - g.MenuWidth) / 2);
            int spare = Math.Max(0, (_view.Height - g.MenuHeight) / 2);
            (title, foot) = (title + spare, foot - spare);
        }
        return _sheet = new Sheet(side, _view.Width - side, title + TitleGap, foot - 5, foot);
    }

    /// <summary>The frame, the panel and the title. A window is left open in the panel for each body of the scene, which is drawn below it.</summary>
    private Sheet OpenSheet(string title, Color? color = null, string note = "", float keep = 0, byte alpha = 232, params ReadOnlySpan<Rectangle> windows)
    {
        FitSmall();
        Sheet s = Measure();
        int top = s.Top - TitleGap - 8;
        int left = s.Left - (_view.Wide ? 8 : 6);
        Rectangle frame = new(left, top, _view.Width - 2 * left, s.Foot + FootHeight + 6 - top);
        PanelAround(frame, Ui.Panel with { A = alpha }, windows);
        Raylib.DrawRectangleLinesEx(frame, 1, Ui.Border);
        if (note != "") keep = SmallWidth(note) + 6;
        // Beside what is at the right end, the title moves aside only when it would touch it.
        float half = MathF.Min(GameFont.Width(title), s.Width - keep) / 2, middle = MathF.Min(s.Middle, s.Right - keep - half);
        _font.CenterWithin(title, middle, s.Top - TitleGap - 3, half * 2, color ?? Ui.Gold);
        if (note != "") _smallFont.Draw(note, s.Right - SmallWidth(note), s.Top - TitleGap - 1.5f, Ui.Gold);
        return s;
    }

    /// <summary>A panel with holes in it.</summary>
    private static void PanelAround(Rectangle box, Color fill, ReadOnlySpan<Rectangle> holes)
    {
        if (holes.Length == 0) { Raylib.DrawRectangleRec(box, fill); return; }
        // Cut at every edge of a hole; the pieces outside all of them are filled, whole rows at a time.
        List<float> rows = [box.Y, box.Y + box.Height];
        foreach (Rectangle h in holes) { rows.Add(Math.Clamp(h.Y, box.Y, box.Y + box.Height)); rows.Add(Math.Clamp(h.Y + h.Height, box.Y, box.Y + box.Height)); }
        rows.Sort();
        for (int i = 1; i < rows.Count; i++)
        {
            float y = rows[i - 1], high = rows[i] - y, x = box.X;
            if (high <= 0) continue;
            while (x < box.X + box.Width)
            {
                // The next hole of this row to the right of what is filled.
                Rectangle? next = null;
                foreach (Rectangle h in holes)
                    if (h.Y <= y && h.Y + h.Height >= y + high && h.X + h.Width > x && (next is not { } n || h.X < n.X)) next = h;
                float until = next is { } hole ? hole.X : box.X + box.Width;
                if (until > x) Raylib.DrawRectangleRec(new Rectangle(x, y, until - x, high), fill);
                x = next is { } past ? past.X + past.Width : until;
            }
        }
    }

    /// <summary>A line between two parts of a sheet, as thin as the screen can draw well.</summary>
    private static void Divide(float x, float y, float length, bool upright = false) =>
        Raylib.DrawRectangleRec(upright ? new Rectangle(x, y, 0.5f, length) : new Rectangle(x, y, length, 0.5f), PauseLine);

    /// <summary>The name of a part of the sheet, in small letters, with what it counts at the other end. Returns where its things begin.</summary>
    private int Section(string title, float x, float y, float width, Color? color = null, string count = "")
    {
        _smallFont.Draw(title, x, y, color ?? Ui.Gold);
        if (count != "") _smallFont.Draw(count, x + width - SmallWidth(count), y, Ui.Soft);
        return (int)y + SectionGap;
    }

    /// <summary>Text that explains, in small letters, as far as it fits. Returns where the next thing goes.</summary>
    private int Explain(string text, float x, float y, float width, Color? color = null, float bottom = float.MaxValue)
    {
        int most = Math.Max(0, (int)((bottom - y) / SmallLine));
        return (int)MathF.Ceiling(Small(SmallWrap(text, width).Take(most), x, y, color ?? Ui.Soft));
    }

    // ---- The foot of the sheet: going back on the left, going on at the right ----

    /// <summary>A third of the foot lying down, as in the pause. Standing up, a small way back and the rest.</summary>
    private int FootThird => _view.Wide ? (_sheet.Width - 8) / 3 : 52;
    private int FootBackWidth => _view.Wide && _platform.Compact ? 80 : FootThird;

    private bool FootBack() => _ui.Button(_sheet.Left, _sheet.Foot, FootBackWidth, FootHeight, _content.Text("back"));

    /// <summary>What the screen is for. Whole takes also the middle, where nothing else is.</summary>
    private bool FootGo(string label, Color? border, bool whole = true)
    {
        int x = !_view.Wide || whole ? _sheet.Left + FootBackWidth + 4 : _sheet.Right - FootThird;
        return _ui.Button(x, _sheet.Foot, _sheet.Right - x, FootHeight, label, border);
    }

    /// <summary>The pages of a list, at the right of the foot. Returns the one to show.</summary>
    private int FootPages(int page, int pages)
    {
        page = Math.Clamp(page, 0, pages - 1);
        if (pages < 2) return page;
        const int arrow = 28;
        int right = _sheet.Right, y = _sheet.Foot;
        if (_ui.Button(right - 2 * arrow - 32, y, arrow, FootHeight, "<<")) { Play("select"); page = (page + pages - 1) % pages; }
        _font.CenterIn($"{page + 1}/{pages}", right - arrow - 32, y, 32, FootHeight, Ui.Bright);
        if (_ui.Button(right - arrow, y, arrow, FootHeight, ">>")) { Play("select"); page = (page + 1) % pages; }
        return page;
    }

    // ---- Rows of options, in one or two columns with a name each ----

    private int _rowColumn, _rowAt, _rowPitch;

    /// <summary>How far apart the rows go, for the most that a column has. Phones get the taller ones.</summary>
    private void FitRows(int rows, int titles, int least = 15)
    {
        int room = _sheet.Height - titles * (SectionGap + 2);
        _rowPitch = Math.Clamp(room / Math.Max(1, rows), least, _platform.Compact ? 20 : _view.Wide ? 23 : 26);
        (_rowColumn, _rowAt) = (-1, _sheet.Top);
    }

    private int RowWidth => _view.Wide ? (_sheet.Width - 12) / 2 : _sheet.Width;
    private int RowLeft => _view.Wide && _rowColumn > 0 ? _sheet.Right - RowWidth : _sheet.Left;

    /// <summary>Starts a named group of rows: a column of its own lying down, under the one before standing up.</summary>
    private void RowGroup(string title, Color? color = null)
    {
        _rowColumn++;
        if (_view.Wide)
        {
            _rowAt = _sheet.Top;
            if (_rowColumn == 1) Divide(_sheet.Middle, _sheet.Top, _sheet.Height, upright: true);
        }
        else if (_rowColumn > 0) _rowAt += 2;
        _rowAt = Section(title, RowLeft, _rowAt, RowWidth, color);
    }

    private (int X, int Y, int W, int H) NextRow()
    {
        int y = _rowAt;
        _rowAt += _rowPitch;
        return (RowLeft, y, RowWidth, _rowPitch - 2);
    }

    private bool OptionRow(string label, Color? border = null)
    {
        (int x, int y, int w, int h) = NextRow();
        return _ui.Button(x, y, w, h, label, border);
    }
}
