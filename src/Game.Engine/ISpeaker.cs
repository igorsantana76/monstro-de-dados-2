namespace Game.Engine;

/// <summary>A player of sounds that the host has, for hosts where raylib's own would stop with every slow frame.</summary>
public interface ISpeaker
{
    /// <summary>False when it cannot play here.</summary>
    bool Open();
    /// <summary>It opened and then turned out unable to read the files.</summary>
    bool Broken { get; }
    /// <summary>Takes an Ogg file, to be decoded in its own time.</summary>
    void Load(string id, byte[] ogg);
    void Play(string id, float volume, float rate);
    /// <summary>The volume of a tune, which plays without end from the first call on.</summary>
    void Tune(string id, float volume);
    /// <summary>Seconds into a tune that is playing, as heard now, or -1.</summary>
    double PositionOf(string id);
    /// <summary>Stops a tune and forgets it.</summary>
    void Drop(string id);
    /// <summary>Milliseconds of sound that went missing so far, or -1 when it is not known.</summary>
    double Lost { get; }
    /// <summary>Seconds of sound played so far.</summary>
    double Clock { get; }
    string About { get; }
}
