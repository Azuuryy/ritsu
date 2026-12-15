# Demandes Twitch : plan d'implémentation

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:subagent-driven-development. Ici : un agent Haiku par tâche, Claude relit, relance les tests et commite (mémoire `ritsu-orchestrator-haiku-luna`).

**Goal:** un lien de beatmap posté dans le chat Twitch du joueur devient une demande dans Ritsu, à ajouter à la file de lecture.

**Architecture:** une source de chat (`IRitsuChatSource`, IRC anonyme), un analyseur de liens, une liste de demandes sans dépendance au jeu, puis un contrôleur dans `OsuGame` qui les relie aux réglages, aux catalogues, à la bibliothèque et à la file.

**Tech Stack:** C# / .NET, `TcpClient` + `SslStream`, NUnit (`client/osu.Game.Tests`).

**Spec:** `docs/superpowers/specs/2026-12-12-twitch-requests-design.md`

## Global Constraints

- Désactivé par défaut ; aucune connexion réseau tant que l'option est désactivée ou que la chaîne est vide.
- Lecture seule : `irc.chat.twitch.tv:6697` en TLS, pseudo `justinfan` suivi de chiffres. Rien n'est envoyé au chat, aucun jeton, aucune authentification.
- Catalogues : uniquement via `RitsuCatalogueClient` (Torii, hinai).
- Délai par viewer : 30 s. Au plus 50 demandes en attente. Demandes gardées pour la session.
- Le texte venu du chat n'est qu'une donnée : jamais exécuté, jamais utilisé comme chemin ou URL tel quel.
- Fichiers C# en CRLF avec BOM, en-tête `// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.` ; pas de `object.Equals`.
- Ne pas toucher à `ProfilerSettings.cs` ni `RitsuFrameProfilerController.cs` (modifications non commitées).
- Docs utilisateur (CHANGELOG, README, ROADMAP « livré ») après la relecture de Nathan.
- Tests : filtre limité aux classes de la tâche.

## Review Focus

1. Un message avec plusieurs liens ou le même lien répété : une seule demande par beatmap, et un seul délai appliqué au message.
2. Un lien imité (`osu.ppy.sh.exemple.com/b/1`, identifiant trop grand, `b/0`) : ignoré.
3. Couper l'option pendant une résolution en cours : aucune demande n'apparaît après coup.
4. Chaîne saisie comme `#Nom`, `https://twitch.tv/nom` ou avec espaces : normalisée ; une saisie invalide ne connecte rien.
5. Connexion coupée par Twitch : reconnexion avec délai croissant (1, 2, 4… jusqu'à 60 s), sans boucle serrée.

Commande de test (bash, racine du dépôt), `S` étant le dossier temporaire de la session :

```
dotnet build client/osu.Game.Tests --artifacts-path $S/build-claude
dotnet test client/osu.Game.Tests --no-build --artifacts-path $S/build-claude --filter "FullyQualifiedName~RitsuTwitch"
```

---

### Task 1: Règles du projet

**Files:** `AGENTS.md`, `ROADMAP.md` (ne commiter que les lignes ajoutées : `ROADMAP.md` a des modifications non relues).

- [ ] Dans `AGENTS.md`, ajouter à la liste des intégrations autorisées la lecture anonyme, facultative et désactivée par défaut, du chat Twitch de la chaîne saisie par le joueur.
- [ ] Dans `ROADMAP.md`, décrire les demandes Twitch comme une étape **prévue**.
- [ ] Commit `docs: allow opt-in Twitch chat requests`.

### Task 2: Liens et source de chat

**Files:** Create `client/osu.Game/Library/Twitch/RitsuTwitchLinks.cs`, `IRitsuChatSource.cs`, `RitsuTwitchIrcSource.cs` ; Test `client/osu.Game.Tests/NonVisual/RitsuTwitchChatTest.cs`.

**Produces:**

```csharp
internal readonly record struct RitsuTwitchLink(int? BeatmapId, int? SetId);
internal static class RitsuTwitchLinks { public static IReadOnlyList<RitsuTwitchLink> Parse(string message); }

internal readonly record struct RitsuChatMessage(string User, string Text);
internal enum RitsuChatState { Off, Connecting, Connected, Retrying }

internal interface IRitsuChatSource : IDisposable
{
    event Action<RitsuChatMessage>? MessageReceived; // may be raised off the update thread
    IBindable<RitsuChatState> State { get; }
    void Connect(string channel); // a normalised channel name; replaces any current connection
    void Disconnect();
}

internal sealed class RitsuTwitchIrcSource : IRitsuChatSource
{
    public RitsuTwitchIrcSource(Func<CancellationToken, Task<Stream>>? open = null); // open: for tests
    public static string? NormaliseChannel(string input); // null when not a valid Twitch login (4-25 of a-z, 0-9, _)
    internal static bool TryParse(string line, out RitsuChatMessage message);
}
```

- [ ] Tests, puis les voir échouer : `ParsesEveryBeatmapLinkForm` (`https://osu.ppy.sh/b/75`, `/beatmaps/75`, `/beatmapsets/1#osu/75`, `/beatmapsets/1`, `/s/1`), `IgnoresLookalikeHostsAndBadIds`, `RepeatedLinkIsReturnedOnce`, `NormalisesChannelInput`, `ParsesPrivmsg` (`:nom!nom@nom.tmi.twitch.tv PRIVMSG #chaine :texte`), `AnswersPing` (`PING :x` → `PONG :x`), `SendsOnlyNickAndJoin`, `ReconnectsAfterTheStreamCloses`.
- [ ] Implémenter ; les tests passent. Commit `feat(twitch): read chat links`.

### Task 3: Liste des demandes

**Files:** Create `client/osu.Game/Library/Twitch/RitsuTwitchRequests.cs` ; Test `client/osu.Game.Tests/NonVisual/RitsuTwitchRequestsTest.cs`.

**Consumes:** `RitsuTwitchLink`, `RitsuTwitchLinks.Parse`, `RitsuChatMessage`.

**Produces:**

```csharp
// Hash is null while the difficulty is not installed.
internal sealed record RitsuTwitchRequest(string Viewer, int SetId, int BeatmapId, string Title, string? Hash);

internal sealed class RitsuTwitchRequests
{
    public RitsuTwitchRequests(Func<RitsuTwitchLink, CancellationToken, Task<RitsuTwitchRequest?>> resolve,
                               Func<string, bool> isQueued, Func<DateTimeOffset> now);
    public IReadOnlyCollection<string> Blocked { get; set; } // viewer names, case-insensitive
    public IReadOnlyList<RitsuTwitchRequest> Pending { get; }
    public event Action<RitsuTwitchRequest>? Added;
    public event Action? Changed;
    public Task ReceiveAsync(RitsuChatMessage message);
    public void Remove(int beatmapId);
    public void Installed(Func<int, string?> hashOfBeatmap); // fills Hash of requests now in the library
    public void Clear(); // also drops resolutions still running
}
```

- [ ] Tests : `LinkAddsRequestOnce`, `QueuedDifficultyIsIgnored`, `ViewerCooldownIs30Seconds`, `BlockedViewerIsIgnored`, `HoldsAtMost50Requests`, `UnresolvedLinkAddsNothing`, `ClearDropsRunningResolutions`, `InstalledFillsHash`.
- [ ] Implémenter ; les tests passent. Commit `feat(twitch): pending requests`.

### Task 4: Réglages et contrôleur

**Files:** Modify `client/osu.Game/Configuration/OsuConfigManager.cs`, `Overlays/Settings/Sections/GeneralSection.cs`, `Library/OsuGame.RitsuLibrary.cs` (ou un nouveau partiel `Library/Twitch/OsuGame.RitsuTwitch.cs`) ; Create `Overlays/Settings/Sections/General/RitsuTwitchSettings.cs`, `Library/Twitch/RitsuTwitchController.cs` ; Test `client/osu.Game.Tests/NonVisual/RitsuTwitchControllerTest.cs`.

**Consumes:** `IRitsuChatSource`, `RitsuTwitchRequests`, `RitsuCatalogueClient.GetBeatmapSetByBeatmapIdAsync` / `GetBeatmapSetAsync`, `BeatmapModelDownloader.Download`, `OsuGame.AddToRitsuQueue`, `RitsuQueue`.

**Produces:** réglages `RitsuTwitchEnabled` (false), `RitsuTwitchChannel` (""), `RitsuTwitchAutoAdd` (false), `RitsuTwitchBlockedUsers` ("", noms séparés par des virgules) ; `RitsuTwitchController` exposant `Requests`, `State`, `Accept(int beatmapId)`, `Download(int beatmapId)`, `Dismiss(int beatmapId)`.

- [ ] Tests avec une source factice : `NoConnectionWhenDisabled`, `NoConnectionWithoutValidChannel`, `DisablingDisconnectsAndClears`, `AutoAddQueuesInstalledOnly`, `AcceptQueuesAndRemovesRequest`.
- [ ] Sous-section **Twitch requests** dans **Settings › General**, à la suite des catalogues : activer, chaîne, ajout automatique, viewers bloqués, état de la connexion.
- [ ] Résolution : bibliothèque locale par `OnlineID` d'abord, catalogue ensuite ; un lien de set prend la difficulté la plus haute du mode courant.
- [ ] Une notification par demande. Vérifier que les notifications sont retenues pendant une partie ; sinon les différer.
- [ ] Commit `feat(twitch): settings and requests controller`.

### Task 5: Demandes dans la file de lecture

**Files:** Modify `client/osu.Game/Library/RitsuQueuePanel.cs` ; Test à côté des tests existants de la file.

**Consumes:** `RitsuTwitchController`.

- [ ] Tests : `RequestsSectionListsPending`, `AcceptMovesRequestToQueue`, `MissingMapOffersDownload`, `SectionHiddenWhenDisabled`.
- [ ] Section **Demandes Twitch** (libellés anglais dans le jeu : **Twitch requests**, **Add**, **Download**, **Dismiss**), suivant `skills/ritsu-ui`. Elle se met à jour sur `Requests.Changed` et se désabonne à la fermeture.
- [ ] Commit `feat(twitch): requests in the play queue`.

### Fin

- [ ] Capture de la section sur la carte graphique, puis essai de Nathan avec sa chaîne.
- [ ] Documentation après sa relecture.

---

## Deuxième lot

### Task 6: Connexion Twitch (module isolé, nouveaux fichiers seulement)
`RitsuTwitchAuth`, `RitsuTwitchEventSubSource : IRitsuChatSource`, `RitsuTwitchChatSender`. HTTP et WebSocket injectés ; tests sans réseau.

### Task 7: Réglages en jeu, origine dans la file, limites, étoiles, Copy link
Modifie les fichiers existants. Ajoute l'événement de refus avec sa raison, pour les réponses dans le chat.

### Task 8: Brancher la connexion (après 6 et 7)
Bouton Connect/Disconnect, choix de la source, réponses facultatives, `AGENTS.md`, Client ID fourni par Nathan.
Client ID (public, fourni par Nathan le 2026-12-12) : `b2ql8h7e82crw4atx081p4swajzj76`
