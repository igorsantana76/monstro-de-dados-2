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

    /// <summary>The objective in large, for some seconds. Returns where the next thing may be drawn.</summary>
    private int DrawGoal(Simulation sim, int y)
    {
        string goal = Goal(sim);
        if (goal != _goalShown) (_goalShown, _goalLeft) = (goal, _content.Graphics.GoalSeconds);
        // The cards need the room, and the entrance of a boss already says it all.
        if (_goalLeft <= 0 || sim.AnyDecision || sim.Entrance is not null || sim.Idle) return y;
        _goalLeft -= _delta;
        int middle = _view.Width / 2;
        // Below the frame rate, where it is at the top. A wide window has little height: one line.
        y = Math.Max(y, _profile.FpsCorner switch { 1 => 37, 2 => 62, _ => 0 }) + 3;
        string title = _content.Text("objective");
        if (!_view.Wide) { Heading(title.ToUpperInvariant(), middle, y, Ui.Soft); y += 15; }
        foreach (string line in GameFont.Wrap((_view.Wide ? title + ": " : "") + GoalText(sim), _view.Width - 64)) { Heading(line, middle, y, Ui.Gold); y += 15; }
        if (goal == "goal") { Heading(_content.Text("goalHow"), middle, y, Ui.Bright); y += 15; }
        return y;
    }
}
