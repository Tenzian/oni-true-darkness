using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace OniTrueDarkness
{
    #region GaugeLights component

    /// <summary>
    /// Puts small lights at each of one object's gauges or indicators. All are dark on a building
    /// that has no power.
    /// </summary>
    public sealed class GaugeLights : MonoBehaviour
    {
        // How far inside the ends of a gauge its end lights sit. Less than a sliver, so that they
        // stay in the tiles that were counted.
        private const float Inset = 0.07f;

        // Shorter gauges and lamps get one light, even if they straddle two tiles.
        private const float MinSpan = 0.6f;

        // A gauge only counts as reaching into a tile if it covers at least this much of it.
        private const float Sliver = 0.1f;

        private sealed class Gauge
        {
            public KBatchedAnimController Anim;
            public string Symbol;
            public Func<float, Color> ColourAt;
            public bool DarkWhenEmpty;
            // Whether the whole gauge changes colour together, rather than being banded.
            public bool OneColour;
            // Whether the gauge is drawn whole, with a cover over the part that is not filled.
            public bool Covered;
            // Whether the gauge only ever has one light, however far it reaches.
            public bool OneLight;
            // Whether this is an indicator lamp, to be lit as a point lamp is, and its light.
            public bool Point;
            public Light2D Spread;
            public readonly List<Light2D> Lights = new List<Light2D>();

            // The frame, position and rotation that the lights were last laid out for.
            public (int Frame, Vector3 Position, Quaternion Rotation)? LaidOut;
        }

        private readonly List<Gauge> gauges = new List<Gauge>();
        private EnergyConsumer power;

        /// <param name="colourAt">Color.clear leaves the gauge unlit.</param>
        public void Add(
            KBatchedAnimController gauge, string symbol, Func<float, Color> colourAt,
            bool darkWhenEmpty = false, bool oneColour = false, bool covered = false,
            bool oneLight = false, bool point = false)
        {
            gauges.Add(new Gauge
            {
                Anim = gauge, Symbol = symbol, ColourAt = colourAt, DarkWhenEmpty = darkWhenEmpty,
                OneColour = oneColour, Covered = covered, OneLight = oneLight || point,
                Point = point,
            });
        }

        /// <summary>Trims slivers from the ends of a span, and counts the tiles it then covers.</summary>
        private static int CountTiles(ref float bottom, ref float top)
        {
            if (Mathf.Ceil(bottom) - bottom < Sliver)
            {
                bottom = Mathf.Ceil(bottom);
            }

            if (top - Mathf.Floor(top) < Sliver)
            {
                top = Mathf.Floor(top);
            }

            return Mathf.CeilToInt(top) - Mathf.FloorToInt(bottom);
        }

        /// <summary>
        /// The matrix that the game draws a gauge with. A gauge follows an anchor in its building's
        /// animation, which may be turned or mirrored, and the gauge's own GetTransformMatrix cannot
        /// express a mirroring: it works such a gauge out upside down.
        /// </summary>
        private static Matrix4x4 DrawnTransform(KBatchedAnimController gauge)
        {
            if (gauge.TryGetComponent<KBatchedAnimTracker>(out var tracker) && !tracker.useTargetPoint
                && tracker.controller != null)
            {
                Matrix2x3 anchor =
                    tracker.controller.GetSymbolLocalTransform(tracker.symbol, out bool found);
                if (found)
                {
                    var scale = new Vector2(
                        gauge.animWidth * gauge.animScale, -gauge.animHeight * gauge.animScale);
                    return (Matrix4x4)(tracker.controller.GetTransformMatrix(scale) * anchor);
                }
            }

            return (Matrix4x4)gauge.GetTransformMatrix();
        }

        private void Start()
        {
            power = GetComponent<EnergyConsumer>();
        }

        private void LateUpdate()
        {
            bool unpowered = power != null && !power.IsPowered;
            for (int i = gauges.Count - 1; i >= 0; i--)
            {
                Gauge gauge = gauges[i];
                if (gauge.Anim == null)
                {
                    gauge.Lights.ForEach(light => Destroy(light.gameObject));
                    if (gauge.Spread != null)
                    {
                        Destroy(gauge.Spread.gameObject);
                    }

                    gauges.RemoveAt(i);
                    continue;
                }

                // An empty store draws none of its level lights, but a bar that is empty is still drawn
                // as a sliver, so the position of the gauge has to be checked too.
                Matrix2x3 sprite = gauge.Anim.GetSymbolLocalTransform(gauge.Symbol, out bool inFrame);
                float level = gauge.Anim.GetPositionPercent();
                bool on = !unpowered && inFrame && gauge.Anim.enabled
                    && gauge.Anim.gameObject.activeSelf
                    && !(gauge.DarkWhenEmpty && level <= 0f) && gauge.ColourAt(level) != Color.clear;
                if (!on)
                {
                    gauge.Lights.ForEach(light => light.enabled = false);
                    if (gauge.Spread != null)
                    {
                        gauge.Spread.enabled = false;
                    }

                    gauge.LaidOut = null;
                    continue;
                }

                // Some gauges are turned on their side after they appear, by their building's anchor.
                var shown = (gauge.Anim.GetCurrentFrameIndex(), gauge.Anim.transform.GetPosition(),
                    gauge.Anim.transform.rotation);
                if (gauge.LaidOut != shown)
                {
                    LayOut(gauge, sprite);
                    gauge.LaidOut = shown;
                }
            }
        }

        /// <summary>Places a gauge's lights to suit how much of it is lit.</summary>
        /// <param name="sprite">The sprite at whose pivot a gauge's light goes if it needs only one.</param>
        private void LayOut(Gauge gauge, Matrix2x3 sprite)
        {
            Matrix4x4 toWorld = DrawnTransform(gauge.Anim);
            Vector3 pivot = toWorld.MultiplyPoint(((Matrix4x4)sprite).GetColumn(3));
            Color endColour = gauge.ColourAt(gauge.Anim.GetPositionPercent());
            Color startColour = gauge.OneColour ? endColour : gauge.ColourAt(0f);

            // Only a gauge that spans more than one tile when full can have more than one light.
            // They go along its longer side: axis 0 is across, and 1 is up.
            int count = 1;
            int axis = 1;
            float low = 0f;
            float high = 0f;
            bool reversed = false;
            KAnim.Anim anim = gauge.Anim.GetCurrentAnim();
            int lastFrame = anim == null ? 0 : anim.firstFrameIdx + anim.numFrames - 1;
            if (anim != null
                && Art.TryGetExtent(gauge.Anim, gauge.Symbol, toWorld, lastFrame,
                    out Vector2 fullMin, out Vector2 fullMax))
            {
                axis = fullMax.x - fullMin.x > fullMax.y - fullMin.y ? 0 : 1;
                low = fullMin[axis];
                high = fullMax[axis];
                int tiles = CountTiles(ref low, ref high);
                // Keeps a lone light out of a tile that the gauge barely enters.
                if (high - low > 2f * Inset)
                {
                    pivot[axis] = Mathf.Clamp(pivot[axis], low + Inset, high - Inset);
                }

                if (!gauge.OneLight && tiles > 1 && fullMax[axis] - fullMin[axis] >= MinSpan
                    && Art.TryGetExtent(gauge.Anim, gauge.Symbol, toWorld,
                        gauge.Anim.GetCurrentFrameIndex(), out Vector2 min, out Vector2 max))
                {
                    low = min[axis];
                    high = max[axis];
                    if (gauge.Covered)
                    {
                        // The sprite is always whole, so the lit length comes from the level.
                        high = Mathf.Lerp(low, high, gauge.Anim.GetPositionPercent());
                        pivot[axis] = (low + high) / 2f;
                    }

                    // A gauge starts at the end that lights first. The order in which its sprites are
                    // listed differs between the game and mods, so cannot be used.
                    Vector2 firstMin = fullMin;
                    Vector2 firstMax = fullMax;
                    for (int frame = anim.firstFrameIdx; frame <= lastFrame; frame++)
                    {
                        if (Art.TryGetExtent(gauge.Anim, gauge.Symbol, toWorld, frame,
                            out firstMin, out firstMax))
                        {
                            break;
                        }
                    }

                    reversed =
                        firstMin[axis] + firstMax[axis] > fullMin[axis] + fullMax[axis] + Sliver;

                    // One for each tile the lit part covers, and two if the colours of its ends differ.
                    count = Mathf.Max(
                        CountTiles(ref low, ref high), endColour == startColour ? 1 : 2);
                }
            }

            var positions = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                positions[i] = pivot;
                if (count > 1)
                {
                    positions[i][axis] = Mathf.Lerp(low + Inset, high - Inset, i / (count - 1f));
                }
            }

            // The rays of a lamp go on the middle of its sprite, wherever the art now draws it.
            if (gauge.Point && Art.TryGetExtent(gauge.Anim, gauge.Symbol, toWorld,
                    gauge.Anim.GetCurrentFrameIndex(), out Vector2 lampMin, out Vector2 lampMax))
            {
                positions[0] = (lampMin + lampMax) / 2f;
            }

            while (gauge.Lights.Count < count)
            {
                gauge.Lights.Add(LightKit.CreateLight(transform));
            }

            for (int i = 0; i < gauge.Lights.Count; i++)
            {
                Light2D light = gauge.Lights[i];
                if (i >= count)
                {
                    light.enabled = false;
                    continue;
                }

                Color colour = i == (reversed ? 0 : count - 1) ? endColour : startColour;
                if (!light.enabled)
                {
                    // Set up on every enable: a lux set only once has been seen to be lost.
                    LightKit.Configure(light, colour);
                    if (gauge.Point)
                    {
                        LightKit.AsGlow(light, rays: true);
                    }
                }

                // Lights that share a tile share the lux too, so that the tile is no brighter.
                int sharing = positions.Count(other =>
                    Mathf.FloorToInt(other[axis]) == Mathf.FloorToInt(positions[i][axis]));
                int lux = gauge.Point ? 0 : Mathf.Max(1, LightStyle.VeryDim / sharing);
                var offset = (Vector2)(positions[i] - light.transform.GetPosition());
                light.Color = colour;
                // Only a lamp has rays, which are its own colour.
                light.overlayColour = colour;
                // Moving the glow is cheap but a refresh is not, and the lamp of a working pump
                // wobbles with every frame of its animation.
                light.Offset = offset;
                if (light.enabled && light.Lux == lux
                    && light.cachedCell == Grid.PosToCell(positions[i]))
                {
                    continue;
                }

                light.Lux = lux;
                light.enabled = true;
                light.FullRefresh();
            }

            // A lamp's light stays where it was first lit, though its rays may move.
            if (gauge.Point && (gauge.Spread == null || !gauge.Spread.enabled))
            {
                if (gauge.Spread == null)
                {
                    gauge.Spread = LightKit.CreateLight(transform);
                }

                LightKit.AsSpread(gauge.Spread, LightStyle.VeryDim);
                LightKit.Shine(gauge.Spread, positions[0] - gauge.Spread.transform.GetPosition());
            }
        }
    }

    #endregion

    #region Building gauges

    [HarmonyPatch(typeof(MeterController), "Initialize")]
    public static class MeterController_Initialize_Patch
    {
        // The sprites of the automation signal on a gauge, which differ between buildings.
        private static readonly string[] IndicatorSymbols = { "light", "logicmeter_level" };

        // The sprites that act as the light of a gauge, and the colour of light each gives.
        private static readonly Dictionary<string, Color> LitSymbols = new Dictionary<string, Color>
        {
            // The charge gauge of the Power Bank Charger.
            { "charger_meter_bloom", LightStyle.Green },
            // The display of the Signal Counter.
            { "digit_bloom", LightStyle.Green },
            // The charge gauges of the Large and Compact Dischargers.
            { "discharger_large_meter_bloom", LightStyle.Green },
            { "discharger_meter_bloom", LightStyle.Green },
            { "energy meter", LightStyle.Pink },
            // The coolant bar of the Metal Refinery.
            { "meter_color", LightStyle.Green },
            { "meter_fill", LightStyle.Green },
            { "meter_green", LightStyle.Green },
            { "meter_level", LightStyle.Green },
            // Among others, Peter Han's Airlock Door.
            { "meter_light", LightStyle.Green },
            { "meter_red", LightStyle.Green },
        };

        // Buildings whose gauges are each drawn with a sprite of its own, so that they cannot be
        // told apart by the art of the building.
        private static readonly Dictionary<(Tag Building, string Meter), (string Symbol, Color Colour)>
            NamedGauges = new Dictionary<(Tag, string), (string, Color)>
            {
                #region Base
                // The charge of the Mini-Pod towards its next delivery.
                { (ExobaseHeadquartersConfig.ID, "meter"), ("meter_fill", LightStyle.Yellow) },
                // The ring in the corner of the Storage Tile.
                { (StorageTileConfig.ID, "meter"), ("meter", LightStyle.Green) },
                // The store of brackwax on the Transit Tube Access.
                { (TravelTubeEntranceConfig.ID, "wax_meter"), ("wax_meter_fill", LightStyle.Teal) },
                #endregion

                #region Farming
                // The milk in the Aquatic Critter Fountain, which the game tints white.
                { (UnderwaterMilkFeederConfig.ID, "meter"), ("meter_fill", LightStyle.BlueWhite) },
                #endregion

                #region Operations
                // How well the Data Miner's temperature suits it, which its art draws white.
                { (DataMinerConfig.ID, "meter"), ("meter_fill", LightStyle.White) },
                // The two halves of the ring on the Jet Suit Dock.
                { (JetSuitLockerConfig.ID, "meter_oxygen"),
                    ("meter_oxygen_bloom", LightStyle.NoGlow) },
                { (JetSuitLockerConfig.ID, "meter_petrol"), ("meter_petrol_bloom", LightStyle.NoGlow) },
                // The oxygen and battery charge of the Lead Suit Dock. The game calls the charge
                // its petrol.
                { (LeadSuitLockerConfig.ID, "meter_oxygen"),
                    ("meter_target_top", LightStyle.Cyan) },
                { (LeadSuitLockerConfig.ID, "meter_petrol"),
                    ("meter_target_side", LightStyle.Green) },
                // The radbolts held by the Materials Study Terminal.
                { (NuclearResearchCenterConfig.ID, "meter"), ("meter", LightStyle.Orange) },
                // The oxygen of the Oxygen Mask Dock.
                { (OxygenMaskLockerConfig.ID, "meter"), ("meter", LightStyle.Green) },
                #endregion

                #region Utilities
                // The back pressure of the Oil Well.
                { (OilWellCapConfig.ID, "meter"), ("meter_fill", LightStyle.Red) },
                // The chlorine left in the Ore Scrubber.
                { (OreScrubberConfig.ID, "meter_clean"), ("meter_clean_fill", LightStyle.Green) },
                // The Marine Drill's progress.
                { (UnderwaterVentDrillConfig.ID, "meter"),
                    ("meter_light", LightStyle.BlueWhite) },
                #endregion

                #region Rocketry
                // The databanks of the Robo-Pilot Capsule.
                { (RoboPilotCommandModuleConfig.ID, "meter"), ("meter", LightStyle.Green) },
                #endregion

                #region Rocket modules
                // The databanks of the Robo-Pilot Module.
                { (RoboPilotModuleConfig.ID, "meter"), ("meter", LightStyle.Green) },
                #endregion

                #region Not in a build menu
                // The charge of the Printing Pod towards its next delivery.
                { (HeadquartersConfig.ID, "meter"), ("meter_fill", LightStyle.Yellow) },
                // The Printerceptor's count of interceptions.
                { (HijackedHeadquartersConfig.ID, "meter"), ("meter_fill", LightStyle.Magenta) },
                // The germ level and the robot's progress on the Biobot Builder.
                { (MorbRoverMakerConfig.ID, "meter_germs"), ("meter_germs_fill", LightStyle.Green) },
                { (MorbRoverMakerConfig.ID, "meter_robot"), ("meter_robot_fill", LightStyle.Blue) },
                #endregion

                #region Ronivan's Legacy mod
                // The Eco Diesel Generator's bar, which is not the sprite that its art leads with.
                { ("Biochemistry_BiodieselGenerator", "meter"), ("meter_level", LightStyle.Lime) },
                // The Custom Gas Generator's tube, amber where the art it copies is pink.
                { ("CustomMethaneGenerator", "meter"), ("energy meter", LightStyle.Orange) },
                // The Custom Steam Turbine's ring, green at any output.
                { ("CustomSteamGenerator", "meter"), ("meter_level", LightStyle.Green) },
                // The Voloxidation Calcinator's bar, green at any level.
                { ("HepCalcinator", "meter"), ("meter_level", LightStyle.Green) },
                #endregion
            };

        // Gauges whose colour changes with their level in a way of their own.
        private static readonly Dictionary<(Tag Building, string Meter),
                (string Symbol, Func<float, Color> Colour, bool OneColour)>
            LevelGauges = new Dictionary<(Tag, string), (string, Func<float, Color>, bool)>
            {
                #region Ronivan's Legacy mod
                // The bar of the mod's powered fridges.
                { ("FridgePod", "meter"), ("meter_fill", FridgeColour, true) },
                { ("HightechBigFridge", "meter"), ("meter_fill", FridgeColour, true) },
                { ("HightechSmallFridge", "meter"), ("meter_fill", FridgeColour, true) },
                // The same bar on its cabinets and Storage Pod, which has no orange.
                { ("CabinetFrozen", "meter"), ("meter_fill", CabinetColour, true) },
                { ("CabinetNormal", "meter"), ("meter_fill", CabinetColour, true) },
                { ("StoragePod", "meter"), ("meter_fill", CabinetColour, true) },
                // The Household Fridge's gauge, each part of which has its own colour.
                { ("AIO_FridgeLarge", "meter"), ("meter_level",
                    level => level < 0.4f ? LightStyle.Teal
                        : level < 0.75f ? LightStyle.Yellow
                        : LightStyle.Orange,
                    false) },
                // The ring of pips on the Heavy-Duty Loader.
                { ("HPA_InBox", "meter"), ("gauge_bg",
                    level => level < 0.36f ? LightStyle.Green
                        : level < 0.7f ? LightStyle.Yellow
                        : LightStyle.Red,
                    true) },
                // The Selective Arc-Furnace's bar, red when full.
                { ("Chemical_SelectiveArcFurnace", "meter"), ("meter_fill",
                    level => level < 0.99f ? LightStyle.Cyan : LightStyle.Red,
                    true) },
                // The coolant arc of the Advanced Metal Refinery.
                { ("Chemical_AdvancedMetalRefinery", "meter_coolant"), ("meter_level",
                    level => level < 0.23f ? LightStyle.Red
                        : level < 0.71f ? LightStyle.Yellow
                        : level < 0.99f ? LightStyle.Green
                        : LightStyle.Blue,
                    true) },
                // The temperature of the ABWR Reactor, banded as the Research Reactor's is.
                { ("LightReactor", "meter_temperature"), ("meter_level", BandColour, false) },
                #endregion
            };

        public static void Postfix(
            MeterController __instance, KAnimControllerBase building_controller,
            string meter_animation)
        {
            // Smart Batteries, Refrigerators, Smart Storage Bins and the like show their automation
            // signal with a second gauge, which has no light while the signal is off.
            if (meter_animation.StartsWith("logicmeter"))
            {
                // The Refrigerator's signal lamp is on the border between its two tiles.
                if (building_controller.PrefabID() == RefrigeratorConfig.ID)
                {
                    KBatchedAnimController signal = __instance.meterController;
                    StateLight.Add(building_controller.gameObject,
                            () => signal.Draws("light") && signal.GetPositionPercent() > 0f
                                ? LightStyle.Green
                                : Color.clear)
                        .Point(new Vector2(0.14f, 1.75f), new Vector2(0.14f, 2.25f))
                        .Pin(new Vector2(0.14f, 1.95f));
                    return;
                }

                var indicator = building_controller.gameObject.AddOrGet<GaugeLights>();
                foreach (string symbol in IndicatorSymbols)
                {
                    indicator.Add(__instance.meterController, symbol, level => LightStyle.Green,
                        darkWhenEmpty: true, point: true);
                }

                return;
            }

            // The gauge of the Liquid Meter Valve is a ring that fills towards the bottom. The Gas
            // and Conveyor Meter Valves name their counters the same, but those are not lights.
            if (building_controller.PrefabID() == LiquidLimitValveConfig.ID)
            {
                KBatchedAnimController ring = __instance.meterController;
                building_controller.gameObject.AddOrGet<GaugeLights>().Add(
                    ring, "meter_counter", level => RingColour(ring), oneColour: true);
                return;
            }

            if (NamedGauges.TryGetValue(
                    (building_controller.PrefabID(), meter_animation), out var named))
            {
                // The Jet Suit Dock's ring halves get one light each. A full ring pokes into the
                // tiles above, which have the arrows' lights.
                bool onSuitDock = building_controller.PrefabID() == JetSuitLockerConfig.ID;
                building_controller.gameObject.AddOrGet<GaugeLights>().Add(
                    __instance.meterController, named.Symbol, level => named.Colour,
                    darkWhenEmpty: true, oneLight: onSuitDock);
                return;
            }

            if (LevelGauges.TryGetValue(
                    (building_controller.PrefabID(), meter_animation), out var banded))
            {
                building_controller.gameObject.AddOrGet<GaugeLights>().Add(
                    __instance.meterController, banded.Symbol, banded.Colour,
                    darkWhenEmpty: true, oneColour: banded.OneColour);
                return;
            }

            // The Breathing Station's gauge is banded, and takes the colour of its top band.
            if (building_controller.PrefabID() == UnderwaterBreathingStationConfig.ID)
            {
                KBatchedAnimController bars = __instance.meterController;
                building_controller.gameObject.AddOrGet<GaugeLights>().Add(
                    bars, "underwater_breathing_station_meter_bloom", level => BarColour(bars),
                    darkWhenEmpty: true, oneColour: true);
                return;
            }

            // The ring of an Incubator fills as its egg does, with an orange centre once ready.
            if (building_controller.PrefabID() == EggIncubatorConfig.ID)
            {
                building_controller.gameObject.AddOrGet<GaugeLights>().Add(
                    __instance.meterController, "meter_dial",
                    level => level >= 30f / 31f ? LightStyle.Orange : LightStyle.Green,
                    darkWhenEmpty: true, oneColour: true);
                return;
            }

            // The Biobot Builder's screen is made as a gauge, but shows whether it is getting germs.
            if (building_controller.PrefabID() == MorbRoverMakerConfig.ID
                && meter_animation == MorbRoverMakerDisplay.OFF_IDLE_ANIM_NAME)
            {
                LightBiobotScreen(__instance.meterController);
                return;
            }

            if (building_controller.PrefabID() == WallToiletConfig.ID)
            {
                LightWallToilet(__instance.meterController, building_controller, meter_animation);
                return;
            }

            // The Research Reactor's temperature gauge is banded, though its animation is not named as
            // other banded gauges' are. Its other gauge shows its water.
            if (building_controller.PrefabID() == NuclearReactorConfig.ID)
            {
                if (meter_animation == "meter_temperature")
                {
                    building_controller.gameObject.AddOrGet<GaugeLights>().Add(
                        __instance.meterController, "meter_level", BandColour, darkWhenEmpty: true);
                }

                return;
            }

            // The Radbolt Chamber's ring fills up both sides at once, and the "Improved Radbolt
            // Handling" mod redraws it, so its tiles are lit by its level rather than by its sprites.
            if (building_controller.PrefabID() == HEPBatteryConfig.ID)
            {
                // That mod adds a second gauge, which points the way the Chamber fires.
                if (meter_animation == "meter")
                {
                    LightRadboltRing(__instance.meterController, building_controller.gameObject);
                }

                return;
            }

            // The cargo gauges of the Interplanetary Launcher and Payload Opener are banded, but the
            // Launcher's radbolt gauge is of one colour.
            if (building_controller.PrefabID() == RailGunConfig.ID
                || building_controller.PrefabID() == RailGunPayloadOpenerConfig.ID)
            {
                var cargo = building_controller.gameObject.AddOrGet<GaugeLights>();
                if (meter_animation == "meter_orb")
                {
                    cargo.Add(__instance.meterController, "meter_orb_fill",
                        level => LightStyle.Green, darkWhenEmpty: true);
                }
                else
                {
                    cargo.Add(__instance.meterController, "meter_storage_level", BandColour,
                        darkWhenEmpty: true);
                }

                return;
            }

            // The fuel gauge of the Small Petroleum Engine is drawn whole, whatever its level.
            if (building_controller.PrefabID() == KeroseneEngineClusterSmallConfig.ID)
            {
                building_controller.gameObject.AddOrGet<GaugeLights>().Add(
                    __instance.meterController, "meter_frame", level => LightStyle.Cyan,
                    darkWhenEmpty: true, oneColour: true, covered: true);
                return;
            }

            // The Meteor Blaster's two ammunition gauges stand in the same tiles, so are lit
            // together, with its lamp.
            if (building_controller.PrefabID() == MissileLauncherConfig.ID)
            {
                return;
            }

            if (building_controller.PrefabID() == SugarEngineConfig.ID)
            {
                LightSugarTanks(__instance.meterController, building_controller.gameObject);
                return;
            }

            var symbols = building_controller.AnimFiles[0].GetData().build.symbols;
            string lit = LitSymbols.Keys.FirstOrDefault(
                name => symbols.Any(symbol => symbol.hash == new KAnimHashedString(name)));
            // A solar panel would collect its own gauge's light, and in the dark that gauge is empty.
            // The Wide Hydroponic Farm's gauge is only the water behind its glass, and that of a
            // Pitcher Pump or bottle emptier only the bottle filling up. The Ice Liquefier's two
            // show the water in its kettle and its bottle.
            if (lit == null
                || building_controller.PrefabID() == "CustomSolarPanel"
                || building_controller.PrefabID() == WideFarmTileConfig.ID
                || building_controller.PrefabID() == IceKettleConfig.ID
                || building_controller.TryGetComponent<LiquidPumpingStation>(out _)
                || building_controller.TryGetComponent<BottleEmptier>(out _)
                || building_controller.TryGetComponent<SolarPanel>(out _)
                || building_controller.TryGetComponent<ModuleSolarPanel>(out _))
            {
                return;
            }

            if (!building_controller.TryGetComponent<GaugeLights>(out var lights))
            {
                lights = building_controller.gameObject.AddComponent<GaugeLights>();
            }

            // The Signal Counter shows a 0 at the position where other gauges are empty.
            lights.Add(__instance.meterController, lit, ColourFor(building_controller, lit),
                darkWhenEmpty: lit != "digit_bloom",
                oneColour: building_controller.TryGetComponent<SteamTurbine>(out _)
                    || building_controller.TryGetComponent<TravelTubeEntrance>(out _),
                covered: lit == "meter_color");
        }

        private static Color CabinetColour(float level)
        {
            return level < 0.49f ? LightStyle.Green
                : level < 0.81f ? LightStyle.Yellow
                : LightStyle.Red;
        }

        private static Color FridgeColour(float level)
        {
            return level < 0.99f && level >= 0.81f ? LightStyle.Orange : CabinetColour(level);
        }

        /// <summary>The colour of a banded level gauge: green, then yellow, then red.</summary>
        private static Color BandColour(float level)
        {
            return level < 0.4f ? LightStyle.Green
                : level < 0.72f ? LightStyle.Yellow
                : LightStyle.Red;
        }

        private static void LightRadboltRing(KBatchedAnimController ring, GameObject chamber)
        {
            // Each tile about the ring, and the level at which the fill reaches it from the bottom.
            foreach (var (across, up, above) in new[]
            {
                (0f, 0.6f, 0f),
                (-0.65f, 0.75f, 0.2f), (0.65f, 0.75f, 0.2f),
                (-0.9f, 1.45f, 0.35f), (0.9f, 1.45f, 0.35f),
                (-0.65f, 2.25f, 0.7f), (0.65f, 2.25f, 0.7f),
                (0f, 2.35f, 0.85f),
            })
            {
                StateLight.Add(chamber, () => ring.GetPositionPercent() > above
                    ? LightStyle.Cyan
                    : Color.clear).Pin(new Vector2(across, up));
            }
        }

        // The Sugar Engine's three tanks of striped fuel are wider than they are tall, so a gauge's
        // lights would fill them from the side. Each tile is instead lit once the fuel reaches it.
        private static void LightSugarTanks(KBatchedAnimController tanks, GameObject engine)
        {
            foreach (float across in new[] { -1f, 0f, 1f })
            {
                foreach (var (up, above) in new[] { (0.6f, 0f), (1.6f, 0.5f) })
                {
                    StateLight.Add(engine, () => tanks.GetPositionPercent() > above
                        ? LightStyle.Magenta
                        : Color.clear).Pin(new Vector2(across, up));
                }
            }
        }

        private static void LightBiobotScreen(KBatchedAnimController screen)
        {
            Color ScreenColour()
            {
                if (screen.currentAnim == MorbRoverMakerDisplay.ON_IDLE_ANIM_NAME)
                {
                    return LightStyle.Blue;
                }

                if (screen.currentAnim == MorbRoverMakerDisplay.GERM_ICON_ANIM_NAME)
                {
                    return LightStyle.Green;
                }

                return screen.currentAnim == MorbRoverMakerDisplay.NO_GERM_ANIM_NAME
                    ? LightStyle.Yellow
                    : Color.clear;
            }

            // The screen is well over a tile wide, so it gets a light towards each side.
            foreach (float aside in new[] { -0.4f, 0.4f })
            {
                StateLight.Add(screen.gameObject, ScreenColour).Follow("meter_display_frame", aside);
            }
        }

        // The bar of the Wall Toilet shows its water. While in use, a bar that is always full takes
        // its place, and turns from the blue of the water to the colour of the waste.
        private static void LightWallToilet(
            KBatchedAnimController bar, KAnimControllerBase toilet, string meter_animation)
        {
            var (symbol, full) = meter_animation == "meter_dirty" ? ("meter_dirty", LightStyle.Green)
                : meter_animation == "meter_gunky" ? ("meter_gunky", LightStyle.Magenta)
                : ("meter_water", LightStyle.Blue);
            toilet.gameObject.AddOrGet<GaugeLights>().Add(
                bar, symbol, level => Color.Lerp(LightStyle.Blue, full, level),
                darkWhenEmpty: symbol == "meter_water", oneColour: true);
        }

        /// <summary>The colour of a gauge's light at each level, to match the art of the gauge.</summary>
        private static Func<float, Color> ColourFor(KAnimControllerBase building, string lit)
        {
            // The game tints a Steam Turbine's bar from red to green with its power output.
            if (building.GetComponent<SteamTurbine>() != null)
            {
                return level => Color.Lerp(LightStyle.Red, LightStyle.Green, level);
            }

            // The whole of the Transit Tube Access's power gauge is red in its lowest quarter.
            if (building.GetComponent<TravelTubeEntrance>() != null)
            {
                return level => level < 0.26f ? LightStyle.Red : LightStyle.Green;
            }

            // The dischargers' gauges have ten steps: red, two of orange, four of yellow and three
            // of green.
            if (lit == "discharger_meter_bloom" || lit == "discharger_large_meter_bloom")
            {
                return level => level < 0.18f ? LightStyle.Red
                    : level < 0.36f ? LightStyle.Orange
                    : level < 0.72f ? LightStyle.Yellow
                    : LightStyle.Green;
            }

            // The door's indicator goes from red, when flat, to green, as do the coolant bar and
            // the charge gauge of the Power Bank Charger.
            if (lit == "meter_color" || lit == "charger_meter_bloom"
                || (lit == "meter_light" && building.GetComponent("AirlockDoor") != null))
            {
                return level => level < 0.34f ? LightStyle.Red
                    : level < 0.67f ? LightStyle.Yellow
                    : LightStyle.Green;
            }

            // Storage and reservoirs have level lights in three colours, the other way about.
            if (lit == "meter_level" && IsBanded(building, new KAnimHashedString(lit)))
            {
                return BandColour;
            }

            Color colour = LitSymbols[lit];
            return level => colour;
        }

        /// <summary>
        /// The colour of the newest part of the Liquid Meter Valve's ring: red, then orange, and
        /// green once the valve has let through all that it is set to.
        /// </summary>
        private static Color RingColour(KBatchedAnimController ring)
        {
            if (ring.currentAnim == "meter_on")
            {
                return LightStyle.Green;
            }

            // Which step of the art is showing. The first has nothing lit.
            int step = ring.GetCurrentFrameIndex() - ring.GetCurrentAnim().firstFrameIdx;
            return step < 1 ? Color.clear : step < 4 ? LightStyle.Red : LightStyle.Orange;
        }

        /// <summary>
        /// The colour of the top of the Breathing Station's gauge, which gains a band at a time.
        /// </summary>
        private static Color BarColour(KBatchedAnimController bars)
        {
            // Which step of the art is showing. The first has no bands.
            int step = bars.GetCurrentFrameIndex() - bars.GetCurrentAnim().firstFrameIdx;
            return step <= 1 ? LightStyle.Red : step == 2 ? LightStyle.Yellow : LightStyle.Green;
        }

        /// <summary>Whether a level gauge's art is banded green, yellow and red.</summary>
        private static bool IsBanded(KAnimControllerBase building, KAnimHashedString symbol)
        {
            // The Gas Reservoir and Liquid Cargo Tank draw the three bands in one sprite, which only
            // the name of their art gives away. Skins keep the prefix.
            string art = building.AnimFiles[0].name;
            if (art.StartsWith("gasstorage") || art.StartsWith("rocket_storage_liquid"))
            {
                return true;
            }

            // Otherwise banded gauges are stacks of sprites, with a variant or more for each colour.
            // A single sprite with many variants is a plain green bar.
            KAnimFileData file = building.AnimFiles[0].GetData();
            KAnim.Anim full = file.GetAnim("meter");
            if (!file.build.symbols.Any(each => each.hash == symbol && each.numFrames >= 3)
                || full == null
                || !full.TryGetFrame(file.animBatchTag, full.numFrames - 1, out KAnim.Anim.Frame frame))
            {
                return false;
            }

            KBatchGroupData data = KAnimBatchManager.Instance().GetBatchGroupData(file.animBatchTag);
            return Enumerable.Range(frame.firstElementIdx, frame.numElements)
                .Count(i => data.GetFrameElement(i).symbol == symbol) > 1;
        }
    }

    #endregion
}
