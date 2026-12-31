using Game.Core;
using Raylib_cs;

namespace Game.Engine;

// What the player has to do, in words: when choosing the map, at the start of the run, each time it changes, and in the pause. Asked for by Igor.
// Whoever changes how a run ends changes only GoalBefore and Goal here, and the texts "goal*" in strings.json.
public sealed partial class GameApp
{
    private string _goalShown = "";
    private float _goalLeft;

    /// <summary>The objective of a map on a difficulty, before the run.</summary>
    private string GoalBefore(int map, int difficulty) =>
        _content.Text(_content.Difficulties[difficulty].NextMap != 0 && map + 1 < _content.Maps.Length ? "goalThenNext" : "goal");

    /// <summary>The text for the objective of this moment of the run.</summary>
    private static string Goal(Simulation sim) =>
        sim.Surviving && sim.BossCalled && !sim.BossDefeated ? "goalBoss" : sim.Surviving ? "goalSurvive" : sim.Victorious ? (sim.HasNextMap ? "goalNext" : "goalWon") : sim.BossDefeated ? "goalAlso" : sim.BossCalled ? "goalBoss" : "goal";

    private string GoalText(Simulation sim) => _content.Text(Goal(sim)).Replace("{0}", sim.Area.ObjectiveName);

    private void ResetGoal() => (_goalShown, _goalLeft) = ("", 0);

    /// <summary>The objective in a small strip for some seconds, without covering the fight. Returns where the next thing may be drawn.</summary>
    private int DrawGoal(Simulation sim, int y)
    {
        string goal = Goal(sim);
        if (goal != _goalShown) (_goalShown, _goalLeft) = (goal, _content.Graphics.GoalSeconds);
        // The cards need the room, and the entrance of a boss already says it all.
        if (_goalLeft <= 0 || sim.WorldPaused || sim.Player.Choosing || sim.Entrance is not null || sim.Idle) return y;
        if (FirstView) _goalLeft -= _delta;
        string title = _content.Text("objective");
        List<string> lines = SmallWrap((_view.Wide ? title + ": " : "") + GoalText(sim), _view.Width - 16);
        if (!_view.Wide) lines.Insert(0, title.ToUpperInvariant());
        if (goal == "goal") lines.Add(_content.Text("goalHow"));
        int middle = _view.Width / 2;
        float width = lines.Max(SmallWidth) + 8;
        int top = y + 2;
        Ui.Box((int)MathF.Round(middle - width / 2), top, (int)MathF.Ceiling(width), (int)(lines.Count * SmallLine) + 4, Ui.Panel with { A = 195 }, Ui.Border with { A = 150 });
        float lineY = top + 2;
        for (int i = 0; i < lines.Count; i++)
        {
            _smallFont.Draw(lines[i], middle - SmallWidth(lines[i]) / 2, lineY, i == 0 && !_view.Wide ? Ui.Soft : Ui.Gold);
            lineY += SmallLine;
        }
        return top + (int)(lines.Count * SmallLine) + 4;
    }
}
