// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Threading;
using System.Threading.Tasks;
using osu.Framework.Bindables;
using osu.Framework.Logging;

namespace osu.Game.Library.Twitch
{
    /// <summary>
    /// Where the Twitch sign-in stands. Settings and the play queue show the same state.
    /// </summary>
    internal enum RitsuTwitchAccountStatus
    {
        SignedOut,
        Starting,
        Waiting,
        SignedIn
    }

    /// <summary>
    /// The sign-in state. <see cref="Code"/> is set while the player has to enter it on Twitch. <see cref="Message"/> is a short
    /// text for the player and never contains a token.
    /// </summary>
    internal sealed record RitsuTwitchAccountState(RitsuTwitchAccountStatus Status, string? Login = null, RitsuTwitchDeviceCode? Code = null, string? Message = null);

    /// <summary>
    /// The player's Twitch account: signs in and out, and checks the sign-in with Twitch at startup and hourly, but only while chat is read.
    /// At most one sign-in attempt runs at a time, whichever place started it. Results arrive off the update thread and are moved onto it.
    /// </summary>
    internal sealed class RitsuTwitchAccount : IDisposable
    {
        /// <summary>
        /// How often the sign-in is checked with Twitch while it is in use.
        /// </summary>
        internal static readonly TimeSpan VALIDATION_INTERVAL = TimeSpan.FromHours(1);

        private const string session_expired = "Your Twitch sign-in expired. Connect again.";

        private readonly RitsuTwitchAuth auth;
        private readonly Bindable<bool> readChat;
        private readonly Action<Action> schedule;
        private readonly Func<TimeSpan, CancellationToken, Task> delay;
        private readonly Bindable<RitsuTwitchAccountState> state = new Bindable<RitsuTwitchAccountState>(new RitsuTwitchAccountState(RitsuTwitchAccountStatus.SignedOut));
        private readonly Bindable<bool> signedIn = new Bindable<bool>();
        private readonly object sync = new object();

        private CancellationTokenSource? attempt;
        private CancellationTokenSource? validation;
        private volatile bool disposed;

        /// <param name="auth">The sign-in. The account owns it and disposes it.</param>
        /// <param name="readChat">Whether chat is read. The sign-in is checked with Twitch only while this is on.</param>
        /// <param name="schedule">Runs an action on the update thread.</param>
        /// <param name="delay">Waits between checks. Defaults to <see cref="VALIDATION_INTERVAL"/>; tests pass a gate.</param>
        public RitsuTwitchAccount(RitsuTwitchAuth auth, Bindable<bool> readChat, Action<Action> schedule, Func<TimeSpan, CancellationToken, Task>? delay = null)
        {
            this.auth = auth ?? throw new ArgumentNullException(nameof(auth));
            this.readChat = readChat ?? throw new ArgumentNullException(nameof(readChat));
            this.schedule = schedule ?? throw new ArgumentNullException(nameof(schedule));
            this.delay = delay ?? ((duration, ct) => Task.Delay(duration, ct));

            string? login = auth.Login;

            if (login != null)
            {
                signedIn.Value = true;
                state.Value = new RitsuTwitchAccountState(RitsuTwitchAccountStatus.SignedIn, Login: login);
            }

            auth.SessionEnded += onSessionEnded;
            readChat.ValueChanged += onReadChat;

            applyValidation();
        }

        /// <summary>
        /// The sign-in state. Changes are made on the update thread by the account only; consumers bind to it and must not set it.
        /// </summary>
        public Bindable<RitsuTwitchAccountState> State => state;

        /// <summary>
        /// Whether the player is signed in. Changes are made on the update thread by the account only; consumers bind to it and must not set it.
        /// </summary>
        public Bindable<bool> SignedIn => signedIn;

        /// <summary>
        /// Starts a sign-in. Does nothing when an attempt is already running or when signed in. The code to enter is in <see cref="State"/>.
        /// </summary>
        public void Connect()
        {
            if (disposed)
                return;

            if (!auth.IsAvailable)
            {
                state.Value = new RitsuTwitchAccountState(RitsuTwitchAccountStatus.SignedOut, Message: "Twitch sign-in is not available in this build.");
                return;
            }

            var cts = new CancellationTokenSource();

            lock (sync)
            {
                if (attempt != null || signedIn.Value)
                    return;

                attempt = cts;
            }

            state.Value = new RitsuTwitchAccountState(RitsuTwitchAccountStatus.Starting);

            _ = Task.Run(() => signInAsync(cts));
        }

        /// <summary>
        /// Stops a running sign-in. The state returns to signed out.
        /// </summary>
        public void CancelSignIn()
        {
            lock (sync)
                attempt?.Cancel();
        }

        /// <summary>
        /// Stops a running sign-in, revokes the sign-in at Twitch and removes it from this device. Chat reconnects without it.
        /// </summary>
        public void Disconnect()
        {
            if (disposed)
                return;

            CancelSignIn();

            _ = Task.Run(async () =>
            {
                try
                {
                    await auth.SignOutAsync().ConfigureAwait(false);
                }
                catch (Exception)
                {
                    Logger.Log("Could not remove the Twitch sign-in from this device.", LoggingTarget.Network);
                }

                post(() => endSession(null));
            });
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;

            readChat.ValueChanged -= onReadChat;
            auth.SessionEnded -= onSessionEnded;

            lock (sync)
            {
                attempt?.Cancel();
                attempt = null;

                validation?.Cancel();
                validation = null;
            }

            auth.Dispose();
        }

        private async Task signInAsync(CancellationTokenSource cts)
        {
            CancellationToken ct = cts.Token;

            try
            {
                RitsuTwitchDeviceCode code = await auth.StartAsync(ct).ConfigureAwait(false);

                post(() => state.Value = new RitsuTwitchAccountState(RitsuTwitchAccountStatus.Waiting, Code: code));

                RitsuTwitchSignInResult result = await auth.WaitAsync(code, ct).ConfigureAwait(false);

                switch (result)
                {
                    case RitsuTwitchSignInResult.Authorised:
                        string login = auth.Login ?? string.Empty;
                        post(() => authorised(login));
                        break;

                    case RitsuTwitchSignInResult.Denied:
                        fail("Sign-in was refused on Twitch.");
                        break;

                    case RitsuTwitchSignInResult.Expired:
                        fail("The code expired. Connect again.");
                        break;

                    case RitsuTwitchSignInResult.Cancelled:
                        post(() => state.Value = new RitsuTwitchAccountState(RitsuTwitchAccountStatus.SignedOut));
                        break;

                    default:
                        fail("Sign-in failed. Try again.");
                        break;
                }
            }
            catch (RitsuTwitchAuthException e)
            {
                fail(e.Message);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                post(() => state.Value = new RitsuTwitchAccountState(RitsuTwitchAccountStatus.SignedOut));
            }
            catch (Exception)
            {
                fail("Sign-in failed. Try again.");
            }
            finally
            {
                lock (sync)
                {
                    if (attempt == cts)
                        attempt = null;
                }
            }
        }

        private void fail(string message) => post(() => state.Value = new RitsuTwitchAccountState(RitsuTwitchAccountStatus.SignedOut, Message: message));

        // Update thread.
        private void authorised(string login)
        {
            signedIn.Value = true;
            state.Value = new RitsuTwitchAccountState(RitsuTwitchAccountStatus.SignedIn, Login: login);
            applyValidation();
        }

        // Update thread. Chat reconnects without the session through the controller, which observes SignedIn.
        private void endSession(string? message)
        {
            signedIn.Value = false;
            state.Value = new RitsuTwitchAccountState(RitsuTwitchAccountStatus.SignedOut, Message: message);
            applyValidation();
        }

        // Update thread. Starts the hourly check while chat is read and the player is signed in; stops it otherwise.
        private void applyValidation()
        {
            bool wanted = !disposed && readChat.Value && signedIn.Value;

            lock (sync)
            {
                if (wanted && validation == null)
                {
                    var cts = validation = new CancellationTokenSource();
                    _ = Task.Run(() => validateLoopAsync(cts));
                }
                else if (!wanted && validation != null)
                {
                    validation.Cancel();
                    validation = null;
                }
            }
        }

        private async Task validateLoopAsync(CancellationTokenSource cts)
        {
            CancellationToken ct = cts.Token;

            try
            {
                while (true)
                {
                    await checkAsync(ct).ConfigureAwait(false);
                    await delay(VALIDATION_INTERVAL, ct).ConfigureAwait(false);
                }
            }
            catch (Exception)
            {
                // Stopped: chat is no longer read, or the account was disposed. The next start checks again.
            }
        }

        private async Task checkAsync(CancellationToken ct)
        {
            try
            {
                bool valid = await auth.ValidateAsync(ct).ConfigureAwait(false);

                if (!valid)
                    post(() =>
                    {
                        if (signedIn.Value)
                            endSession(session_expired);
                    });
            }
            catch (RitsuTwitchAuthException)
            {
                // Twitch could not be reached: the session is kept and checked again later.
            }
        }

        private void onSessionEnded() => post(() =>
        {
            if (signedIn.Value)
                endSession(session_expired);
        });

        private void onReadChat(ValueChangedEvent<bool> _) => applyValidation();

        private void post(Action action) => schedule(() =>
        {
            if (!disposed)
                action();
        });
    }
}
