using UnityEngine;

namespace Spellships.World
{
    /// <summary>
    /// Shared procedural water surface: a small sum of directional sine waves giving a height
    /// and surface normal at any world XZ and time. The SAME wave set is duplicated in the
    /// <c>Spellships/Water</c> shader (driving its shimmer + crest foam) and sampled by
    /// <see cref="Spellships.Ship.BobOnWater"/> (so a ship's bob rides the same swell the water
    /// shows). Keep the two in sync — the constants in <see cref="Wave"/> below are mirrored in
    /// Water.shader's <c>WaterHeight</c>/<c>WaterNormal</c>.
    ///
    /// The water mesh is a flat plane (too coarse to displace), so these waves drive shading,
    /// foam, and the ship bob rather than real geometry; matching the *timing* is what visually
    /// ties the bob to the moving water.
    /// </summary>
    public static class WaterWaves
    {
        // (dirX, dirZ, wavelength m, amplitude m, speed rad/s). Direction is normalised in use.
        // Large slow swell first, finer faster ripple last. MIRROR THESE IN Water.shader.
        private static readonly float[,] Wave =
        {
            {  1.00f,  0.35f, 19.0f, 0.130f, 0.55f },
            { -0.60f,  1.00f, 12.0f, 0.080f, 0.75f },
            {  0.85f, -0.55f,  7.5f, 0.045f, 0.95f },
            {  0.20f,  1.00f,  4.5f, 0.025f, 1.25f },
        };

        /// <summary>Largest possible |height| (sum of amplitudes) — handy for scaling/clamping.</summary>
        public static float MaxHeight
        {
            get
            {
                float sum = 0f;
                for (int i = 0; i < Wave.GetLength(0); i++) sum += Wave[i, 3];
                return sum;
            }
        }

        /// <summary>Surface height (metres, around 0) at world (x,z) and time t.</summary>
        public static float SampleHeight(float x, float z, float t)
        {
            float h = 0f;
            for (int i = 0; i < Wave.GetLength(0); i++)
            {
                NormalizedWave(i, out float dx, out float dz, out float k, out float amp, out float speed);
                h += amp * Mathf.Sin((dx * x + dz * z) * k + t * speed);
            }
            return h;
        }

        /// <summary>Unit surface normal at world (x,z) and time t (analytic, from the wave slopes).</summary>
        public static Vector3 SampleNormal(float x, float z, float t)
        {
            float dHdx = 0f, dHdz = 0f;
            for (int i = 0; i < Wave.GetLength(0); i++)
            {
                NormalizedWave(i, out float dx, out float dz, out float k, out float amp, out float speed);
                float c = amp * k * Mathf.Cos((dx * x + dz * z) * k + t * speed);
                dHdx += c * dx;
                dHdz += c * dz;
            }
            return new Vector3(-dHdx, 1f, -dHdz).normalized;
        }

        private static void NormalizedWave(int i, out float dx, out float dz, out float k, out float amp, out float speed)
        {
            dx = Wave[i, 0];
            dz = Wave[i, 1];
            float inv = 1f / Mathf.Sqrt(dx * dx + dz * dz);
            dx *= inv;
            dz *= inv;
            k = 2f * Mathf.PI / Wave[i, 2];
            amp = Wave[i, 3];
            speed = Wave[i, 4];
        }
    }
}
