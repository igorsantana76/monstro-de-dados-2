namespace Game.Core.Tests;

public class InputMapTests
{
    [Fact]
    public void AnInputInUseChangesPlaces()
    {
        var map = new InputMap();
        Assert.Equal(Act.Ult, map.Set(Act.Roll, 0, 82, pad: false)); // R was the ult; Q goes there
        Assert.Equal([82, InputMap.Mouse + 1], map.Of(Act.Roll, false));
        Assert.Equal([81, InputMap.Mouse], map.Of(Act.Ult, false));
    }

    [Fact]
    public void AnEmptyPlaceTakesItAndTheSameAgainLetsGo()
    {
        var map = new InputMap();
        Assert.Equal(Act.View, map.Set(Act.Roll, 2, 67, pad: false));
        Assert.Equal([81, InputMap.Mouse + 1, 67], map.Of(Act.Roll, false));
        Assert.Empty(map.Of(Act.View, false));
        Assert.Null(map.Set(Act.Roll, 2, 67, pad: false));
        Assert.Equal([81, InputMap.Mouse + 1], map.Of(Act.Roll, false));
    }

    [Fact]
    public void TheSaveKeepsWhatWasChangedAndForgivesTheRest()
    {
        var profile = new Profile();
        profile.Map("Xbox").Set(Act.Roll, 0, InputMap.Pad + 5, pad: true);
        profile.PadVibration = VibrationLevel.Low;
        Profile again = Profile.Parse(profile.Serialize());
        Assert.Equal([InputMap.Pad + 5, InputMap.Pad + 1], again.Map("Xbox").Of(Act.Roll, true));
        Assert.Equal(VibrationLevel.Low, again.PadVibration);
        Profile odd = Profile.Parse("""{"version":1,"maps":{"Keys":{"changed":{"Fly":[1],"Roll":[1,2,3,4,5]},"speed":9999},"Xbox":null},"phoneVibration":77}""");
        Assert.Equal([1, 2, 3], odd.Map("Keys").Of(Act.Roll, false));
        Assert.Equal(300, odd.Map("Keys").Speed);
        Assert.Equal(VibrationLevel.Normal, odd.PhoneVibration);
    }
}
