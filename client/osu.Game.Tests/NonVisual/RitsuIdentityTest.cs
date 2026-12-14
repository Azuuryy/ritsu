// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using NUnit.Framework;
using NUnit.Framework.Legacy;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class RitsuIdentityTest
    {
        [Test]
        public void GameNameIsRitsu()
        {
            ClassicAssert.IsTrue(OsuGameBase.GAME_NAME.Contains("Ritsu"), OsuGameBase.GAME_NAME);
            ClassicAssert.IsFalse(OsuGameBase.GAME_NAME.Contains("Torii"), OsuGameBase.GAME_NAME);
        }
    }
}
