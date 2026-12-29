using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using PeterHan.PLib.Options;
using UnityEngine;

namespace OniTrueDarkness
{
    #region Shared values

    public static class Settings
    {
        // Any lux at all has gameplay effects: it counts as lit for work speed and decor, and stops
        // plants that need darkness. From 500 the game no longer treats the cell as dark for sleeping.
        // A range under 1 lights only the light's own cell, while still sizing the coloured wash.
        public const float Range = 0.75f;

        /// <summary>The lux of one light: the player's brightness, or half of it.</summary>
        /// <param name="halved">For lights clustered four to a group, which add to one another.</param>
        public static int Lux(bool halved)
        {
            return Mathf.Max(1, halved ? Chosen.GaugeLux / 2 : Chosen.GaugeLux);
        }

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
        public static readonly Color Green = new Color(0.2f, 0.8f, 0.2f, 1f);
        public static readonly Color Magenta = new Color(0.9f, 0.2f, 0.8f, 1f);
        public static readonly Color Orange = new Color(0.9f, 0.5f, 0.15f, 1f);
        public static readonly Color Pink = new Color(0.9f, 0.2f, 0.45f, 1f);
        public static readonly Color Red = new Color(0.9f, 0.2f, 0.2f, 1f);
        public static readonly Color ScreenBlue = new Color(0.1f, 0.2f, 1f, 1f);
        public static readonly Color Teal = new Color(0.2f, 0.8f, 0.55f, 1f);
        public static readonly Color White = new Color(0.9f, 0.9f, 0.9f, 1f);
        public static readonly Color Yellow = new Color(0.9f, 0.8f, 0.2f, 1f);

        // The colour of light a robot gives: that of its eyes, or for a Biobot of its lamp. The
        // Flydo is not listed, as it shows the state of its power bank instead.
        public static readonly Dictionary<Tag, Color> RobotColours = new Dictionary<Tag, Color>
        {
            { MorbRoverConfig.ID, Magenta },
            { ScoutRoverConfig.ID, Cyan },
        };

        // The sprites of the automation signal on a gauge, which differ between buildings.
        public static readonly string[] IndicatorSymbols = { "light", "logicmeter_level" };

        // The sprites that act as the light of a gauge, and the colour of light each gives.
        public static readonly Dictionary<string, Color> LitSymbols = new Dictionary<string, Color>
        {
            // The charge gauge of the Power Bank Charger.
            { "charger_meter_bloom", Green },
            // The display of the Signal Counter.
            { "digit_bloom", Green },
            // The charge gauges of the Large and Compact Dischargers.
            { "discharger_large_meter_bloom", Green },
            { "discharger_meter_bloom", Green },
            { "energy meter", Pink },
            // The coolant bar of the Metal Refinery.
            { "meter_color", Green },
            { "meter_fill", Green },
            { "meter_green", Green },
            { "meter_level", Green },
            // Radbolt battery of the "Improved Radbolt Handling" mod.
            { "meter_level_fill", Green },
            { "meter_level_fill_flipped", Green },
            // Among others, Peter Han's Airlock Door.
            { "meter_light", Green },
            { "meter_red", Green },
        };
    }

    #endregion

    #region GaugeLights component

    /// <summary>Puts small lights at each of one object's gauges or indicators.</summary>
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
            // Whether the gauge is one of a cluster, each lit at half brightness.
            public bool Halved;
            public readonly List<Light2D> Lights = new List<Light2D>();

            // The frame, position and rotation that the lights were last laid out for.
            public (int Frame, Vector3 Position, Quaternion Rotation)? LaidOut;
        }

        private readonly List<Gauge> gauges = new List<Gauge>();

        /// <param name="colourAt">Color.clear leaves the gauge unlit.</param>
        public void Add(
            KBatchedAnimController gauge, string symbol, Func<float, Color> colourAt,
            bool darkWhenEmpty = false, bool oneColour = false, bool covered = false,
            bool oneLight = false, bool halved = false)
        {
            gauges.Add(new Gauge
            {
                Anim = gauge, Symbol = symbol, ColourAt = colourAt, DarkWhenEmpty = darkWhenEmpty,
                OneColour = oneColour, Covered = covered, OneLight = oneLight, Halved = halved,
            });
        }

        /// <summary>Makes a disabled light at the base of the given object.</summary>
        public static Light2D CreateLight(Transform parent)
        {
            var child = new GameObject("GaugeLight");
            // Inactive until the light is disabled, so that it does not register with its defaults.
            child.SetActive(false);
            child.transform.SetParent(parent, worldPositionStays: false);
            var light = child.AddComponent<Light2D>();
            light.enabled = false;
            light.autoRespondToOperational = false;
            child.SetActive(true);
            return light;
        }

        /// <param name="halved">Half the brightness.</param>
        /// <param name="faint">Half the colour strength.</param>
        public static void Configure(
            Light2D light, Color colour, bool halved = false, bool faint = false)
        {
            light.shape = LightShape.Circle;
            light.Range = Settings.Range;
            light.Lux = Settings.Lux(halved);
            light.Color = colour;
            // The overlay is what draws the rays.
            light.drawOverlay = false;
            light.IntensityAnimation = Settings.Chosen.GaugeColourStrength * (faint ? 0.5f : 1f);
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

        /// <summary>Finds the area of one symbol's sprites in one frame of an animation.</summary>
        public static bool TryGetExtent(
            KBatchedAnimController anim, string name, Matrix4x4 toWorld, int frameIndex,
            out Vector2 min, out Vector2 max)
        {
            min = new Vector2(float.MaxValue, float.MaxValue);
            max = new Vector2(float.MinValue, float.MinValue);
            KBatchGroupData data = anim.GetBatch()?.group.data;
            if (data == null || !data.TryGetFrame(frameIndex, out KAnim.Anim.Frame frame))
            {
                return false;
            }

            var symbol = new KAnimHashedString(name);
            for (int i = frame.firstElementIdx; i < frame.firstElementIdx + frame.numElements; i++)
            {
                KAnim.Anim.FrameElement element = data.GetFrameElement(i);
                if (element.symbol != symbol)
                {
                    continue;
                }

                var sprite = data.GetSymbol(symbol).GetFrame(element.frame, data);
                Matrix4x4 matrix = toWorld * (Matrix4x4)element.transform;
                foreach (float x in new[] { sprite.bboxMin.x, sprite.bboxMax.x })
                {
                    foreach (float y in new[] { sprite.bboxMin.y, sprite.bboxMax.y })
                    {
                        Vector2 corner = matrix.MultiplyPoint(new Vector3(x, y));
                        min = Vector2.Min(min, corner);
                        max = Vector2.Max(max, corner);
                    }
                }
            }

            return min.x <= max.x;
        }

        private void LateUpdate()
        {
            for (int i = gauges.Count - 1; i >= 0; i--)
            {
                Gauge gauge = gauges[i];
                if (gauge.Anim == null)
                {
                    gauge.Lights.ForEach(light => Destroy(light.gameObject));
                    gauges.RemoveAt(i);
                    continue;
                }

                // An empty store draws none of its level lights, but a bar that is empty is still drawn
                // as a sliver, so the position of the gauge has to be checked too.
                Matrix2x3 sprite = gauge.Anim.GetSymbolLocalTransform(gauge.Symbol, out bool inFrame);
                float level = gauge.Anim.GetPositionPercent();
                bool on = inFrame && gauge.Anim.enabled && gauge.Anim.gameObject.activeSelf
                    && !(gauge.DarkWhenEmpty && level <= 0f) && gauge.ColourAt(level) != Color.clear;
                if (!on)
                {
                    gauge.Lights.ForEach(light => light.enabled = false);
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
                && TryGetExtent(gauge.Anim, gauge.Symbol, toWorld, lastFrame,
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
                    && TryGetExtent(gauge.Anim, gauge.Symbol, toWorld,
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
                        if (TryGetExtent(gauge.Anim, gauge.Symbol, toWorld, frame,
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

            while (gauge.Lights.Count < count)
            {
                gauge.Lights.Add(CreateLight(transform));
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
                    Configure(light, colour);
                }

                // Lights that share a tile share the lux too, so that the tile is no brighter.
                int sharing = positions.Count(other =>
                    Mathf.FloorToInt(other[axis]) == Mathf.FloorToInt(positions[i][axis]));
                int lux = Mathf.Max(1, Settings.Lux(gauge.Halved) / sharing);
                var offset = (Vector2)(positions[i] - light.transform.GetPosition());
                light.Color = colour;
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
        }
    }

    #endregion

    #region StateLight component

    /// <summary>Lights an indicator in one colour or another, following the state of its object.</summary>
    public sealed class StateLight : KMonoBehaviour, IRenderEveryTick
    {
        private Func<bool> isOn;
        private Vector2 onPlace;
        private Vector2 offPlace;
        private Func<Color> onColour;
        private Color offColour;
        private Light2D lamp;
        private KBatchedAnimController anim;
        private string followed;
        private float followedAside;
        private Vector2? pinned;
        private bool halved;
        private bool faint;
        private Action<Light2D> restyle;

        /// <summary>Adds an indicator that is green while on and red while off.</summary>
        /// <param name="height">How far the indicator is above the base of the object.</param>
        public static StateLight Add(GameObject owner, Func<bool> isOn, float height)
        {
            return Add(owner, isOn, height, Settings.Green, Settings.Red);
        }

        /// <param name="offColour">Color.clear leaves the indicator unlit while off.</param>
        public static StateLight Add(
            GameObject owner, Func<bool> isOn, float height, Color onColour, Color offColour)
        {
            StateLight state = Add(owner, () => onColour);
            state.isOn = isOn;
            state.offColour = offColour;
            state.SetPlaces(new Vector2(0f, height), new Vector2(0f, height));
            return state;
        }

        /// <summary>Adds a light whose colour is asked for each frame.</summary>
        /// <param name="colour">Color.clear leaves it unlit.</param>
        public static StateLight Add(GameObject owner, Func<Color> colour)
        {
            var state = owner.AddComponent<StateLight>();
            state.isOn = () => true;
            state.onColour = colour;
            return state;
        }

        /// <summary>For a light in a cluster, to be given half the brightness.</summary>
        /// <param name="strengthToo">Halves the colour strength as well.</param>
        public StateLight Halve(bool strengthToo = false)
        {
            halved = true;
            faint = strengthToo;
            return this;
        }

        /// <summary>For a light that is more than an indicator's glow.</summary>
        /// <param name="change">Applied over the usual set-up each time the light comes on.</param>
        public StateLight Restyle(Action<Light2D> change)
        {
            restyle = change;
            return this;
        }

        /// <summary>For an object with separate lamps for on and off.</summary>
        public void SetPlaces(Vector2 on, Vector2 off)
        {
            onPlace = on;
            offPlace = off;
        }

        /// <summary>
        /// Keeps the light on a sprite of the object, wherever its animation draws it. A robot's
        /// jump is drawn by its animation alone, with the robot's position following at the end.
        /// </summary>
        /// <param name="aside">How far to the right of the middle of the sprite to keep it.</param>
        public void Follow(string symbol, float aside = 0f)
        {
            anim = GetComponent<KBatchedAnimController>();
            followed = symbol;
            followedAside = aside;
        }

        /// <summary>
        /// Keeps the light on a point of the object's art, however the object is flipped. For a
        /// screen or lamp that has no sprite of its own to follow.
        /// </summary>
        /// <param name="point">In tiles from the origin of the art, with up positive.</param>
        public void Pin(Vector2 point)
        {
            anim = GetComponent<KBatchedAnimController>();
            pinned = point;
        }

        // On the game's render tick, which keeps a light in step with an object that moves.
        public void RenderEveryTick(float dt)
        {
            bool on = isOn();
            Color colour = on ? onColour() : offColour;
            Vector2 place = on ? onPlace : offPlace;
            // Some animations do not draw the sprite, which leaves the light at its usual place.
            if (followed != null
                && GaugeLights.TryGetExtent(anim, followed, anim.GetTransformMatrix(),
                    anim.GetCurrentFrameIndex(), out Vector2 min, out Vector2 max))
            {
                place = (min + max) / 2f - (Vector2)transform.GetPosition();
                place.x += followedAside;
            }
            else if (pinned is Vector2 point)
            {
                // The art is in units of 200 to a tile, with down positive.
                Vector3 drawn = ((Matrix4x4)anim.GetTransformMatrix())
                    .MultiplyPoint(new Vector3(point.x, -point.y) * 200f);
                place = drawn - transform.GetPosition();
            }

            if (colour == Color.clear)
            {
                if (lamp != null)
                {
                    lamp.enabled = false;
                }

                return;
            }

            if (lamp == null)
            {
                lamp = GaugeLights.CreateLight(transform);
            }

            if (!lamp.enabled)
            {
                GaugeLights.Configure(lamp, colour, halved, faint);
                restyle?.Invoke(lamp);
                lamp.Offset = place;
                lamp.enabled = true;
                lamp.FullRefresh();
                return;
            }

            lamp.Color = colour;
            // Light2D follows only the cell changes of its own object, not of one it is a child of.
            // Moving the glow is cheap, but a refresh is only needed on reaching another cell.
            lamp.Offset = place;
            if (lamp.cachedCell != Grid.PosToCell(lamp.transform.GetPosition() + (Vector3)place))
            {
                lamp.FullRefresh();
            }
        }
    }

    #endregion

    #region Building gauges

    [HarmonyPatch(typeof(MeterController), "Initialize")]
    public static class MeterController_Initialize_Patch
    {
        // Buildings whose gauges are each drawn with a sprite of its own, so that they cannot be
        // told apart by the art of the building.
        private static readonly Dictionary<(Tag Building, string Meter), (string Symbol, Color Colour)>
            NamedGauges = new Dictionary<(Tag, string), (string, Color)>
            {
                // The ring in the corner of the Storage Tile.
                { (StorageTileConfig.ID, "meter"), ("meter", Settings.Green) },
                // The milk in the Aquatic Critter Fountain, which the game tints white.
                { (UnderwaterMilkFeederConfig.ID, "meter"), ("meter_fill", Settings.BlueWhite) },
                // The germ level and the robot's progress on the Biobot Builder.
                { (MorbRoverMakerConfig.ID, "meter_germs"), ("meter_germs_fill", Settings.Green) },
                { (MorbRoverMakerConfig.ID, "meter_robot"), ("meter_robot_fill", Settings.Blue) },
                // The two halves of the ring on the Jet Suit Dock.
                { (JetSuitLockerConfig.ID, "meter_petrol"), ("meter_petrol_bloom", Settings.Orange) },
                { (JetSuitLockerConfig.ID, "meter_oxygen"), ("meter_oxygen_bloom", Settings.Cyan) },
                // The Printerceptor's count of interceptions.
                { (HijackedHeadquartersConfig.ID, "meter"), ("meter_fill", Settings.Magenta) },
                // The store of brackwax on the Transit Tube Access.
                { (TravelTubeEntranceConfig.ID, "wax_meter"), ("wax_meter_fill", Settings.Teal) },
                // The charge of the Printing Pod and the Mini-Pod towards their next delivery.
                { (HeadquartersConfig.ID, "meter"), ("meter_fill", Settings.Yellow) },
                { (ExobaseHeadquartersConfig.ID, "meter"), ("meter_fill", Settings.Yellow) },
            };

        public static void Postfix(
            MeterController __instance, KAnimControllerBase building_controller,
            string meter_animation)
        {
            // Smart Batteries, Refrigerators, Smart Storage Bins and the like show their automation
            // signal with a second gauge, which has no light while the signal is off.
            if (meter_animation.StartsWith("logicmeter"))
            {
                var indicator = building_controller.gameObject.AddOrGet<GaugeLights>();
                foreach (string symbol in Settings.IndicatorSymbols)
                {
                    indicator.Add(__instance.meterController, symbol, level => Settings.Green,
                        darkWhenEmpty: true);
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
                // The Jet Suit Dock's ring halves get one dim light each. A full ring pokes into the
                // tiles above, and more light there washes out the art.
                bool onSuitDock = building_controller.PrefabID() == JetSuitLockerConfig.ID;
                building_controller.gameObject.AddOrGet<GaugeLights>().Add(
                    __instance.meterController, named.Symbol, level => named.Colour,
                    darkWhenEmpty: true, oneLight: onSuitDock, halved: onSuitDock);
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
                    level => level >= 30f / 31f ? Settings.Orange : Settings.Green,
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

            var symbols = building_controller.AnimFiles[0].GetData().build.symbols;
            string lit = Settings.LitSymbols.Keys.FirstOrDefault(
                name => symbols.Any(symbol => symbol.hash == new KAnimHashedString(name)));
            // A solar panel would collect its own gauge's light, and in the dark that gauge is empty.
            // The Wide Hydroponic Farm's gauge is only the water behind its glass.
            if (lit == null
                || building_controller.PrefabID() == WideFarmTileConfig.ID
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

        private static void LightBiobotScreen(KBatchedAnimController screen)
        {
            Color ScreenColour()
            {
                if (screen.currentAnim == MorbRoverMakerDisplay.ON_IDLE_ANIM_NAME)
                {
                    return Settings.Blue;
                }

                if (screen.currentAnim == MorbRoverMakerDisplay.GERM_ICON_ANIM_NAME)
                {
                    return Settings.Green;
                }

                return screen.currentAnim == MorbRoverMakerDisplay.NO_GERM_ANIM_NAME
                    ? Settings.Yellow
                    : Color.clear;
            }

            // The screen is well over a tile wide, so it gets a light towards each side.
            foreach (float aside in new[] { -0.4f, 0.4f })
            {
                StateLight.Add(screen.gameObject, ScreenColour).Follow("meter_display_frame", aside);
            }
        }

        /// <summary>The colour of a gauge's light at each level, to match the art of the gauge.</summary>
        private static Func<float, Color> ColourFor(KAnimControllerBase building, string lit)
        {
            // The game tints a Steam Turbine's bar from red to green with its power output.
            if (building.GetComponent<SteamTurbine>() != null)
            {
                return level => Color.Lerp(Settings.Red, Settings.Green, level);
            }

            // The whole of the Transit Tube Access's power gauge is red in its lowest quarter.
            if (building.GetComponent<TravelTubeEntrance>() != null)
            {
                return level => level < 0.26f ? Settings.Red : Settings.Green;
            }

            // The dischargers' gauges have ten steps: red, two of orange, four of yellow and three
            // of green.
            if (lit == "discharger_meter_bloom" || lit == "discharger_large_meter_bloom")
            {
                return level => level < 0.18f ? Settings.Red
                    : level < 0.36f ? Settings.Orange
                    : level < 0.72f ? Settings.Yellow
                    : Settings.Green;
            }

            // The door's indicator goes from red, when flat, to green, as do the coolant bar and
            // the charge gauge of the Power Bank Charger.
            if (lit == "meter_color" || lit == "charger_meter_bloom"
                || (lit == "meter_light" && building.GetComponent("AirlockDoor") != null))
            {
                return level => level < 0.34f ? Settings.Red
                    : level < 0.67f ? Settings.Yellow
                    : Settings.Green;
            }

            // Storage and reservoirs have level lights in three colours, the other way about.
            if (lit == "meter_level" && IsBanded(building, new KAnimHashedString(lit)))
            {
                return level => level < 0.4f ? Settings.Green
                    : level < 0.72f ? Settings.Yellow
                    : Settings.Red;
            }

            Color colour = Settings.LitSymbols[lit];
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
                return Settings.Green;
            }

            // Which step of the art is showing. The first has nothing lit.
            int step = ring.GetCurrentFrameIndex() - ring.GetCurrentAnim().firstFrameIdx;
            return step < 1 ? Color.clear : step < 4 ? Settings.Red : Settings.Orange;
        }

        /// <summary>
        /// The colour of the top of the Breathing Station's gauge, which gains a band at a time.
        /// </summary>
        private static Color BarColour(KBatchedAnimController bars)
        {
            // Which step of the art is showing. The first has no bands.
            int step = bars.GetCurrentFrameIndex() - bars.GetCurrentAnim().firstFrameIdx;
            return step <= 1 ? Settings.Red : step == 2 ? Settings.Yellow : Settings.Green;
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

    #region Automation and robots

    // The Signal Switch draws its indicator itself: one bloom sprite when on, another when off.
    [HarmonyPatch(typeof(LogicSwitch), "OnSpawn")]
    public static class LogicSwitch_OnSpawn_Patch
    {
        public static void Postfix(LogicSwitch __instance)
        {
            var controller = __instance.GetComponent<KBatchedAnimController>();
            var lights = __instance.gameObject.AddOrGet<GaugeLights>();
            lights.Add(controller, "light_bloom", level => Settings.Green);
            lights.Add(controller, "light_bloom_red", level => Settings.Red);
        }
    }

    // Automation sensors are Switches, and most have a red and green indicator.
    [HarmonyPatch(typeof(Switch), "OnSpawn")]
    public static class Switch_OnSpawn_Patch
    {
        public static void Postfix(Switch __instance)
        {
            // Power switches and other non-sensors are left alone, as are the Signal Switch and
            // Signal Counter, which are lit elsewhere. A Light Sensor would detect its own light,
            // and the Atmo and Hydro Sensors are plain dials.
            if (__instance is CircuitSwitch
                || __instance is Gantry
                || __instance is LogicCounter
                || __instance is LogicHammer
                || __instance is LogicLightSensor
                || __instance is LogicPressureSensor
                || __instance is LogicSwitch
                || __instance is ObjectDispenser)
            {
                return;
            }

            // The "Control your Robots" mod turns robots off and on with a Switch. The Flydo's
            // head shows a green symbol while it runs on a charged power bank, and a red one when
            // the bank is low or flat, or the Flydo is off.
            if (__instance.PrefabID() == FetchDroneConfig.ID)
            {
                bool IsCharged()
                {
                    var battery = __instance.GetSMI<RobotElectroBankMonitor.Instance>();
                    return battery != null
                        && battery.IsInsideState(battery.sm.powered.highBattery);
                }

                StateLight.Add(__instance.gameObject,
                    () => __instance.IsSwitchedOn && IsCharged(), 0.5f)
                    .Halve(strengthToo: true)
                    .Restyle(SpreadForRobot)
                    .Follow("meter_target");
                return;
            }

            // Other robots are left dark while off or defunct.
            if (Settings.RobotColours.TryGetValue(__instance.PrefabID(), out Color eyes))
            {
                StateLight.Add(__instance.gameObject,
                    () => __instance.IsSwitchedOn && !__instance.HasTag(GameTags.Dead), 0.5f,
                    eyes, Color.clear)
                    .Halve(strengthToo: true)
                    .Restyle(SpreadForRobot)
                    .Follow("scout_body");
                return;
            }

            StateLight.Add(__instance.gameObject, () => __instance.IsSwitchedOn, 0.5f);
        }

        // Robots move, and the game lights whole tiles, so a light of one tile visibly hops after
        // them. A wide, soft light hides that, as do the rays that Duplicants' and Shine Bugs'
        // lights have too, which move smoothly.
        private static void SpreadForRobot(Light2D light)
        {
            // The tiles next to the middle one get as much light as it, then a half and a third.
            light.Range = 3f;
            light.FalloffRate = 1f;
            light.drawOverlay = true;
            light.overlayColour = TUNING.LIGHT2D.LIGHT_OVERLAY;
        }
    }

    [HarmonyPatch(typeof(LogicAlarm), "OnSpawn")]
    public static class LogicAlarm_OnSpawn_Patch
    {
        private static readonly AccessTools.FieldRef<LogicAlarm, bool> WasOn =
            AccessTools.FieldRefAccess<LogicAlarm, bool>("wasOn");

        public static void Postfix(LogicAlarm __instance)
        {
            StateLight.Add(__instance.gameObject, () => WasOn(__instance), 0.5f);
        }
    }

    // The Ribbon Reader and Writer each have a lamp for their one-bit signal, and a row of four for
    // the bits of their ribbon, which are only drawn once connected.
    public static class RibbonLights
    {
        public static void Add(GameObject owner, string lamp, Func<int> signal, Func<int, bool> isBitSet)
        {
            var anim = owner.GetComponent<KBatchedAnimController>();
            bool IsDrawn(string symbol)
            {
                anim.GetSymbolLocalTransform(symbol, out bool drawn);
                return drawn;
            }

            Color LampColour()
            {
                if (!IsDrawn(lamp))
                {
                    return Color.clear;
                }

                return LogicCircuitNetwork.IsBitActive(0, signal()) ? Settings.Green : Settings.Red;
            }

            // The four are too close together for a light each, so they share one.
            Color RowColour()
            {
                if (!IsDrawn("bit2_bloom"))
                {
                    return Color.clear;
                }

                int set = Enumerable.Range(0, 4).Count(isBitSet);
                return set == 4 ? Settings.Green : set == 0 ? Settings.Red : Settings.Yellow;
            }

            StateLight.Add(owner, LampColour).Follow(lamp);
            StateLight.Add(owner, RowColour).Follow("bit2_bloom");
        }
    }

    [HarmonyPatch(typeof(LogicRibbonReader), "OnSpawn")]
    public static class LogicRibbonReader_OnSpawn_Patch
    {
        public static void Postfix(LogicRibbonReader __instance)
        {
            RibbonLights.Add(__instance.gameObject, "output_light_bloom",
                __instance.GetOutputValue, __instance.IsBitActive);
        }
    }

    [HarmonyPatch(typeof(LogicRibbonWriter), "OnSpawn")]
    public static class LogicRibbonWriter_OnSpawn_Patch
    {
        public static void Postfix(LogicRibbonWriter __instance)
        {
            RibbonLights.Add(__instance.gameObject, "input_light_bloom",
                __instance.GetInputValue, __instance.IsBitActive);
        }
    }

    // The Duplicant Checkpoint's sign is at the top of the three cells it covers.
    [HarmonyPatch(typeof(Checkpoint), "OnSpawn")]
    public static class Checkpoint_OnSpawn_Patch
    {
        public static void Postfix(Checkpoint __instance)
        {
            StateLight.Add(__instance.gameObject, () => !__instance.RedLight, 2.5f);
        }
    }

    #endregion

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
                    Settings.Blue, Settings.Red)
                    .Follow("blue_bloom");
                return;
            }

            var lights = __instance.gameObject.AddOrGet<GaugeLights>();
            lights.Add(anim, "lamp_bloom", level => Settings.Yellow);
            lights.Add(anim, "blue_bloom", level => Settings.Blue);
            lights.Add(anim, "red_bloom", level => Settings.Red);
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
                level => Settings.Green);
        }
    }

    // The Conveyor Shutoff's two domes light while it is on, as does an arrow, which turns into a
    // red stop sign while it holds something back.
    [HarmonyPatch(typeof(SolidLogicValve), "OnSpawn")]
    public static class SolidLogicValve_OnSpawn_Patch
    {
        public static void Postfix(SolidLogicValve __instance)
        {
            var anim = __instance.GetComponent<KBatchedAnimController>();
            __instance.gameObject.AddOrGet<GaugeLights>().Add(
                anim, "light_bloom", level => Settings.Green);

            bool IsSignShown(bool stop)
            {
                anim.GetSymbolLocalTransform("stop_symbol", out bool drawn);
                return drawn && (anim.currentAnim == "off_flow") == stop;
            }

            StateLight.Add(__instance.gameObject, () => IsSignShown(false), 0f,
                Settings.Green, Color.clear)
                .Follow("stop_symbol");
            StateLight.Add(__instance.gameObject, () => IsSignShown(true), 0f,
                Settings.Red, Color.clear)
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
                    anim, "light_bloom", level => Settings.Yellow);
                return;
            }

            bool IsLampDrawn()
            {
                anim.GetSymbolLocalTransform("light_bloom", out bool drawn);
                return drawn;
            }

            // The Aquatuner's lamp is midway between its two bottom tiles, so both are lit, from
            // their centres. The game's list of its cells allows for it being flipped.
            Vector3 origin = __instance.transform.GetPosition();
            int row = Grid.CellRow(Grid.PosToCell(origin));
            foreach (int cell in __instance.GetComponent<Building>().PlacementCells)
            {
                if (Grid.CellRow(cell) != row)
                {
                    continue;
                }

                var place = (Vector2)(Grid.CellToPosCCC(cell, Grid.SceneLayer.Building) - origin);
                StateLight.Add(__instance.gameObject, IsLampDrawn, 0f, Settings.Yellow, Color.clear)
                    .SetPlaces(place, place);
            }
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
                    Settings.Green, Settings.Red)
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

            // Measured from the art. The green light sits between the lamp and the arrows, so
            // that one light serves both without doubling the lux of their tile.
            StateLight.Add(anim.gameObject, IsCharging, 0f, Settings.Green, Settings.Red)
                .SetPlaces(new Vector2(0.1f, 1.28f), new Vector2(-0.2f, 1.08f));
            StateLight.Add(anim.gameObject, IsCharging, 0.53f, Settings.Green, Color.clear)
                .SetPlaces(new Vector2(0.07f, 0.53f), new Vector2(0.07f, 0.53f));
        }
    }

    #endregion

    #region Building lamps and glows

    // The fires, lamps and glowing parts of buildings that have no gauge or state of their own to
    // go by, only their animation. The lights are steady where the art pulses.
    [HarmonyPatch(typeof(BuildingComplete), "OnSpawn")]
    public static class BuildingComplete_OnSpawn_Patch
    {
        private static readonly string[] Working = { "working_pre", "working_loop", "working_pst" };
        // For art that starts to glow only as working_pre ends.
        private static readonly string[] Running = { "working_loop", "working_pst" };
        // For lamps that are also lit while the building is ready to work.
        private static readonly string[] Powered =
            { "on", "working_pre", "working_loop", "working_pst", "working_pst_complete" };

        // The lamp on each of the two doors of Peter Han's Airlock Door. A lamp slides out of
        // sight as its door opens, so it is unlit until that door has closed again, while the
        // other door's stays red. Both are unlit with no power, though the art is red then.
        private static readonly (Color Colour, string[] LitIn, Vector2[] Places)[] AirlockLamps =
        {
            (Settings.Green, new[] { "idle" }, At(-0.99f, 1.5f, 0.99f, 1.5f)),
            // The left door's lamp, then the right's.
            (Settings.Red, new[] { "locked_pre", "locked", "locked_pst", "vacuum",
                "open_right", "exit_right", "static_right", "close_right" }, At(-0.99f, 1.5f)),
            (Settings.Red, new[] { "locked_pre", "locked", "locked_pst", "vacuum",
                "open_left", "exit_left", "static_left", "close_left" }, At(0.99f, 1.5f)),
        };

        // The place of the Dehydrator's base lamps, whose light is dimmed to half the brightness
        // and colour strength, or it hides them.
        private static readonly Vector2 DehydratorBaseLamps = new Vector2(-0.05f, 0.45f);

        // What each building lights, in which animations, and with a light for each tile that it
        // reaches. Places are in tiles from the origin of the art, which others need not share.
        private static readonly Dictionary<string, (Color Colour, string[] LitIn, Vector2[] Places)[]>
            Glows = new Dictionary<string, (Color, string[], Vector2[])[]>
            {
                // The oven door.
                { GlassForgeConfig.ID, new[] {
                    (Settings.Orange, Working, At(1.2f, 1.6f, 1.8f, 1.6f)) } },
                // The chamber and embers.
                { KilnConfig.ID, new[] {
                    (Settings.Orange, Working, At(-0.5f, 0.8f, 0.5f, 0.8f)) } },
                // The burner.
                { OilRefineryConfig.ID, new[] {
                    (Settings.Orange, Running, At(-1.3f, 1.4f, -0.6f, 1.4f)) } },
                // The burner, and the bar on top of the tank.
                { EthanolDistilleryConfig.ID, new[] {
                    (Settings.Orange, Running, At(0.85f, 0.55f, 1.6f, 0.55f)),
                    (Settings.Green, Running, At(-1.5f, 2.55f)) } },
                // The porthole.
                { OxyliteRefineryConfig.ID, new[] {
                    (Settings.Cyan, Running, At(-0.75f, 0.9f, -0.25f, 0.9f)) } },
                // The Molecular Forge's rods, core and panel lamp.
                { SupermaterialRefineryConfig.ID, new[] {
                    (Settings.Cyan, Running, At(-0.6f, 0.85f, 0.45f, 0.85f)),
                    (Settings.Green, Running, At(-0.5f, 3.4f, 0.5f, 3.4f)),
                    (Settings.Green, Powered, At(-1.75f, 2.15f)) } },
                // The Water Sieve's bulb.
                { WaterPurifierConfig.ID, new[] {
                    (Settings.Yellow, Running, At(1.75f, 1.55f)) } },
                // The Vulcanizer's dome.
                { RubberMakerConfig.ID, new[] {
                    (Settings.Yellow, Powered, At(0.98f, 2.8f)) } },
                { DiamondPressConfig.ID, new[] {
                    (Settings.Green, Powered, At(0f, 2.5f)) } },
                // The Gleaner's lamp, which calls for it to be emptied.
                { MilkFatSeparatorConfig.ID, new[] {
                    (Settings.Green, new[] { "ready", "working_pre", "working_loop" },
                        At(-0.5f, 2.98f)) } },
                // The Emulsifier's lamp.
                { ChemicalRefineryConfig.ID, new[] {
                    (Settings.Yellow, new[] { "on", "working_pre", "working_loop" },
                        At(-1.74f, 2.62f)) } },
                // The Mechanized Airlock's lamp. It slides out of sight as the door opens.
                { PressureDoorConfig.ID, new[] {
                    (Settings.Green, new[] { "closed" }, At(0f, 1.49f)),
                    (Settings.Red, new[] { "locked_pre", "locked", "locked_pst" },
                        At(0f, 1.49f)) } },
                // Peter Han's Airlock Door and its insulated version.
                { "PAirlockDoor", AirlockLamps },
                { "PAirlockDoorInsulated", AirlockLamps },
                // The lamp on the console of the Transit Tube Access.
                { TravelTubeEntranceConfig.ID, new[] {
                    (Settings.Yellow,
                        new[] { "on", "working_pre", "working_loop", "working_pst", "wax" },
                        At(1.28f, 1.6f)) } },
                // The Bleach Stone Hopper's lamp.
                { ChlorinatorConfig.ID, new[] {
                    (Settings.Red, new[] { "working_loop" }, At(1.25f, 1.43f)) } },
                // The Sublimation Station's pair of lamps.
                { SublimationStationConfig.ID, new[] {
                    (Settings.Yellow, Powered, At(0.86f, 0.13f)) } },
                // The Microbe Musher's bulb.
                { MicrobeMusherConfig.ID, new[] {
                    (Settings.Yellow, new[] { "working_loop" }, At(0.9f, 2.68f)) } },
                // The strip of heat along the Electric Grill.
                { CookingStationConfig.ID, new[] {
                    (Settings.Orange, new[] { "working_loop" },
                        At(-0.9f, 1.05f, 0.1f, 1.05f, 1.1f, 1.05f)) } },
                // The Deep Fryer's two wells.
                { DeepfryerConfig.ID, new[] {
                    (Settings.Orange, new[] { "working_loop" },
                        At(-0.3f, 1.05f, 0.27f, 1.05f)) } },
                // The Gas Range's oven window, lamp and vent slots. All are dark while it is idle.
                { GourmetCookingStationConfig.ID, new[] {
                    (Settings.Orange, Running, At(-0.45f, 0.7f)),
                    (Settings.Green, Working, At(0.69f, 1.8f)),
                    (Settings.Yellow, Working, At(1.12f, 0.94f)) } },
                // The Dehydrator's lamp, the small green and orange lamps on its base, which share
                // one dim light, and the glow over the food in its window.
                { FoodDehydratorConfig.ID, new[] {
                    (Settings.Yellow, Running, At(1f, 1.66f)),
                    (Settings.Yellow, Running, new[] { DehydratorBaseLamps }),
                    (Settings.Yellow, new[] { "working_loop" },
                        At(-0.9f, 1.6f, -0.9f, 2.3f)) } },
                // The screen on the Spice Grinder's mill.
                { SpiceGrinderConfig.ID, new[] {
                    (Settings.Teal, Running, At(-0.17f, 2.14f)) } },
                // The Farm Station's two lamps, and the bubbles in its screen.
                { FarmStationConfig.ID, new[] {
                    (Settings.Red, new[] { "off", "on" }, At(0.28f, 0.5f)),
                    (Settings.Green, Running, At(0.28f, 0.8f)),
                    (Settings.Green, new[] { "working_loop" }, At(0.55f, 1.55f)) } },
                // The Botanical Analyzer's two screens, a light for each tile, and its small lamp.
                { GeneticAnalysisStationConfig.ID, new[] {
                    (Settings.Green, new[] { "working_loop" },
                        At(-0.9f, 1.55f, 0f, 1.55f, 0.9f, 1.55f, 2.88f, 0.84f)) } },
                // The Critter Fountain's lamps: one on its base, and one that shows it has milk.
                { MilkFeederConfig.ID, new[] {
                    (Settings.Green, new[] { "on", "empty", "fill", "full", "emptying" },
                        At(-1.09f, 0.31f)),
                    (Settings.Green, new[] { "on", "full", "emptying" }, At(1.35f, 2.25f)) } },
                // The Shearing Station's lamp, and the arcs that play around its shears.
                { ShearingStationConfig.ID, new[] {
                    (Settings.Red, new[] { "working_loop" }, At(1.03f, 0.7f)),
                    (Settings.BlueWhite, new[] { "working_loop" }, At(0.35f, 1.8f)) } },
                // The spotlight of the Aquatic Shearing Station.
                { UnderwaterShearingStationConfig.ID, new[] {
                    (Settings.White, new[] { "working_loop" }, At(-0.7f, 1.6f, -0.7f, 0.6f)) } },
                // The two round lightning signs of the transformers, lit while they hold power.
                { PowerTransformerConfig.ID, new[] {
                    (Settings.Yellow, Working, At(-1.03f, 1.46f, 1.04f, 0.45f)) } },
                { PowerTransformerSmallConfig.ID, new[] {
                    (Settings.Yellow, Working, At(-0.53f, 1.46f, 0.68f, 0.45f)) } },
                // The plasma chambers of the dischargers, which arc while they discharge: the
                // sphere of the Large one and the cylinder of the Compact one.
                { LargeElectrobankDischargerConfig.ID, new[] {
                    (Settings.BlueWhite, Working, At(-0.73f, 1.8f)) } },
                { SmallElectrobankDischargerConfig.ID, new[] {
                    (Settings.BlueWhite, new[] { "working_loop" }, At(-0.39f, 0.78f)) } },
                // The Power Shutoff's dome.
                { LogicPowerRelayConfig.ID, new[] {
                    (Settings.Green, new[] { "on_pre", "on" }, At(0f, 0.66f)) } },
                // The Wood Burner's fire door and lamp.
                { WoodGasGeneratorConfig.ID, new[] {
                    (Settings.Orange, Running, At(-0.53f, 1.08f)),
                    (Settings.Yellow, new[] { "working_loop" }, At(0.4f, 1.53f)) } },
                // The Peat Burner's fire door.
                { PeatGeneratorConfig.ID, new[] {
                    (Settings.Orange, Running, At(-0.85f, 0.45f)) } },
                // The Hydrogen Generator's bulb rides a piston and flashes, so both of the tiles
                // that it travels through are lit, steadily.
                { HydrogenGeneratorConfig.ID, new[] {
                    (Settings.Yellow, new[] { "working_loop" }, At(0.9f, 1.5f, 0.9f, 2.5f)) } },
            };

        // Buildings whose glows are given half the brightness. The Compact Discharger's shares its
        // one tile with the lights of its gauge and lamp.
        private static readonly HashSet<string> Halved = new HashSet<string>
        {
            PowerTransformerConfig.ID,
            PowerTransformerSmallConfig.ID,
            SmallElectrobankDischargerConfig.ID,
        };

        public static void Postfix(BuildingComplete __instance)
        {
            if (!Glows.TryGetValue(__instance.PrefabID().Name, out var glows))
            {
                return;
            }

            var anim = __instance.GetComponent<KBatchedAnimController>();
            foreach (var (colour, litIn, places) in glows)
            {
                Color GlowColour()
                {
                    return litIn.Any(name => anim.currentAnim == name) ? colour : Color.clear;
                }

                foreach (Vector2 place in places)
                {
                    StateLight light = StateLight.Add(__instance.gameObject, GlowColour);
                    light.Pin(place);
                    if (place == DehydratorBaseLamps)
                    {
                        light.Halve(strengthToo: true);
                    }
                    else if (Halved.Contains(__instance.PrefabID().Name))
                    {
                        light.Halve();
                    }
                }
            }
        }

        /// <summary>Places given as pairs of how far across and up each is.</summary>
        private static Vector2[] At(params float[] pairs)
        {
            return Enumerable.Range(0, pairs.Length / 2)
                .Select(i => new Vector2(pairs[2 * i], pairs[2 * i + 1]))
                .ToArray();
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
                { UnderwaterBreathingStationConfig.ID, new Vector2(0.6f, 0.61f) },
                { SmallElectrobankDischargerConfig.ID, new Vector2(-0.25f, 0.1f) },
                { LargeElectrobankDischargerConfig.ID, new Vector2(0.1f, 0.75f) },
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
                    return Settings.Green;
                }

                anim.GetSymbolLocalTransform("red_light_bloom", out bool red);
                return red ? Settings.Red : Color.clear;
            }

            StateLight.Add(__instance.gameObject, LampColour).Pin(place);
        }
    }

    // A tuned up generator carries a gadget with a blue lamp, which is hidden otherwise. The lamp
    // rides the generator's moving parts, so its light is kept where it is while the generator
    // idles. Tended farm plants have no gadget, and nor does the art of the Tidal Turbine.
    [HarmonyPatch(typeof(Tinkerable), "OnSpawn")]
    public static class Tinkerable_OnSpawn_Patch
    {
        public static void Postfix(Tinkerable __instance)
        {
            if (__instance.boostSymbolNames == null)
            {
                return;
            }

            var anim = __instance.GetComponent<KBatchedAnimController>();
            KAnim.Anim rest = anim.GetAnim("on");
            if (rest == null || !GaugeLights.TryGetExtent(anim, "blue_light_bloom",
                anim.GetTransformMatrix(), rest.firstFrameIdx, out Vector2 min, out Vector2 max))
            {
                return;
            }

            var effects = __instance.GetComponent<Klei.AI.Effects>();
            Color Colour()
            {
                return effects.HasEffect(__instance.addedEffect) ? Settings.Cyan : Color.clear;
            }

            Vector2 place = (min + max) / 2f - (Vector2)__instance.transform.GetPosition();
            StateLight.Add(__instance.gameObject, Colour).SetPlaces(place, place);
        }
    }

    #endregion

    #region Geysers and vents

    // An analysed geyser or vent carries a spinner with a green lamp, which becomes a green screen
    // while a Geotuner is tuning it. The art bobs the spinner about as the geyser erupts, so the
    // light is kept where it rests.
    [HarmonyPatch(typeof(Studyable), "OnSpawn")]
    public static class Studyable_OnSpawn_Patch
    {
        public static void Postfix(Studyable __instance)
        {
            var anim = __instance.GetComponent<KBatchedAnimController>();
            KAnim.Anim rest = anim.GetAnim("inactive");
            if (rest == null || !GaugeLights.TryGetExtent(anim, __instance.meterTrackerSymbol,
                anim.GetTransformMatrix(), rest.firstFrameIdx, out Vector2 min, out Vector2 max))
            {
                return;
            }

            Color Colour()
            {
                return __instance.Studied ? Settings.Green : Color.clear;
            }

            // The box with the lamp or screen is at the bottom of the spinner.
            Vector2 origin = __instance.transform.GetPosition();
            var box = new Vector2((min.x + max.x) / 2f - origin.x, min.y + 0.35f - origin.y);
            StateLight.Add(__instance.gameObject, Colour).SetPlaces(box, box);
        }
    }

    #endregion

    #region Suit docks and checkpoint

    // While a suit charges on an Atmo Suit Dock, a gauge runs across its belly, which shows a
    // warning there instead if it cannot charge. The dock's own gauge is lit with the others.
    [HarmonyPatch(typeof(SuitLocker), "OnSpawn")]
    public static class SuitLocker_OnSpawn_Patch
    {
        public static void Postfix(SuitLocker __instance)
        {
            // The Jet and Lead Suit Docks have art of their own.
            if (__instance.PrefabID() != SuitLockerConfig.ID)
            {
                return;
            }

            var anim = __instance.GetComponent<KBatchedAnimController>();
            Color GaugeColour()
            {
                // The charging gauge sweeps from red to yellow over and over, so a light that
                // followed its colours would pulse.
                if (anim.currentAnim == "charging_loop")
                {
                    return Settings.Orange;
                }

                return anim.currentAnim == "not_charging_loop" || anim.currentAnim == "no_o2_loop"
                    ? Settings.Red
                    : Color.clear;
            }

            StateLight.Add(__instance.gameObject, GaugeColour).Pin(new Vector2(0f, 1.52f));
        }
    }

    // Besides its gauges, the Jet Suit Dock has an arrow for each of the two tanks and a lamp on
    // top. The picture of a suit in the middle of the gauges is left dark: more light there, with
    // the game's bloom, washes out the gauges.
    [HarmonyPatch(typeof(JetSuitLocker), "OnSpawn")]
    public static class JetSuitLocker_OnSpawn_Patch
    {
        public static void Postfix(JetSuitLocker __instance)
        {
            var anim = __instance.GetComponent<KBatchedAnimController>();
            GameObject dock = __instance.gameObject;

            // The arrows are red while the docked suit has too little to be used. They are drawn red
            // on an empty dock too, but are left dark then, as the lamp drops down beside them.
            Color ArrowColour(bool enough, Color colour)
            {
                if (__instance.GetStoredOutfit() == null)
                {
                    return Color.clear;
                }

                return enough ? colour : Settings.Red;
            }

            StateLight.Add(dock, () => ArrowColour(
                    __instance.IsFuelTankAboveMinimumLevel(), Settings.Yellow))
                .Halve(strengthToo: true)
                .Follow("petrol_no_bloom");
            StateLight.Add(dock, () => ArrowColour(
                    __instance.IsOxygenTankAboveMinimumLevel(), Settings.Cyan))
                .Halve(strengthToo: true)
                .Follow("oxygen_no_bloom");

            // The lamp is on the line between the dock's two tiles, so it gets a light either side.
            foreach (float aside in new[] { -0.25f, 0.25f })
            {
                StateLight.Add(dock, () => anim.currentAnim != "off", 0f)
                    .Follow("dock_light_bloom", aside);
            }
        }
    }

    // The Jet Suit Checkpoint's arrow is green while there is a suit to take, and red when not.
    [HarmonyPatch(typeof(SuitMarker), "OnSpawn")]
    public static class SuitMarker_OnSpawn_Patch
    {
        public static void Postfix(SuitMarker __instance)
        {
            // The other checkpoints have art of their own.
            if (__instance.PrefabID() != JetSuitMarkerConfig.ID)
            {
                return;
            }

            var anim = __instance.GetComponent<KBatchedAnimController>();
            // The arrow is at the middle of the top four tiles, so each gets a light. They stay put
            // while the arrow sweeps, as moving with it would flicker.
            foreach (float aside in new[] { -0.25f, 0.25f })
            {
                foreach (float above in new[] { -0.25f, 0.25f })
                {
                    StateLight.Add(__instance.gameObject, () => anim.currentAnim != "no_suit", 0f)
                        .Halve()
                        .Pin(new Vector2(-0.07f + aside, 3.13f + above));
                }
            }
        }
    }

    #endregion

    #region Gravitas screens

    // The blue screens of Gravitas objects. They are found by their art, which takes in the copies
    // that the "POIs Now Included" mod lets the player build, as those have none of the originals'
    // components.
    [HarmonyPatch(typeof(KBatchedAnimController), "OnStart")]
    public static class KBatchedAnimController_OnStart_Patch
    {
        // A light's place for each tile that each screen covers, in tiles from the origin of its
        // art, and the animations in which the screen is off.
        private static readonly Dictionary<string, (Vector2[] Places, string[] Dark)> Screens =
            new Dictionary<string, (Vector2[], string[])>
            {
                { "gravitas_display1_kanim", (Block(1.5f), new string[0]) },
                { "gravitas_display2_kanim", (Block(1.5f), new string[0]) },
                { "gravitas_display3_kanim", (Block(0.5f), new string[0]) },
                { "gravitas_display4_kanim", (Column(0f, 1.5f), new string[0]) },
                { "gravitas_display_showroom_kanim", (Column(0f, 1.5f), new string[0]) },
                // The teleporters.
                { "warp_portal_sender_kanim", (Column(-1f, 0.5f), new[] { "off", "recharge" }) },
                { "warp_portal_receiver_kanim", (Column(-1f, 0.5f), new string[0]) },
                { "warp_conduit_sender_kanim", (Column(-1.5f, 0.5f), new[] { "off" }) },
                { "warp_conduit_receiver_kanim", (Column(1.5f, 0.5f), new[] { "off" }) },
                // The Critter Flux-o-Matic, and the Cryo Tank, whose screen is within one tile.
                { "gravitas_critter_manipulator_kanim",
                    (Column(0f, 0.5f), new[] { "working_cooldown" }) },
                { "cryo_chamber_kanim", (new[] { new Vector2(0.5f, 0.8f) }, new string[0]) },
            };

        public static void Postfix(KBatchedAnimController __instance)
        {
            // Meters and the front layers of buildings share their art but occupy no cells. A
            // building that is only planned has the art too.
            if (!__instance.TryGetComponent<OccupyArea>(out _)
                || __instance.TryGetComponent<BuildingPreview>(out _)
                || __instance.TryGetComponent<BuildingUnderConstruction>(out _)
                || __instance.AnimFiles == null
                || __instance.AnimFiles.Length == 0
                || !Screens.TryGetValue(__instance.AnimFiles[0].name, out var screen))
            {
                return;
            }

            Color ScreenColour()
            {
                return screen.Dark.Any(name => __instance.currentAnim == name)
                    ? Color.clear
                    : Settings.ScreenBlue;
            }

            foreach (Vector2 place in screen.Places)
            {
                StateLight light = StateLight.Add(__instance.gameObject, ScreenColour);
                // Four lights together are too bright at full strength.
                if (screen.Places.Length == 4)
                {
                    light.Halve();
                }

                light.Pin(place);
            }
        }

        /// <summary>The places for a screen two tiles each way, on an object two tiles wide.</summary>
        private static Vector2[] Block(float bottom)
        {
            return Column(-0.5f, bottom).Concat(Column(0.5f, bottom)).ToArray();
        }

        /// <summary>The places for a screen two tiles high.</summary>
        private static Vector2[] Column(float across, float bottom)
        {
            return new[] { new Vector2(across, bottom), new Vector2(across, bottom + 1f) };
        }
    }

    #endregion

    #region Printerceptor

    // The Printerceptor's three lamps are red while it is locked, yellow once it is open, and off
    // while it prints. Its antenna glows while it intercepts, and two rods glow once it is ready to
    // print. The lights are steady where the art blinks or pulses. The open portal lights the room.
    [HarmonyPatch(typeof(HijackedHeadquarters.Instance), "StartSM")]
    public static class HijackedHeadquarters_Instance_Patch
    {
        private static readonly string[] Intercepting =
            { "intercept_pre", "intercept_loop", "intercept" };
        private static readonly string[] Locked = { "idle_locked" };
        private static readonly string[] Open = { "unlocking", "idle_unlocked" };
        private static readonly string[] Ready = { "print_ready_pre", "print_ready_loop" };

        public static void Postfix(HijackedHeadquarters.Instance __instance)
        {
            GameObject printer = __instance.gameObject;
            var anim = printer.GetComponent<KBatchedAnimController>();

            bool Showing(string[] names)
            {
                return names.Any(name => anim.currentAnim == name);
            }

            Color LampColour()
            {
                if (Showing(Locked))
                {
                    return Settings.Red;
                }

                return Showing(Open) || Showing(Intercepting) ? Settings.Yellow : Color.clear;
            }

            // Places are in tiles from the origin of the art.
            void Light(Func<Color> colour, float across, float up)
            {
                StateLight.Add(printer, colour).Pin(new Vector2(across, up));
            }

            // The left and right lamps each reach over two tiles, and the top one is within one.
            Light(LampColour, -1.95f, 1.9f);
            Light(LampColour, -1.05f, 1.9f);
            Light(LampColour, -0.07f, 4.07f);
            Light(LampColour, 1.2f, 1.17f);
            Light(LampColour, 1.7f, 1.17f);

            Light(() => Showing(Intercepting) ? Settings.Cyan : Color.clear, 2.35f, 4.65f);
            foreach (float across in new[] { -1.07f, 1.05f })
            {
                Light(() => Showing(Ready) ? Settings.Magenta : Color.clear, across, 4.19f);
            }

            // The portal shows while intercepting (first as a small orb, waiting to be told to),
            // while a print is ready, and during printing until its swirl closes.
            bool PortalOpen()
            {
                return Showing(Intercepting) || anim.currentAnim == "print_ready_loop"
                    || (anim.currentAnim == "printing" && GaugeLights.TryGetExtent(
                        anim, "fxvortexloop_bloom", anim.GetTransformMatrix(),
                        anim.GetCurrentFrameIndex(), out _, out _));
            }

            // A lamp's light, rays and all, whatever brightness is chosen for the indicators.
            StateLight.Add(printer, () => PortalOpen() ? Settings.Magenta : Color.clear)
                .Restyle(light =>
                {
                    light.Lux = 1800;
                    light.Range = 5f;
                    light.IntensityAnimation = 2f;
                    light.drawOverlay = true;
                    light.overlayColour = Settings.Magenta;
                })
                .Pin(new Vector2(0f, 2.05f));
        }
    }

    #endregion
}
