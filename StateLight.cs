using System;
using TUNING;
using UnityEngine;

namespace OniTrueDarkness
{
    #region StateLight component

    /// <summary>
    /// Lights an indicator in one colour or another, following the state of its object. Nothing is
    /// lit on a building that has no power, whatever colour its art is then.
    /// </summary>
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
        private float followedAbove;
        private Vector2? pinned;
        private Func<Vector3> tracked;
        private bool halved;
        private bool faint;
        private float taken;
        private float takenOff;
        private Action<Light2D> restyle;
        private EnergyConsumer power;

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
        /// Adds a lamp with rays. Its light is very dim, stays in one tile and spreads to those
        /// about it, which get a half and then a quarter as much. Its rays and colour, which give
        /// no light, follow the lamp as the art moves it.
        /// </summary>
        /// <param name="colour">Color.clear leaves it unlit.</param>
        /// <param name="tile">A point in the tile to light, as for Pin.</param>
        /// <param name="sprite">The sprite of the lamp.</param>
        public static void AddRayed(
            GameObject owner, Func<Color> colour, Vector2 tile, string sprite)
        {
            Add(owner, () => colour() == Color.clear ? Color.clear : LightStyle.NoGlow)
                .Restyle(light => Spread(light, LightStyle.VeryDim))
                .Pin(tile);

            StateLight rays = Add(owner, colour).Restyle(light =>
            {
                Spread(light, 0);
                light.drawOverlay = true;
                light.overlayColour = LIGHT2D.LIGHT_OVERLAY;
            });
            rays.Pin(tile);
            rays.Follow(sprite);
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
        /// Keeps the light on a point of something that moves apart from the object's art, such as
        /// a tool.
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
            else if (pinned is Vector2 point)
            {
                // The art is in units of 200 to a tile, with down positive.
                Vector3 drawn = ((Matrix4x4)anim.GetTransformMatrix())
                    .MultiplyPoint(new Vector3(point.x, -point.y) * 200f);
                place = drawn - transform.GetPosition();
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
                restyle?.Invoke(lamp);
                lamp.Offset = place;
                lamp.enabled = true;
                lamp.FullRefresh();
                return;
            }

            lamp.Color = shone;
            // Light2D follows only the cell changes of its own object, not of one it is a child of.
            // Moving the glow is cheap, but a refresh is only needed on reaching another cell.
            lamp.Offset = place;
            if (lamp.cachedCell != Grid.PosToCell(lamp.transform.GetPosition() + (Vector3)place))
            {
                lamp.FullRefresh();
            }
        }

        private static void Spread(Light2D light, int lux)
        {
            light.Lux = lux;
            light.Range = 2f;
            light.FalloffRate = 2f;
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
}
