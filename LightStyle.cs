using PeterHan.PLib.Options;
using TUNING;
using UnityEngine;

namespace OniTrueDarkness
{
    #region Shared values

    public static class LightStyle
    {
        // Any lux at all has gameplay effects: it counts as lit for work speed and decor, and stops
        // plants that need darkness. From 500 the game no longer treats the cell as dark for sleeping.
        // A range under 1 lights only the light's own cell, while still sizing the coloured wash.
        public const float Range = 0.75f;

        /// <summary>
        /// The lux of a hat, a gauge or a magma cell: the least at which a tile is not very dim.
        /// Fixed, so that the choice is how dark each level of light looks, not how much is given.
        /// </summary>
        /// <param name="halved">For lights clustered four to a group, which add to one another.</param>
        public static int Lux(bool halved = false)
        {
            int dim = DUPLICANTSTATS.STANDARD.Light.LOW_LIGHT;
            return halved ? dim / 2 : dim;
        }

        /// <summary>
        /// Very dim, as the light of the game's Wood Heater is: for a light that is not to make a
        /// tile dim.
        /// </summary>
        public const int VeryDim = 450;

        // The player's choices, read again each time a colony is loaded.
        public static TrueDarknessSettings Chosen { get; private set; } = new TrueDarknessSettings();

        public static void Load()
        {
            // ReadSettings gives null until the options file has been written once.
            Chosen = POptions.ReadSettings<TrueDarknessSettings>() ?? new TrueDarknessSettings();
        }

        public static readonly Color Blue = new Color(0.2f, 0.45f, 0.9f, 1f);
        public static readonly Color BlueWhite = new Color(0.55f, 0.75f, 1f, 1f);
        public static readonly Color Cyan = new Color(0.2f, 0.8f, 0.9f, 1f);
        // For a heat source over pale art, which washes Orange out to yellow.
        public static readonly Color DeepOrange = new Color(0.9f, 0.3f, 0.05f, 1f);
        // For red over nearly white art, where Red floods it: dimmer, and a little towards yellow.
        public static readonly Color DimRed = new Color(0.45f, 0.2f, 0.1f, 1f);
        public static readonly Color Green = new Color(0.2f, 0.8f, 0.2f, 1f);
        // For a green lamp that looks too green when the other colours are taken away.
        public static readonly Color Lime = new Color(0.5f, 0.8f, 0.2f, 1f);
        public static readonly Color Magenta = new Color(0.9f, 0.2f, 0.8f, 1f);
        // Gives lux, which lifts the darkness, but draws nothing over the art. Color.clear would
        // mean no light at all.
        public static readonly Color NoGlow = new Color(0f, 0f, 0f, 1f);
        public static readonly Color Orange = new Color(0.9f, 0.5f, 0.15f, 1f);
        public static readonly Color Pink = new Color(0.9f, 0.2f, 0.45f, 1f);
        public static readonly Color Red = new Color(0.9f, 0.2f, 0.2f, 1f);
        public static readonly Color ScreenBlue = new Color(0.1f, 0.2f, 1f, 1f);
        public static readonly Color Teal = new Color(0.2f, 0.8f, 0.55f, 1f);
        public static readonly Color White = new Color(0.9f, 0.9f, 0.9f, 1f);
        public static readonly Color Yellow = new Color(0.9f, 0.8f, 0.2f, 1f);
    }

    #endregion
}
