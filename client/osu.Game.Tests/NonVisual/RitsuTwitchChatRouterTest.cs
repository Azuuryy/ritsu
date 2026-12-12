// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using NUnit.Framework;
using osu.Framework.Bindables;
using osu.Game.Library.Twitch;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class RitsuTwitchChatRouterTest
    {
        private Bindable<bool> signedIn = null!;
        private RecordingChat anonymous = null!;
        private RecordingChat account = null!;
        private RitsuTwitchChatRouter router = null!;
        private List<RitsuChatMessage> received = null!;

        [SetUp]
        public void SetUp()
        {
            signedIn = new Bindable<bool>(false);
            anonymous = new RecordingChat();
            account = new RecordingChat();
            router = new RitsuTwitchChatRouter(anonymous, account, signedIn);
            received = new List<RitsuChatMessage>();
            router.MessageReceived += m => received.Add(m);
        }

        [TearDown]
        public void TearDown() => router.Dispose();

        [Test]
        public void SignedOutConnectsTheTypedChannelAnonymously()
        {
            router.Connect("streamer");

            Assert.That(anonymous.Connected, Is.EqualTo(new[] { "streamer" }));
            Assert.That(account.Connected, Is.Empty);
        }

        [Test]
        public void SignedInUsesTheAccountSourceOnly()
        {
            signedIn.Value = true;

            router.Connect("streamer");

            Assert.That(account.Connected, Is.EqualTo(new[] { "streamer" }));
            Assert.That(anonymous.Connected, Is.Empty);
        }

        [Test]
        public void SigningInStopsTheAnonymousSource()
        {
            router.Connect("streamer");

            signedIn.Value = true;
            router.Connect("streamer");

            Assert.That(anonymous.Disconnects, Is.GreaterThan(0));
            Assert.That(account.Connected, Has.Count.EqualTo(1));
        }

        [Test]
        public void MessagesOfTheInactiveSourceAreDropped()
        {
            router.Connect("streamer");

            account.Raise(new RitsuChatMessage("viewer", "not read"));
            Assert.That(received, Is.Empty);

            anonymous.Raise(new RitsuChatMessage("viewer", "read"));
            Assert.That(received, Is.EqualTo(new[] { new RitsuChatMessage("viewer", "read") }));
        }

        [Test]
        public void StateFollowsTheActiveSource()
        {
            router.Connect("streamer");
            Assert.That(router.State.Value, Is.EqualTo(RitsuChatState.Connected));

            router.Disconnect();
            Assert.That(router.State.Value, Is.EqualTo(RitsuChatState.Off));
        }

        [Test]
        public void DisconnectStopsBothSources()
        {
            signedIn.Value = true;
            router.Connect("streamer");

            router.Disconnect();

            Assert.That(account.Disconnects, Is.GreaterThan(0));
            Assert.That(anonymous.Disconnects, Is.GreaterThan(0));
        }

        private sealed class RecordingChat : IRitsuChatSource
        {
            public readonly List<string> Connected = new List<string>();
            public int Disconnects;

            private readonly Bindable<RitsuChatState> state = new Bindable<RitsuChatState>(RitsuChatState.Off);

            public event Action<RitsuChatMessage>? MessageReceived;

            public IBindable<RitsuChatState> State => state;

            public void Connect(string channel)
            {
                Connected.Add(channel);
                state.Value = RitsuChatState.Connected;
            }

            public void Disconnect()
            {
                Disconnects++;
                state.Value = RitsuChatState.Off;
            }

            public void Raise(RitsuChatMessage message) => MessageReceived?.Invoke(message);

            public void Dispose()
            {
            }
        }
    }
}
