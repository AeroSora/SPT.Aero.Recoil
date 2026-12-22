using System;

namespace Aero.Recoil.Rifle
{
    /// Round weight to recoil strength. Plain maths with no game types, so it can be tested on its own.
    public static class RoundWeightMath
    {
        /// Weight of a 5.56 round in grams. Rounds at or below this weight change nothing.
        public const float ReferenceGrams = 12f;

        /// Rounds heavier than this count as this heavy.
        public const float HeaviestGrams = 60f;

        /// The weight in the middle of the list (the upper middle for an even count). Values that are NaN or
        /// zero or below are ignored. 0 when no value is left.
        public static float TypicalGrams(float[] grams)
        {
            if (grams == null) return 0f;
            float[] kept = new float[grams.Length];
            int count = 0;
            for (int i = 0; i < grams.Length; i++)
            {
                float g = grams[i];
                if (float.IsNaN(g) || g <= 0f) continue;
                kept[count++] = g;
            }
            if (count == 0) return 0f;
            Array.Sort(kept, 0, count);
            return kept[count / 2];
        }

        /// 1 for a round of 12 g or less, an unknown weight, or influence 0. Above that the factor grows with
        /// the square root of the weight ratio, scaled by influence, and stops growing at 60 g.
        public static float Factor(float grams, float influence)
        {
            if (float.IsNaN(grams) || grams <= ReferenceGrams || influence <= 0f) return 1f;
            float ratio = Math.Min(grams, HeaviestGrams) / ReferenceGrams;
            return 1f + influence * ((float)Math.Sqrt(ratio) - 1f);
        }
    }
}
