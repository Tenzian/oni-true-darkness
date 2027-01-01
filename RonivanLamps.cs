using System.Collections.Generic;
using UnityEngine;
using static OniTrueDarkness.Art;

namespace OniTrueDarkness
{
    #region The lamps of Ronivan's Legacy

    // The part of the lamp table for the buildings of the mod Ronivan's Legacy, apart from the rest
    // as there are so many. A region per module of the mod, and within each by the name of the
    // building in its code.
    public static partial class LampTable
    {
        // A method rather than a field, as fields of two files are set up in no particular order,
        // and these go by the animation lists of the other.
        private static Dictionary<string, Lamp[]> RonivanLegacyLamps()
        {
            var idle = new[] { "on" };
            var starting = new[] { "working_pre" };
            var loop = new[] { "working_loop" };
            var stopping = new[] { "working_pst" };
            var changing = new[] { "working_pre", "working_pst" };

            // The lamp on top of the custom combustion and gas generators.
            Lamp[] engineLamps =
            {
                Status(LightStyle.Red, LightStyle.Green, LightStyle.Green, At(0f, 4.37f)),
            };
            // The dome on the Chlorine Gas Filter and the CO2 Filter.
            Lamp[] filterLamps =
            {
                Status(LightStyle.Red, LightStyle.Red, LightStyle.Red, At(0f, 0.75f, 0f, 1.25f)),
            };
            // The three pips of a rail's reduction valve.
            Lamp[] railValveLamps =
            {
                Diffuse(LightStyle.Lime, new[] { "on", "on_flow" },
                    At(0.25f, 0.85f, 0.25f, 1.1f)),
            };
            // The acid and liquid mixers.
            Lamp[] mixerLamps = { Status(At(0f, 2.84f)) };

            return new Dictionary<string, Lamp[]>
            {
                #region Chemical Processing
                { "Chemical_AIO_ChlorinePump", filterLamps },
                // The strip of the Advanced Kiln, which wears unused art of the game's.
                { "Chemical_AdvancedKiln", new[] {
                    Diffuse(LightStyle.White, loop, At(-1f, 1.82f, 0f, 1.82f, 1f, 1.82f)) } },
                // Yellow while it waits, and red once it has finished.
                { "Chemical_AdvancedMetalRefinery", new[] {
                    Point(At(-1.2f, 0.88f),
                        (idle, LightStyle.Yellow),
                        (Working, LightStyle.Green),
                        (new[] { "working_pst_complete" }, LightStyle.Red)) } },
                { "Chemical_AmmoniaBreaker", new[] {
                    Status(At(0f, 1.73f)),
                    // The porthole.
                    Diffuse(LightStyle.Blue, Running, At(0f, 0.75f, 0f, 1.25f)) } },
                { "Chemical_AmmoniaCompressor", new[] { Status(At(0.43f, 1.3f)) } },
                { "Chemical_BallCrusherMill", new[] { Status(At(1f, 2.64f)) } },
                { "Chemical_CarbonDioxideCompressor", new[] { Status(At(0.43f, 1.3f)) } },
                { "Chemical_ChlorineCompressor", new[] { Status(At(0.43f, 1.3f)) } },
                { "Chemical_Co2Pump", filterLamps },
                { "Chemical_Co2Recycler", new[] {
                    // The lower lamp, then the upper, which is dark while it waits.
                    Status(At(0.21f, 1.44f)),
                    Diffuse(At(0.18f, 1.68f),
                        (starting, LightStyle.Yellow),
                        (loop, LightStyle.Yellow),
                        (stopping, LightStyle.Red)),
                    // The porthole, and the grill.
                    Diffuse(LightStyle.Blue, loop, At(-0.13f, 2.56f)),
                    Diffuse(LightStyle.Orange, loop, At(1.1f, 1.4f, 1.8f, 1.4f)) } },
                { "Chemical_Coal_Boiler", new[] {
                    Status(At(-0.72f, 1.83f)),
                    // The firebox.
                    Diffuse(LightStyle.Orange, Running, At(-0.66f, 1.3f)) } },
                { "Chemical_CrudeOilRefinery", new[] { Status(At(0.07f, 2.18f)) } },
                { "Chemical_CrudeOilRefineryStaged", new[] { Status(At(-1.09f, 1.45f)) } },
                { "Chemical_ElectricBoiler", new[] { Status(At(-0.24f, 1.27f)) } },
                { "Chemical_EndothermicUnit", new[] {
                    Status(At(-0.4f, 1.75f, -0.4f, 2.25f)) } },
                { "Chemical_Gas_Boiler", new[] {
                    Status(At(-0.06f, 1.71f)),
                    // The window onto the flame.
                    Diffuse(LightStyle.Blue, Working, At(-0.57f, 1.76f)) } },
                { "Chemical_GlassFoundry", new[] {
                    Status(LightStyle.Green, LightStyle.Yellow, LightStyle.Red, At(-0.24f, 1.67f)),
                    // The flames of the two burners.
                    Diffuse(LightStyle.BlueWhite, new[] { "working_pre", "working_loop" },
                        At(-1.3f, 1.45f, -1.3f, 2.05f)) } },
                { "Chemical_Liquid_Boiler", new[] {
                    Status(At(-0.06f, 1.71f)),
                    // The window onto the flame.
                    Diffuse(LightStyle.Orange, Working, At(-0.57f, 1.76f)) } },
                { "Chemical_MixingUnit", new[] {
                    Status(At(1.32f, 1.4f)),
                    // The screen.
                    Diffuse(LightStyle.Blue, Running, At(-0.4f, 1.4f, 0.2f, 1.4f)) } },
                { "Chemical_NaphthaReformer", new[] {
                    Status(At(-0.62f, 1.52f)),
                    // The porthole, below the platform.
                    Diffuse(LightStyle.Yellow, Running, At(-0.63f, -0.76f)) } },
                { "Chemical_PropaneReformer", new[] { Status(At(0.31f, 2.79f)) } },
                { "Chemical_RawGasRefinery", new[] { Status(At(-0.28f, 3.37f)) } },
                { "Chemical_RawGasRefineryStaged", new[] { Status(At(-1.1f, 1.45f)) } },
                { "Chemical_RayonLoom", new[] {
                    Status(LightStyle.Red, LightStyle.Yellow, LightStyle.Green,
                        At(1.75f, 2.13f, 2.25f, 2.13f)),
                    // The screen.
                    Diffuse(LightStyle.Green, loop, At(1.72f, 2.51f)) } },
                { "Chemical_SelectiveArcFurnace", new[] {
                    Status(At(0.21f, 2.2f)),
                    // The porthole, and the flame above it.
                    Diffuse(LightStyle.BlueWhite, Working,
                        At(-1.26f, 1.75f, -1.26f, 2.25f, -1.1f, 3f)) } },
                { "Chemical_SmallCrusherMill", new[] {
                    Status(LightStyle.Red, LightStyle.Green, LightStyle.Green,
                        At(-0.12f, 0.48f)) } },
                { "Chemical_SoilMixer", new[] { Status(At(1.15f, 1.52f)) } },
                { "Chemical_SourGasSweetener", new[] { Status(At(0.41f, 1.15f)) } },
                { "Chemical_SourWaterStripper", new[] { Status(At(2.14f, 1.39f)) } },
                { "Chemical_SyngasRefinery", new[] {
                    Status(At(0.52f, 2.21f)),
                    // The furnace.
                    Diffuse(LightStyle.Lime, Running, At(-0.7f, 1.12f)) } },
                { "Chemical_SynthesizerNitric", mixerLamps },
                { "Chemical_SynthesizerSaltWater", mixerLamps },
                { "Chemical_SynthesizerSulfuric", mixerLamps },
                { "Chemical_Wooden_Boiler", new[] {
                    Status(At(-0.75f, 1.86f, -0.25f, 1.86f)),
                    // The firebox, whose flames the art draws green.
                    Diffuse(LightStyle.Lime, loop, At(-1.05f, 1.55f)) } },
                #endregion

                #region Bio-Chemistry
                { "Biochemistry_AlgaeGrowingBasin", new[] {
                    Status(At(1.14f, 0.62f)),
                    // The monitor.
                    Diffuse(LightStyle.Blue, Working, At(-3.12f, 1.16f)) } },
                { "Biochemistry_AnaerobicDigester", new[] {
                    Status(LightStyle.Yellow, LightStyle.Red, LightStyle.Red,
                        At(-0.4f, 1.39f)) } },
                { "Biochemistry_BiodieselGenerator", new[] { Status(At(-0.66f, 1.56f)) } },
                { "Biochemistry_BiodieselRefinery", new[] {
                    Status(At(-1.09f, 3.08f)),
                    // The porthole.
                    Diffuse(LightStyle.Cyan, Running, At(-1.1f, 1.9f, -1.1f, 2.4f)) } },
                { "Biochemistry_BioplasticPrinter", new[] {
                    // Its lamp is cyan while it prints.
                    Point(At(-1.25f, 0.75f, -1.25f, 1.25f),
                        (new[] { "on", "stop" }, LightStyle.Red),
                        (changing, LightStyle.Yellow),
                        (loop, LightStyle.Cyan)),
                    // The screen.
                    Diffuse(LightStyle.Cyan,
                        new[] { "on", "working_pre", "working_loop", "working_pst", "stop" },
                        At(0.47f, 1.14f)) } },
                { "Biochemistry_ExpellerPress", new[] {
                    Status(LightStyle.Red, LightStyle.Red, LightStyle.Yellow,
                        At(-1.02f, 1.68f)) } },
                { "Biochemistry_SynthesizerPhytoOil", mixerLamps },
                #endregion

                #region Metallurgy
                { "Metallurgy_BallCrusherMill", new[] { Status(At(0.43f, 2.64f)) } },
                // The window onto the furnace.
                { "Metallurgy_BasicOilRefinery", new[] {
                    Diffuse(LightStyle.Orange, Working, At(-0.8f, 1.2f)) } },
                { "Metallurgy_PlasmaFurnace", new[] {
                    Status(At(0.88f, 2.7f)),
                    // The lamp on the arm, dark while it waits.
                    Diffuse(At(1.24f, 3.7f),
                        (starting, LightStyle.Yellow),
                        (loop, LightStyle.Green),
                        (stopping, LightStyle.Red)),
                    // The plasma, and the coils.
                    Diffuse(LightStyle.Violet, Running, At(-1f, 3.2f)),
                    Diffuse(LightStyle.Orange, Working, At(2.1f, 1.8f, 2.1f, 2.94f)) } },
                #endregion

                #region Mining
                { "Mining_AugerDrill", new[] {
                    // The traffic light.
                    Point("signal_light_green", LightStyle.Green,
                        At(-1.75f, 5.53f, -1.25f, 5.53f)),
                    Point("signal_light_yellow", LightStyle.Yellow,
                        At(-1.75f, 5.75f, -1.25f, 5.75f, -1.75f, 6.25f, -1.25f, 6.25f)),
                    // The light inside the output hatch, which shuts as the drill works.
                    Diffuse(LightStyle.Yellow, idle, At(4.84f, 2.84f)) } },
                { "Mining_CNCMachine", new[] {
                    // The light inside, which the door shuts in as it works.
                    Diffuse(LightStyle.White, idle, At(0f, 2.55f)),
                    // The screen.
                    Diffuse(LightStyle.Green, Working, At(1.98f, 1.8f, 1.98f, 2.3f)) } },
                { "Mining_MineralDrill", new[] {
                    Status(LightStyle.Red, LightStyle.Green, LightStyle.Yellow,
                        At(1.63f, 1.69f)) } },
                #endregion

                #region Machinery
                { "EthanolStill", new[] {
                    Status(LightStyle.Red, LightStyle.Red, LightStyle.Red,
                        At(-1.25f, 0.9f, -0.75f, 0.9f)) } },
                { "FlocculationSieve", new[] { Status(At(0.78f, 0.7f)) } },
                // The two screens of the Slime Vat.
                { "SlimeVat", new[] {
                    Diffuse(At(-0.81f, 1.34f, 1.08f, 2.71f),
                        (idle, LightStyle.Blue),
                        (Working, LightStyle.Green)) } },
                #endregion

                #region Nuclear Processing
                { "HepCalcinator", new[] {
                    Status(LightStyle.Yellow, LightStyle.Green, LightStyle.Yellow,
                        At(0.46f, 1.32f)),
                    // The beam from the furnace, and the charts on the screen.
                    Diffuse(LightStyle.Blue, loop, At(-3f, 1.4f, -2f, 1.4f)),
                    Diffuse(LightStyle.Cyan, Working, At(2f, 1.45f)) } },
                { "HepCentrifuge", new[] {
                    Status(LightStyle.Red, LightStyle.Red, LightStyle.Green,
                        At(-0.35f, 0.75f, -0.35f, 1.25f)),
                    // The tube.
                    Diffuse(LightStyle.Lime, Running, At(-0.3f, 1.9f, -0.3f, 2.9f)) } },
                { "HepProjector", new[] {
                    // The glows above and below, and the bulb.
                    Diffuse(At(0f, -0.2f, 0f, 1.2f),
                        (idle, LightStyle.Red),
                        (changing, LightStyle.Yellow),
                        (loop, LightStyle.Green)),
                    Diffuse(LightStyle.Green, Running, At(0f, 0.5f)) } },
                // The tube of the ABWR Reactor, which hangs below its floor.
                { "LightReactor", new[] {
                    Diffuse(LightStyle.Green,
                        new[] { "working_loop", "working_pst", "venting", "venting_issue",
                            "almost_meltdown_pre", "almost_meltdown_loop", "meltdown_pre" },
                        At(-0.5f, -1.7f, 0.5f, -1.7f, -0.5f, -0.7f, 0.5f, -0.7f)) } },
                #endregion

                #region Engineering
                // The Cement Mixer's bulb.
                { "CementMixer", new[] {
                    Point(LightStyle.Yellow, loop, At(-0.8f, 1.8f)) } },
                // The lamp on the Security Glass Door, out of sight while it is open.
                { "GlassDoorComplex", new[] {
                    Diffuse(At(0f, 1.29f),
                        (new[] { "closed", "locked_pst" }, LightStyle.Green),
                        (new[] { "locked_pre" }, LightStyle.Yellow),
                        (new[] { "locked" }, LightStyle.Red)) } },
                #endregion

                #region High Pressure Applications
                // The Heavy-Duty Loader's lamp, which its art shows lit even while it is off.
                { "HPA_InBox", new[] {
                    Point(LightStyle.Yellow,
                        new[] { "on", "off", "working_pre", "working_loop", "working_pst" },
                        At(0.46f, 0.21f)) } },
                { "HPA_MultiSolidFilter", new[] {
                    Point(LightStyle.Yellow, Running, At(0.36f, 0.19f)) } },
                { "HPA_SolidRailValve", railValveLamps },
                { "HPA_TransferArm", new[] {
                    Point("light_bloom", LightStyle.Yellow, At(0.71f, 0.29f)) } },
                { "PressureGasPump", new[] {
                    Status(LightStyle.Yellow, LightStyle.Yellow, LightStyle.Green,
                        At(0.56f, 2.2f)) } },
                { "PressureLiquidPump", new[] {
                    Status(LightStyle.Yellow, LightStyle.Yellow, LightStyle.Green,
                        At(-0.22f, 2.39f)) } },
                #endregion

                #region Logistics
                // These are lit as the game's own shipping buildings are.
                { "LogisticFilter", new[] {
                    Point("light_bloom", LightStyle.Yellow,
                        At(0.25f, 0.75f, 0.75f, 0.75f, 0.25f, 1.25f, 0.75f, 1.25f)) } },
                { "LogisticLoader", new[] {
                    Point("light_bloom", LightStyle.Yellow, At(0f, 1.75f, 0f, 2.25f)) } },
                { "LogisticRailValve", railValveLamps },
                { "LogisticTransferArm", new[] {
                    Point("light_bloom", LightStyle.Yellow, At(-0.65f, 0.9f)) } },
                #endregion

                #region Refrigeration
                // The dot below the Household Fridge's gauge.
                { "AIO_FridgeLarge", new[] {
                    Diffuse(LightStyle.Orange, new[] { "working" }, At(-0.18f, 0.97f)) } },
                #endregion

                #region Custom Generators
                { "CustomMethaneGenerator", engineLamps },
                { "CustomPetroleumGenerator", engineLamps },
                { "CustomSolidGenerator", new[] { Status(At(-0.78f, 1.26f)) } },
                // The green ring about the lamp is across two tiles.
                { "CustomSteamGenerator", new[] {
                    Point(At(0f, 1.75f, 0f, 2.25f),
                        (new[] { "on", "working_pre", "buildup" }, LightStyle.Yellow),
                        (Running, LightStyle.Green),
                        (new[] { "overheated" }, LightStyle.Red)) } },
                #endregion
            };
        }

        // The status lamp of most of the mod's machines: red while they wait, yellow as they start
        // and stop, and green while they work.
        private static Lamp Status(Vector2[] tiles)
        {
            return Status(LightStyle.Red, LightStyle.Yellow, LightStyle.Yellow, tiles);
        }

        // For a machine whose lamp goes otherwise.
        private static Lamp Status(Color idle, Color starting, Color stopping, Vector2[] tiles)
        {
            return Point(tiles,
                (new[] { "on" }, idle),
                (new[] { "working_pre" }, starting),
                (new[] { "working_loop" }, LightStyle.Green),
                (new[] { "working_pst" }, stopping));
        }
    }

    #endregion
}
