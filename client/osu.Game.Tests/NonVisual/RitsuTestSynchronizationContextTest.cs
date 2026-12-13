// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Threading;
using NUnit.Framework;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class RitsuTestSynchronizationContextTest
    {
        /// <summary>
        /// A realm opened on a test thread must not be given a scheduler (see <see cref="WithoutSynchronizationContextAttribute"/>).
        /// </summary>
        [Test]
        public void TestTestThreadHasNoSynchronizationContext() => Assert.That(SynchronizationContext.Current, Is.Null);
    }
}
