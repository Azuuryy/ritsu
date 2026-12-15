# Installateurs et mises à jour multiplateformes, plan d'implémentation

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Ritsu s'installe et se met à jour depuis le jeu sur Windows, Linux et macOS, et se publie depuis le PC Windows de Nathan.

**Architecture:** La logique sans plateforme (canal, version, signature, lecture d'une release) est dans `osu.Game`, où elle est testable. Dans `osu.Desktop`, une base commune porte le comportement en jeu ; deux gestionnaires en dérivent : Velopack (Windows, Linux) et un script embarqué (macOS). Trois scripts construisent, signent et publient.

**Tech Stack:** .NET 11 (bureau), Velopack 0.0.1298 et `vpk` 0.0.1298, PowerShell 7, bash, Python 3, NUnit.

**Spec:** [docs/superpowers/specs/2026-12-14-cross-platform-updates-design.md](../specs/2026-12-14-cross-platform-updates-design.md)

## Global Constraints

- Branche `feat/cross-platform-updates` depuis `main`, dans le dépôt principal (jamais de jonction du framework dans un worktree). Ne pas commencer tant que le travail non committé de `feat/save-as-new-skin` n'est pas committé.
- Identité : `Ritsu.Desktop` ; dépôt `https://github.com/Azuuryy/ritsu` ; canaux `win-x64`, `linux-x64`, `osx-x64`, `osx-arm64`.
- Données signées, en UTF-8 : `Ritsu.Desktop\n<canal>\n<version>\n<SHA-256 hexadécimal majuscule>\n`, RSA PKCS#1 SHA-256 ; fichier `Ritsu-<canal>.update.sig`.
- Seules les versions stables `major.minor.patch` plus récentes sont proposées.
- Mise à jour activée sur les quatre plateformes. Vérification automatique activée par défaut. Rien pendant une partie.
- Seuls les fichiers de l'application sont écrits : jamais les réglages, les données ni un dossier osu!lazer lié.
- La clé privée n'entre ni dans le dépôt ni dans GitHub. Aucune release n'est publiée par un script : brouillon seulement.
- Nouveaux fichiers C# en CRLF avec l'en-tête `// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.`
- Docs (CHANGELOG, INSTALLATION, GUIDE, ROADMAP, VALIDATION, `artifacts/README.md`) seulement après la revue de Nathan : aucune tâche ici ne les modifie.

## Review Focus

1. Application macOS lancée depuis le dossier de téléchargement (translocation) : rien n'est installé, le jeu demande de la déplacer.
2. Archive tronquée ou coupure en cours de remplacement : l'ancienne application reste en place et démarre.
3. Chemins avec espaces ou apostrophe (`~/Applications/Jeux d'Ana/Ritsu.app`) : la mise à jour fonctionne.
4. Release sans le fichier de la plateforme (repli sans Mac) : « aucune mise à jour », pas d'erreur.
5. GitHub injoignable ou quota anonyme dépassé : un message, le jeu continue.

---

### Task 1: Logique commune de mise à jour

**Files:**
- Create: `client/osu.Game/Updater/RitsuUpdatePackages.cs`
- Test: `client/osu.Game.Tests/NonVisual/RitsuUpdatePackagesTest.cs`

**Interfaces (Produces), dans `osu.Game.Updater` :**

```csharp
public static class RitsuUpdatePackages
{
    public const string APP_ID = "Ritsu.Desktop";
    public const string REPOSITORY = "https://github.com/Azuuryy/ritsu";
    public static string? ChannelFor(RuntimeInfo.Platform platform, Architecture architecture);
    public static bool IsNewer(string candidate, string current);
    public static bool Verify(Stream package, string channel, string version, byte[] signature, string publicKeyPem);
    public static RitsuRelease? ParseLatestRelease(string json, string channel);
}

public record RitsuRelease(string Version, string Notes, string ArchiveUrl, string SignatureUrl);
```

- [ ] **Step 1: Écrire les tests**
  - `ChannelPerPlatform` : Windows x64, Linux x64, macOS x64 et arm64 donnent les quatre canaux ; Windows arm64, Linux arm64, Android donnent `null`.
  - `OnlyNewerStableVersions` : `0.8.0 > 0.7.0`, `0.10.0 > 0.9.1` ; `0.7.0` contre `0.7.0`, `0.6.9`, `0.8.0-beta`, `abc` donnent `false`.
  - `SignatureAcceptsOnlyTheSignedPackage` : clé RSA créée dans le test ; vrai pour les bons octets ; faux si un octet, le canal, la version ou la clé change.
  - `LatestReleaseOfTheChannel` : JSON avec `tag_name` `v0.8.0`, `body`, et les assets `Ritsu-0.8.0-osx-arm64.zip` et `Ritsu-osx-arm64.update.sig` → les deux URL et la version `0.8.0`.
  - `UnusableReleaseIsIgnored` : `draft`, `prerelease`, archive absente (canal `osx-x64`), signature absente, URL hors de `REPOSITORY + "/releases/download/"`, JSON invalide → `null`.
- [ ] **Step 2:** `dotnet test client/osu.Game.Tests/osu.Game.Tests.csproj --filter "FullyQualifiedName~RitsuUpdatePackages" --blame-hang-timeout 3m` ; attendu : échec de compilation.
- [ ] **Step 3: Implémenter.** La vérification reprend `verifyPackage` de `RitsuWindowsUpdateManager`.
- [ ] **Step 4:** même commande ; attendu : tout passe.
- [ ] **Step 5: Commit** `feat(update): platform channels, versions and signatures`

### Task 2: Windows et Linux avec Velopack

**Files:**
- Create: `client/osu.Desktop/Updater/RitsuUpdateManager.cs` (base commune), `client/osu.Desktop/Updater/RitsuVelopackUpdateManager.cs`
- Delete: `client/osu.Desktop/Updater/RitsuWindowsUpdateManager.cs`
- Modify: `client/osu.Desktop/OsuGameDesktop.cs:117`, `client/osu.Desktop/Program.cs:345-355`, `client/osu.Desktop/osu.Desktop.csproj:48`

**Interfaces:**
- Consumes: Task 1.
- Produces:

```csharp
internal abstract partial class RitsuUpdateManager : osu.Game.Updater.UpdateManager
{
    public static bool IsManagedInstallation { get; }
    public static RitsuUpdateManager? Create();          // null : installation non gérée
    protected static string? PublicKey { get; }
    // Télécharge et vérifie ; null si rien de plus récent.
    protected abstract Task<RitsuPendingUpdate?> Download(CancellationToken cancellationToken);
}

internal record RitsuPendingUpdate(string Version, string Notes, Action Apply);
```

- [ ] **Step 1: Base commune.** Y déplacer sans changement de comportement : réglage `RitsuAutomaticUpdates`, reprise toutes les 15 minutes, blocage pendant `Player` et `PlayerLoader`, notification « Ritsu X is ready to install. », dialogue « Restart and install » / « Later », `PerformFromScreen` vers le menu avant `Apply`. La notification d'échec gagne un clic qui ouvre `REPOSITORY + "/releases/latest"`.
- [ ] **Step 2: Gestionnaire Velopack.** Canal par `ChannelFor`. Localisateur `WindowsVelopackLocator` ou `LinuxVelopackLocator`, mêmes arguments `(processPath, pid, null!)`. Signature par `RitsuUpdatePackages.Verify`.
- [ ] **Step 3: Démarrage.** `VelopackApp.Build().SetAutoApplyOnStartup(false).Run()` aussi sous Linux pour une installation gérée ; `OsuGameDesktop` utilise `RitsuUpdateManager.Create() ?? new UpdateManager()` en gardant le test `IsPackageManaged`.
- [ ] **Step 4: Clé publique.** Dans le csproj, `RitsuUpdatePublicKey` vaut par défaut `ritsu-update.pub.pem` à côté du projet s'il existe.
- [ ] **Step 5:** `dotnet build client/osu.Desktop/osu.Desktop.csproj` ; attendu : 0 erreur.
- [ ] **Step 6: Commit** `feat(update): Velopack updates on Windows and Linux`

### Task 3: macOS

**Files:**
- Create: `client/osu.Desktop/Updater/RitsuMacUpdateManager.cs`, `client/osu.Desktop/Updater/ritsu-mac-update.sh` (ressource `Ritsu.MacUpdate.sh`, LF), `tools/test-mac-update.sh`
- Modify: `client/osu.Desktop/osu.Desktop.csproj`, `client/osu.Desktop/Updater/RitsuUpdateManager.cs` (`Create` et `IsManagedInstallation`), `tools/package-artifacts.py` (identifiant), `.gitattributes`

**Interfaces:**
- Consumes: Task 1, `RitsuUpdateManager`.
- Script : `ritsu-mac-update.sh <pid> <archive.zip> <chemin de Ritsu.app>` ; code de sortie 0 si remplacée.

- [ ] **Step 1: Écrire `tools/test-mac-update.sh`** : il fabrique dans un dossier temporaire une fausse application et une archive `Ritsu-9.9.9-osx-x64/Ritsu.app`, puis vérifie : (a) remplacement réussi et aucun dossier de secours restant ; (b) archive tronquée → code non nul, ancienne application intacte ; (c) archive sans `Ritsu.app` → idem ; (d) chemin contenant une espace et une apostrophe → réussite.
- [ ] **Step 2:** `bash tools/test-mac-update.sh` ; attendu : échec, script absent.
- [ ] **Step 3: Écrire le script.** Attendre la fin du `pid` ; extraire avec `ditto -x -k`, sinon `unzip` ; vérifier `Contents/MacOS/ritsu` ; renommer l'ancienne en `.previous` à côté, placer la nouvelle, restaurer si l'une des étapes échoue ; `chmod +x` ; relancer avec `open` s'il existe.
- [ ] **Step 4:** même commande ; attendu : les quatre cas passent.
- [ ] **Step 5: Gestionnaire.** Gérée si le processus est dans `*.app/Contents/MacOS/`. `Download` : `GET https://api.github.com/repos/Azuuryy/ritsu/releases/latest` avec `User-Agent: Ritsu`, `ParseLatestRelease`, `IsNewer`, téléchargement dans le cache de Ritsu, `Verify` ou suppression. Si le chemin contient `/AppTranslocation/` ou si le dossier parent n'est pas modifiable : notification « Move Ritsu to your Applications folder to update it. » et rien n'est téléchargé. `Apply` : copier le script dans un fichier temporaire, le lancer par `/bin/bash` avec `ArgumentList` (jamais une ligne concaténée), quitter.
- [ ] **Step 6: Identifiant.** `CFBundleIdentifier` devient `com.ritsu.desktop` dans `package-artifacts.py`.
- [ ] **Step 7:** build du bureau ; attendu : 0 erreur.
- [ ] **Step 8: Commit** `feat(update): macOS updates from a bundled script`

### Task 4: Construire, signer, publier

**Files:**
- Create: `New-RitsuUpdateKey.ps1`, `Build-Release.ps1`, `Sign-Release.ps1`, `Publish-Release.ps1`
- Delete: `Package-WindowsUpdate.ps1`

**Interfaces (Produces), sorties dans `artifacts/release-<version>/` :**

```powershell
New-RitsuUpdateKey.ps1 -PrivateKeyPath <hors dépôt>      # refuse d'écraser ; écrit client/osu.Desktop/ritsu-update.pub.pem
Build-Release.ps1 [-Version] [-WindowsSignTemplate] [-SkipBootstrap]
Sign-Release.ps1 -PrivateKeyPath <...> [-ReleaseDirectory]
Publish-Release.ps1 [-Version]                            # gh release create --draft
```

- [ ] **Step 1: Clé.** RSA 3072. Refuse un chemin privé situé dans le dépôt.
- [ ] **Step 2: Build.** Échoue sans clé publique. Appelle `Package.ps1` (archives), puis `vpk pack --channel win-x64` (`--signTemplate` seulement si fourni) et `vpk [linux] pack --channel linux-x64 --mainExe ritsu --icon client/assets/ritsu-512.png` à partir des mêmes sorties `.cache/Ritsu-<version>-<rid>`. Vérifie que `vpk` est en 0.0.1298.
- [ ] **Step 3: Signature.** Un `.update.sig` par canal : sur `*-full.nupkg` pour `win-x64` et `linux-x64`, sur le ZIP pour macOS. Vérifie chaque signature avec la clé publique versionnée ; échoue si une plateforme manque.
- [ ] **Step 4: Publication.** Notes tirées de `CHANGELOG.md` (comme `artifacts/README.md`), plus la phrase « Updates have not been tried on Linux or macOS yet: feedback is welcome. » ; `--draft` toujours ; refuse si une signature manque.
- [ ] **Step 5: Essai avec une clé jetable**, puis supprimer la clé publique d'essai :
  `Build-Release.ps1 -SkipBootstrap` puis `Sign-Release.ps1` ; attendu : `Setup.exe`, AppImage, deux ZIP macOS, deux flux `releases.<canal>.json`, quatre `.update.sig`.
- [ ] **Step 6: Commit** `build(release): build, sign and draft every platform`

### Task 5: Construction sur GitHub Actions

**Files:**
- Create: `.github/workflows/release-build.yml`

- [ ] **Step 1:** workflow `workflow_dispatch` seul, `windows-latest`, `permissions: contents: read`, qui installe .NET 11, Python et `vpk` 0.0.1298, lance `Build-Release.ps1` et dépose `artifacts/` en artefact. Aucun secret.
- [ ] **Step 2: Vérification** après fusion, avec l'accord de Nathan : un lancement manuel produit les mêmes fichiers qu'un build local.
- [ ] **Step 3: Commit** `ci(release): build the release files on demand`

### Task 6: Essai de montée de version

**Files:**
- Modify: `client/osu.Desktop/osu.Desktop.csproj`, `RitsuVelopackUpdateManager.cs`, `Build-Release.ps1`, `Publish-Release.ps1`

- [ ] **Step 1:** `Build-Release.ps1 -TrialFeed <dossier>` embarque ce dossier comme flux Velopack (métadonnée d'assembly) ; `Publish-Release.ps1` refuse de publier un build d'essai.
- [ ] **Step 2:** sur ce PC, avec une clé et un profil jetables : installer une 9.0.0 avec `Setup.exe`, mettre à jour vers 9.0.1 ; puis coupure pendant le téléchargement et paquet altéré. Attendu : 9.0.1 démarre ; dans les deux autres cas la 9.0.0 reste intacte, ainsi que les données.
- [ ] **Step 3: Commit** `test(update): trial feed for upgrade rehearsals`

## Ce qui reste à Nathan

1. Lancer `New-RitsuUpdateKey.ps1` une fois et sauvegarder la clé privée ailleurs.
2. Valider la montée de version Windows en jeu.
3. Publier le brouillon, puis demander des retours Linux et macOS.
