// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using NUnit.Framework;
using osu.Framework.Bindables;
using osu.Game.Library.Twitch;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class RitsuTwitchChatTest
    {
        [Test]
        public void ParsesEveryBeatmapLinkForm()
        {
            Assert.That(RitsuTwitchLinks.Parse("https://osu.ppy.sh/b/75"), Is.EqualTo(new[] { new RitsuTwitchLink(75, null) }));
            Assert.That(RitsuTwitchLinks.Parse("https://osu.ppy.sh/beatmaps/75"), Is.EqualTo(new[] { new RitsuTwitchLink(75, null) }));
            Assert.That(RitsuTwitchLinks.Parse("https://osu.ppy.sh/beatmapsets/1#osu/75"), Is.EqualTo(new[] { new RitsuTwitchLink(75, 1) }));
            Assert.That(RitsuTwitchLinks.Parse("https://osu.ppy.sh/beatmapsets/1"), Is.EqualTo(new[] { new RitsuTwitchLink(null, 1) }));
            Assert.That(RitsuTwitchLinks.Parse("https://osu.ppy.sh/s/1"), Is.EqualTo(new[] { new RitsuTwitchLink(null, 1) }));
            Assert.That(RitsuTwitchLinks.Parse("osu.ppy.sh/b/75"), Is.EqualTo(new[] { new RitsuTwitchLink(75, null) }));
        }

        [Test]
        public void IgnoresLookalikeHostsAndBadIds()
        {
            Assert.That(RitsuTwitchLinks.Parse("https://osu.ppy.sh.exemple.com/b/1"), Is.Empty);
            Assert.That(RitsuTwitchLinks.Parse("https://evil-osu.ppy.sh/b/1"), Is.Empty);
            Assert.That(RitsuTwitchLinks.Parse("https://osu.ppy.sh/b/0"), Is.Empty);
            Assert.That(RitsuTwitchLinks.Parse("https://osu.ppy.sh/b/-1"), Is.Empty);
            Assert.That(RitsuTwitchLinks.Parse("https://osu.ppy.sh/b/99999999999"), Is.Empty);
            Assert.That(RitsuTwitchLinks.Parse("https://osu.ppy.sh/b/abc"), Is.Empty);
            Assert.That(RitsuTwitchLinks.Parse("ftp://osu.ppy.sh/b/1"), Is.Empty);
            Assert.That(RitsuTwitchLinks.Parse("https://example.com/?x=osu.ppy.sh/b/1"), Is.Empty);
        }

        [Test]
        public void RepeatedLinkIsReturnedOnce()
        {
            Assert.That(RitsuTwitchLinks.Parse("https://osu.ppy.sh/b/75 https://osu.ppy.sh/b/75"), Is.EqualTo(new[] { new RitsuTwitchLink(75, null) }));
        }

        [Test]
        public void NormalisesChannelInput()
        {
            Assert.That(RitsuTwitchIrcSource.NormaliseChannel("#Nomi"), Is.EqualTo("nomi"));
            Assert.That(RitsuTwitchIrcSource.NormaliseChannel("  nom_1  "), Is.EqualTo("nom_1"));
            Assert.That(RitsuTwitchIrcSource.NormaliseChannel("https://twitch.tv/Nomi/videos"), Is.EqualTo("nomi"));
            Assert.That(RitsuTwitchIrcSource.NormaliseChannel("www.twitch.tv/nomi?x=1"), Is.EqualTo("nomi"));
            Assert.That(RitsuTwitchIrcSource.NormaliseChannel("abc"), Is.Null);
            Assert.That(RitsuTwitchIrcSource.NormaliseChannel(new string('a', 26)), Is.Null);
            Assert.That(RitsuTwitchIrcSource.NormaliseChannel("bad name"), Is.Null);
            Assert.That(RitsuTwitchIrcSource.NormaliseChannel("https://evil.com/nomi"), Is.Null);
            Assert.That(RitsuTwitchIrcSource.NormaliseChannel("nomi!"), Is.Null);
            Assert.That(RitsuTwitchIrcSource.NormaliseChannel(string.Empty), Is.Null);
        }

        [Test]
        public void ParsesPrivmsg()
        {
            Assert.That(RitsuTwitchIrcSource.TryParse(":nom!nom@nom.tmi.twitch.tv PRIVMSG #chaine :texte", out var message), Is.True);
            Assert.That(message, Is.EqualTo(new RitsuChatMessage("nom", "texte")));

            Assert.That(RitsuTwitchIrcSource.TryParse(":tmi.twitch.tv 366 justinfan1 #chaine :End", out _), Is.False);
            Assert.That(RitsuTwitchIrcSource.TryParse("PING :x", out _), Is.False);
        }

        [Test]
        public void AnswersPing()
        {
            var stream = new FakeStream();

            using var source = new RitsuTwitchIrcSource(_ => Task.FromResult<Stream>(stream), (_, _) => Task.CompletedTask);
            source.Connect("nomi");

            stream.Feed("PING :tmi.twitch.tv\r\n");

            WaitFor(() => stream.Written.Contains("PONG :tmi.twitch.tv\r\n"));
        }

        [Test]
        public void SendsOnlyNickAndJoin()
        {
            var stream = new FakeStream();

            using var source = new RitsuTwitchIrcSource(_ => Task.FromResult<Stream>(stream), (_, _) => Task.CompletedTask);
            source.Connect("Nomi");

            WaitFor(() => stream.Written.Count >= 2);

            var written = stream.Written;
            Assert.That(written, Has.Count.EqualTo(2));
            Assert.That(written[0], Does.Match(@"^NICK justinfan[0-9]+\r\n$"));
            Assert.That(written[1], Is.EqualTo("JOIN #nomi\r\n"));
        }

        [Test]
        public void ParsesMessagesFromTheStream()
        {
            var stream = new FakeStream();
            var received = new ConcurrentQueue<RitsuChatMessage>();

            using var source = new RitsuTwitchIrcSource(_ => Task.FromResult<Stream>(stream), (_, _) => Task.CompletedTask);
            source.MessageReceived += received.Enqueue;
            source.Connect("nomi");

            stream.Feed(":nom!nom@nom.tmi.twitch.tv PRIVMSG #nom :https://osu.ppy.sh/b/75\r\n");

            WaitFor(() => received.Contains(new RitsuChatMessage("nom", "https://osu.ppy.sh/b/75")));
        }

        [Test]
        public void OverlongLineIsDropped()
        {
            var stream = new FakeStream();
            var received = new ConcurrentQueue<RitsuChatMessage>();

            using var source = new RitsuTwitchIrcSource(_ => Task.FromResult<Stream>(stream), (_, _) => Task.CompletedTask);
            source.MessageReceived += received.Enqueue;
            source.Connect("nomi");

            stream.Feed(":a!a@a PRIVMSG #nom :" + new string('x', 5000) + " https://osu.ppy.sh/b/1\r\n");
            stream.Feed(":b!b@b PRIVMSG #nom :ok\r\n");

            WaitFor(() => received.Contains(new RitsuChatMessage("b", "ok")));
            Assert.That(received.Select(m => m.User), Does.Not.Contain("a"));
        }

        [Test]
        public void ReconnectsAfterTheStreamCloses()
        {
            var first = new FakeStream();
            var second = new FakeStream();
            var delays = new ConcurrentQueue<TimeSpan>();
            int opened = 0;

            async Task<Stream> open(CancellationToken ct)
            {
                int n = Interlocked.Increment(ref opened);

                if (n == 1)
                    return first;
                if (n == 2)
                    return second;

                await Task.Delay(Timeout.Infinite, ct);
                return second;
            }

            using var source = new RitsuTwitchIrcSource(open, (delay, _) =>
            {
                delays.Enqueue(delay);
                return Task.CompletedTask;
            });

            source.Connect("nomi");
            WaitFor(() => first.Written.Count >= 2);

            first.Finish();

            WaitFor(() => second.Written.Count >= 2);

            Assert.That(delays.ToArray(), Is.EqualTo(new[] { TimeSpan.FromSeconds(1) }));
            Assert.That(second.Written[0], Does.Match(@"^NICK justinfan[0-9]+\r\n$"));
        }

        [Test]
        public void BackoffDoublesToSixtySeconds()
        {
            var delays = new ConcurrentQueue<TimeSpan>();

            using var source = new RitsuTwitchIrcSource(
                _ => Task.FromException<Stream>(new InvalidOperationException("offline")),
                (delay, _) =>
                {
                    delays.Enqueue(delay);
                    return Task.CompletedTask;
                });

            source.Connect("nomi");

            WaitFor(() => delays.Count >= 8);

            var expected = new[] { 1, 2, 4, 8, 16, 32, 60, 60 }.Select(s => TimeSpan.FromSeconds(s)).ToArray();
            Assert.That(delays.ToArray().Take(8).ToArray(), Is.EqualTo(expected));
        }

        [Test]
        public void ReconnectsAfterSilence()
        {
            int opened = 0;

            using var source = new RitsuTwitchIrcSource(_ =>
            {
                Interlocked.Increment(ref opened);
                return Task.FromResult<Stream>(new FakeStream());
            }, (_, _) => Task.CompletedTask, TimeSpan.FromMilliseconds(50));

            source.Connect("nomi");

            WaitFor(() => Volatile.Read(ref opened) >= 2);
        }

        [TestCase("https://osu.ppy.sh/b/75/")]
        [TestCase("https://osu.ppy.sh/b/75&m=0")]
        public void ParsesLinkEndings(string link)
        {
            Assert.That(RitsuTwitchLinks.Parse(link), Is.EqualTo(new[] { new RitsuTwitchLink(75, null) }));
        }

        [Test]
        public void DisconnectClosesStream()
        {
            var stream = new FakeStream();

            using var source = new RitsuTwitchIrcSource(_ => Task.FromResult<Stream>(stream), (_, _) => Task.CompletedTask);
            source.Connect("nomi");

            WaitFor(() => stream.Written.Count >= 2);

            source.Disconnect();

            Assert.That(stream.Disposed, Is.True);
            Assert.That(source.State.Value, Is.EqualTo(RitsuChatState.Off));
        }

        [Test]
        public void InvalidChannelOpensNothing()
        {
            int opened = 0;

            using var source = new RitsuTwitchIrcSource(_ =>
            {
                Interlocked.Increment(ref opened);
                return Task.FromResult<Stream>(new FakeStream());
            }, (_, _) => Task.CompletedTask);

            source.Connect("bad name");

            Assert.That(opened, Is.EqualTo(0));
            Assert.That(source.State.Value, Is.EqualTo(RitsuChatState.Off));
        }

        private static void WaitFor(Func<bool> condition)
        {
            var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);

            while (!condition())
            {
                if (DateTime.UtcNow > deadline)
                    Assert.Fail("Condition not met in time.");

                Thread.Sleep(5);
            }
        }

        /// <summary>
        /// An in-memory stream: inbound bytes come from <see cref="Feed"/>, outbound writes are kept as text.
        /// </summary>
        private sealed class FakeStream : Stream
        {
            private readonly Channel<byte[]> inbound = Channel.CreateUnbounded<byte[]>();
            private readonly List<string> written = new List<string>();
            private byte[] leftover = Array.Empty<byte>();

            public bool Disposed { get; private set; }

            public void Feed(string text) => inbound.Writer.TryWrite(Encoding.UTF8.GetBytes(text));

            public void Finish() => inbound.Writer.TryComplete();

            public IReadOnlyList<string> Written
            {
                get
                {
                    lock (written)
                        return written.ToArray();
                }
            }

            public override bool CanRead => true;
            public override bool CanSeek => false;
            public override bool CanWrite => true;
            public override long Length => throw new NotSupportedException();

            public override long Position
            {
                get => throw new NotSupportedException();
                set => throw new NotSupportedException();
            }

            public override void Flush()
            {
            }

            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

            public override void SetLength(long value) => throw new NotSupportedException();

            public override int Read(byte[] buffer, int offset, int count) =>
                ReadAsync(buffer.AsMemory(offset, count)).AsTask().GetAwaiter().GetResult();

            public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            {
                while (leftover.Length == 0)
                {
                    if (!await inbound.Reader.WaitToReadAsync(cancellationToken))
                        return 0;

                    if (inbound.Reader.TryRead(out var chunk))
                        leftover = chunk;
                }

                int n = Math.Min(buffer.Length, leftover.Length);
                leftover.AsMemory(0, n).CopyTo(buffer);
                leftover = leftover[n..];
                return n;
            }

            public override void Write(byte[] buffer, int offset, int count) => Capture(buffer.AsSpan(offset, count));

            public override void Write(ReadOnlySpan<byte> buffer) => Capture(buffer);

            public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
            {
                Capture(buffer.Span);
                return ValueTask.CompletedTask;
            }

            protected override void Dispose(bool disposing)
            {
                base.Dispose(disposing);

                if (disposing)
                {
                    Disposed = true;
                    inbound.Writer.TryComplete();
                }
            }

            private void Capture(ReadOnlySpan<byte> bytes)
            {
                lock (written)
                    written.Add(Encoding.UTF8.GetString(bytes));
            }
        }
    }
}
