# Labyrinthe VR — le labyrinthe à clés

Projet de cours INFO4900 — Réalité virtuelle et technologies immersives (UMoncton, automne 2026).
Application VR Unity pour **Meta Quest 3**.

## Membres et rôles

| Membre | Rôle principal | Compte GitHub |
|---|---|---|
| Henock SEGOUN | Gestion de projet et intégration | hsegoun |
| _à compléter_ | Interactions VR | |
| Jean Regis Kabeya | Locomotion, ergonomie et interface | regis685 |
| Mohamed Souley.K | Environnement et systèmes | promomo722 |
| _à compléter_ | Tests, build et performance | |

## Objectif et scénario d'utilisation

Le joueur est enfermé dans un labyrinthe. Il ouvre chaque porte avec un objet ou un mécanisme trouvé ailleurs,
et s'oriente à l'oreille grâce à l'audio spatial (occlusion par les murs, propagation dans les couloirs).
Il gagne en atteignant la sortie.

Extension prévue si le temps le permet : un Gardien aveugle qui chasse au son.

## Fonctionnalités

| # | Critère | Réalisation |
|---|---|---|
| 1 | Environnement immersif | Labyrinthe à l'échelle humaine |
| 2 | Locomotion | Téléportation, déplacement continu avec vignette, rotation par crans |
| 3 | Interactions (5) | Clé dans une serrure, levier, pierre sur plaque de pression, cylindre à symboles, saisie à distance (rayon) |
| 4 | Retour utilisateur | Son, vibration, lumière, animation |
| 5 | Interface immersive | Montre au poignet, panneaux dans le monde |
| 6 | Gestion des états | Menu, en jeu, pause, victoire, recommencer |
| 7 | Fonctionnalité avancée | Audio spatial avec occlusion et propagation |
| 8 | Stabilité Quest 3 | Build testé chaque semaine |
| 9 | Performance | Objectif 72 Hz |

## Version de Unity et packages XR

- Unity : **6000.6.7f1** (Universal Render Pipeline 17.6.0)
- OpenXR 1.18.0, Meta OpenXR 2.6.1, XR Interaction Toolkit 3.6.1, XR Hands 1.9.0, XR Management 4.7.0
- Meta XR Audio SDK : _à ajouter (audio spatial avancé)_

## Ouvrir et construire le projet

1. Installer Git LFS puis cloner : `git lfs install` puis `git clone <url>`.
2. Ouvrir le dossier avec Unity Hub (Add → Add project from disk), dans la version indiquée ci-dessus.
3. Build : File → Build Settings → Android → Build. _Étapes détaillées à compléter._

L'APK final est publié dans les **Releases** GitHub.

## Organisation du dépôt

```
Assets/_Project/
├── Audio/
├── Materials/
├── Prefabs/      (Environment, Gameplay, Player, UI)
├── Scenes/       (MainScene.unity, Sandboxes/)
└── Scripts/      (AI, Core, Interactions, Locomotion, génération )
docs/
├── reunions/     traces des réunions
├── CREDITS.md    ressources externes et licences
└── IA.md         utilisation de l'IA générative
```

Tout ce qui est dans `Assets/_Project/` est créé par l'équipe. Les ressources externes restent dans leur propre
dossier sous `Assets/` et sont listées dans [docs/CREDITS.md](docs/CREDITS.md).

## Règles de travail Git

- Une branche par tâche : `feature/<sujet>` (ex. `feature/levier`). Pas de commit direct sur `main`.
- Chacun ne modifie que **sa scène Sandbox**. `MainScene.unity` est modifiée uniquement par l'intégrateur.
- On partage le travail sous forme de **prefabs**, qui sont déposés dans `MainScene` le vendredi.
- Commits courts et descriptifs, liés à une issue : `Levier : ouverture de la grille (#12)`.

## Architecture

_Schéma à ajouter (jalon 3)._

## Limitations connues

_À compléter._
