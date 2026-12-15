# Demandes de maps depuis le chat Twitch

Statut : approuvée par Nathan le 2026-12-12.

## Intention

Pendant un live, les viewers postent un lien de beatmap dans le chat Twitch du joueur, et la demande arrive dans Ritsu sans copier le lien à la main.

## Objectifs

- Désactivé par défaut. Le joueur saisit le nom de sa chaîne et active l'option.
- Chaque lien de beatmap crée une demande, avec une notification.
- La demande est acceptée d'un clic, ou automatiquement si le joueur le choisit. Accepter l'ajoute à la file de lecture.
- Une map absente est proposée au téléchargement depuis les catalogues autorisés (Torii ou hinai).

## Hors périmètre (cette version)

- Écrire dans le chat Twitch.
- Toute connexion à un compte Twitch ou osu!.
- Un serveur Ritsu ou un bot hébergé.
- L'envoi de scores et la télémétrie, qui restent désactivés.

## À ne pas faire

- Ouvrir une connexion réseau quand l'option est désactivée.
- Télécharger une map ou modifier la file sans action du joueur, sauf s'il a choisi l'ajout automatique. L'ajout automatique ne télécharge rien.
- Écrire dans un dossier osu!lazer lié autrement que par un téléchargement demandé par le joueur.

## Approches

| Approche | Ce qu'il faut | Choix |
| --- | --- | --- |
| Lecture anonyme du chat IRC (`justinfan`) | Le nom de la chaîne. Non documenté officiellement par Twitch, peut cesser de marcher. | **Cette version** |
| Connexion Twitch (Device Code Flow) et EventSub WebSocket, scope `user:read:chat` | Une application enregistrée sur dev.twitch.tv (Client ID, sans secret), un jeton stocké dans les données de Ritsu, à renouveler ; reconnexion après 30 jours sans usage. Permet aussi de répondre avec `user:write:chat`, sous le nom du streamer. Aucun backend ni domaine. | Étape suivante |
| Bot hébergé comme RonniaBot | Un backend, un domaine et un canal entre le serveur et le client. Utile seulement pour un bot commun ou actif quand Ritsu est fermé. | Avec le futur serveur Ritsu |

La source du chat est derrière une interface (`IRitsuChatSource`) : les deux approches suivantes la remplacent sans toucher au reste.

## Fonctionnement

1. **Source** : connexion TLS à `irc.chat.twitch.tv:6697`, anonyme, sur la seule chaîne saisie ; reconnexion avec délai croissant. Seul le nom de la chaîne est envoyé.
2. **Analyse** : liens `osu.ppy.sh/b/<id>`, `/beatmaps/<id>`, `/beatmapsets/<set>#<mode>/<id>`, `/beatmapsets/<set>` et `/s/<set>`. Le texte du chat n'est jamais exécuté ni affiché comme autre chose que du texte.
3. **Résolution** : d'abord dans la bibliothèque locale (`OnlineID`), sinon par le catalogue (`SetByBeatmapUrl`, `SetUrl`).
4. **Filtres** : une demande déjà en attente ou déjà dans la file est ignorée ; délai par viewer de 1 s ; au plus 3 demandes par viewer, en attente ou encore dans la file (Nathan, 2026-12-12) ; liste de viewers bloqués ; au plus 50 demandes en attente.
5. **Demandes** : gardées pour la session seulement. La file de lecture n'accepte que des difficultés installées, les demandes en attente sont donc une liste à part.

## Mes choix, à corriger si besoin

- Les demandes s'affichent dans la file de lecture (Tab au Song Select), dans une section **Demandes Twitch**.
- Les réglages sont dans **Settings › General**, à la suite des catalogues (il n'y a pas de section « Ritsu »).
- Un lien vers un set propose la difficulté la plus haute du mode courant.
- Une notification par demande ; pendant une partie, elles attendent la fin.
- Pas de filtre par rôle (modérateurs, abonnés) dans cette version.

## Règles du projet

`AGENTS.md` et `ROADMAP.md` ajoutent l'intégration Twitch (facultative, désactivée par défaut) aux intégrations autorisées, comme Nathan l'a décidé le 2026-12-11. La roadmap ne la décrit pas comme livrée avant sa relecture.

## Vérification

Tests avec une source de chat factice : un lien ajoute la map une seule fois ; une map inconnue crée une demande à télécharger ; aucun réseau quand l'option est désactivée ; délai et blocage respectés. La connexion réelle à Twitch se vérifie avec la chaîne de Nathan.

## Deuxième lot : réglages en jeu et connexion Twitch (Nathan, 2026-12-12)

**Réglages dans la file de lecture.** En-tête « Twitch requests » avec l'état de la connexion, l'ouverture ou la fermeture de la file et un bouton de réglages (chaîne, lecture du chat, ajout automatique, limite de la file 10, limite par viewer 3, étoiles minimum et maximum, viewers bloqués). Chaque demande : Add ou Download, Copy link, Dismiss. Les réglages restent aussi dans Settings › General. Pas d'historique.

**Origine dans la file.** Une difficulté venue de Twitch porte, dans la file de lecture, une icône Twitch et le pseudo du viewer.

**Connexion Twitch.** Device Code Flow, application publique (Client ID sans secret), scopes `user:read:chat` et `user:write:chat`. Le chat vient alors d'EventSub WebSocket sur la chaîne du compte connecté. Le jeton est gardé dans les données propres à Ritsu, jamais dans un dossier lié. La déconnexion révoque et efface le jeton. Les réponses dans le chat sont désactivées par défaut et ne contiennent aucun lien. La lecture sans compte reste le mode par défaut.

**Plus tard.** Points de chaîne, quand la chaîne de Nathan sera Affiliée.
