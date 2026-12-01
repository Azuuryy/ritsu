// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Localisation;
using osuTK.Graphics;

namespace osu.Game.Overlays.Volume
{
    public partial class MasterVolumeMeter : MutableVolumeMeter
    {
        public MasterVolumeMeter(LocalisableString name, float circleSize, Color4 meterColour)
            : base(name, circleSize, meterColour, audio => audio)
        {
        }
    }
}
