// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using ManagedBass.Wasapi;
using NUnit.Framework;
using NUnit.Framework.Interfaces;

[assembly: osu.Game.Tests.WithoutAudioDeviceNotifications]

namespace osu.Game.Tests
{
    /// <summary>
    /// Unregisters the WASAPI device notification after every test and fixture.
    /// </summary>
    /// <remarks>
    /// The notification is process-wide while its callback belongs to one host's audio thread. Once a test host has been disposed and
    /// collected, the next device change on the machine calls a collected delegate, which kills the test host.
    /// The game has a single host for its whole life and is not concerned.
    /// </remarks>
    [AttributeUsage(AttributeTargets.Assembly)]
    public class WithoutAudioDeviceNotificationsAttribute : Attribute, ITestAction
    {
        public ActionTargets Targets => ActionTargets.Test | ActionTargets.Suite;

        public void BeforeTest(ITest test)
        {
        }

        public void AfterTest(ITest test)
        {
            if (OperatingSystem.IsWindows())
                BassWasapi.SetNotify(null);
        }
    }
}
