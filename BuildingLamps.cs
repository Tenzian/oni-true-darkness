using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TUNING;
using UnityEngine;

namespace OniTrueDarkness
{
    #region Pumps, valves and temperature control

    // Pumps have lamps: the two large ones while they work, and the Mini Gas Pump a blue one, or a
    // red one while off.
    [HarmonyPatch(typeof(Pump), "OnSpawn")]
    public static class Pump_OnSpawn_Patch
    {
        public static void Postfix(Pump __instance)
        {
            var anim = __instance.GetComponent<KBatchedAnimController>();
            // The Mini Liquid Pump draws both colours with one sprite, which moves between them.
            if (__instance.PrefabID() == LiquidMiniPumpConfig.ID)
            {
                StateLight.Add(__instance.gameObject, () => anim.currentAnim != "off", 0f,
                    LightStyle.Blue, LightStyle.Red)
                    .Point()
                    .Follow("blue_bloom");
                return;
            }

            // The Mini Gas Pump's body is nearly white.
            if (__instance.PrefabID() == GasMiniPumpConfig.ID)
            {
                foreach (var (sprite, colour) in new[] {
                    ("blue_bloom", LightStyle.Blue), ("red_bloom", LightStyle.Red) })
                {
                    StateLight.Add(__instance.gameObject, () =>
                        {
                            anim.GetSymbolLocalTransform(sprite, out bool drawn);
                            return drawn ? colour : Color.clear;
                        })
                        .TakeAway(0.7f)
                        .Point()
                        .Follow(sprite);
                }

                return;
            }

            // The Liquid Pump's lamp is on the border between its two rows of tiles.
            if (__instance.PrefabID() == LiquidPumpConfig.ID)
            {
                StateLight.Add(__instance.gameObject, () =>
                    {
                        anim.GetSymbolLocalTransform("lamp_bloom", out bool drawn);
                        return drawn ? LightStyle.Yellow : Color.clear;
                    })
                    .Point(new Vector2(-0.4f, 0.75f), new Vector2(-0.4f, 1.25f))
                    .Follow("lamp_bloom");
                return;
            }

            var lights = __instance.gameObject.AddOrGet<GaugeLights>();
            lights.Add(anim, "lamp_bloom", level => LightStyle.Yellow, point: true);
            lights.Add(anim, "blue_bloom", level => LightStyle.Blue, point: true);
            lights.Add(anim, "red_bloom", level => LightStyle.Red, point: true);
        }
    }

    // Gas and Liquid Valves, and the shutoffs, which are a kind of valve, light up while open.
    [HarmonyPatch(typeof(ValveBase), "OnSpawn")]
    public static class ValveBase_OnSpawn_Patch
    {
        public static void Postfix(ValveBase __instance)
        {
            __instance.gameObject.AddOrGet<GaugeLights>().Add(
                __instance.GetComponent<KBatchedAnimController>(), "light_bloom",
                level => LightStyle.Green, point: true);
        }
    }

    // The Conveyor Shutoff's art has an animation with a red stop sign that the game never plays:
    // one held shut by automation looks as dark as one with no power. This plays it for the former.
    // As the game treats a shutoff with no automation wire as held shut, that shows the sign too.
    public sealed class ShutoffSign : KMonoBehaviour, IRenderEveryTick
    {
        private KBatchedAnimController anim;
        private BuildingEnabledButton button;
        private Operational operational;
        private EnergyConsumer power;

        protected override void OnSpawn()
        {
            base.OnSpawn();
            anim = GetComponent<KBatchedAnimController>();
            button = GetComponent<BuildingEnabledButton>();
            operational = GetComponent<Operational>();
            power = GetComponent<EnergyConsumer>();
        }

        // Watched rather than set on an event, as the game plays the one animation for off for
        // every reason, and nothing says when only the reason changes.
        public void RenderEveryTick(float dt)
        {
            if (anim.currentAnim != "off" && anim.currentAnim != "off_flow")
            {
                return;
            }

            bool held = power.IsPowered && (button == null || button.IsEnabled)
                && !operational.GetFlag(LogicOperationalController.LogicOperationalFlag);
            string wanted = held ? "off_flow" : "off";
            if (anim.currentAnim != wanted)
            {
                // Played once, it shudders and then stays on its last frame.
                anim.Play(wanted);
            }
        }
    }

    // The Conveyor Shutoff shows a green arrow while it is on, and a red stop sign while it is held
    // shut. Its two domes light up with the arrow, and are left to the art: lights on them as well
    // are too bright.
    [HarmonyPatch(typeof(SolidLogicValve), "OnSpawn")]
    public static class SolidLogicValve_OnSpawn_Patch
    {
        public static void Postfix(SolidLogicValve __instance)
        {
            __instance.gameObject.AddOrGet<ShutoffSign>();
            var anim = __instance.GetComponent<KBatchedAnimController>();
            bool IsSignShown(bool stop)
            {
                // The animation for off holds the sign with no picture, which the game still
                // reports as drawn.
                anim.GetSymbolLocalTransform("stop_symbol", out bool drawn);
                return drawn && anim.currentAnim != "off"
                    && (anim.currentAnim == "off_flow") == stop;
            }

            // The sign is midway between the two tiles, so both are lit.
            var tiles = new[] { new Vector2(-0.25f, 0.5f), new Vector2(-0.25f, 1.5f) };
            StateLight.Add(__instance.gameObject, () => IsSignShown(false), 0f,
                LightStyle.Green, Color.clear)
                .Point(tiles)
                .Follow("stop_symbol");
            StateLight.Add(__instance.gameObject, () => IsSignShown(true), 0f,
                LightStyle.Red, Color.clear)
                .Point(tiles)
                .Follow("stop_symbol");
        }
    }

    // The lamp of the Thermo Aquatuner, and of the Thermo Regulator, which glows while they work.
    [HarmonyPatch(typeof(AirConditioner), "OnSpawn")]
    public static class AirConditioner_OnSpawn_Patch
    {
        public static void Postfix(AirConditioner __instance)
        {
            var anim = __instance.GetComponent<KBatchedAnimController>();
            if (__instance.PrefabID() != LiquidConditionerConfig.ID)
            {
                __instance.gameObject.AddOrGet<GaugeLights>().Add(
                    anim, "light_bloom", level => LightStyle.Yellow, point: true);
                return;
            }

            Color LampColour()
            {
                anim.GetSymbolLocalTransform("light_bloom", out bool drawn);
                return drawn ? LightStyle.Yellow : Color.clear;
            }

            // The Aquatuner's lamp is midway between its two bottom tiles, so both are lit.
            StateLight.Add(__instance.gameObject, LampColour)
                .Point(new Vector2(-0.5f, 0.5f), new Vector2(0.5f, 0.5f))
                .Follow("light_bloom");
        }
    }

    #endregion

    #region Metal Refinery and Power Bank Charger

    // The Metal Refinery shows a green lamp while it can operate, and a red one below it otherwise.
    [HarmonyPatch(typeof(LiquidCooledRefinery), "OnSpawn")]
    public static class LiquidCooledRefinery_OnSpawn_Patch
    {
        public static void Postfix(LiquidCooledRefinery __instance)
        {
            // The lamps are placed by eye from this building's art, which others need not share.
            if (__instance.PrefabID() != MetalRefineryConfig.ID)
            {
                return;
            }

            var operational = __instance.GetComponent<Operational>();
            StateLight
                .Add(__instance.gameObject, () => operational.IsOperational, 0f,
                    LightStyle.Green, LightStyle.Red)
                .Point()
                .SetPlaces(new Vector2(-0.82f, 1.35f), new Vector2(-0.82f, 0.63f));
        }
    }

    // The Power Bank Charger's lamp is red until it charges, and then green. While it charges, a
    // wheel also turns below the lamp, and arrows light up beside it. Its charge gauge is lit with
    // the other gauges.
    [HarmonyPatch(typeof(ElectrobankCharger.Instance), MethodType.Constructor,
        typeof(IStateMachineTarget), typeof(ElectrobankCharger.Def))]
    public static class ElectrobankCharger_Instance_Patch
    {
        public static void Postfix(ElectrobankCharger.Instance __instance)
        {
            var anim = __instance.GetComponent<KBatchedAnimController>();
            bool IsCharging()
            {
                anim.GetSymbolLocalTransform("green_light_bloom", out bool drawn);
                return drawn;
            }

            // Measured from the art. The lamp's light serves the arrows beside it too.
            StateLight.Add(anim.gameObject, IsCharging, 0f, LightStyle.Green, LightStyle.Red)
                .Point()
                .SetPlaces(new Vector2(-0.2f, 1.08f), new Vector2(-0.2f, 1.08f));
            StateLight.Add(anim.gameObject, IsCharging, 0.53f, LightStyle.Green, Color.clear)
                .SetPlaces(new Vector2(0.07f, 0.53f), new Vector2(0.07f, 0.53f));
        }
    }

    #endregion

    #region Building lamps and glows

    // The fires, lamps and glowing parts of buildings that have no gauge or state of their own to
    // go by, only their animation. The lights are steady where the art pulses. Bulbs and indicator
    // lamps are point lamps; fires, windows, screens and other soft glows are diffuse.
    [HarmonyPatch(typeof(BuildingComplete), "OnSpawn")]
    public static class BuildingComplete_OnSpawn_Patch
    {
        private static readonly string[] Working = { "working_pre", "working_loop", "working_pst" };
        // For art that starts to glow only as working_pre ends.
        private static readonly string[] Running = { "working_loop", "working_pst" };
        // For lamps that are also lit while the building is ready to work.
        private static readonly string[] Powered =
            { "on", "working_pre", "working_loop", "working_pst", "working_pst_complete" };
        private static readonly string[] Controlling = { "working_pre", "hat_pre",
            "working_loop_1", "working_loop_2", "working_loop_3", "working_loop_4",
            "working_loop_5", "working_pst", "working_hat_pst" };
        // Every state of the Research Reactor short of the wreck that a meltdown leaves.
        private static readonly string[] Intact = { "on", "off", "working_pre", "working_loop",
            "working_pst", "venting", "venting_issue", "almost_meltdown_pre",
            "almost_meltdown_loop", "meltdown_pre", "meltdown_loop" };

        // The lamp on each of the two doors of Peter Han's Airlock Door. A lamp slides out of
        // sight as its door opens, so it is unlit until that door has closed again, while the
        // other door's stays red. Both are unlit with no power, though the art is red then.
        private static readonly (Color Colour, string[] LitIn, Vector2[] Tiles)[] AirlockLamps =
        {
            (LightStyle.Green, new[] { "idle" }, At(-0.99f, 1.5f)),
            (LightStyle.Green, new[] { "idle" }, At(0.99f, 1.5f)),
            // The left door's lamp, then the right's.
            (LightStyle.Red, new[] { "locked_pre", "locked", "locked_pst", "vacuum",
                "open_right", "exit_right", "static_right", "close_right" }, At(-0.99f, 1.5f)),
            (LightStyle.Red, new[] { "locked_pre", "locked", "locked_pst", "vacuum",
                "open_left", "exit_left", "static_left", "close_left" }, At(0.99f, 1.5f)),
        };

        // The place of the Dehydrator's base lamps, whose light is dimmed to half the brightness
        // and colour strength, or it hides them.
        private static readonly Vector2 DehydratorBaseLamps = new Vector2(-0.05f, 0.45f);

        // The point lamps of each building, and the animations in which each is lit. A lamp has a
        // tile, or two on a border, or four on a corner. Places are in tiles from the origin of the
        // art, which others need not share.
        private static readonly Dictionary<string, (Color Colour, string[] LitIn, Vector2[] Tiles)[]>
            PointLamps = new Dictionary<string, (Color, string[], Vector2[])[]>
            {
                #region Base
                // The lamp on the console of the Transit Tube Access.
                { TravelTubeEntranceConfig.ID, new[] {
                    (LightStyle.Yellow,
                        new[] { "on", "working_pre", "working_loop", "working_pst", "wax" },
                        At(1.28f, 1.6f)) } },
                #endregion

                #region Oxygen
                // The Sublimation Station's pair of lamps.
                { SublimationStationConfig.ID, new[] {
                    (LightStyle.Yellow, Powered, At(0.86f, 0.13f)) } },
                #endregion

                #region Power
                // The Wood Burner's lamp.
                { WoodGasGeneratorConfig.ID, new[] {
                    (LightStyle.Yellow, new[] { "working_loop" }, At(0.4f, 1.53f)) } },
                // The orange and pink lamps on the end of the Tidal Turbine, across two tiles,
                // lit while the tide is flowing out and giving it power.
                { ReefGeneratorConfig.ID, new[] {
                    (Color.Lerp(LightStyle.Orange, LightStyle.Magenta, 0.5f),
                        new[] { "exhale_pre", "exhale_loop", "exhale_pst" },
                        At(1f, 2.4f, 1.6f, 2.4f)) } },
                // The Power Shutoff's dome.
                { LogicPowerRelayConfig.ID, new[] {
                    (LightStyle.Green, new[] { "on_pre", "on" }, At(0f, 0.66f)) } },
                #endregion

                #region Food
                // The Microbe Musher's bulb.
                { MicrobeMusherConfig.ID, new[] {
                    (LightStyle.Yellow, new[] { "working_loop" }, At(0.9f, 2.68f)) } },
                // The Gas Range's lamp.
                { GourmetCookingStationConfig.ID, new[] {
                    (LightStyle.Green, Working, At(0.69f, 1.8f)) } },
                // The Dehydrator's lamp.
                { FoodDehydratorConfig.ID, new[] {
                    (LightStyle.Yellow, Running, At(1f, 1.66f)) } },
                #endregion

                #region Farming
                // The Farm Station's two lamps.
                { FarmStationConfig.ID, new[] {
                    (LightStyle.Red, new[] { "off", "on" }, At(0.28f, 0.5f)),
                    (LightStyle.Green, Running, At(0.28f, 0.8f)) } },
                // The Botanical Analyzer's small lamp.
                { GeneticAnalysisStationConfig.ID, new[] {
                    (LightStyle.Green, new[] { "working_loop" }, At(2.88f, 0.84f)) } },
                // The Critter Fountain's lamps: one on its base, and one that shows it has milk.
                { MilkFeederConfig.ID, new[] {
                    (LightStyle.Green, new[] { "on", "empty", "fill", "full", "emptying" },
                        At(-1.09f, 0.31f)),
                    (LightStyle.Green, new[] { "on", "full", "emptying" }, At(1.35f, 2.25f)) } },
                // The Shearing Station's lamp.
                { ShearingStationConfig.ID, new[] {
                    (LightStyle.Red, new[] { "working_loop" }, At(1.03f, 0.7f)) } },
                // The spotlight of the Aquatic Shearing Station.
                { UnderwaterShearingStationConfig.ID, new[] {
                    (LightStyle.White, new[] { "working_loop" }, At(-0.7f, 2.2f)) } },
                #endregion

                #region Refinement
                // The Water Sieve's bulb.
                { WaterPurifierConfig.ID, new[] {
                    (LightStyle.Yellow, Running, At(1.75f, 1.55f)) } },
                // The Vulcanizer's dome.
                { RubberMakerConfig.ID, new[] {
                    (LightStyle.Yellow, Powered, At(0.98f, 2.8f)) } },
                // The Bleach Stone Hopper's lamp.
                { ChlorinatorConfig.ID, new[] {
                    (LightStyle.Red, new[] { "working_loop" }, At(1.25f, 1.43f)) } },
                // The Emulsifier's lamp.
                { ChemicalRefineryConfig.ID, new[] {
                    (LightStyle.Yellow, new[] { "on", "working_pre", "working_loop" },
                        At(-1.74f, 2.62f)) } },
                // The Molecular Forge's panel lamp.
                { SupermaterialRefineryConfig.ID, new[] {
                    (LightStyle.Green, Powered, At(-1.75f, 2.15f)) } },
                // The Diamond Press's lamp.
                { DiamondPressConfig.ID, new[] {
                    (LightStyle.Green, Powered, At(0f, 2.5f)) } },
                #endregion

                #region Furniture
                // The lamp in the roof of the Sauna's pod.
                { SaunaConfig.ID, new[] {
                    (LightStyle.Yellow, Powered, At(-0.3f, 2.5f)) } },
                #endregion

                #region Operations
                // The lens of the Materials Study Terminal.
                { NuclearResearchCenterConfig.ID, new[] {
                    (LightStyle.Green, Powered, At(-2f, 1.5f)) } },
                // The Power Control Station's lamp, green while it can be used and red while not.
                // It is between two tiles.
                { PowerControlStationConfig.ID, new[] {
                    (LightStyle.Green, Powered, At(-0.25f, 0.78f, 0.25f, 0.78f)),
                    (LightStyle.Red, new[] { "off" }, At(-0.25f, 0.78f, 0.25f, 0.78f)) } },
                // The Artifact Analysis Station's lamp.
                { ArtifactAnalysisStationConfig.ID, new[] {
                    (LightStyle.Green, new[] { "working_loop" }, At(1.75f, 0.75f)) } },
                // The blue button of the Blastshot Maker, and the light bulb on its side.
                { MissileFabricatorConfig.ID, new[] {
                    (LightStyle.Blue, Powered, At(2.05f, 0.85f)),
                    (LightStyle.Yellow, Powered, At(2.75f, 2.32f)) } },
                #endregion

                #region Radiation
                // The status lamps on the side of the Uranium Centrifuge.
                { UraniumCentrifugeConfig.ID, new[] {
                    (LightStyle.Green, Powered,
                        At(1.2f, 1.75f, 1.7f, 1.75f, 1.2f, 2.25f, 1.7f, 2.25f)) } },
                #endregion
            };

        // The diffuse glows of each building, with a light for each tile that each reaches.
        private static readonly Dictionary<string, (Color Colour, string[] LitIn, Vector2[] Places)[]>
            DiffuseLamps = new Dictionary<string, (Color, string[], Vector2[])[]>
            {
                #region Base
                // The lamps of airlock doors are diffuse, as a closed door is solid: from there a
                // point lamp's light would miss the tiles touching it, but not those beyond them.
                // The Mechanized Airlock's lamp. It slides out of sight as the door opens.
                { PressureDoorConfig.ID, new[] {
                    (LightStyle.Green, new[] { "closed" }, At(0f, 1.49f)),
                    (LightStyle.Red, new[] { "locked_pre", "locked", "locked_pst" },
                        At(0f, 1.49f)) } },
                #endregion

                #region Power
                // The Wood Burner's fire door.
                { WoodGasGeneratorConfig.ID, new[] {
                    (LightStyle.Orange, Running, At(-0.53f, 1.08f)) } },
                // The Peat Burner's fire door.
                { PeatGeneratorConfig.ID, new[] {
                    (LightStyle.Orange, Running, At(-0.85f, 0.45f)) } },
                // The plasma chambers of the dischargers, which arc while they discharge: the
                // sphere of the Large one and the cylinder of the Compact one.
                { LargeElectrobankDischargerConfig.ID, new[] {
                    (LightStyle.BlueWhite, Working, At(-0.73f, 1.8f)) } },
                { SmallElectrobankDischargerConfig.ID, new[] {
                    (LightStyle.BlueWhite, new[] { "working_loop" }, At(-0.39f, 0.78f)) } },
                // The two round lightning signs of the transformers, lit while they hold power.
                { PowerTransformerConfig.ID, new[] {
                    (LightStyle.Yellow, Working, At(-1.03f, 1.46f, 1.04f, 0.45f)) } },
                { PowerTransformerSmallConfig.ID, new[] {
                    (LightStyle.Yellow, Working, At(-0.53f, 1.46f, 0.68f, 0.45f)) } },
                #endregion

                #region Food
                // The strip of heat along the Electric Grill.
                { CookingStationConfig.ID, new[] {
                    (LightStyle.Orange, new[] { "working_loop" },
                        At(-0.9f, 1.05f, 0.1f, 1.05f, 1.1f, 1.05f)) } },
                // The Deep Fryer's two wells.
                { DeepfryerConfig.ID, new[] {
                    (LightStyle.Orange, new[] { "working_loop" },
                        At(-0.3f, 1.05f, 0.27f, 1.05f)) } },
                // The Gas Range's oven window and vent slots. All are dark while it is idle.
                { GourmetCookingStationConfig.ID, new[] {
                    (LightStyle.Orange, Running, At(-0.45f, 0.7f)),
                    (LightStyle.Yellow, Working, At(1.12f, 0.94f)) } },
                // The screen on the Spice Grinder's mill.
                { SpiceGrinderConfig.ID, new[] {
                    (LightStyle.Teal, Running, At(-0.17f, 2.14f)) } },
                // The small green and orange lamps on the Dehydrator's base, which share one dim
                // light, and the glow over the food in its window.
                { FoodDehydratorConfig.ID, new[] {
                    (LightStyle.Yellow, Running, new[] { DehydratorBaseLamps }),
                    (LightStyle.Yellow, new[] { "working_loop" },
                        At(-0.9f, 1.6f, -0.9f, 2.3f)) } },
                #endregion

                #region Farming
                // The bubbles in the Farm Station's screen.
                { FarmStationConfig.ID, new[] {
                    (LightStyle.Green, new[] { "working_loop" }, At(0.55f, 1.55f)) } },
                // The Botanical Analyzer's two screens, a light for each tile.
                { GeneticAnalysisStationConfig.ID, new[] {
                    (LightStyle.Green, new[] { "working_loop" },
                        At(-0.9f, 1.55f, 0f, 1.55f, 0.9f, 1.55f)) } },
                // The arcs that play around the Shearing Station's shears.
                { ShearingStationConfig.ID, new[] {
                    (LightStyle.BlueWhite, new[] { "working_loop" }, At(0.35f, 1.8f)) } },
                // The beam of the Aquatic Shearing Station's spotlight.
                { UnderwaterShearingStationConfig.ID, new[] {
                    (LightStyle.White, new[] { "working_loop" }, At(-0.7f, 0.6f)) } },
                #endregion

                #region Refinement
                // The burner, and the bar on top of the tank.
                { EthanolDistilleryConfig.ID, new[] {
                    (LightStyle.Orange, Running, At(0.85f, 0.55f, 1.6f, 0.55f)),
                    (LightStyle.Green, Running, At(-1.5f, 2.55f)) } },
                // The chamber and embers.
                { KilnConfig.ID, new[] {
                    (LightStyle.Orange, Working, At(-0.5f, 0.8f, 0.5f, 0.8f)) } },
                // The oven door.
                { GlassForgeConfig.ID, new[] {
                    (LightStyle.Orange, Working, At(1.2f, 1.6f, 1.8f, 1.6f)) } },
                // The burner.
                { OilRefineryConfig.ID, new[] {
                    (LightStyle.Orange, Running, At(-1.3f, 1.4f, -0.6f, 1.4f)) } },
                // The porthole.
                { OxyliteRefineryConfig.ID, new[] {
                    (LightStyle.Cyan, Running, At(-0.75f, 0.9f, -0.25f, 0.9f)) } },
                // The Molecular Forge's rods and core.
                { SupermaterialRefineryConfig.ID, new[] {
                    (LightStyle.Cyan, Running, At(-0.6f, 0.85f, 0.45f, 0.85f)),
                    (LightStyle.Green, Running, At(-0.5f, 3.4f, 0.5f, 3.4f)) } },
                #endregion

                #region Furniture
                // The violet glows at the base and top of the Vertical Wind Tunnel.
                { VerticalWindTunnelConfig.ID, new[] {
                    (LightStyle.Magenta, Powered,
                        At(-1f, 0.5f, 0f, 0.5f, 1f, 0.5f, -1f, 5.3f, 0f, 5.3f, 1f, 5.3f)) } },
                #endregion

                #region Operations
                // The screen and overhead light of the Remote Controller.
                { RemoteWorkTerminalConfig.ID, new[] {
                    (LightStyle.Magenta, Controlling,
                        At(-1.15f, 1.45f, 0f, 2.7f, 0.8f, 2.7f)) } },
                // The Exosuit Forge's battery, which blinks all the while it works, and the cyan bar
                // on its right. The art draws the bar as a gauge that the game never drives.
                { SuitFabricatorConfig.ID, new[] {
                    (LightStyle.Green, new[] { "working_loop" }, At(-1.47f, 0.2f)),
                    (LightStyle.Cyan, Powered, At(1.44f, 1.45f)) } },
                // The arrows of the Oxygen Mask and Lead Suit Checkpoints, which light as a
                // Duplicant passes.
                { OxygenMaskMarkerConfig.ID, new[] {
                    (Color.Lerp(LightStyle.Green, LightStyle.Yellow, 0.5f), Working,
                        At(0f, 1.85f)) } },
                { LeadSuitMarkerConfig.ID, new[] {
                    (LightStyle.Green, Working, At(-0.25f, 3.05f, 0.25f, 3.05f)) } },
                #endregion

                #region Utilities
                // The wood fire under the Ice Liquefier, alight while it boils.
                { IceKettleConfig.ID, new[] {
                    (LightStyle.Orange,
                        new[] { "boiling_pre", "boiling_loop", "boiling_pst" },
                        At(0.15f, 0.3f)) } },
                #endregion

                #region Radiation
                // The green front of the Radiation Lamp.
                { RadiationLightConfig.ID, new[] {
                    (LightStyle.Green, new[] { "on" }, At(0.4f, 0.6f)) } },
                // The four pads about the head of the Manual Radbolt Generator.
                { ManualHighEnergyParticleSpawnerConfig.ID, new[] {
                    (LightStyle.Green, Working, At(0f, 2.6f)) } },
                // The two console screens of the Research Reactor.
                { NuclearReactorConfig.ID, new[] {
                    (LightStyle.Teal, Intact, At(0.82f, 1.17f, 2.45f, 3.43f)) } },
                // The two windows of the Uranium Centrifuge.
                { UraniumCentrifugeConfig.ID, new[] {
                    (LightStyle.Green, Working, At(-0.57f, 1.76f, -0.99f, 3.52f)) } },
                // The honeycomb of the Radbolt Generator, while it takes in radiation.
                { HighEnergyParticleSpawnerConfig.ID, new[] {
                    (LightStyle.Green, Working, At(0f, 0.4f)) } },
                #endregion

                #region Airlock Door mod
                // Peter Han's Airlock Door and its insulated version.
                { "PAirlockDoor", AirlockLamps },
                { "PAirlockDoorInsulated", AirlockLamps },
                #endregion

                #region Giga-watt Wire mod
                // Giga-watt Wire's two transformers, which wear the art of the large one.
                { "PowerTransformer2MW", new[] {
                    (LightStyle.Yellow, Working, At(-1.03f, 1.46f, 1.04f, 0.45f)) } },
                { "PowerTransformer100kW", new[] {
                    (LightStyle.Yellow, Working, At(-1.03f, 1.46f, 1.04f, 0.45f)) } },
                #endregion
            };

        // Lamps in front of nearly white art, which more colour alone cannot tint.
        private static readonly HashSet<(string, Vector2)> Pale = new HashSet<(string, Vector2)>
        {
            #region Farming
            (GeneticAnalysisStationConfig.ID, new Vector2(2.88f, 0.84f)),
            #endregion

            #region Refinement
            (SupermaterialRefineryConfig.ID, new Vector2(-1.75f, 2.15f)),
            #endregion
        };

        // Buildings whose glows are given half the brightness. The Compact Discharger's shares its
        // one tile with the lights of its gauge and lamp.
        private static readonly HashSet<string> Halved = new HashSet<string>
        {
            #region Power
            SmallElectrobankDischargerConfig.ID,
            PowerTransformerSmallConfig.ID,
            PowerTransformerConfig.ID,
            #endregion

            #region Giga-watt Wire mod
            "PowerTransformer2MW",
            "PowerTransformer100kW",
            #endregion
        };

        public static void Postfix(BuildingComplete __instance)
        {
            var anim = __instance.GetComponent<KBatchedAnimController>();
            string id = __instance.PrefabID().Name;
            Func<Color> While(Color colour, string[] litIn)
            {
                return () => litIn.Any(name => anim.currentAnim == name) ? colour : Color.clear;
            }

            if (PointLamps.TryGetValue(id, out var lamps))
            {
                foreach (var (colour, litIn, tiles) in lamps)
                {
                    StateLight light = StateLight.Add(__instance.gameObject, While(colour, litIn))
                        .Point(tiles);
                    light.Pin(Middle(tiles));
                    if (Pale.Contains((id, tiles[0])))
                    {
                        light.TakeAway();
                    }
                }
            }

            if (!DiffuseLamps.TryGetValue(id, out var glows))
            {
                return;
            }

            foreach (var (colour, litIn, places) in glows)
            {
                foreach (Vector2 place in places)
                {
                    StateLight light = StateLight.Add(__instance.gameObject, While(colour, litIn));
                    light.Pin(place);
                    if (place == DehydratorBaseLamps)
                    {
                        light.Halve(strengthToo: true);
                    }
                    else if (Halved.Contains(id))
                    {
                        light.Halve();
                    }
                }
            }
        }

        /// <summary>Where the rays of a lamp go that is drawn across the given tiles.</summary>
        internal static Vector2 Middle(Vector2[] tiles)
        {
            return tiles.Aggregate((sum, tile) => sum + tile) / tiles.Length;
        }

        /// <summary>Places given as pairs of how far across and up each is.</summary>
        internal static Vector2[] At(params float[] pairs)
        {
            return Enumerable.Range(0, pairs.Length / 2)
                .Select(i => new Vector2(pairs[2 * i], pairs[2 * i + 1]))
                .ToArray();
        }
    }

    // The Hydrogen Generator's bulb rides a piston, and glows only on the way down.
    [HarmonyPatch(typeof(BuildingComplete), "OnSpawn")]
    public static class BuildingComplete_OnSpawn_HydrogenBulb_Patch
    {
        public static void Postfix(BuildingComplete __instance)
        {
            if (__instance.PrefabID() != HydrogenGeneratorConfig.ID)
            {
                return;
            }

            var anim = __instance.GetComponent<KBatchedAnimController>();

            Color BulbColour()
            {
                anim.GetSymbolLocalTransform("light_bloom", out bool glowing);
                return glowing ? LightStyle.Yellow : Color.clear;
            }

            // Its light stays in the four tiles that the bulb rides among: it is on the border
            // between two columns, and goes from one row to the next.
            StateLight.Add(__instance.gameObject, BulbColour)
                .Point(BuildingComplete_OnSpawn_Patch.At(
                    0.72f, 1.5f, 1.22f, 1.5f, 0.72f, 2.5f, 1.22f, 2.5f))
                .Follow("light_bloom");
        }
    }

    // The Disease Clinic's lamp. The chamber below it is left unlit: with a patient's hat in there
    // too, it was far too bright.
    [HarmonyPatch(typeof(BuildingComplete), "OnSpawn")]
    public static class BuildingComplete_OnSpawn_DiseaseClinic_Patch
    {
        public static void Postfix(BuildingComplete __instance)
        {
            if (__instance.Def.PrefabID != AdvancedDoctorStationConfig.ID)
            {
                return;
            }

            var anim = __instance.GetComponent<KBatchedAnimController>();

            Color LampColour()
            {
                anim.GetSymbolLocalTransform("light_bloom", out bool lit);
                return lit ? LightStyle.Yellow : Color.clear;
            }

            StateLight.Add(__instance.gameObject, LampColour).Point().Follow("light_bloom");
        }
    }

    // The headrest, screen and ready lamp of the Lubrication Station.
    [HarmonyPatch(typeof(BuildingComplete), "OnSpawn")]
    public static class BuildingComplete_OnSpawn_LubricationStation_Patch
    {
        public static void Postfix(BuildingComplete __instance)
        {
            if (__instance.Def.PrefabID != OilChangerConfig.ID)
            {
                return;
            }

            GameObject station = __instance.gameObject;
            var anim = __instance.GetComponent<KBatchedAnimController>();

            Color InUse(Color colour)
            {
                return anim.currentAnim == "working_loop" ? colour : Color.clear;
            }

            // The lamp is a gauge of its own to the game, lit for as long as the station is ready.
            Color ReadyColour()
            {
                var changer = station.GetSMI<OilChanger.Instance>();
                return changer != null && changer.IsInsideState(changer.sm.operational.ready)
                    ? LightStyle.Green
                    : Color.clear;
            }

            StateLight.Add(station, () => InUse(LightStyle.Yellow)).Pin(new Vector2(-1.05f, 2.65f));
            StateLight.Add(station, () => InUse(LightStyle.Green)).Pin(new Vector2(0.6f, 1.5f));
            // The ready lamp is on the white tank.
            StateLight.Add(station, ReadyColour)
                .TakeAway()
                .Point(new Vector2(0.2f, 2.3f), new Vector2(0.7f, 2.3f))
                .Pin(new Vector2(0.45f, 2.3f));
        }
    }

    // The cyan rocker of the Canister Filler pops up to show that a canister is ready.
    [HarmonyPatch(typeof(BuildingComplete), "OnSpawn")]
    public static class BuildingComplete_OnSpawn_CanisterFiller_Patch
    {
        public static void Postfix(BuildingComplete __instance)
        {
            if (__instance.Def.PrefabID != GasBottlerConfig.ID)
            {
                return;
            }

            var anim = __instance.GetComponent<KBatchedAnimController>();

            Color ReadyColour()
            {
                KAnim.Anim current = anim.GetCurrentAnim();
                if (current == null)
                {
                    return Color.clear;
                }

                // It pops up early in the bottling animation, and drops late in the emptying one.
                int step = anim.GetCurrentFrameIndex() - current.firstFrameIdx;
                bool up = anim.currentAnim == "ready"
                    || (anim.currentAnim == "working" && step >= 10)
                    || (anim.currentAnim == "pick_up" && step <= 90);
                return up ? LightStyle.Cyan : Color.clear;
            }

            StateLight.Add(__instance.gameObject, ReadyColour).Point().Follow("button");
        }
    }

    // The arrow and rocket on the screen of a rocket port, whether for liquid, gas or solids. The
    // art lights them while a rocket is docked, and blinks them during a transfer.
    [HarmonyPatch(typeof(BuildingComplete), "OnSpawn")]
    public static class BuildingComplete_OnSpawn_RocketPort_Patch
    {
        public static void Postfix(BuildingComplete __instance)
        {
            if (__instance.gameObject.GetDef<ModularConduitPortController.Def>() == null)
            {
                return;
            }

            var anim = __instance.GetComponent<KBatchedAnimController>();

            Color IconColour()
            {
                anim.GetSymbolLocalTransform("arrow_fx", out bool arrow);
                anim.GetSymbolLocalTransform("rocket_fx", out bool rocket);
                return arrow || rocket ? LightStyle.Cyan : Color.clear;
            }

            // The screen is two tiles tall.
            foreach (float up in new[] { 0.5f, 1.5f })
            {
                StateLight.Add(__instance.gameObject, IconColour).Pin(new Vector2(-0.15f, up));
            }
        }
    }

    // Lamps that the art draws green while the building is at work, or can be used, and red while
    // not. The Breathing Station takes no power, so its lamp is red for want of oxygen; the
    // dischargers are green while they discharge.
    [HarmonyPatch(typeof(BuildingComplete), "OnSpawn")]
    public static class BuildingComplete_OnSpawn_GreenRedLamp_Patch
    {
        // In tiles from the origin of the art.
        private static readonly Dictionary<string, Vector2> Places =
            new Dictionary<string, Vector2>
            {
                #region Oxygen
                { UnderwaterBreathingStationConfig.ID, new Vector2(0.6f, 0.61f) },
                #endregion

                #region Power
                { SmallElectrobankDischargerConfig.ID, new Vector2(-0.25f, 0.1f) },
                { LargeElectrobankDischargerConfig.ID, new Vector2(0.1f, 0.75f) },
                #endregion
            };

        public static void Postfix(BuildingComplete __instance)
        {
            if (!Places.TryGetValue(__instance.PrefabID().Name, out Vector2 place))
            {
                return;
            }

            var anim = __instance.GetComponent<KBatchedAnimController>();

            Color LampColour()
            {
                anim.GetSymbolLocalTransform("green_light_bloom", out bool green);
                if (green)
                {
                    return LightStyle.Green;
                }

                anim.GetSymbolLocalTransform("red_light_bloom", out bool red);
                return red ? LightStyle.Red : Color.clear;
            }

            StateLight.Add(__instance.gameObject, LampColour).Point().Pin(place);
        }
    }

    // Lights that the art draws only while they are on, each with its own sprite. The rays of the
    // point lamps follow their sprites.
    [HarmonyPatch(typeof(BuildingComplete), "OnSpawn")]
    public static class BuildingComplete_OnSpawn_SpriteLamp_Patch
    {
        // A point lamp has a tile, or two on a border, or four on a corner.
        private static readonly Dictionary<string, (string Sprite, Color Colour, Vector2[] Tiles)[]>
            PointLamps = new Dictionary<string, (string, Color, Vector2[])[]>
            {
                #region Refinement
                // The Gleaner's lamp, which calls for it to be emptied.
                { MilkFatSeparatorConfig.ID, new[] {
                    ("glow", LightStyle.Green, At(-0.5f, 2.9f, -0.5f, 3.1f)) } },
                #endregion

                #region Furniture
                // The Jukebot's five party lights, from left to right, which take turns.
                { PhonoboxConfig.ID, new[] {
                    ("light_purple", LightStyle.Magenta, At(-2f, 1.5f)),
                    ("light_blue", LightStyle.Blue, At(-1f, 1.5f)),
                    ("light_green", LightStyle.Green, At(0f, 1.5f)),
                    ("light_red", LightStyle.Red, At(1f, 1.5f)),
                    ("light_yellow", LightStyle.Yellow, At(2f, 1.5f)) } },
                // The lamp of the Space Cadet Centrifuge, which glows while it spins.
                { AstronautTrainingCenterConfig.ID, new[] {
                    ("light_bloom", LightStyle.Yellow, At(2.29f, 0.43f)) } },
                #endregion

                #region Operations
                // The lamp on top of the Virtual Planetarium.
                { DLC1CosmicResearchCenterConfig.ID, new[] {
                    ("glowglow_fg", LightStyle.Cyan, At(-0.5f, 3.85f, 0.5f, 3.85f)) } },
                // The Data Miner's lamp.
                { DataMinerConfig.ID, new[] {
                    ("lamp", LightStyle.Yellow, At(-0.77f, 2.1f)) } },
                #endregion

                #region Utilities
                // The lamp while Sweepy sleeps in its dock.
                { SweepBotStationConfig.ID, new[] {
                    ("green light", LightStyle.Green, At(0.78f, 0.65f)) } },
                #endregion

                #region Shipping
                // The lamp on the Auto-Sweeper's antenna.
                { SolidTransferArmConfig.ID, new[] {
                    ("light_bloom", LightStyle.Yellow, At(-0.65f, 0.9f)) } },
                // The dome on top of the Conveyor Loader.
                { SolidConduitInboxConfig.ID, new[] {
                    ("light_bloom", LightStyle.Yellow, At(0f, 1.75f, 0f, 2.25f)) } },
                // The lamp on the Conveyor Filter.
                { SolidFilterConfig.ID, new[] {
                    ("light_bloom", LightStyle.Yellow,
                        At(0.25f, 0.75f, 0.75f, 0.75f, 0.25f, 1.25f, 0.75f, 1.25f)) } },
                #endregion

                #region Rocketry
                // The Targeting Beacon's bulb, which blinks while it works.
                { LandingBeaconConfig.ID, new[] {
                    ("light", LightStyle.Green, At(0f, 2.3f)) } },
                #endregion

                #region Rocket modules
                // The beacon on the tip of the Solo Spacefarer Nosecone, which flashes while the
                // rocket is ready to launch.
                { HabitatModuleSmallConfig.ID, new[] {
                    ("light_glow", LightStyle.Red, At(0.12f, 2.64f)) } },
                #endregion
            };

        // A diffuse glow has a light for each tile that it reaches.
        private static readonly Dictionary<string, (string Sprite, Color Colour, Vector2[] Places)[]>
            DiffuseLamps = new Dictionary<string, (string, Color, Vector2[])[]>
            {
                #region Furniture
                // The Arcade Cabinet's screen, and the sign above it.
                { ArcadeMachineConfig.ID, new[] {
                    ("arcade_monitor_bloom", LightStyle.ScreenBlue,
                        At(-1f, 1.5f, 0f, 1.5f, 1f, 1.5f)),
                    ("arcade_fancy_light_bloom", LightStyle.Yellow, At(0f, 2.3f)) } },
                #endregion

                #region Operations
                // The burner under the Research Station's flask.
                { ResearchCenterConfig.ID, new[] {
                    ("flame_bloom", LightStyle.Orange, At(0.55f, 1.45f)) } },
                // The Super Computer's three screens.
                { AdvancedResearchCenterConfig.ID, new[] {
                    ("screenjunk", LightStyle.Green,
                        At(-0.8f, 1.7f, -0.2f, 2.5f, 1f, 2.3f)) } },
                // The Materials Study Terminal's screen.
                { NuclearResearchCenterConfig.ID, new[] {
                    ("screen_fx", LightStyle.Green, At(1.65f, 2.35f)) } },
                // The screen of the Orbital Data Collection Lab, and the sample it lights up.
                { OrbitalResearchCenterConfig.ID, new[] {
                    ("green_bar", LightStyle.Green, At(-0.25f, 2.75f, 0.25f, 2.75f)),
                    ("glow_shimmer", LightStyle.Green, At(-0.85f, 1.9f)) } },
                // The screen of the Virtual Planetarium. The globe is left dark: the hat of the
                // Duplicant sitting in it is light enough.
                { DLC1CosmicResearchCenterConfig.ID, new[] {
                    ("grid_fg", LightStyle.Green, At(1.05f, 0.9f)) } },
                // The Geotuner's screen.
                { GeoTunerConfig.ID, new[] {
                    ("oscillatorthing_bloom", LightStyle.Green, At(1.5f, 1.5f)) } },
                // The Crafting Station's welding beam, which is between two tiles.
                { CraftingTableConfig.ID, new[] {
                    ("beam_bloom", LightStyle.Orange, At(-0.25f, 1.2f, 0.25f, 1.2f)) } },
                #endregion

                #region Utilities
                // The Space Heater's coil.
                { SpaceHeaterConfig.ID, new[] {
                    ("halo_bloom", LightStyle.DeepOrange, At(-0.5f, 1.3f, 0.5f, 1.3f)) } },
                // The glow as Sweepy empties into its dock.
                { SweepBotStationConfig.ID, new[] {
                    ("glow", LightStyle.Green, At(-0.5f, 0.5f, 0.5f, 0.5f)) } },
                #endregion

                #region Automation
                // The rings and lamps of the Automation Broadcaster and Receiver, one tile each.
                { LogicInterasteroidSenderConfig.ID, new[] {
                    ("on_glow", LightStyle.Green, At(0f, 0.7f)) } },
                { LogicInterasteroidReceiverConfig.ID, new[] {
                    ("on_glow", LightStyle.Green, At(0f, 0.5f)) } },
                // The red panel on the Space Scanner, which flashes while it detects something.
                { CometDetectorConfig.ID, new[] {
                    ("meteor_flashing", LightStyle.Red, At(0.3f, 0.35f)) } },
                #endregion

                #region Shipping
                // The scanner stripes of the Conveyor Meter, while items pass.
                { SolidLimitValveConfig.ID, new[] {
                    ("light_bloom_scan", LightStyle.Teal, At(0f, 0.65f)) } },
                // The panel on the base of the Auto-Miner.
                { AutoMinerConfig.ID, new[] {
                    ("light_bloom", LightStyle.Yellow, At(-0.73f, 0.46f)) } },
                #endregion

                #region Rocket modules
                // The Cartographic Module's screen, which is two tiles tall.
                { ScannerModuleConfig.ID, new[] {
                    ("screen_light", LightStyle.Green, At(1.05f, 2.6f, 1.05f, 3.5f)) } },
                #endregion
            };

        public static void Postfix(BuildingComplete __instance)
        {
            var anim = __instance.GetComponent<KBatchedAnimController>();
            string id = __instance.PrefabID().Name;
            Func<Color> WhileDrawn(string sprite, Color colour)
            {
                return () =>
                {
                    anim.GetSymbolLocalTransform(sprite, out bool drawn);
                    return drawn ? colour : Color.clear;
                };
            }

            if (PointLamps.TryGetValue(id, out var lamps))
            {
                foreach (var (sprite, colour, tiles) in lamps)
                {
                    Func<Color> drawn = WhileDrawn(sprite, colour);
                    // The Data Miner's lamp is drawn even while it is off.
                    StateLight light = StateLight.Add(__instance.gameObject,
                            () => anim.currentAnim == "off" ? Color.clear : drawn())
                        .Point(tiles);
                    light.Pin(BuildingComplete_OnSpawn_Patch.Middle(tiles));
                    light.Follow(sprite);
                }
            }

            if (!DiffuseLamps.TryGetValue(id, out var glows))
            {
                return;
            }

            foreach (var (sprite, colour, places) in glows)
            {
                foreach (Vector2 place in places)
                {
                    StateLight light = StateLight.Add(
                        __instance.gameObject, WhileDrawn(sprite, colour));
                    // The broadcaster's rings are nearly white.
                    if (__instance.PrefabID() == LogicInterasteroidSenderConfig.ID)
                    {
                        light.TakeAway();
                    }

                    light.Pin(place);
                }
            }
        }

        private static Vector2[] At(params float[] pairs)
        {
            return BuildingComplete_OnSpawn_Patch.At(pairs);
        }
    }

    // The Soldering Station and Skill Scrubber have a lamp that the art draws green while they can
    // be used and red while not, and the Ice Maker one that is blue or red. The Soldering Station
    // has a yellow lamp and an orange control panel besides.
    [HarmonyPatch(typeof(BuildingComplete), "OnSpawn")]
    public static class BuildingComplete_OnSpawn_PowerLamp_Patch
    {
        public static void Postfix(BuildingComplete __instance)
        {
            bool scrubber = __instance.Def.PrefabID == ResetSkillsStationConfig.ID;
            bool iceMaker = __instance.Def.PrefabID == IceMachineConfig.ID;
            if (!scrubber && !iceMaker
                && __instance.Def.PrefabID != AdvancedCraftingTableConfig.ID)
            {
                return;
            }

            GameObject station = __instance.gameObject;
            var anim = __instance.GetComponent<KBatchedAnimController>();

            Color ready = iceMaker ? LightStyle.Blue : LightStyle.Green;
            StateLight lamp = StateLight.Add(
                    station, () => anim.currentAnim == "off" ? LightStyle.Red : ready)
                .Point();
            if (iceMaker)
            {
                lamp.Pin(new Vector2(-0.3f, 1.85f));
                return;
            }

            if (scrubber)
            {
                // The lamp rides the chamber, which moves while it works.
                lamp.Follow("chamber_lock_indicator_fg");
                return;
            }

            lamp.Pin(new Vector2(0.1f, 2.57f));
            StateLight.Add(station, () => LightStyle.Yellow)
                .Point(new Vector2(0.2f, 1.9f), new Vector2(0.7f, 1.9f))
                .Pin(new Vector2(0.45f, 1.9f));
            StateLight.Add(station, () => LightStyle.Orange).Pin(new Vector2(1f, 1.25f));

            Color SparkColour()
            {
                anim.GetSymbolLocalTransform("spark_individual", out bool sparking);
                return sparking ? LightStyle.Yellow : Color.clear;
            }

            // The flash of the soldering, inside the chamber.
            StateLight.Add(station, SparkColour).Pin(new Vector2(-0.6f, 1.2f));
        }
    }

    // The Liquid Tepidizer's two bulbs, one green and one red while it heats, both red at its
    // hardest, and its coil: a glow that spills a tile up and down, or in turbo mode a lamp.
    [HarmonyPatch(typeof(BuildingComplete), "OnSpawn")]
    public static class BuildingComplete_OnSpawn_Tepidizer_Patch
    {
        public static void Postfix(BuildingComplete __instance)
        {
            if (__instance.Def.PrefabID != LiquidHeaterConfig.ID)
            {
                return;
            }

            GameObject heater = __instance.gameObject;
            var anim = __instance.GetComponent<KBatchedAnimController>();

            Color BulbColour(Color working)
            {
                if (anim.currentAnim == "working_loop")
                {
                    return working;
                }

                return anim.currentAnim == "working_loop_turbo" ? LightStyle.Red : Color.clear;
            }

            bool Turbo()
            {
                return anim.currentAnim == "working_loop_turbo";
            }

            Color CoilColour()
            {
                anim.GetSymbolLocalTransform("glow_bloom", out bool glowing);
                return glowing && !Turbo() ? LightStyle.Orange : Color.clear;
            }

            Color TurboColour()
            {
                return Turbo() ? LightStyle.Orange : Color.clear;
            }

            // The bulbs stand on the two ends, in the tiles above the building.
            StateLight.Add(heater, () => BulbColour(LightStyle.Green))
                .Point()
                .Pin(new Vector2(-1.55f, 1.25f));
            StateLight.Add(heater, () => BulbColour(LightStyle.Red))
                .Point()
                .Pin(new Vector2(1.52f, 1.25f));

            foreach (float across in new[] { -1.5f, -0.5f, 0.5f, 1.5f })
            {
                StateLight.Add(heater, CoilColour).Pin(new Vector2(across, 0.5f));
                StateLight.Add(heater, CoilColour).Halve().Pin(new Vector2(across, 1.5f));
                StateLight.Add(heater, CoilColour).Halve().Pin(new Vector2(across, -0.5f));
            }

            // Two lamps of 750 lux add to 1500 over the coil, which has no middle tile for one.
            foreach (float across in new[] { -0.5f, 0.5f })
            {
                StateLight.Add(heater, TurboColour)
                    .Restyle(light =>
                    {
                        light.Lux = 750;
                        light.Range = LIGHT2D.FLOORLAMP_RANGE;
                        light.IntensityAnimation = 2f;
                        light.drawOverlay = true;
                        light.overlayColour = LightStyle.Orange;
                    })
                    .Pin(new Vector2(across, 0.5f));
            }
        }
    }

    // The Marine Drill's two lamps: orange while it drills, and blue for as long as it is able to.
    // Its animation is the same when it is off as when it is waiting.
    [HarmonyPatch(typeof(BuildingComplete), "OnSpawn")]
    public static class BuildingComplete_OnSpawn_MarineDrill_Patch
    {
        public static void Postfix(BuildingComplete __instance)
        {
            if (__instance.Def.PrefabID != UnderwaterVentDrillConfig.ID)
            {
                return;
            }

            var anim = __instance.GetComponent<KBatchedAnimController>();
            var operational = __instance.GetComponent<Operational>();

            Color DrillingColour()
            {
                return anim.currentAnim == "working_pre" || anim.currentAnim == "working_loop"
                    || anim.currentAnim == "working_pst" ? LightStyle.Orange : Color.clear;
            }

            StateLight.Add(__instance.gameObject, DrillingColour)
                .Point()
                .Pin(new Vector2(0.58f, 3.62f));
            StateLight.Add(__instance.gameObject,
                () => operational.IsOperational ? LightStyle.Blue : Color.clear)
                .Point()
                .Pin(new Vector2(1.54f, 3.15f));
        }
    }

    // The glow at the tip of the Auto-Miner's gun while it digs. The gun is an object of its own,
    // which turns about its base to aim.
    [HarmonyPatch(typeof(AutoMiner), "OnSpawn")]
    public static class AutoMiner_OnSpawn_Patch
    {
        private static readonly AccessTools.FieldRef<AutoMiner, GameObject> Gun =
            AccessTools.FieldRefAccess<AutoMiner, GameObject>("arm_go");

        // From the base of the gun to its tip, as it is drawn pointing straight up.
        private static readonly Vector3 Tip = new Vector3(0f, 1.23f, 0f);

        public static void Postfix(AutoMiner __instance)
        {
            Transform gun = Gun(__instance).transform;
            var anim = gun.GetComponent<KBatchedAnimController>();

            Color TipColour()
            {
                return anim.currentAnim == "gun_digging" ? LightStyle.Yellow : Color.clear;
            }

            StateLight.Add(__instance.gameObject, TipColour)
                .Restyle(RobotLights.SpreadForMoving)
                .Track(() => gun.position + gun.rotation * Tip);
        }
    }

    // The back panel and rings of the Remote Worker Dock. Its animations are many, and only those
    // named as off are dark.
    [HarmonyPatch(typeof(BuildingComplete), "OnSpawn")]
    public static class BuildingComplete_OnSpawn_RemoteDock_Patch
    {
        private static readonly string[] Dark = { "off", "off_full", "off_empty" };

        public static void Postfix(BuildingComplete __instance)
        {
            if (__instance.Def.PrefabID != RemoteWorkerDockConfig.ID)
            {
                return;
            }

            var anim = __instance.GetComponent<KBatchedAnimController>();

            Color WhileOn(Color colour)
            {
                return Dark.Any(name => anim.currentAnim == name) ? Color.clear : colour;
            }

            StateLight.Add(__instance.gameObject, () => WhileOn(LightStyle.Blue))
                .Pin(new Vector2(0f, 1.5f));
            StateLight.Add(__instance.gameObject, () => WhileOn(LightStyle.Magenta))
                .Pin(new Vector2(0f, 0.6f));
        }
    }

    // A tuned up generator carries a gadget with a blue lamp, which is hidden otherwise. The lamp
    // rides the generator's moving parts: its rays go with it, while its light stays put, where the
    // lamp is at rest. Tended farm plants have no gadget, and nor does the art of the Tidal
    // Turbine.
    [HarmonyPatch(typeof(Tinkerable), "OnSpawn")]
    public static class Tinkerable_OnSpawn_Patch
    {
        // The tiles of the bulbs that are on a border between two.
        private static readonly Dictionary<string, Vector2[]> Astride =
            new Dictionary<string, Vector2[]>
            {
                #region Power
                { WoodGasGeneratorConfig.ID,
                    BuildingComplete_OnSpawn_Patch.At(-0.25f, 2.73f, 0.25f, 2.73f) },
                { PeatGeneratorConfig.ID,
                    BuildingComplete_OnSpawn_Patch.At(1.04f, 1.75f, 1.04f, 2.25f) },
                #endregion
            };

        public static void Postfix(Tinkerable __instance)
        {
            if (__instance.boostSymbolNames == null)
            {
                return;
            }

            var anim = __instance.GetComponent<KBatchedAnimController>();
            KAnim.Anim rest = anim.GetAnim("on");
            if (rest == null || !TryGetBulb(anim, rest.firstFrameIdx, out Vector2 resting))
            {
                return;
            }

            var effects = __instance.GetComponent<Klei.AI.Effects>();
            Color Colour()
            {
                return effects.HasEffect(__instance.addedEffect) ? LightStyle.Cyan : Color.clear;
            }

            if (!Astride.TryGetValue(__instance.PrefabID().Name, out Vector2[] lit))
            {
                lit = new[] { resting };
            }

            Vector3 InWorld(Vector2 art)
            {
                // The art is in units of 200 to a tile, with down positive.
                return ((Matrix4x4)anim.GetTransformMatrix())
                    .MultiplyPoint(new Vector3(art.x, -art.y) * 200f);
            }

            StateLight.Add(__instance.gameObject, Colour)
                .Point(lit)
                .Track(() => InWorld(
                    TryGetBulb(anim, anim.GetCurrentFrameIndex(), out Vector2 bulb)
                        ? bulb
                        : resting));
        }

        /// <summary>
        /// Where the gadget's bulb is, in tiles from the origin of the art. The lamp's bloom is one
        /// sprite, of the bulb on top of the gadget and a strip along its foot, so the sprite's
        /// middle is on neither. Some generators carry the gadget on its side or upside down.
        /// </summary>
        private static bool TryGetBulb(
            KBatchedAnimController anim, int frameIndex, out Vector2 bulb)
        {
            bulb = Vector2.zero;
            KBatchGroupData data = anim.GetBatch()?.group.data;
            if (data == null || !data.TryGetFrame(frameIndex, out KAnim.Anim.Frame frame))
            {
                return false;
            }

            var symbol = new KAnimHashedString("blue_light_bloom");
            for (int i = frame.firstElementIdx; i < frame.firstElementIdx + frame.numElements; i++)
            {
                KAnim.Anim.FrameElement element = data.GetFrameElement(i);
                if (element.symbol != symbol)
                {
                    continue;
                }

                var sprite = data.GetSymbol(symbol).GetFrame(element.frame, data);
                Vector2 point = (sprite.bboxMin + sprite.bboxMax) / 2f;
                // The art has down as positive.
                point.y -= (sprite.bboxMax.y - sprite.bboxMin.y) * 0.28f;
                Vector3 art = ((Matrix4x4)element.transform).MultiplyPoint(point);
                bulb = new Vector2(art.x, -art.y) / 200f;
                return true;
            }

            return false;
        }
    }

    #endregion
}
