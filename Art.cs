using System.Linq;
using UnityEngine;

namespace OniTrueDarkness
{
    #region Reading the art

    // Places "on the art" are in tiles from its origin, with up positive.
    public static class Art
    {
        /// <summary>Places given as pairs of how far across and up each is.</summary>
        public static Vector2[] At(params float[] pairs)
        {
            return Enumerable.Range(0, pairs.Length / 2)
                .Select(i => new Vector2(pairs[2 * i], pairs[2 * i + 1]))
                .ToArray();
        }

        /// <summary>Whether the art draws a symbol in the frame that it is showing.</summary>
        public static bool Draws(this KBatchedAnimController anim, string symbol)
        {
            anim.GetSymbolLocalTransform(symbol, out bool drawn);
            return drawn;
        }

        /// <summary>Where a point on the art is in the world, however the art is turned.</summary>
        public static Vector3 InWorld(this KBatchedAnimController anim, Vector2 art)
        {
            // The art is in units of 200 to a tile, with down positive.
            return ((Matrix4x4)anim.GetTransformMatrix())
                .MultiplyPoint(new Vector3(art.x, -art.y) * 200f);
        }

        /// <summary>
        /// Whether this is the art of an object in the world. Meters and the front layers of
        /// buildings share their art but occupy no cells, and a building that is only planned has
        /// the art too.
        /// </summary>
        public static bool IsPlacedObject(KBatchedAnimController anim)
        {
            return anim.TryGetComponent<OccupyArea>(out _)
                && !anim.TryGetComponent<BuildingPreview>(out _)
                && !anim.TryGetComponent<BuildingUnderConstruction>(out _)
                && anim.AnimFiles != null
                && anim.AnimFiles.Length > 0;
        }

        /// <summary>Where the rays of a lamp go that is drawn across the given tiles.</summary>
        public static Vector2 Middle(Vector2[] tiles)
        {
            return tiles.Aggregate((sum, tile) => sum + tile) / tiles.Length;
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
    }

    #endregion
}
