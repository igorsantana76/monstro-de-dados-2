using System.Numerics;
using Game.Core;
using Game.Engine;
using Raylib_cs;

namespace Game.Screen.Tests;

[Collection("window")]
public sealed class SoundTests(GameWindow window)
{
    [Fact]
    public void EverySoundHasItsFile()
    {
        Content content = Content.Load(Path.Combine(AppContext.BaseDirectory, "content"));
        foreach (SoundDef sound in content.Sounds)
            Assert.True(File.Exists(Path.Combine(AppContext.BaseDirectory, "assets", "audio", sound.Id + ".ogg")), $"assets/audio/{sound.Id}.ogg");
    }

    [Fact]
    public void ARunIsHeard() => window.Play(720, 1280, p =>
    {
        var heard = new HashSet<string>();
        p.App.Audio.Asked = id => heard.Add(id);
        p.App.AutoStart(0, autopilot: true);
        p.Frames(2);
        string[] wanted = ["fire", "kill", "gem", "level", "pick"];
        // The run goes on with frames, because sounds come from what each frame changed.
        for (int i = 0; i < 40 && !wanted.All(heard.Contains) && p.Seen.Scene == Scene.Play; i++)
        {
            p.Frames(60);
            if (!p.App.CardsShown) continue;
            p.Frames(30); // the cards ignore touches at first
            Rectangle card = p.Seen.Touch.First(t => t.Label == "" && t.Area.Height >= 30).Area;
            p.Tap(new Vector2(card.X + card.Width / 2, card.Y + card.Height / 2));
        }
        foreach (string expected in wanted) Assert.Contains(expected, heard);
    });

    [Theory, InlineData(0, "music_cabos"), InlineData(1, "music_deserto"), InlineData(2, "music_nucleo")]
    public void EachMapHasItsTune(int map, string tune) => window.Play(720, 1280, p =>
    {
        p.Frames(2);
        Assert.Equal("music_menu", p.App.Audio.Tune);
        p.App.AutoStart(0, autopilot: true, map);
        p.Frames(2);
        Assert.Equal(tune, p.App.Audio.Tune);
    });

    [Fact]
    public void EveryButtonAnswers() => window.Play(720, 1280, p =>
    {
        Content content = Content.Load(Path.Combine(AppContext.BaseDirectory, "content"));
        string last = "";
        p.App.Audio.Asked = id => last = id;
        p.Frames(2);
        void Hears(string label, string sound) { last = ""; p.Tap(label); Assert.Equal(sound, last); }
        Hears(content.Text("options"), "tap");
        Hears(content.Text("shake"), "off");
        Hears(content.Text("shake"), "on");
        Hears(content.Text("controls"), "tap");
        Hears(content.Text("stick"), "tap"); // no sound of its own
        Hears(content.Text("wallRoll"), "off");
        Hears(content.Text("back"), "back");
        Hears(content.Text("back"), "back");
        Hears(content.Text("play"), "tap");
        Hears(content.Text("map"), "tap");
        Hears("-", "deny"); // a difficulty still closed
        Hears(content.Text("play"), "start");
    });

    [Fact]
    public void SilenceIsRespected() => window.Play(720, 1280, p =>
    {
        int heard = 0;
        p.App.Audio.Asked = _ => heard++;
        p.App.AutoStart(0, autopilot: true);
        p.Frames(300);
        Assert.Equal("", p.App.Audio.Tune);
        Assert.Equal(0, heard);
    }, new Profile { Muted = true }.Serialize());
}
