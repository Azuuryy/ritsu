# Profilage local Ritsu

Le profileur est disponible sous Windows et Linux. Il se pilote depuis **Réglages › Debug › Frame profiler** ou depuis la palette (Ctrl+Maj+P). Les deux entrées commandent la même capture : une seule peut tourner à la fois. Les fichiers restent en local, dans `ritsu/profiles/frame` sous le stockage par défaut du client. Le bouton **Open profiles folder** ouvre ce dossier, et un clic sur la notification de fin l’ouvre aussi. Rien n’est envoyé.

## Capture de 30 secondes

Cliquer **Capture 30 s** ou lancer `/profiler start`, puis reproduire la séquence à observer. La capture se termine au bout de 30 secondes, ou plus tôt via `/profiler stop`. Ouvrir le `report.html` indiqué par la notification. Le fichier `trace.json` du dossier `capture-…` contient les données brutes, version de schéma 1.

## Enregistrement continu

Pour chercher l’origine de chutes de FPS, de latence ou de saccades sur une longue session, cliquer **Start continuous recording** ou lancer `/profiler continuous`. L’enregistrement continue jusqu’à **Stop continuous recording** ou `/profiler stop`. Les réglages affichent le temps écoulé.

- La mémoire reste bornée. Le framework alterne deux tampons de 100 000 frames et 100 000 opérations. Un segment est écrit au moins toutes les 60 secondes, ou plus tôt quand un tampon atteint 75 %. Chaque segment est un fichier `segment-NNNN.json.gz` (schéma 2) qui contient la trace brute, la mémoire et les écrans traversés.
- Chaque frame est associée à un libellé : l’écran courant, puis les overlays ouverts (réglages, mods, collections, notifications…) et le précalcul Max PP s’il tourne, par exemple `SoloSongSelect + SettingsOverlay`. Les changements sont horodatés, donc chaque pic indique où il s’est produit.
- La mémoire du processus est échantillonnée environ toutes les 500 ms : tas managé, taille du tas hors fragmentation au dernier GC, working set et mémoire privée. La taille au dernier GC dépend de la génération collectée. Pour évaluer la rétention, comparer des points pris après des GC de génération 2 dans un parcours identique.
- `report.html` et `summary.json` sont réécrits après chaque segment. Une session interrompue garde donc un rapport jusqu’au dernier segment écrit. Le rapport final couvre tous les segments : tableau par segment (écrans, frames, dépassements, p99 le plus haut, GC), les 200 pires frames hors budget avec les opérations qui les chevauchent sur le même thread et sur les autres, les plus grosses pauses GC par intervalle de 500 ms, les opérations nommées classées par temps total, la mémoire et les compteurs.
- `segment-writes.jsonl` horodate cinq étapes par export : récupération du tampon, sérialisation JSON compressée et écriture, fermeture du fichier avec vidage vers le disque sous Windows, calcul du résumé, puis publication des rapports. Les allocations mesurées concernent le thread d’écriture. Les compteurs et pauses GC concernent tout le processus et indiquent un chevauchement temporel. Le script d’analyse rapproche ces étapes des frames Draw et Update en jeu, en excluant l’export final du tableau.
- Garde-fou : l’enregistrement s’arrête seul après 2 heures ou 2 Gio de segments. La notification indique alors quel plafond a été atteint.
- À la fermeture du jeu, le client arrête l’enregistrement et attend au plus 10 secondes l’écriture du dernier segment et du rapport.

## Capture ciblée des saccades de rendu

Lancer `/profiler spikes`, puis terminer avec `/profiler stop`. Le dossier `spikes-…` contient un bilan et les extraits des segments où une frame Draw atteint **8 ms**. Chaque extrait conserve aussi les frames des autres threads et les opérations situées jusqu’à 10 ms avant et après, dans les limites du segment. Le seuil de 8 ms est adapté à une session à FPS élevés. Ces extraits servent à diagnostiquer les pics, tandis que l’enregistrement continu permet de calculer les FPS et percentiles de toute la session.

Pour les frames déclenchées, `DrawPhases` donne les horodatages de l’attente de disponibilité du renderer, de l’attente des données Update, de la finalisation des commandes de dessin et de la présentation. `Present` est inclus dans `Swap`. Le script `Analyze-FrameCapture.py` affiche les plus longues frames de la capture ciblée. Pour une analyse Windows au niveau du système, le fournisseur `Ritsu-FrameProfiler` peut émettre un marqueur `DrawSpike` dans une trace ETW collectée en parallèle, avec les horodatages du début et de la fin de la frame.

Le script indique aussi la plus longue frame Update qui chevauche chaque pic Draw et ses opérations les plus coûteuses. `Gameplay.FrameStability` couvre le traitement du gameplay, y compris les itérations de rattrapage. `Gameplay.ActivateHitObject`, `DrawablePool.Expand`, `Gameplay.SliderRefresh` et `Gameplay.SliderSnaking` détaillent le chargement des objets et le calcul de la géométrie des sliders lorsqu’une opération dure au moins 1 ms. Ces durées peuvent s’imbriquer.

`UpdatePhases` détaille la consommation des entrées, la mise à jour de la scène, les masques, la génération des `DrawNode` et la publication. Les phases sont conservées pour les frames Update d’au moins 2 ms et pour un échantillon périodique. Les allocations indiquées appartiennent au thread Update. Les métadonnées incluent les identifiants des modules client et framework, le renderer résolu, la résolution, le mode écran et les limites des quatre threads au début de la capture. Chaque frame signale aussi une éventuelle perte de focus.

La capture échantillonne une entrée native sur 64 à sa mise en file côté client. Le lot consommé sur Update suit l’identifiant de la publication jusqu’à sa lecture sur Draw et au retour de `Present`. Le lot indique le nombre d’entrées appliquées, filtrées et échantillonnées. Quand plusieurs échantillons arrivent dans la même frame, les délais sont calculés sur le plus récent. Les champs `Delivery` fournissent aussi l’âge de la publication et le compteur de publications sautées. Ces repères utilisent l’horloge interne. Le temps avant la mise en file et le délai jusqu’à l’affichage physique nécessitent une mesure distincte.

## Mesure de référence du jeu

Pour comparer les performances avant et après une modification, enregistrer la même séquence avec **Start continuous recording**, en fenêtre ou plein écran comme d’habitude, sans autre application lourde ouverte :

1. Menu principal immobile, 20 secondes.
2. Song Select : défilement rapide de la liste pendant 20 secondes, puis 10 secondes immobile.
3. Ouvrir et fermer les réglages, le menu des mods, **Manage collections**, le profil local et les notifications (environ 5 secondes chacun).
4. Jouer une map de 1 à 2 minutes, puis rester 10 secondes sur l’écran de résultats.
5. Revenir à Song Select, puis arrêter l’enregistrement.

Le client enregistre et exporte les profils directement. Python sert uniquement à l’analyse manuelle après la capture. Pour résumer l’enregistrement par écran, utiliser `python3` sous Linux ou `python` sous Windows.

```
python3 tools/Analyze-FrameCapture.py <dossier continuous-…>
```

Le script donne, par écran et par thread, les FPS moyens, les « 1 % low » et « 0,1 % low » (FPS sur les 1 % et 0,1 % de frames les plus lentes), les temps de frame p50/p95/p99, les FPS au p95 (1000 / p95), les FPS max (frames les plus rapides à 5 %), la part de frames hors budget et les allocations par frame. Il résume aussi le tas managé, le working set et les pauses GC par écran. Il lit aussi une capture de 30 secondes (`capture-…`), sans découpage par écran.

Le script rapporte la mémoire privée en MiB et le CPU du client en équivalents de cœurs logiques (1,00 correspond à un cœur occupé sur tout l’intervalle). La moyenne CPU est pondérée par la durée et inclut le travail du profileur. Les intervalles qui traversent un changement d’écran sont exclus. Le processus Max PP a sa propre consommation CPU. Les FPS de Draw mesurent la cadence du thread de rendu. La charge GPU et la VRAM nécessitent une mesure séparée.

Pour comparer des sessions complètes, ajouter `--gameplay --json <rapport.json>`. Le script distingue le chargeur, les deux premières secondes de l’écran de jeu et la suite, puis sépare les frames hors focus. Il donne les p95, p99 et p99,9, les dépassements de 8 et 16,7 ms par minute couverte et le maximum par thread. Le JSON contient aussi les allocations, les pauses GC chevauchant chaque thread, les pics de mémoire et la latence interne échantillonnée. Les pauses globales qui chevauchent plusieurs threads se comptent une seule fois dans une analyse du processus.

## Comparer les priorités du précalcul Max PP

Le précalcul Max PP tourne dans un processus séparé. Pendant qu’il tourne, les frames sont marquées avec l’écran et la priorité de ce processus, par exemple `SoloSongSelect + Max PP worker (Low)`. La priorité se règle dans **Réglages › Maintenance › Max PP › Precalculation priority** et s’applique tout de suite au processus en cours.

1. Déplacer la sauvegarde `perfect-pp-cache.db` (jeu fermé) pour relancer le précalcul au prochain démarrage.
2. Lancer **Start continuous recording**, puis naviguer dans Song Select pendant le calcul.
3. Changer la priorité en cours de route : chaque valeur apparaît comme un écran distinct dans le rapport.
4. Comparer, par libellé, les frames hors budget, le p99 et les pires frames, puis la durée totale indiquée dans la notification de fin.

## Comparer le menu des mods ouvert et fermé

Démarrer la capture depuis Song Select. Attendre quelques secondes avec le menu fermé, ouvrir le menu des mods, attendre que l’animation se termine, puis le fermer. Dans le rapport, comparer les plages du thread Draw et du thread Update. Les opérations `Mods.Overlay.Open`, `Mods.Overlay.Update` et `Mods.Overlay.Close` permettent de repérer la transition et le travail propre à l’overlay. Le coût du rendu de ses enfants se lit dans les frames Draw et les compteurs du framework. La pause de Ctrl+F11 fige l’affichage de cet overlay. La trace est créée par les commandes du profileur.

## Lire les mesures

- La durée d’une frame suit l’horloge monotone du processus. Le budget dépend du plafond du thread. Les phases du moniteur couvrent le travail, le scheduler, les attentes et le swap selon le thread. L’attente et le pacing peuvent participer au dépassement d’un budget.
- Les index de frame appartiennent à chaque thread. Les frames update et draw qui partagent un identifiant produit se rapportent à la même publication. Les autres threads et workers se comparent par horodatage.
- Les événements d’opération ont un thread et un intervalle. Leurs durées peuvent se chevaucher. Le temps GC provient du compteur de pauses globales. Les allocations de frame sont managées et propres au thread courant. Le tas managé et le working set sont des échantillons du processus. Les courbes de cache suivent les sites instrumentés et leurs points de mesure.
- Sur Update, les opérations `Scheduler: …` identifient les tâches planifiées qui dépassent 1 ms. Les opérations `LoadComplete: …` identifient les drawables dont la finalisation et les callbacks dépassent ensemble 1 ms. Ces durées suivent l’horloge réelle et peuvent inclure une pause GC ou une opération imbriquée.
- Une capture saturée indique les événements perdus. Réduire le scénario ou le plafond de frames pour isoler un pic. L’analyse physique de l’entrée à l’affichage nécessite un protocole et un matériel de mesure distincts.

## Référence reproductible

Pour l’A/B de cadence sur l’écran 240 Hz, garder Direct3D 11 standard en plein écran avec le même replay et la même synchronisation. `Limit4x` donne 960 FPS et `Limit2x` donne 480 FPS. Les options `-FrameRenderer Direct3D11 -FrameFullscreen -FramePacing Limit4x` ou `Limit2x` configurent la fixture isolée dans `Verify.ps1`. Pour la mesure longue, faire trois paires de dix minutes au premier plan et inverser l’ordre à chaque paire. Relever la cadence effective de Draw dans les métadonnées. Utiliser le mode continu pour les percentiles et les extraits ciblés pour le temps dans `Present`. Écarter les sorties de partie et les abords des passages hors focus lors de l’attribution.

Exécuter `Verify.ps1 -FrameBenchmark -FrameBenchmarkRuns 5` depuis la racine, puis ajouter `-LinkedLibrary` pour le parcours lié. Le premier scénario produit le replay de fixture. Chaque mode ouvre ensuite la bibliothèque dans un processus frais et rejoue le fichier après une recherche Song Select à froid puis des accès à chaud. Laisser la fenêtre du replay au premier plan. L’ordre des modes s’inverse à chaque répétition. Les dossiers `run-01`, etc. contiennent `frame-baseline.json`, `frame-instrumented.json` et `frame-spikes.json`. Les écarts de p95 par phase et thread donnent une estimation de la surcharge des deux modes instrumentés par rapport à la capture légère. `FirstGameplayDrawEndMs` indique la fin de la première frame Draw basée sur une mise à jour commencée après le lancement du gameplay.

Conserver la résolution, le plafond de FPS et le mode d’exécution entre les runs. Pour comparer les renderers sur le même build, exécuter le benchmark avec `-FrameRenderer Direct3D11` puis `-FrameRenderer Deferred_Direct3D11` et vérifier les identifiants des binaires et le renderer résolu. La fixture contrôle le chargement et la lecture du replay. Pour juger la stabilité réelle, répéter trois paires de dix minutes sur un parcours fixe avec une map classique et une map dense, puis comparer les phases en jeu avec le focus. Une capture d’une heure permet ensuite de vérifier une dérive ou une signature rare. Pour isoler un calcul, réutiliser les benchmarks Release `BenchmarkBeatmapParsing`, `BenchmarkCarouselFilter`, `BenchmarkRealmReads` et `BenchmarkDifficultyCalculation` dans `osu.Game.Benchmarks`.

Pour relier une durée à une pile, collecter séparément une trace EventPipe avec [dotnet-trace](https://learn.microsoft.com/en-us/dotnet/core/diagnostics/dotnet-trace). Pour examiner les objets retenus, faire un autre run avec [dotnet-gcdump](https://learn.microsoft.com/en-us/dotnet/core/diagnostics/dotnet-gcdump). L’export intégré ne déclenche pas de collecte du tas.
