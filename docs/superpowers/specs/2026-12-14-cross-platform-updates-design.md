# Installateurs et mises à jour sur Windows, Linux et macOS

Spec du 2026-12-14. À valider avant le plan d'implémentation.

## Pourquoi

Aujourd'hui seule une installation Windows faite avec l'installateur sait se mettre à jour, et aucun installateur n'a été publié : Ritsu 0.7.0 ne contient que des archives. Le joueur retélécharge et réinstalle à la main.

## But

- Chaque plateforme a un premier téléchargement clair, puis se met à jour depuis le jeu : Windows x64, Linux x64, macOS Intel et Apple Silicon.
- Tout peut être construit, signé et publié depuis le PC Windows de Nathan. GitHub Actions est un confort, jamais une obligation.

## Hors périmètre

- Android et iOS.
- Certificat de signature Windows et compte développeur Apple (payants). Sans eux : avertissement SmartScreen sous Windows, avertissement Gatekeeper à la première installation sur macOS.
- Canal de préversion, choix de canal et retour à une version antérieure.
- Mise à jour sans redémarrage.
- Mise à jour des installations par archive Windows et Linux.

## Approches envisagées

| Construction | Verdict |
|---|---|
| A. Tout sur GitHub Actions | écartée : la clé privée serait stockée chez GitHub |
| B. GitHub construit, le PC signe et publie | **retenue** comme voie normale |
| C. Tout sur le PC | **retenue** comme repli ; les deux voies lancent le même script |

| Mise à jour | Verdict |
|---|---|
| Velopack partout | écartée : ses paquets macOS exigent un Mac |
| Code maison partout | écartée : réécrit ce que Velopack fait déjà sur Windows et Linux |
| Velopack sur Windows et Linux, script maison sur macOS (modèle de Torii) | **retenue** |

## Ce qui est publié à chaque version

Dans une seule release GitHub `v<version>` :

| Plateforme | Premier téléchargement | Mise à jour |
|---|---|---|
| Windows x64 | `Setup.exe` | paquet et flux Velopack `win-x64`, signature Ritsu |
| Linux x64 | AppImage | paquet et flux Velopack `linux-x64`, signature Ritsu |
| macOS Intel | `Ritsu-<version>-osx-x64.zip` | la même archive, signature Ritsu |
| macOS Apple Silicon | `Ritsu-<version>-osx-arm64.zip` | la même archive, signature Ritsu |

Les archives Windows et Linux actuelles et les fichiers `.sha256` restent publiés.

Il n'y a pas de `.pkg` macOS : il exigerait un Mac. Le joueur décompresse l'archive et glisse `Ritsu.app` dans Applications.

## La signature Ritsu

- Une paire de clés RSA d'au moins 2048 bits, créée une fois. La clé privée reste hors du dépôt, sur le PC de Nathan, avec une copie de secours. La perdre oblige tous les joueurs à réinstaller.
- La clé publique est versionnée dans le dépôt et embarquée dans **toutes** les constructions publiées, archives comprises.
- Chaque paquet de mise à jour a un fichier `Ritsu-<canal>.update.sig`, avec le format déjà utilisé sous Windows : `Ritsu.Desktop`, canal, version, SHA-256.
- Le jeu n'installe rien dont la signature ne correspond pas ; le fichier téléchargé est supprimé.

## Construire, signer, publier

Trois étapes, dans des scripts du dépôt :

1. **Construire** les fichiers des quatre plateformes. Depuis Windows, Linux est empaqueté avec `vpk [linux] pack`. La version de `vpk` suit celle de la bibliothèque Velopack du client.
2. **Signer** sur le PC avec la clé privée.
3. **Publier** un brouillon de release GitHub avec tous les fichiers. Nathan le publie lui-même.

Un workflow GitHub Actions lancé à la main exécute la seule étape 1 et laisse les fichiers en artefacts. L'étape 2 les récupère. Sans Actions, les trois étapes se lancent sur le PC.

Le script Windows actuel exige un certificat (`SignTemplate`) : il devient facultatif.

## Mise à jour dans le jeu

Commun aux trois systèmes, comme aujourd'hui sous Windows :

- Vérification au démarrage puis toutes les 15 minutes, activée par défaut (décision de Nathan, 2026-12-15), et à la demande. Le réglage permet de la couper.
- Aucune vérification ni téléchargement pendant une partie.
- Seules les releases stables et plus récentes du dépôt `Azuuryy/ritsu` sont proposées.
- Notes de version affichées, puis « Redémarrer et installer » ou « Plus tard ».
- Si GitHub est injoignable, un message et le jeu continue.
- Seuls les fichiers de l'application sont écrits. Réglages, données et dossier osu!lazer lié ne sont jamais touchés.

**Windows et Linux :** le gestionnaire Velopack existant est étendu à `linux-x64` (détection de l'installation AppImage, amorçage Velopack au démarrage).

**macOS :** un gestionnaire distinct.

1. Il lit la dernière release, télécharge l'archive de son architecture et sa signature, et vérifie.
2. À « Redémarrer et installer », il lance un script **embarqué dans le jeu**, puis se ferme. Aucun script n'est téléchargé.
3. Le script attend la fermeture, extrait l'archive, met l'ancienne application de côté, place la nouvelle et la relance. En cas d'échec, il remet l'ancienne.
4. Si l'application est dans un emplacement non modifiable (lancée depuis le dossier de téléchargement, par exemple), le jeu demande de la déplacer dans Applications et n'installe rien.

À corriger au passage : l'identifiant de l'application macOS est encore celui de Torii (`com.shikkesora.torii`).

## Essais

- **Automatiques :** comparaison de versions, choix du fichier de la plateforme, rejet d'une signature fausse, refus pendant une partie.
- **Montée de version réelle**, sur chaque plateforme, depuis un flux local ou une release d'essai, avec une clé d'essai et un profil jetable : installation, mise à jour, coupure pendant le téléchargement, paquet altéré, données intactes.
- Windows : sur le PC de Nathan. Linux et macOS : par un testeur.

La mise à jour est **activée sur les quatre plateformes dès la première version** (décision de Nathan) : sans cela, aucun retour n'arriverait des systèmes qu'il n'a pas. Les notes de version disent qu'elle n'a pas été essayée sous Linux et macOS et demandent un retour. Une mise à jour ratée doit laisser l'ancienne version en place, et la page de téléchargement reste le recours.

## Non vérifié à ce jour

- Les archives macOS et Linux n'ont jamais été lancées sur ces systèmes.
- Qu'une application Apple Silicon assemblée sous Windows démarre sans signature Apple.
- Qu'un fichier téléchargé par le jeu échappe à Gatekeeper.
- La construction d'une AppImage depuis Windows (décrite par la documentation Velopack, jamais essayée ici).

Si l'un des deux points Apple Silicon échoue, la mise à jour macOS est revue.

## Transition

Les joueurs de la 0.7.0 réinstallent une fois, avec `Setup.exe`, l'AppImage ou la nouvelle archive macOS. La mise à jour automatique commence à la version suivante.

## Laissé à l'implémentation

Noms des scripts et des classes, emplacement des fichiers temporaires, texte des notifications, partage du code de vérification entre les deux gestionnaires.
