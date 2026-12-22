namespace Game.Engine;

/// <summary>What the debug tools need from the host. Every member is optional.</summary>
public class Platform
{
    /// <summary>A content folder that can be edited: in-game changes are written there and file edits reload.</summary>
    public string? ContentDirectory { get; init; }

    /// <summary>Where in-game changes are kept when the files cannot be written.</summary>
    public ISaveStore? Changes { get; init; }

    public bool DebugByDefault { get; init; }

    /// <summary>A touch screen: landscape asks the person to turn it.</summary>
    public bool Touch { get; set; }

    public virtual bool HasFullscreen => false;

    /// <summary>Whether the game covers the whole screen now. A browser may refuse, or leave it on its own.</summary>
    public virtual bool Fullscreen { get => false; set { } }

    /// <summary>True when <see cref="Ask"/> and <see cref="Show"/> do something.</summary>
    public virtual bool HasText => false;

    /// <summary>Lets the person type a value; <paramref name="done"/> is not called if they give up.</summary>
    public virtual void Ask(string title, string current, Action<string> done) { }

    /// <summary>Shows text that the person can copy.</summary>
    public virtual void Show(string title, string text) { }
}
