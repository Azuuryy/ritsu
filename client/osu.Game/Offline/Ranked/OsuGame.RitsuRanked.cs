// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using osu.Framework.Allocation;
using osu.Game.IO;
using osu.Game.LocalPriority;
using osu.Game.Offline;
using osu.Game.Offline.Ranked;
using osu.Game.Overlays.RitsuRanked;

namespace osu.Game
{
    public partial class OsuGame
    {
        private RitsuRankedAuth? ritsuRankedAuth;
        private RitsuRankedApi? ritsuRankedApi;
        private RitsuRankedOverlay? ritsuRankedOverlay;

        /// <summary>
        /// Runs <paramref name="action"/> once the Ranked board has loaded, for a top bar that loaded first.
        /// </summary>
        internal void WhenRitsuRankedReady(Action<RitsuRankedOverlay> action)
        {
            if (ritsuRankedAuth != null)
                waitForReady(() => ritsuRankedOverlay, action);
        }

        /// <summary>
        /// Prepares the Ranked sign-in. Nothing is sent to the server unless a session was saved earlier or the player signs in.
        /// </summary>
        private void loadRitsuRanked()
        {
            if (RitsuRankedEndpoint.Origin is not { } origin)
                return;

            // The session is kept in Ritsu's own data, like the library: never in a linked osu!lazer folder.
            var dataStorage = Storage is OsuStorage osuStorage ? Host.GetStorage(osuStorage.DefaultStoragePath) : Storage;
            var auth = ritsuRankedAuth = new RitsuRankedAuth(origin, null, new RitsuRankedSessionStore(dataStorage),
                url => OpenRankedSignIn(new Uri(url)), schedule: action => Schedule(action));

            Dependencies.CacheAs(auth);

            // Reads of the board send the session only while the server has not refused it.
            Dependencies.CacheAs(ritsuRankedApi = new RitsuRankedApi(origin, null, () => RitsuScoreServer.Session));

            var profiles = Dependencies.Get<LocalProfileManager>();
            RitsuRankedState previous = auth.State.Value;

            auth.State.BindValueChanged(state =>
            {
                var session = auth.Session.Value;

                // Scores are sent only with a session the server has not refused.
                RitsuScoreServer.Session = state.NewValue is RitsuRankedState.SignedIn or RitsuRankedState.Unreachable ? session : null;

                // A new sign-in opens the account's Ranked profile; a session restored at startup only makes sure the profile exists.
                if (session != null && state.NewValue == RitsuRankedState.SignedIn)
                    profiles?.OpenRankedProfile(session.OsuId, session.Username, switchTo: previous == RitsuRankedState.Waiting);

                previous = state.NewValue;
            }, true);

            if (auth.Session.Value != null)
                _ = auth.CheckAsync();
        }

        private void disposeRitsuRanked()
        {
            ritsuRankedAuth?.Dispose();
            ritsuRankedApi?.Dispose();
        }
    }
}
