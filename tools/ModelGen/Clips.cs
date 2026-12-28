namespace ModelGen;

/// <summary>All animations. A clip moves bones by name, so one clip serves every body that has them.</summary>
internal static class Clips
{
    public static Dictionary<string, Clip> All() => new()
    {
        // ---- The player's monsters
        ["idle"] = new Clip(1.8f, true).Breathe("body", 0.035f).Bob("head", 0.35f, 1, 0.1f).Swing("head", 'z', 2.5f)
            .Swing("armL", 'z', 5, 0, -14).Swing("armR", 'z', 5, 0.5f, 14).Swing("tail", 'y', 16).Swing("tail2", 'y', 20, 0.2f)
            .Swing("earL", 'z', 4, 0.1f).Swing("earR", 'z', 4, 0.6f).Bob("orbL", 1.1f).Bob("orbR", 1.1f, 1, 0.5f)
            .Swing("wingL", 'y', 8, 0, -8).Swing("wingR", 'y', 8, 0.5f, 8).Swing("crest", 'x', 3),
        ["walk"] = new Clip(0.46f, true).Swing("legL", 'x', 46).Swing("legR", 'x', 46, 0.5f)
            .Swing("armL", 'x', 42, 0.5f).Swing("armR", 'x', 42).Swing("body", 'z', 4, 0.25f).Swing("body", 'x', 0, 0, 7)
            .Bob("body", 0.9f, 2, 0.05f, 0.5f).Swing("head", 'x', 3, 0, -5).Swing("head", 'z', 4, 0.75f)
            .Swing("tail", 'y', 26, 0.25f).Swing("tail2", 'y', 30, 0.05f).Swing("earL", 'x', 10, 0.2f, -16).Swing("earR", 'x', 10, 0.3f, -16)
            .Bob("orbL", 1.4f).Bob("orbR", 1.4f, 1, 0.5f).Swing("wingL", 'y', 20, 0, -14).Swing("wingR", 'y', 20, 0.5f, 14).Swing("crest", 'x', 6, 0, -9),
        ["attack"] = new Clip(0.36f, false).Turn("body", (0, 0, 0, 0), (0.22f, -14, -22, 0), (0.45f, 16, 20, 0), (1, 0, 0, 0))
            .Turn("armR", (0, 0, 0, 0), (0.22f, -150, 0, 20), (0.45f, -55, -30, 0), (1, 0, 0, 0))
            .Turn("armL", (0, 0, 0, 0), (0.22f, 40, 0, -20), (0.45f, -70, 20, 0), (1, 0, 0, 0))
            .Turn("head", (0, 0, 0, 0), (0.22f, -10, 14, 0), (0.45f, 8, -12, 0), (1, 0, 0, 0))
            .Turn("crest", (0, 0, 0, 0), (0.45f, -26, 0, 0), (1, 0, 0, 0)).Turn("tail", (0, 0, 0, 0), (0.45f, 24, -30, 0), (1, 0, 0, 0))
            .Size("body", (0, 1, 1, 1), (0.22f, 1.06f, 0.9f, 1.06f), (0.45f, 0.95f, 1.1f, 1.02f), (1, 1, 1, 1)),
        ["roll"] = new Clip(1, false).Turn("legL", (0, 0, 0, 0), (0.2f, -95, 0, 0), (0.8f, -95, 0, 0), (1, 0, 0, 0))
            .Turn("legR", (0, 0, 0, 0), (0.2f, -95, 0, 0), (0.8f, -95, 0, 0), (1, 0, 0, 0))
            .Turn("armL", (0, 0, 0, 0), (0.2f, -80, 30, 0), (0.8f, -80, 30, 0), (1, 0, 0, 0))
            .Turn("armR", (0, 0, 0, 0), (0.2f, -80, -30, 0), (0.8f, -80, -30, 0), (1, 0, 0, 0))
            .Turn("head", (0, 0, 0, 0), (0.2f, 34, 0, 0), (0.8f, 34, 0, 0), (1, 0, 0, 0))
            .Turn("tail", (0, 0, 0, 0), (0.2f, -60, 0, 0), (0.8f, -60, 0, 0), (1, 0, 0, 0))
            .Size("body", (0, 1, 1, 1), (0.25f, 1.06f, 0.82f, 1.06f), (0.75f, 1.06f, 0.82f, 1.06f), (1, 1, 1, 1)),
        ["ult"] = new Clip(0.9f, false).Move("root", (0, 0, 0, 0), (0.15f, 0, -1.4f, 0), (0.45f, 0, 13, 0), (0.7f, 0, 12, 0), (1, 0, 0, 0))
            .Turn("root", (0, 0, 0, 0), (0.15f, 0, -30, 0), (0.7f, 0, 720, 0), (1, 0, 720, 0))
            .Turn("armL", (0, 0, 0, 0), (0.35f, 0, 0, -130), (0.75f, 0, 0, -140), (1, 0, 0, 0))
            .Turn("armR", (0, 0, 0, 0), (0.35f, 0, 0, 130), (0.75f, 0, 0, 140), (1, 0, 0, 0))
            .Turn("head", (0, 0, 0, 0), (0.4f, -28, 0, 0), (0.75f, -20, 0, 0), (1, 0, 0, 0))
            .Turn("legL", (0, 0, 0, 0), (0.4f, 30, 0, 0), (0.75f, 20, 0, 0), (1, 0, 0, 0))
            .Turn("legR", (0, 0, 0, 0), (0.4f, -24, 0, 0), (0.75f, -20, 0, 0), (1, 0, 0, 0))
            .Size("body", (0, 1, 1, 1), (0.15f, 1.14f, 0.8f, 1.14f), (0.4f, 0.92f, 1.16f, 0.92f), (1, 1, 1, 1)),
        ["win"] = new Clip(0.8f, true).Move("root", (0, 0, 0, 0), (0.25f, 0, 6, 0), (0.5f, 0, 0, 0), (0.75f, 0, 6, 0), (1, 0, 0, 0))
            .Swing("armL", 'z', 20, 0, -130).Swing("armR", 'z', 20, 0.5f, 130).Swing("head", 'z', 8).Swing("tail", 'y', 30)
            .Swing("wingL", 'y', 20, 0, -14).Swing("wingR", 'y', 20, 0.5f, 14).Breathe("body", 0.08f, 2),
        // Ready for the fight, on the first screen: feet apart, chest forward, fists low and the head down.
        ["stance"] = new Clip(2.4f, true).Breathe("body", 0.045f).Swing("body", 'x', 1.5f, 0, 9).Swing("body", 'y', 2, 0.2f, -14).Swing("head", 'x', 2, 0.15f, 5).Swing("head", 'y', 3, 0.3f, 16)
            .Swing("armL", 'z', 4, 0, -34).Swing("armL", 'x', 3, 0.1f, -26).Swing("armR", 'z', 4, 0.5f, 40).Swing("armR", 'x', 3, 0.6f, 24)
            .Swing("legL", 'z', 0, 0, -13).Swing("legL", 'x', 0, 0, -16).Swing("legR", 'z', 0, 0, 13).Swing("legR", 'x', 0, 0, 12)
            .Swing("wingL", 'y', 7, 0, 16).Swing("wingR", 'y', 7, 0.5f, -16).Swing("tail", 'y', 16).Swing("tail2", 'y', 20, 0.2f)
            .Swing("earL", 'z', 4, 0.1f).Swing("earR", 'z', 4, 0.6f).Bob("orbL", 1.1f).Bob("orbR", 1.1f, 1, 0.5f).Swing("crest", 'x', 5),
        ["lose"] = new Clip(2.4f, true).Swing("body", 'x', 2, 0, 24).Swing("head", 'x', 3, 0.2f, 26).Swing("armL", 'x', 3, 0, -30)
            .Swing("armR", 'x', 3, 0, -30).Swing("tail", 'x', 3, 0, 24).Swing("earL", 'x', 3, 0, 30).Swing("earR", 'x', 3, 0, 30),
        // Glub hops instead of walking.
        ["hop"] = new Clip(0.5f, true).Move("root", (0, 0, 0, 0), (0.12f, 0, -0.6f, 0), (0.5f, 0, 5.4f, 0), (0.88f, 0, 0, 0), (1, 0, 0, 0))
            .Size("body", (0, 1.08f, 0.86f, 1.08f), (0.12f, 1.14f, 0.76f, 1.14f), (0.35f, 0.92f, 1.14f, 0.92f), (0.7f, 1, 1, 1), (1, 1.08f, 0.86f, 1.08f))
            .Turn("legL", (0, 0, 0, 0), (0.3f, 60, 0, 0), (0.7f, -30, 0, 0), (1, 0, 0, 0)).Turn("legR", (0, 0, 0, 0), (0.3f, 60, 0, 0), (0.7f, -30, 0, 0), (1, 0, 0, 0))
            .Turn("armL", (0, 0, 0, 0), (0.5f, 0, 0, -60), (1, 0, 0, 0)).Turn("armR", (0, 0, 0, 0), (0.5f, 0, 0, 60), (1, 0, 0, 0))
            .Turn("crest", (0, 0, 0, 0), (0.3f, 8, 0, 0), (0.7f, -10, 0, 0), (1, 0, 0, 0)).Bob("orbL", 1.4f).Bob("orbR", 1.4f, 1, 0.5f),
        // Zunzo never lands.
        ["hover"] = new Clip(1.2f, true).Bob("root", 1.3f, 1, 0, 5).Swing("wingL", 'z', 10).Swing("wingR", 'z', 10, 0.5f).Swing("tail", 'x', 8)
            .Swing("head", 'z', 3).Swing("earL", 'x', 8).Swing("earR", 'x', 8, 0.4f).Swing("legL", 'x', 8, 0, 16).Swing("legR", 'x', 8, 0.5f, 16)
            .Bob("orbL", 1.1f).Bob("orbR", 1.1f, 1, 0.5f),
        ["fly"] = new Clip(0.6f, true).Bob("root", 0.9f, 1, 0, 5).Swing("body", 'x', 4, 0, 20).Swing("tail", 'x', 8, 0, 10).Swing("head", 'x', 3, 0, -14)
            .Swing("earL", 'x', 10, 0, -22).Swing("earR", 'x', 10, 0.4f, -22).Swing("legL", 'x', 10, 0, 40).Swing("legR", 'x', 10, 0.5f, 40)
            .Bob("orbL", 1.1f).Bob("orbR", 1.1f, 1, 0.5f),
        // Played on top of the others all the time.
        ["flutter"] = new Clip(0.09f, true).Swing("wingL", 'z', 34, 0, -10).Swing("wingR", 'z', 34, 0.5f, 10),

        // The guardian's feathered wings beat slowly, all the time.
        ["flap"] = new Clip(0.7f, true).Swing("wingL", 'z', 20, 0, -4).Swing("wingR", 'z', 20, 0.5f, 4).Swing("wingL", 'y', 12, 0.2f).Swing("wingR", 'y', 12, 0.7f),

        // ---- Marombyte. The axe points up in the hand; half a turn makes it a longer arm.
        ["mb_idle"] = new Clip(2f, true).Breathe("body", 0.025f).Swing("head", 'y', 6).Swing("armL", 'z', 3, 0, -20).Turn("foreL", (0, -24, 0, 14), (1, -24, 0, 14))
            .Swing("armR", 'x', 3, 0, 14).Turn("foreR", (0, -118, 0, 0), (0.5f, -114, 0, 0), (1, -118, 0, 0)).Turn("axe", (0, 74, 0, -16), (1, 74, 0, -16)).Turn("blade", (0, 0, 78, 0), (1, 0, 78, 0)).Swing("tail", 'x', 4, 0, 4)
            .Turn("legL", (0, 0, 0, -7), (1, 0, 0, -7)).Turn("legR", (0, 0, 0, 7), (1, 0, 0, 7)),
        ["mb_walk"] = new Clip(0.62f, true).Swing("legL", 'x', 36).Swing("legR", 'x', 36, 0.5f).Swing("body", 'z', 5, 0.25f).Swing("body", 'y', 8, 0.5f).Swing("body", 'x', 0, 0, 8).Bob("body", 0.9f, 2, 0.05f, 0.3f)
            .Swing("armL", 'x', 34, 0.5f).Swing("armL", 'z', 0, 0, -18).Turn("foreL", (0, -40, 0, 0), (1, -40, 0, 0)).Swing("armR", 'x', 8, 0, 10)
            .Turn("foreR", (0, -116, 0, 0), (1, -116, 0, 0)).Turn("axe", (0, 74, 0, -16), (1, 74, 0, -16)).Turn("blade", (0, 0, 78, 0), (1, 0, 78, 0)).Swing("tail", 'x', 9, 0, 22),
        ["mb_cleave"] = new Clip(0.62f, false).Turn("body", (0, 0, 0, 0), (0.22f, 6, -62, 0), (0.62f, 8, 270, 0), (0.8f, 4, 368, 0), (1, 0, 360, 0))
            .Turn("armR", (0, 0, 0, 20), (0.2f, 0, 0, 84), (0.75f, 0, 0, 88), (1, 0, 0, 20)).Turn("foreR", (0, -60, 0, 0), (0.18f, 0, 0, 0), (0.8f, 0, 0, 0), (1, -100, 0, 0))
            .Turn("axe", (0, 90, 0, 0), (0.2f, 180, 0, 0), (0.8f, 180, 0, 0), (1, 70, 0, 0)).Turn("armL", (0, 0, 0, -20), (0.3f, 0, 0, -74), (0.75f, 0, 0, -70), (1, 0, 0, -20))
            .Turn("tail", (0, 0, 0, 0), (0.45f, 62, 0, 0), (0.75f, 50, 0, 0), (1, 6, 0, 0)).Turn("legL", (0, 0, 0, 0), (0.3f, 0, 0, -20), (0.75f, 0, 0, -20), (1, 0, 0, 0)).Turn("legR", (0, 0, 0, 0), (0.3f, 0, 0, 20), (0.75f, 0, 0, 20), (1, 0, 0, 0))
            .Move("body", (0, 0, 0, 0), (0.3f, 0, -1, 0), (0.75f, 0, -1, 0), (1, 0, 0, 0)),
        // The classic pose, both arms up, held with a tremble.
        ["mb_flex"] = new Clip(1.1f, true).Turn("armL", (0, 0, 0, -84), (0.5f, 0, 0, -98), (1, 0, 0, -84)).Turn("foreL", (0, 0, 0, -112), (0.5f, 0, 0, -128), (1, 0, 0, -112))
            .Turn("armR", (0, 0, 0, 84), (0.5f, 0, 0, 98), (1, 0, 0, 84)).Turn("foreR", (0, 0, 0, 100), (0.5f, 0, 0, 112), (1, 0, 0, 100)).Turn("axe", (0, 180, 0, 0), (1, 180, 0, 0)).Turn("blade", (0, 0, 90, 0), (1, 0, 90, 0))
            .Swing("head", 'y', 16, 0, 0).Size("body", (0, 1, 1, 1), (0.5f, 1.06f, 1.02f, 1.05f), (1, 1, 1, 1)).Turn("legL", (0, 0, 0, -12), (1, 0, 0, -12)).Turn("legR", (0, 0, 0, 12), (1, 0, 0, 12)).Swing("tail", 'x', 5, 0, 12),
        // One leap of the special: up with the axe overhead, down like a guillotine.
        ["mb_leap"] = new Clip(0.6f, false).Move("root", (0, 0, 0, 0), (0.12f, 0, -1, 0), (0.42f, 0, 26, 0), (0.55f, 0, 25, 0), (0.75f, 0, 0, 0), (1, 0, 0, 0))
            .Turn("body", (0, 14, 0, 0), (0.42f, -20, 0, 0), (0.75f, 34, 0, 0), (1, 8, 0, 0)).Turn("armR", (0, -40, 0, 0), (0.4f, -178, 0, -14), (0.55f, -178, 0, -14), (0.75f, -58, 0, -10), (1, -30, 0, 0))
            .Turn("armL", (0, -40, 0, 0), (0.4f, -172, 0, 22), (0.55f, -172, 0, 22), (0.75f, -58, 0, 22), (1, -10, 0, -14)).Turn("foreR", (0, -40, 0, 0), (0.4f, -24, 0, 0), (0.75f, 0, 0, 0), (1, -70, 0, 0))
            .Turn("axe", (0, 90, 0, 0), (0.4f, 130, 0, 0), (0.75f, 172, 0, 0), (1, 90, 0, 0)).Turn("legL", (0, 0, 0, 0), (0.42f, 50, 0, 0), (0.75f, -44, 0, 0), (1, 0, 0, 0)).Turn("legR", (0, 0, 0, 0), (0.42f, 66, 0, 0), (0.75f, 26, 0, 0), (1, 0, 0, 0))
            .Turn("tail", (0, 0, 0, 0), (0.42f, 20, 0, 0), (0.65f, 95, 0, 0), (1, 6, 0, 0)),

        // ---- Enemies
        ["run"] = new Clip(0.4f, true).Swing("legA", 'x', 44).Swing("legB", 'x', 44, 0.5f).Bob("body", 0.8f, 2, 0, 0.4f).Swing("body", 'x', 6, 0.1f).Swing("head", 'x', 8, 0.35f).Swing("tail", 'y', 26),
        ["plod"] = new Clip(1f, true).Swing("legA", 'x', 26).Swing("legB", 'x', 26, 0.5f).Bob("body", 0.7f, 2, 0, 0.4f).Swing("body", 'z', 4, 0.2f).Swing("head", 'x', 7, 0.3f).Swing("tail", 'z', 24),
        ["bristle"] = new Clip(0.5f, true).Bob("root", 1.4f, 1, 0, 1.4f).Swing("body", 'z', 9).Swing("body", 'x', 9, 0.25f).Breathe("spikes", 0.12f, 2),
        ["scuttle"] = new Clip(0.4f, true).Swing("legA", 'y', 17).Swing("legB", 'y', 17, 0.5f).Bob("legA", 0.7f, 1, 0.25f, 0.5f).Bob("legB", 0.7f, 1, 0.75f, 0.5f)
            .Swing("body", 'z', 5, 0.25f).Bob("body", 0.35f, 2).Swing("head", 'y', 7, 0.1f).Swing("jawL", 'y', 14, 0, 6).Swing("jawR", 'y', 14, 0.5f, -6),
        ["buzz"] = new Clip(0.5f, true).Bob("root", 1.2f, 1, 0, 7).Swing("body", 'x', 6, 0, 14).Swing("body", 'z', 8, 0.25f),
        ["waddle"] = new Clip(0.6f, true).Swing("legL", 'x', 38).Swing("legR", 'x', 38, 0.5f).Swing("body", 'z', 9, 0.25f).Bob("body", 0.6f, 2, 0, 0.4f)
            .Swing("spark", 'y', 40).Swing("armL", 'x', 24, 0.5f).Swing("armR", 'x', 24),
        ["fuse"] = new Clip(0.24f, true).Breathe("body", 0.14f).Swing("body", 'z', 7).Swing("legL", 'z', 10).Swing("legR", 'z', 10, 0.5f).Breathe("spark", 0.7f),
        ["squish"] = new Clip(0.8f, true).Breathe("body", 0.1f).Move("cellL", (0, 0, 0, 0), (0.25f, -0.9f, 0.6f, 0), (0.5f, 0, 0, 0), (0.75f, 0.5f, -0.2f, 0), (1, 0, 0, 0))
            .Move("cellR", (0, 0, 0, 0), (0.25f, 0.9f, -0.2f, 0), (0.5f, 0, 0, 0), (0.75f, -0.5f, 0.6f, 0), (1, 0, 0, 0)).Swing("body", 'z', 6),
        ["float"] = new Clip(1.6f, true).Bob("root", 1.4f, 1, 0, 5).Swing("fins", 'z', 12).Swing("body", 'x', 5).Spin("ring", 'y', 0.5f),
        ["nag"] = new Clip(0.52f, true).Swing("legL", 'x', 44).Swing("legR", 'x', 44, 0.5f).Swing("body", 'z', 8, 0.25f).Bob("body", 0.8f, 2, 0, 0.6f)
            .Swing("armL", 'z', 26, 0, -60).Swing("armR", 'z', 26, 0.5f, 60),
        ["stomp"] = new Clip(1.0f, true).Swing("legL", 'x', 30).Swing("legR", 'x', 30, 0.5f).Swing("body", 'z', 5, 0.25f).Swing("body", 'y', 7)
            .Bob("body", 0.7f, 2, 0.05f, 0.5f).Swing("armL", 'x', 26, 0.5f).Swing("armR", 'x', 26).Swing("head", 'y', 6, 0.3f),
        ["trot"] = new Clip(0.62f, true).Swing("legA", 'x', 34).Swing("legB", 'x', 34, 0.5f).Bob("body", 0.8f, 2, 0, 0.4f).Swing("body", 'x', 4)
            .Swing("head", 'x', 9, 0.3f).Swing("tail", 'y', 22).Swing("cargo", 'z', 4, 0.2f),
        ["paw"] = new Clip(0.36f, true).Swing("legA", 'x', 26, 0, -14).Swing("body", 'x', 3, 0, 9).Swing("head", 'x', 5, 0, 26).Move("body", (0, 0, -0.6f, -1.6f), (0.5f, 0, -0.4f, -2.2f), (1, 0, -0.6f, -1.6f)),
        ["gallop"] = new Clip(0.3f, true).Swing("legA", 'x', 58).Swing("legB", 'x', 58, 0.6f).Swing("body", 'x', 10).Bob("body", 1.4f, 1, 0.3f, 1).Swing("head", 'x', 5, 0, 30).Swing("tail", 'x', 12, 0, 34),
        ["sneak"] = new Clip(0.42f, true).Swing("legL", 'x', 50).Swing("legR", 'x', 50, 0.5f).Swing("body", 'x', 4, 0, 20).Bob("body", 0.7f, 2).Swing("sack", 'x', 9, 0.2f)
            .Swing("armL", 'x', 30, 0.5f, -30).Swing("armR", 'x', 30, 0, -30).Swing("head", 'x', 3, 0, -10),
        ["spinball"] = new Clip(1.1f, true).Spin("spikes", 'y').Bob("root", 0.9f, 2, 0, 1.6f).Swing("body", 'z', 7),
        ["shamble"] = new Clip(1.3f, true).Swing("legL", 'x', 24).Swing("legR", 'x', 15, 0.5f).Swing("body", 'z', 8, 0.25f).Swing("body", 'x', 4, 0, 10)
            .Swing("armL", 'x', 9, 0, -82).Swing("armR", 'x', 9, 0.4f, -74).Swing("head", 'z', 9, 0.4f, 8),
        ["down"] = new Clip(2f, true).Turn("body", (0, 86, 0, 0), (0.5f, 84, 3, 0), (1, 86, 0, 0)).Move("body", (0, 0, -4.5f, 0), (1, 0, -4.5f, 0))
            .Turn("armL", (0, -160, 0, 0), (1, -160, 0, 0)).Turn("armR", (0, -150, 0, 0), (1, -150, 0, 0)),

        // Skeletons: a loose walk with the arms ahead, a hop on the leg that is left, and a crawl on the arms.
        ["sk_walk"] = new Clip(1.15f, true).Swing("legL", 'x', 30).Swing("legR", 'x', 30, 0.5f).Bob("body", 0.6f, 2, 0, 0.3f).Swing("body", 'x', 3, 0, 9).Swing("body", 'z', 6, 0.25f).Swing("body", 'y', 8)
            .Swing("armL", 'x', 14, 0.4f, -62).Swing("armR", 'x', 14, 0.9f, -40).Swing("head", 'z', 9, 0.4f, 5).Swing("head", 'x', 5, 0.1f, -6),
        ["sk_hop"] = new Clip(0.6f, true).Move("root", (0, 0, 0, 0), (0.15f, 0, -0.4f, 0), (0.5f, 0, 4.2f, 0), (0.85f, 0, 0, 0), (1, 0, 0, 0))
            .Turn("legL", (0, -6, 0, 0), (0.3f, 26, 0, 0), (0.7f, -24, 0, 0), (1, -6, 0, 0)).Turn("legR", (0, -6, 0, 0), (0.3f, 26, 0, 0), (0.7f, -24, 0, 0), (1, -6, 0, 0))
            .Turn("body", (0, 16, 0, 4), (0.3f, 4, 0, -5), (0.7f, 10, 0, 5), (1, 16, 0, 4)).Turn("head", (0, 8, 0, 0), (0.3f, -12, 0, 6), (0.7f, 0, 0, -6), (1, 8, 0, 0))
            .Turn("armL", (0, -30, 0, -30), (0.5f, -50, 0, -78), (1, -30, 0, -30)).Turn("armR", (0, -30, 0, 30), (0.5f, -50, 0, 78), (1, -30, 0, 30)),
        ["sk_crawl"] = new Clip(0.8f, true).Move("body", (0, 0, -5.6f, -3), (0.25f, 0, -5, -2), (0.5f, 0, -5.6f, -3), (0.75f, 0, -5, -2), (1, 0, -5.6f, -3))
            .Turn("body", (0, 62, 9, 6), (0.5f, 62, -9, -6), (1, 62, 9, 6)).Turn("stump", (0, 24, 0, -14), (0.5f, 24, 0, 14), (1, 24, 0, -14)).Turn("head", (0, -56, -8, -8), (0.5f, -56, 8, 8), (1, -56, -8, -8))
            .Turn("armL", (0, -152, 0, -22), (0.45f, -84, 0, -38), (0.72f, -112, 0, -56), (1, -152, 0, -22)).Turn("armR", (0, -88, 0, 40), (0.22f, -112, 0, 56), (0.5f, -152, 0, 22), (1, -88, 0, 40)),

        // ---- Bosses
        ["creep"] = new Clip(1.4f, true).Swing("legA", 'y', 13).Swing("legB", 'y', 13, 0.5f).Bob("legA", 1.8f, 1, 0.25f, 1).Bob("legB", 1.8f, 1, 0.75f, 1)
            .Breathe("body", 0.03f, 2).Swing("body", 'z', 3).Swing("armL", 'z', 8, 0, 4).Swing("armR", 'z', 8, 0.5f, -4).Swing("top", 'z', 7, 0.2f).Swing("spikes", 'z', 6),
        ["march"] = new Clip(1.2f, true).Swing("legL", 'x', 26).Swing("legR", 'x', 26, 0.5f).Swing("body", 'z', 4, 0.25f).Bob("body", 1.1f, 2, 0, 0.8f)
            .Swing("armL", 'x', 20, 0.5f).Swing("armR", 'x', 20).Swing("head", 'y', 6).Swing("top", 'x', 4).Swing("pawA", 'x', 20).Swing("pawB", 'x', 20, 0.5f)
            .Swing("wingL", 'z', 9, 0, -4).Swing("wingR", 'z', 9, 0.5f, 4).Swing("tail", 'y', 16).Swing("trunk", 'x', 10).Swing("trunk2", 'x', 16, 0.2f).Swing("earL", 'y', 14).Swing("earR", 'y', 14, 0.5f)
            .Swing("hydraL", 'z', 9, 0.1f).Swing("hydraR", 'z', 9, 0.45f).Swing("hydraM", 'x', 8, 0.3f).Swing("hydraM", 'z', 7, 0.7f),
        ["slither"] = new Clip(1.5f, true).Swing("neck1", 'z', 9).Swing("neck2", 'z', 12, 0.14f).Swing("neck3", 'z', 14, 0.28f).Swing("neck4", 'z', 14, 0.42f)
            .Swing("head", 'x', 9, 0.2f).Swing("jawL", 'y', 12, 0, 10).Swing("jawR", 'y', 12, 0.5f, -10).Bob("root", 0.8f).Swing("coil", 'y', 9),
        ["drift"] = new Clip(2.2f, true).Bob("root", 2, 1, 0, 6).Swing("body", 'z', 4).Swing("body", 'x', 4, 0.25f).Spin("ring", 'y', 0.5f).Swing("armL", 'x', 10).Swing("armR", 'x', 10, 0.5f),
        ["bosscast"] = new Clip(0.7f, true).Breathe("body", 0.07f, 2).Turn("armL", (0, -140, 0, -30), (0.5f, -155, 0, -50), (1, -140, 0, -30))
            .Turn("armR", (0, -140, 0, 30), (0.5f, -155, 0, 50), (1, -140, 0, 30)).Swing("top", 'z', 14).Swing("head", 'x', 5, 0, -14).Spin("ring", 'y')
            .Bob("root", 0.8f, 2, 0, 2).Swing("neck2", 'x', 6, 0, -14).Swing("neck3", 'x', 6, 0, -14).Swing("wingL", 'z', 14, 0, 26).Swing("wingR", 'z', 14, 0.5f, -26).Swing("trunk", 'x', 8, 0, -70).Swing("trunk2", 'x', 10, 0, -40)
            .Swing("hydraL", 'x', 8, 0, -16).Swing("hydraM", 'x', 8, 0.3f, -16).Swing("hydraR", 'x', 8, 0.6f, -16).Swing("spikes", 'y', 20).Swing("jawL", 'y', 6, 0, 32).Swing("jawR", 'y', 6, 0, -32),
        ["bosscharge"] = new Clip(0.3f, true).Swing("body", 'x', 3, 0, 20).Swing("body", 'z', 5).Swing("legL", 'x', 50).Swing("legR", 'x', 50, 0.5f)
            .Swing("legA", 'y', 24).Swing("legB", 'y', 24, 0.5f).Swing("armL", 'x', 6, 0, 50).Swing("armR", 'x', 6, 0, 50).Swing("neck1", 'x', 4, 0, 16).Swing("neck2", 'x', 4, 0, 16)
            .Swing("neck3", 'x', 4, 0, 18).Swing("jawL", 'y', 8, 0, 36).Swing("jawR", 'y', 8, 0, -36).Swing("pawA", 'x', 44).Swing("pawB", 'x', 44, 0.5f).Swing("wingL", 'y', 8, 0, -30).Swing("wingR", 'y', 8, 0.5f, 30)
            .Swing("hydraL", 'x', 5, 0, 26).Swing("hydraM", 'x', 5, 0.3f, 26).Swing("hydraR", 'x', 5, 0.6f, 26).Swing("trunk", 'x', 6, 0, -40).Spin("ring", 'y').Bob("root", 0.6f, 1, 0, 3),
        ["bossslam"] = new Clip(0.8f, true).Move("root", (0, 0, 0, 0), (0.3f, 0, 7, 0), (0.5f, 0, 8, 0), (0.62f, 0, 0, 0), (1, 0, 0, 0))
            .Turn("armL", (0, 0, 0, 0), (0.4f, -165, 0, 0), (0.62f, -40, 0, 0), (1, 0, 0, 0)).Turn("armR", (0, 0, 0, 0), (0.4f, -165, 0, 0), (0.62f, -40, 0, 0), (1, 0, 0, 0))
            .Turn("body", (0, 0, 0, 0), (0.4f, -14, 0, 0), (0.62f, 16, 0, 0), (1, 0, 0, 0)).Turn("neck2", (0, 0, 0, 0), (0.4f, -24, 0, 0), (0.62f, 30, 0, 0), (1, 0, 0, 0))
            .Turn("hydraL", (0, 0, 0, 0), (0.4f, -30, 0, 0), (0.62f, 46, 0, 0), (1, 0, 0, 0)).Turn("hydraM", (0, 0, 0, 0), (0.4f, -30, 0, 0), (0.62f, 50, 0, 0), (1, 0, 0, 0)).Turn("hydraR", (0, 0, 0, 0), (0.4f, -30, 0, 0), (0.62f, 46, 0, 0), (1, 0, 0, 0))
            .Turn("wingL", (0, 0, 0, 0), (0.4f, 0, 0, 40), (0.62f, 0, 0, -40), (1, 0, 0, 0)).Turn("wingR", (0, 0, 0, 0), (0.4f, 0, 0, -40), (0.62f, 0, 0, 40), (1, 0, 0, 0))
            .Turn("trunk", (0, 0, 0, 0), (0.4f, -80, 0, 0), (0.62f, 20, 0, 0), (1, 0, 0, 0)).Size("body", (0, 1, 1, 1), (0.4f, 0.95f, 1.08f, 0.95f), (0.66f, 1.12f, 0.84f, 1.12f), (1, 1, 1, 1)).Spin("ring", 'y'),
        // A javelin held back over the shoulder, trembling, before it flies.
        ["hurl"] = new Clip(0.5f, true).Turn("armR", (0, -148, 0, 24), (0.5f, -156, 0, 28), (1, -148, 0, 24)).Turn("armL", (0, -78, 0, -10), (0.5f, -72, 0, -14), (1, -78, 0, -10))
            .Turn("body", (0, -10, -26, 0), (0.5f, -13, -30, 0), (1, -10, -26, 0)).Turn("head", (0, 6, 22, 0), (0.5f, 9, 26, 0), (1, 6, 22, 0)).Turn("legL", (0, -20, 0, 0), (1, -20, 0, 0)).Turn("legR", (0, 22, 0, 0), (1, 22, 0, 0)),
        // The hooded walkers never touch the floor.
        ["glide"] = new Clip(1.8f, true).Bob("root", 1.2f, 1, 0, 2.6f).Swing("body", 'x', 3, 0, 7).Swing("body", 'z', 3, 0.25f).Swing("armL", 'x', 7, 0, 10).Swing("armR", 'x', 7, 0.5f, 10).Swing("head", 'y', 6, 0.3f),
        ["chant"] = new Clip(0.8f, true).Bob("root", 0.9f, 2, 0, 5).Turn("armL", (0, -110, 0, -46), (0.5f, -124, 0, -58), (1, -110, 0, -46)).Turn("armR", (0, -110, 0, 46), (0.5f, -124, 0, 58), (1, -110, 0, 46))
            .Swing("head", 'x', 4, 0, -12).Breathe("body", 0.05f, 2),
        // The ice around the behemoth.
        ["halo"] = new Clip(6, true).Spin("ring", 'y'),
        // The roc's turbine never stops.
        ["fan"] = new Clip(0.5f, true).Spin("fan", 'z'),

        // ---- Structures, pickups and shots
        ["tower"] = new Clip(2.4f, true).Bob("orb", 1.2f).Spin("ring", 'y').Swing("flag", 'y', 18).Breathe("orb", 0.06f, 2),
        ["portal"] = new Clip(4, true).Spin("ring", 'y').Spin("swirl", 'y', -2).Spin("core", 'y', 3).Bob("core", 0.8f, 2).Bob("shards", 1.2f).Swing("shards", 'y', 14),
        ["turn"] = new Clip(2.2f, true).Spin("root", 'y').Bob("root", 1, 1, 0, 3.4f),
        ["spinfast"] = new Clip(0.28f, true).Spin("root", 'y'),
        ["pulse"] = new Clip(0.6f, true).Breathe("root", 0.16f).Spin("ring", 'y'),
        ["beckon"] = new Clip(1.8f, true).Breathe("body", 0.04f).Swing("head", 'y', 14).Swing("armR", 'x', 24, 0, -70),
        // Looks over one shoulder, then over the other, and only then ahead.
        ["shifty"] = new Clip(4.2f, true).Breathe("body", 0.03f, 2).Turn("head", (0, 0, 0, 0), (0.12f, 0, 0, 0), (0.18f, 0, 58, 0), (0.36f, 0, 58, 0), (0.42f, 0, -58, 0), (0.62f, 0, -58, 0), (0.7f, 8, 0, 0), (1, 0, 0, 0))
            .Turn("armR", (0, -20, 0, 0), (0.66f, -20, 0, 0), (0.74f, -78, 0, 0), (0.92f, -78, 0, 0), (1, -20, 0, 0)),
        ["offering"] = new Clip(2.4f, true).Bob("orb", 0.8f).Breathe("orb", 0.12f, 2),
        ["adrift"] = new Clip(4, true).Bob("orb", 0.8f, 2).Breathe("orb", 0.12f, 3).Bob("shards", 0.9f).Bob("head", 0.7f, 1, 0.3f).Swing("head", 'z', 4).Bob("armR", 0.6f, 1, 0.6f).Swing("shards", 'y', 3),
        ["scan"] = new Clip(1.6f, true).Move("light", (0, -5.4f, 0, 0), (0.5f, 5.4f, 0, 0), (1, -5.4f, 0, 0)).Move("paper", (0, 0, 0, 0), (0.6f, 0, 0, 0), (0.85f, 0, 0, 3), (1, 0, 0, 0)),
        ["jiggle"] = new Clip(1.6f, true).Turn("lid", (0, 0, 0, 0), (0.7f, 0, 0, 0), (0.78f, -16, 0, 0), (0.86f, 0, 0, 0), (0.93f, -9, 0, 0), (1, 0, 0, 0))
            .Size("root", (0, 1, 1, 1), (0.7f, 1, 1, 1), (0.78f, 0.96f, 1.08f, 0.96f), (0.86f, 1.05f, 0.94f, 1.05f), (1, 1, 1, 1)),
        // A chest about to open, and opening.
        ["rattle"] = new Clip(0.3f, true).Turn("lid", (0, 0, 0, 0), (0.25f, -9, 0, 0), (0.5f, 0, 0, 0), (0.75f, -5, 0, 0), (1, 0, 0, 0)).Swing("root", 'z', 4)
            .Size("root", (0, 1, 1, 1), (0.25f, 0.95f, 1.08f, 0.95f), (0.5f, 1.05f, 0.93f, 1.05f), (1, 1, 1, 1)),
        ["unlid"] = new Clip(0.45f, false).Turn("lid", (0, 0, 0, 0), (0.4f, -128, 0, 0), (0.7f, -104, 0, 0), (1, -112, 0, 0))
            .Size("root", (0, 1.1f, 0.84f, 1.1f), (0.35f, 0.9f, 1.18f, 0.9f), (0.7f, 1.04f, 0.96f, 1.04f), (1, 1, 1, 1)),
        ["sway"] = new Clip(3.2f, true).Swing("top", 'z', 5).Swing("top", 'x', 4, 0.25f).Swing("tip", 'z', 9, 0.15f),
    };
}
