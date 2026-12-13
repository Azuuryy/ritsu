// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Threading;
using NUnit.Framework;
using NUnit.Framework.Interfaces;

[assembly: osu.Game.Tests.WithoutSynchronizationContext]

namespace osu.Game.Tests
{
    /// <summary>
    /// Runs every test without NUnit's synchronization context.
    /// </summary>
    /// <remarks>
    /// Tests open realms on their own thread, directly or through <c>RealmAccess.Run</c> and <c>Write</c>. With a context present,
    /// realm posts change notifications to it. NUnit's runs them on the thread pool, where one can arrive after its realm was closed.
    /// The test host then dies with an access violation and the remaining tests never run.
    /// </remarks>
    [AttributeUsage(AttributeTargets.Assembly)]
    public class WithoutSynchronizationContextAttribute : Attribute, ITestAction
    {
        public ActionTargets Targets => ActionTargets.Test;

        public void BeforeTest(ITest test) => SynchronizationContext.SetSynchronizationContext(null);

        public void AfterTest(ITest test)
        {
        }
    }
}
