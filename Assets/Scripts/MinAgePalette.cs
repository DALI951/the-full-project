using UnityEngine;

/// <summary>
/// MinAge Art Bible — Single authoritative color palette for the Age of Empires IV golden-hour visual style.
/// Style: Warm storybook-realistic medieval RTS with golden afternoon sun, cool slate shadow bounce,
/// burnished heraldic gold accents, and high-readability silhouettes from an isometric 48-degree camera.
/// </summary>
public static class MinAgePalette
{
    // Environment & Terrain
    public static readonly Color MeadowLush      = Hex("#5F7D38");
    public static readonly Color ForestShade     = Hex("#365224");
    public static readonly Color DirtRoadWarm    = Hex("#8C6F4C");
    public static readonly Color ForestMulch     = Hex("#4F3B26");
    public static readonly Color LimestoneRock   = Hex("#7B766E");
    public static readonly Color RiverShallow    = Hex("#2E808F");
    public static readonly Color RiverDeep       = Hex("#0F3357");

    // Lighting & Atmosphere
    public static readonly Color SunGolden       = Hex("#FFE5BA");
    public static readonly Color AmbientSky      = Hex("#8DAEDB");
    public static readonly Color AmbientEquator  = Hex("#8C8472");
    public static readonly Color AmbientGround   = Hex("#473D31");
    public static readonly Color ValleyHaze      = Hex("#B5C4CF");
    public static readonly Color TorchFlame      = Hex("#FF9433");

    // UI & Heraldry
    public static readonly Color SlateNavyBg     = new Color(0.055f, 0.082f, 0.135f, 0.94f);
    public static readonly Color SlateNavyPanel  = new Color(0.085f, 0.120f, 0.190f, 0.96f);
    public static readonly Color RoyalGold       = Hex("#D9B24C");
    public static readonly Color BrightGold      = Hex("#F5D36C");
    public static readonly Color ParchmentText   = Hex("#F2ECE0");
    public static readonly Color MutedParchment  = Hex("#B8B09E");
    public static readonly Color CrimsonAccent   = Hex("#C4362D");
    public static readonly Color EmeraldSelect   = Hex("#42D96B");
    public static readonly Color RallyBlue       = Hex("#3CA0F5");

    // Fog of War
    public static readonly Color FogUnexplored   = new Color(0.025f, 0.036f, 0.058f, 0.96f);
    public static readonly Color FogExplored     = new Color(0.045f, 0.062f, 0.095f, 0.44f);

    public static Color Hex(string hex)
    {
        return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;
    }
}
