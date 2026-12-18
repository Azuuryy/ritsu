# Profilage local Ritsu

Le profileur est disponible sous Windows. Il se pilote depuis **Réglages › Debug › Frame profiler** ou depuis la palette (Ctrl+Maj+P). Les deux entrées commandent la même capture : une seule peut tourner à la fois. Les fichiers restent en local, dans `ritsu/profiles/frame` sous le stockage par défaut du client. Le bouton **Open profiles folder** ouvre ce dossier, et un clic sur la notification de fin l’ouvre aussi. Rien n’est envoyé.

## Capture de 30 secondes

Cliquer **Capture 30 s** ou lancer `/profiler start`, puis reproduire la séquence à observer. La capture se termine au bout de 30 secondes, ou plus tôt via `/profiler stop`. Ouvrir le `report.html` indiqué par la notification. Le fichier `trace.json` du dossier `capture-…` contient les données brutes, version de schéma 1.

## Enregistrement continu

Pour chercher l’origine de chutes de FPS, de latence ou de saccades sur une longue session, cliquer **Start continuous recording** ou lancer `/profiler continuous`. L’enregistrement continue jusqu’à **Stop continuous recording** ou `/profiler stop`. Les réglages affichent le temps écoulé.

- La mémoire reste bornée. Le framework alterne deux tampons de 100 000 frames et 100 000 opérations. Un segment est écrit au moins toutes les 60 secondes, ou plus tôt quand un tampon atteint 75 %. Chaque segment est un fichier `segment-NNNN.json.gz` (schéma 2) qui contient la trace brute, la mémoire et les écrans traversés.
- Chaque segment est associé à l’écran courant. Les changements d’écran sont horodatés, donc chaque pic indique l’écran où il s’est produit.
- `report.html` et `summary.json` sont réécrits après chaque segment. Une session interrompue garde donc un rapport jusqu’au dernier segment écrit. Le rapport final couvre tous les segments : tableau par segment (écrans, frames, dépassements, p99 le plus haut, GC), les 200 pires frames hors budget avec les opérations qui les chevauchent sur le même thread et sur les autres, les plus grosses pauses GC par intervalle de 500 ms, les opérations nommées classées par temps total, la mémoire et les compteurs.
- Garde-fou : l’enregistrement s’arrête seul après 2 heures ou 2 Gio de segments. La notification indique alors quel plafond a été atteint.
- À la fermeture du jeu, le client arrête l’enregistrement et attend au plus 10 secondes l’écriture du dernier segment et du rapport.

## Comparer le menu des mods ouvert et fermé

Démarrer la capture depuis Song Select. Attendre quelques secondes avec le menu fermé, ouvrir le menu des mods, attendre que l’animation se termine, puis le fermer. Dans le rapport, comparer les plages du thread Draw et du thread Update. Les opérations `Mods.Overlay.Open`, `Mods.Overlay.Update` et `Mods.Overlay.Close` permettent de repérer la transition et le travail propre à l’overlay. Le coût du rendu de ses enfants se lit dans les frames Draw et les compteurs du framework. La pause de Ctrl+F11 fige l’affichage de cet overlay. La trace est créée par les commandes du profileur.

## Lire les mesures

- La durée d’une frame suit l’horloge monotone du processus. Le budget dépend du plafond du thread. Les phases du moniteur couvrent le travail, le scheduler, les attentes et le swap selon le thread. L’attente et le pacing peuvent participer au dépassement d’un budget.
- Les index de frame appartiennent à chaque thread. Les frames update et draw qui partagent un identifiant produit se rapportent à la même publication. Les autres threads et workers se comparent par horodatage.
- Les événements d’opération ont un thread et un intervalle. Leurs durées peuvent se chevaucher. Le temps GC provient du compteur de pauses globales. Les allocations de frame sont managées et propres au thread courant. Le tas managé et le working set sont des échantillons du processus. Les courbes de cache suivent les sites instrumentés et leurs points de mesure.
- Une capture saturée indique les événements perdus. Réduire le scénario ou le plafond de frames pour isoler un pic. L’analyse physique de l’entrée à l’affichage nécessite un protocole et un matériel de mesure distincts.

## Référence reproductible

Exécuter `Verify.ps1 -IncludeGameScenarios -FrameBenchmark` depuis la racine, puis répéter avec `-LinkedLibrary` pour le parcours lié. Le premier scénario produit le replay de fixture. Deux processus frais ouvrent la bibliothèque et rejouent ce même fichier, après un chargement et une recherche Song Select avec caches froids, puis des accès à chaud. Comparer `frame-baseline.json` et `frame-instrumented.json`. La référence collecte les durées minimales de frame dans les deux runs. La version instrumentée ajoute les phases, allocations et événements. La différence de p95 estime la surcharge de cette instrumentation, avec le bruit du système.

Conserver la résolution, le renderer, le plafond de FPS et le mode d’exécution entre les runs. Les rapports relèvent la révision de build, le renderer, le plafond update, le CPU déclaré, les p50/p95/p99 et les dépassements par thread. Répéter la paire avant de retenir une différence. Pour isoler un calcul, réutiliser les benchmarks Release `BenchmarkBeatmapParsing`, `BenchmarkCarouselFilter`, `BenchmarkRealmReads` et `BenchmarkDifficultyCalculation` dans `osu.Game.Benchmarks`.

Pour relier une durée à une pile, collecter séparément une trace EventPipe avec [dotnet-trace](https://learn.microsoft.com/en-us/dotnet/core/diagnostics/dotnet-trace). Pour examiner les objets retenus, faire un autre run avec [dotnet-gcdump](https://learn.microsoft.com/en-us/dotnet/core/diagnostics/dotnet-gcdump). L’export intégré ne déclenche pas de collecte du tas.
