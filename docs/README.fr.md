<p align="center">
  <img src="../assets/icons/editor-256.png" width="96" alt="Sandcastle Editor">
  <img src="../assets/icons/launcher-256.png" width="96" alt="Lanceur Sandcastle">
</p>

<h1 align="center">Sandcastle</h1>

<p align="center">
  <a href="../README.md">English</a> · <a href="README.de.md">Deutsch</a> · <b>Français</b> ·
  <a href="README.es.md">Español</a> · <a href="README.pt.md">Português</a>
</p>

Sandcastle est une interface conviviale pour **Windows Sandbox** – le Windows vierge et isolé qui s'exécute dans une
fenêtre sur votre PC et oublie tout à sa fermeture. Au lieu d'écrire des fichiers `.wsb` à la main, vous créez des
configurations dans un éditeur guidé où chaque paramètre est expliqué simplement, puis vous les démarrez d'un clic.

Windows Sandbox n'offre rien de tout cela : par défaut, il ouvre un Windows vide, suffisant pour naviguer un peu sur
le Web – tout le reste, comme les dossiers partagés, une commande de démarrage ou des outils préinstallés, oblige à
modifier du XML à la main. Sandcastle est l'interface que Microsoft a laissée de côté, et il fait de Windows Sandbox
un véritable outil de travail : tester des logiciels, ouvrir des fichiers douteux ou disposer d'une boîte à outils
prête à l'emploi.

Sandcastle se compose de deux programmes :

| Programme | Rôle |
|---|---|
| **Sandcastle Editor** | Créer, modifier, dupliquer et supprimer des configurations ; importer et exporter des fichiers `.wsb` ; sauvegarder et restaurer toutes les configurations. |
| **Lanceur Sandcastle** | Affiche vos configurations sous forme de tuiles et les démarre d'un clic ; crée des raccourcis sur le bureau. |

## Fonctionnalités

- **Tous les paramètres de Windows Sandbox** – réseau, dossiers partagés (lecture seule ou écriture), commande de
  démarrage, accélération graphique (vGPU), microphone, webcam, imprimantes, presse-papiers, client protégé et
  mémoire – chacun avec une explication de son effet et de son impact sur la sécurité.
- **Installation automatique de programmes** à chaque démarrage : 7-Zip, Notepad++, VLC, Firefox, Sysinternals et
  des milliers d'autres du catalogue winget. Les fichiers d'installation sont téléchargés une seule fois et installés
  silencieusement – même si le bac à sable n'a pas Internet.
- **Modèles** pour les usages courants : navigation sécurisée, test de logiciels, boîte à outils, isolation maximale.
- **Vérification en direct** qui signale les dossiers manquants, les partages en écriture risqués et d'autres erreurs.
- **Raccourcis sur le bureau** qui démarrent directement une configuration.
- **Sauvegarde et restauration** de toutes les configurations dans un seul fichier `.zip` – par exemple pour les transférer sur un autre PC.
- **Cinq langues** : English, Deutsch, Français, Español, Português – par défaut la langue de Windows.
- Mode clair et sombre, comme Windows.

## Configuration requise

- Windows 10 ou 11 **Professionnel, Entreprise ou Éducation** avec la fonctionnalité *Windows Sandbox* activée
  (menu Démarrer → « Activer ou désactiver des fonctionnalités Windows » → *Windows Sandbox*, puis redémarrer).
- [.NET 11 Desktop Runtime](https://dotnet.microsoft.com/download) – inutile pour les versions autonomes.
- Pour l'installation automatique de programmes : le Gestionnaire de package Windows (*Programme d'installation
  d'application* du Microsoft Store).

## Prise en main

1. Téléchargez et extrayez une archive de version, ou compilez vous-même (voir ci-dessous).
2. Lancez **Sandcastle.Editor.exe**, cliquez sur **Nouvelle configuration** et choisissez un modèle.
3. Ajustez les paramètres, **Enregistrez**, puis démarrez le bac à sable depuis l'éditeur (**Tester**) ou avec
   **Sandcastle.Launcher.exe**.

Gardez les deux programmes dans le même dossier : ils s'y retrouvent mutuellement.

## Dépannage

**« La connexion à l'environnement Windows Sandbox a été perdue » ou le bac à sable reste bloqué au chargement :**
c'est souvent dû au pilote graphique. Réglez *Accélération graphique (vGPU)* sur *Désactivé* dans la configuration.

## Compilation

```powershell
.\build.ps1                                   # compiler (Release)
.\build.ps1 -Package zip                      # dossier prêt à l'emploi + .zip dans artifacts\release
.\build.ps1 -Bump minor -Icons -Clean -Package both -Tag   # version complète
```

Nécessite le SDK .NET 11. Les options du script, la structure du projet, les traductions et les icônes sont décrites
dans la documentation développeur (en anglais) : **[DEVELOPMENT.md](DEVELOPMENT.md)**.

## Licence

[GPL-3.0-or-later](../LICENSE) - Copyright (c) 2026 LostPing. Les versions modifiées qui sont distribuées doivent être publiées sous la même licence, avec leur code source.
