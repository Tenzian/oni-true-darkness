using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using KMod;
using PeterHan.PLib.Core;
using PeterHan.PLib.Options;
using TUNING;
using UnityEngine;

namespace OniTrueDarkness
{
    #region Mod setup

    public sealed class TrueDarknessMod : UserMod2
    {
        public override void OnLoad(Harmony harmony)
        {
            base.OnLoad(harmony);
            PUtil.InitLibrary();
            new POptions().RegisterOptions(this, typeof(TrueDarknessSettings));
        }

        // Not in OnLoad, so that a fog writer replaced by any other mod can be seen.
        public override void OnAllModsLoaded(Harmony harmony, IReadOnlyList<Mod> mods)
        {
            base.OnAllModsLoaded(harmony, mods);
            Darkness.Install();
        }
    }

    #endregion

    #region Darkness

    /// <summary>
    /// Stands in for the game's fog of war writer, which runs on worker threads every frame for the
    /// cells on screen. Anything that needs Unity is read beforehand, on the main thread.
    /// </summary>
    internal static class Darkness
    {
        private static TrueDarknessSettings settings = new TrueDarknessSettings();

        private static bool darkening;
        private static float fadeInStep;
        private static float fadeOutStep;
        private static int frame;
        private static float minimum;
        private static float sunlight;
        private static int topRow;

        // What each cell was last drawn at, and when, for fading.
        private static int[] drawnFrame;
        private static float[] shown;

        public static void BeginFrame()
        {
            if (!Grid.IsInitialized())
            {
                return;
            }
            if (shown == null || shown.Length != Grid.CellCount)
            {
                drawnFrame = new int[Grid.CellCount];
                shown = new float[Grid.CellCount];
            }
            frame++;

            WorldContainer world = ClusterManager.Instance != null ? ClusterManager.Instance.activeWorld : null;
            topRow = world != null ? world.WorldSize.y + world.WorldOffset.y - 1 : Grid.HeightInCells;
            sunlight = world != null ? world.currentSunlightIntensity : 0f;

            // Overlays are for planning, so they are left alone.
            darkening = world != null
                && PropertyTextures.IsFogOfWarEnabled
                && OverlayScreen.Instance != null
                && OverlayScreen.Instance.GetMode() == OverlayModes.None.ID;

            // Timelapse pictures record the dark as it is: no help for a selected tool, and no fade.
            bool capturing = GameUtil.IsCapturingTimeLapse();

            InterfaceTool tool = PlayerController.Instance != null ? PlayerController.Instance.ActiveTool : null;
            minimum = !capturing && tool != null && !(tool is SelectTool) ? settings.ToolMinimum / 100f : 0f;

            fadeInStep = capturing ? 1f : FadeStep(settings.FadeInSeconds);
            fadeOutStep = capturing ? 1f : FadeStep(settings.FadeSeconds);
        }

        public static void Install()
        {
            FieldInfo field = AccessTools.Field(typeof(PropertyTextures), "UpdateFogOfWar");
            var current = field?.GetValue(null) as Delegate;
            if (current == null || current.Method.DeclaringType.Assembly != typeof(PropertyTextures).Assembly)
            {
                PUtil.LogWarning("The game's fog of war writer is missing or already replaced, most likely by another darkness mod. True Darkness is doing nothing.");
                return;
            }
            field.SetValue(null, Delegate.CreateDelegate(field.FieldType, AccessTools.Method(typeof(Darkness), nameof(WriteFog))));
        }

        public static void LoadSettings()
        {
            settings = POptions.ReadSettings<TrueDarknessSettings>() ?? new TrueDarknessSettings();
        }

        private static float BandBrightness(int cell)
        {
            int lux = (int)(Grid.ExposedToSunlight[cell] / 255f * sunlight) + Grid.LightCount[cell];
            int sleepLimit = DUPLICANTSTATS.STANDARD.Light.LOW_LIGHT;
            if (lux <= 0)
            {
                return settings.PitchBlack / 100f;
            }
            if (lux >= settings.FullLux)
            {
                return 1f;
            }
            if (lux < sleepLimit)
            {
                return Mathf.Lerp(settings.VeryDimLow, settings.VeryDimHigh, Mathf.InverseLerp(1, sleepLimit - 1, lux)) / 100f;
            }
            return Mathf.Lerp(settings.Dim, 100, Mathf.InverseLerp(sleepLimit, settings.FullLux, lux)) / 100f;
        }

        private static float CellBrightness(int cell)
        {
            float brightness = BandBrightness(cell);
            if (!Grid.Solid[cell])
            {
                return brightness;
            }
            float share = settings.Walls / 100f;
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int beside = cell + dx + dy * Grid.WidthInCells;
                    // Unexplored neighbours are skipped so their light does not show through.
                    if (Grid.IsValidCell(beside) && !Grid.Solid[beside] && Grid.Visible[beside] > 0)
                    {
                        brightness = Mathf.Max(brightness, BandBrightness(beside) * share);
                    }
                }
            }
            return brightness;
        }

        private static float Fade(int cell, float target)
        {
            // A cell just scrolled into view has only a stale value, so it is not faded from.
            float value = drawnFrame[cell] == frame - 1
                ? Mathf.Clamp(target, shown[cell] - fadeOutStep, shown[cell] + fadeInStep)
                : target;
            drawnFrame[cell] = frame;
            shown[cell] = value;
            return value;
        }

        /// <returns>How much of full brightness a fade may cover this frame.</returns>
        private static float FadeStep(float seconds)
        {
            return seconds > 0f ? Time.unscaledDeltaTime / seconds : 1f;
        }

        private static void WriteFog(TextureRegion region, int x0, int y0, int x1, int y1)
        {
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    int cell = Grid.XYToCell(x, y);
                    // As the game does, cells beyond the active world repeat its top row.
                    int source = Grid.IsActiveWorld(cell) ? cell : Grid.XYToCell(x, topRow);
                    byte explored = Grid.IsValidCell(source) ? Grid.Visible[source] : (byte)0;
                    if (darkening && explored > 0)
                    {
                        float brightness = Fade(cell, Mathf.Max(CellBrightness(source), minimum));
                        region.SetBytes(x, y, (byte)(explored * brightness));
                    }
                    else
                    {
                        region.SetBytes(x, y, explored);
                    }
                }
            }
        }
    }

    #endregion

    #region Patches

    [HarmonyPatch(typeof(Game), "OnPrefabInit")]
    internal static class GameOnPrefabInitPatch
    {
        internal static void Postfix(Game __instance)
        {
            Darkness.LoadSettings();
            // Before any building spawns, as their lights are set up from these.
            LightStyle.Load();
            __instance.gameObject.AddOrGet<MagmaGlow>();
        }
    }

    // Standard and Bionic Duplicants both use MinionIdentity.
    [HarmonyPatch(typeof(MinionIdentity), "OnPrefabInit")]
    internal static class MinionIdentityOnPrefabInitPatch
    {
        internal static void Postfix(MinionIdentity __instance)
        {
            __instance.gameObject.AddOrGet<HatLight>();
        }
    }

    [HarmonyPatch(typeof(PropertyTextures), "LateUpdate")]
    internal static class PropertyTexturesLateUpdatePatch
    {
        internal static void Prefix()
        {
            Darkness.BeginFrame();
        }
    }

    #endregion
}
