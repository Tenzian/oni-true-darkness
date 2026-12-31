using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace OniTrueDarkness
{
    #region StateLight component

    /// <summary>
    /// Lights an indicator in one colour or another, following the state of its object. Nothing is
    /// lit on a building that has no power, whatever colour its art is then.
    /// <para>
    /// A light is soft, as of a screen, window or fire, and lights its own tile, unless it is made
    /// a point lamp.
    /// </para>
    /// </summary>
    public sealed class StateLight : KMonoBehaviour, IRenderEveryTick
    {
        /// <summary>
        /// The falloff rate that marks a point lamp's spreading light. It rounds as 2 does, and no
        /// light of the game's has it.
        /// </summary>
        public const float PointFalloffRate = 2.0625f;

        private Func<bool> isOn;
        private Vector2 onPlace;
        private Vector2 offPlace;
        private Func<Color> onColour;
        private Color offColour;
        private Light2D lamp;
        private KBatchedAnimController anim;
        private string followed;
        private float followedAside;
        private float followedAbove;
        private Vector2? pinned;
        private Func<Vector3> tracked;
        private bool halved;
        private bool faint;
        private float taken;
        private float takenOff;
        private Action<Light2D> restyle;
        private EnergyConsumer power;
        private bool point;
        private Vector2[] tiles;
        private readonly List<Light2D> spread = new List<Light2D>();
        // Where the light of a point lamp with no usual place was first lit, while on and off.
        private Vector2? firstOn;
        private Vector2? firstOff;

        /// <summary>Adds an indicator that is green while on and red while off.</summary>
        /// <param name="height">How far the indicator is above the base of the object.</param>
        public static StateLight Add(GameObject owner, Func<bool> isOn, float height)
        {
            return Add(owner, isOn, height, LightStyle.Green, LightStyle.Red);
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

        /// <summary>
        /// For a bulb or indicator lamp. It has rays of its own colour, and its light is very dim
        /// and spreads to the tiles about it. The rays and colour, which give no light, stay on the
        /// lamp as the art moves it, while the light stays put. A lamp that takes colour away has
        /// no rays.
        /// <para>
        /// The rule for the light: a lamp within a tile gives 450 lux there, 225 in the four tiles
        /// beside it, and 112 on the diagonals and two tiles out. A lamp whose art falls on the
        /// border between two tiles is given both: each then has 450, the tiles beside the pair
        /// 225, and those further out 75. One on a corner is given all four: each then has 450,
        /// the tiles beside them 200, and those further out 50. A halved lamp gives half of each.
        /// </para>
        /// </summary>
        /// <param name="litTiles">
        /// Points in the tiles to light, as for Pin: two for a lamp on a border, or four for one on
        /// a corner. Without any, the light stays at the lamp's usual place, or where it was first
        /// lit.
        /// </param>
        public StateLight Point(params Vector2[] litTiles)
        {
            point = true;
            tiles = litTiles;
            anim = GetComponent<KBatchedAnimController>();
            return this;
        }

        /// <summary>For a light in a cluster, to be given half the brightness.</summary>
        /// <param name="strengthToo">Halves the colour strength as well.</param>
        public StateLight Halve(bool strengthToo = false)
        {
            halved = true;
            faint = strengthToo;
            return this;
        }

        /// <summary>
        /// Takes the other colours from what the light falls on, which adding more of its own cannot
        /// do to white art. The light is as bright as before.
        /// </summary>
        /// <param name="share">
        /// Less than 1 for a gentler colour, or for one of several lights close together, as what
        /// they take adds up.
        /// </param>
        /// <param name="offShare">The share while off, if not the same.</param>
        public StateLight TakeAway(float share = 1f, float? offShare = null)
        {
            taken = share;
            takenOff = offShare ?? share;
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
        /// <param name="above">How far above the middle of the sprite to keep it.</param>
        public void Follow(string symbol, float aside = 0f, float above = 0f)
        {
            anim = GetComponent<KBatchedAnimController>();
            followed = symbol;
            followedAside = aside;
            followedAbove = above;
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

        /// <summary>
        /// Keeps the light on a point that neither Follow nor Pin can give, such as the tip of a
        /// tool or a part of a sprite.
        /// </summary>
        /// <param name="point">Gives the point, in the world.</param>
        public StateLight Track(Func<Vector3> point)
        {
            tracked = point;
            return this;
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            // A gauge's object is a child of its building, whose power it goes by.
            power = GetComponentInParent<EnergyConsumer>();
        }

        // On the game's render tick, which keeps a light in step with an object that moves.
        public void RenderEveryTick(float dt)
        {
            bool on = isOn();
            Color colour = power != null && !power.IsPowered ? Color.clear
                : on ? onColour()
                : offColour;
            Vector2 place = on ? onPlace : offPlace;
            // Some animations do not draw the sprite, which leaves the light at its usual place.
            if (followed != null
                && GaugeLights.TryGetExtent(anim, followed, anim.GetTransformMatrix(),
                    anim.GetCurrentFrameIndex(), out Vector2 min, out Vector2 max))
            {
                place = (min + max) / 2f - (Vector2)transform.GetPosition();
                place.x += followedAside;
                place.y += followedAbove;
            }
            else if (pinned is Vector2 art)
            {
                place = OnArt(art);
            }
            else if (tracked != null)
            {
                place = tracked() - transform.GetPosition();
            }

            if (colour == Color.clear)
            {
                if (lamp != null)
                {
                    lamp.enabled = false;
                }

                spread.ForEach(light => light.enabled = false);
                return;
            }

            if (lamp == null)
            {
                lamp = GaugeLights.CreateLight(transform);
            }

            float share = on ? taken : takenOff;
            Color shone = share > 0f ? Against(colour, Amount(colour) * share) : colour;
            if (!lamp.enabled)
            {
                GaugeLights.Configure(lamp, shone, halved, faint);
                if (point)
                {
                    AsGlow(lamp, rays: share <= 0f);
                }

                restyle?.Invoke(lamp);
            }

            lamp.Color = shone;
            Shine(lamp, place);
            if (point)
            {
                // The game's rays are grey unless told otherwise.
                lamp.overlayColour = colour;
                LightTiles(on, place);
            }
        }

        /// <summary>
        /// Makes a light the rays and colour of a point lamp, which give no light. A colour that
        /// takes away is kept close to the lamp, and has no rays.
        /// </summary>
        public static void AsGlow(Light2D light, bool rays)
        {
            light.Lux = 0;
            if (rays)
            {
                light.Range = 2f;
                light.FalloffRate = 2f;
                light.drawOverlay = true;
            }
        }

        /// <summary>Lights the tiles about a point lamp, drawing nothing.</summary>
        public static void AsSpread(Light2D light, int lux)
        {
            GaugeLights.Configure(light, LightStyle.NoGlow);
            light.Lux = lux;
            light.Range = 2f;
            light.FalloffRate = PointFalloffRate;
        }

        /// <summary>Shines a light at a place, which is from the light's own object.</summary>
        public static void Shine(Light2D light, Vector2 place)
        {
            // Moving the glow is cheap, but a refresh is only needed on reaching another cell.
            // Light2D follows only the cell changes of its own object, not of one it is a child of.
            light.Offset = place;
            if (light.enabled
                && light.cachedCell == Grid.PosToCell(light.transform.GetPosition() + (Vector3)place))
            {
                return;
            }

            light.enabled = true;
            light.FullRefresh();
        }

        // The light of a point lamp, which stays put while its rays follow the art.
        private void LightTiles(bool on, Vector2 place)
        {
            int count = Math.Max(1, tiles.Length);
            // A tile gets half as much again from a lit tile beside it, and a quarter from one
            // across a corner, so each of two or four tiles is given less to come to the same.
            int lux = count == 4 ? LightStyle.VeryDim * 4 / 9
                : count == 2 ? LightStyle.VeryDim * 2 / 3
                : LightStyle.VeryDim;
            while (spread.Count < count)
            {
                spread.Add(GaugeLights.CreateLight(transform));
            }

            for (int i = 0; i < count; i++)
            {
                if (!spread[i].enabled)
                {
                    AsSpread(spread[i], halved ? lux / 2 : lux);
                }

                Shine(spread[i], tiles.Length > 0 ? OnArt(tiles[i]) : Resting(on, place));
            }
        }

        // Where a point of the object's art is, from the object.
        private Vector2 OnArt(Vector2 art)
        {
            // The art is in units of 200 to a tile, with down positive.
            Vector3 drawn = ((Matrix4x4)anim.GetTransformMatrix())
                .MultiplyPoint(new Vector3(art.x, -art.y) * 200f);
            return drawn - transform.GetPosition();
        }

        // The usual place of a lamp, or for one that only follows its art, where it was first lit.
        private Vector2 Resting(bool on, Vector2 place)
        {
            Vector2 usual = on ? onPlace : offPlace;
            if (usual != Vector2.zero)
            {
                return usual;
            }

            if (on)
            {
                return firstOn ?? (firstOn = place).Value;
            }

            return firstOff ?? (firstOff = place).Value;
        }

        // Red and blue count for so little towards brightness that taking much away adds enough of
        // them to flood the black lines about the lamp.
        private static float Amount(Color colour)
        {
            return colour == LightStyle.Red || colour == LightStyle.DimRed || colour == LightStyle.Blue
                ? 1.5f
                : 2.5f;
        }

        // The game adds its lights together, so a colour below zero takes that colour away. The
        // light's own colour is raised to keep the brightness, which is all the art is shaded by.
        private static Color Against(Color colour, float taken)
        {
            float white = Mathf.Min(colour.r, colour.g, colour.b);
            Color own = colour - new Color(white, white, white, 0f);
            float scale = (colour.grayscale + taken) / own.grayscale;
            return new Color(
                own.r * scale - taken, own.g * scale - taken, own.b * scale - taken, colour.a);
        }
    }

    #endregion

    #region The game's light about a point lamp

    // The game divides a light's lux by round(falloffRate * max(distance, 1)), which gives a light's
    // own tile no more than the tiles beside it. A point lamp's own tile is given its full lux.
    [HarmonyPatch(typeof(LightGridManager.LightGridEmitter), "ComputeFalloff")]
    public static class LightGridEmitter_ComputeFalloff_Patch
    {
        public static void Postfix(
            int cell, LightGridManager.LightGridEmitter.State ___state, ref int __result)
        {
            if (cell == ___state.origin && ___state.falloffRate == StateLight.PointFalloffRate)
            {
                __result = 1;
            }
        }
    }

    // The game lights a tile only if the one before it, towards the light, is not solid. From a
    // solid tile, such as a closed door's, that misses the four tiles touching the light but not
    // those beyond them. A point lamp's light is given the four.
    [HarmonyPatch(typeof(LightGridManager.LightGridEmitter), "UpdateLitCells")]
    public static class LightGridEmitter_UpdateLitCells_Patch
    {
        public static void Postfix(
            LightGridManager.LightGridEmitter.State ___state, List<int> ___litCells)
        {
            int origin = ___state.origin;
            if (___state.falloffRate != StateLight.PointFalloffRate
                || !Grid.IsValidCell(origin) || !Grid.Solid[origin])
            {
                return;
            }

            foreach (int cell in new[] {
                Grid.CellAbove(origin), Grid.CellBelow(origin),
                Grid.CellLeft(origin), Grid.CellRight(origin) })
            {
                if (Grid.IsValidCell(cell) && !___litCells.Contains(cell))
                {
                    ___litCells.Add(cell);
                }
            }
        }
    }

    #endregion
}
