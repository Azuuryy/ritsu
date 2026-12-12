// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Textures;
using osu.Game.Screens.Menu;

namespace osu.Game.Tests.Visual.Menus
{
    public partial class TestSceneRitsuMenuLogo : OsuTestScene
    {
        [Resolved]
        private TextureStore textures { get; set; } = null!;

        [Test]
        public void TestTheCircleIsRitsus()
        {
            AddStep("show the logo", () => Child = new OsuLogo { Anchor = Anchor.Centre, Origin = Anchor.Centre });
            AddAssert("the Ritsu circle texture loads", () => textures.Get(@"Ritsu/circle"), () => Is.Not.Null);
            AddAssert("it is drawn as large as the circle it replaces", () => textures.Get(@"Ritsu/circle").DisplayWidth, () => Is.EqualTo(textures.Get(@"Torii/cookie").DisplayWidth));
        }
    }
}
