using Newtonsoft.Json;
using PeterHan.PLib.Options;

namespace OniTrueDarkness
{
    #region Options

    /// <summary>
    /// The percentages are of the game's normal brightness. Format is set because PLib's slider
    /// labels default to "G3", which shows 1000 as 1E+03.
    /// </summary>
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class TrueDarknessSettings
    {
        #region Darkness

        [Option("Pitch Black (%)", "A tile with no light at all, where Duplicants get no work bonus. 0 shows nothing. Applies the next time a colony is loaded.", "Darkness", Format = "F0")]
        [Limit(0, 100)]
        [JsonProperty]
        public int PitchBlack { get; set; }

        [Option("Very Dim, at 1 lux (%)", "The faintest light that still counts as lit for work. Applies the next time a colony is loaded.", "Darkness", Format = "F0")]
        [Limit(0, 100)]
        [JsonProperty]
        public int VeryDimLow { get; set; }

        [Option("Very Dim, at 499 lux (%)", "The brightest light a Duplicant still sleeps well in. Applies the next time a colony is loaded.", "Darkness", Format = "F0")]
        [Limit(0, 100)]
        [JsonProperty]
        public int VeryDimHigh { get; set; }

        [Option("Dim, at 500 lux (%)", "Too bright to sleep well. Rises from here to full brightness. Applies the next time a colony is loaded.", "Darkness", Format = "F0")]
        [Limit(0, 100)]
        [JsonProperty]
        public int Dim { get; set; }

        [Option("Full brightness (lux)", "Light at or above this is drawn as the game normally draws it. The game calls 1000 lux Well Lit. Applies the next time a colony is loaded.", "Darkness", Format = "F0")]
        [Limit(500, 2000)]
        [JsonProperty]
        public int FullLux { get; set; }

        [Option("Walls (%)", "A solid tile shows at least this share of the brightness of the brightest open tile beside it, so rooms keep their shape. Applies the next time a colony is loaded.", "Darkness", Format = "F0")]
        [Limit(0, 100)]
        [JsonProperty]
        public int Walls { get; set; }

        [Option("Minimum while using a tool (%)", "Nothing is drawn darker than this while digging, building or using any other tool. 0 leaves the dark as it is. Applies the next time a colony is loaded.", "Darkness", Format = "F0")]
        [Limit(0, 100)]
        [JsonProperty]
        public int ToolMinimum { get; set; }

        [Option("Fade-in (seconds)", "How long a tile takes to brighten fully when light reaches it. Softens lights that hop between tiles, but trails a little behind moving ones. 0 shows light at once. Applies the next time a colony is loaded.", "Darkness", Format = "F2")]
        [Limit(0, 1)]
        [JsonProperty]
        public float FadeInSeconds { get; set; }

        [Option("Fade-out (seconds)", "How long a tile takes to go dark when its light goes. Applies the next time a colony is loaded.", "Darkness", Format = "F1")]
        [Limit(0, 3)]
        [JsonProperty]
        public float FadeSeconds { get; set; }

        #endregion

        #region Work

        [Option("Dark Workspace penalty (%)", "How much slower Duplicants work on a tile under 500 lux, where it is very dim or darker. Eating is slowed too, though a meal still gives the same calories. Above 0, Lit Workspace also needs 1000 lux instead of any light at all. 0 leaves work as the game has it. Applies the next time a colony is loaded.", "Work", Format = "F0")]
        [Limit(0, 50)]
        [JsonProperty]
        public int DarkPenalty { get; set; }

        #endregion

        #region Hats

        // Game reference points: a floor lamp is 1000 lux with a range of 4, a shine bug is 1800 lux
        // with a range of 5 and the Bionic Duplicant's mouth light is 1800 lux with a range of 3.
        [Option("Hat light range (cells)", "How far a skill hat's light reaches, in cells. Solid tiles block it. A floor lamp reaches 4 cells. Applies the next time a colony is loaded.", "Hats", Format = "F0")]
        [Limit(1, 12)]
        [JsonProperty]
        public int HatRange { get; set; }

        [Option("Hat colour strength", "How strongly the orange glow of skill hats is drawn, where 1 is as the game draws it. Does not change the lux. Applies the next time a colony is loaded.", "Hats", Format = "F1")]
        [Limit(0, 8)]
        [JsonProperty]
        public float HatColourStrength { get; set; }

        #endregion

        #region Gauges

        [Option("Gauge colour strength", "How strongly the coloured glow of gauges and indicators is drawn. At 1 it is hard to tell the colour. Does not change the lux. Applies the next time a colony is loaded.", "Gauges", Format = "F1")]
        [Limit(1, 8)]
        [JsonProperty]
        public float GaugeColourStrength { get; set; }

        #endregion

        #region Robots

        [Option("Robot light range (cells)", "How far the light of a robot, or of the Space Scanner's antenna or the Auto-Miner's gun, reaches, in cells. A wider one hides that the game lights whole tiles, which shows as the light hopping after whatever moves. Applies the next time a colony is loaded.", "Robots", Format = "F0")]
        [Limit(1, 8)]
        [JsonProperty]
        public int RobotRange { get; set; }

        [Option("Robot colour strength", "How strongly the coloured glow of robots, the Space Scanner's antenna and the Auto-Miner's gun is drawn, where 1 is as the game draws a light. Does not change the lux. Applies the next time a colony is loaded.", "Robots", Format = "F1")]
        [Limit(0, 8)]
        [JsonProperty]
        public float RobotColourStrength { get; set; }

        #endregion

        #region Defaults

        public TrueDarknessSettings()
        {
            PitchBlack = 8;
            VeryDimLow = 35;
            VeryDimHigh = 55;
            Dim = 75;
            FullLux = 1000;
            Walls = 50;
            ToolMinimum = 0;
            FadeInSeconds = 0.15f;
            FadeSeconds = 0.4f;
            DarkPenalty = 30;
            HatRange = 4;
            HatColourStrength = 2f;
            GaugeColourStrength = 2f;
            RobotRange = 2;
            RobotColourStrength = 2f;
        }

        #endregion
    }

    #endregion
}
