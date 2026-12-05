// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using osuTK.Graphics;

namespace osu.Game.Skinning.Retouches
{
    /// <summary>
    /// Ritsu: follows a dynamic <see cref="RitsuColour"/> for one element. An element calls <see cref="TryAdvance"/> each frame and applies
    /// the colour only when it changed at 8-bit precision, so slow changes cost nothing on the frames in between.
    /// </summary>
    public sealed class RitsuColourTracker
    {
        public readonly RitsuColour Colour;

        private readonly IRitsuColourSources? sources;
        private uint? last;

        public RitsuColourTracker(RitsuColour colour, IRitsuColourSources? sources)
        {
            Colour = colour;
            this.sources = sources;
        }

        /// <summary>The colour now; true on the first call and whenever it differs from the last one returned.</summary>
        public bool TryAdvance(out Color4 colour)
        {
            colour = Colour.Current(sources);

            uint packed = pack(colour);

            if (last == packed)
                return false;

            last = packed;
            return true;
        }

        /// <summary>The colour at 8-bit precision, as compared by <see cref="TryAdvance"/>.</summary>
        internal static uint Pack(Color4 colour) => pack(colour);

        private static uint pack(Color4 colour) => (uint)byteOf(colour.R) << 24 | (uint)byteOf(colour.G) << 16 | (uint)byteOf(colour.B) << 8 | byteOf(colour.A);

        private static byte byteOf(float channel) => (byte)System.Math.Clamp(System.Math.Round(channel * 255), 0, 255);
    }
}
