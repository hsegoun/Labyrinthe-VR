# Labyrinthe VR — le labyrinthe à clés

Projet de cours INFO4900 — Réalité virtuelle et technologies immersives (UMoncton, automne 2026).
Application VR Unity pour **Meta Quest 3**.

## Membres et rôles

| Membre | Rôle principal | Compte GitHub |
|---|---|---|
| Henock SEGOUN | Gestion de projet et intégration | hsegoun |
| Kenneth | Interactions VR | MageMonarch |
| Jean Regis Kabeya | Locomotion, ergonomie et interface | regis685 |
| Mohamed Souley.K | Environnement et systèmes | promomo722 |
| Mohamed/Regis | Tests, build et performance | promomo722/regis685 |

## Livrables

| Livrable | Où le trouver |
|---|---|
| Vidéo de démonstration sur Meta Quest 3 | [Release v1.0](https://github.com/hsegoun/Labyrinthe-VR/releases/tag/v1.0), fichier `Labyrinthe_Echo_demo.mp4` |
| Build final (APK) | [Release v1.0](https://github.com/hsegoun/Labyrinthe-VR/releases/tag/v1.0) |
| Captures d'écran | section [Captures d'écran](#captures-décran), images dans [docs/captures/](docs/captures) |
| Crédits et licences | [docs/CREDITS.md](docs/CREDITS.md) |
| Utilisation de l'IA générative | [docs/IA.md](docs/IA.md) |
| Réunions et décisions de l'équipe | [docs/reunions/decisions.md](docs/reunions/decisions.md) |
| Rapport de tests sur Quest 3 | [docs/reunions/rapport.md](docs/reunions/rapport.md) |
| Journal d'intégration (PR par jalon) | [docs/journal-integration.md](docs/journal-integration.md) |
| Tâches, jalons et Kanban | onglets [Issues](https://github.com/hsegoun/Labyrinthe-VR/issues), [Milestones](https://github.com/hsegoun/Labyrinthe-VR/milestones) et Projects du dépôt |

## Objectif et scénario d'utilisation
 
Le joueur se réveille enfermé dans un labyrinthe de couloirs jaunâtres inspiré des « Backrooms » (Level 0).
Pour sortir, il doit traverser cinq salles, chacune avec sa propre ambiance : salon abandonné, parking à
piliers, bureaux, boucherie et fosse. Dans chaque salle, un panneau explique quoi faire. Les portes s'ouvrent
avec un objet ou un mécanisme trouvé ailleurs (clé, levier, pierre posée sur une plaque de pression). Des
culs-de-sac et des boucles cherchent à le perdre. Il s'oriente grâce aux indices écrits sur les murs et aux
sons : ambiance propre à chaque salle, réverbération des couloirs, portes qu'on entend s'ouvrir au loin.
 
La sortie ne se déverrouille que lorsque tous les objectifs sont accomplis : 5 salles traversées et
5 interactions réussies (10/10). Le joueur gagne en atteignant la sortie, et un panneau de félicitations
s'affiche. Il peut ensuite rejouer depuis le menu pause.
 
Extension prévue au départ, **non réalisée** : un Gardien aveugle qui chasse au son. À la place, un gardien
immobile et animé (décor) surveille le fond de la fosse de la salle 5.
 
## Fonctionnalités
 
| # | Critère | Réalisation |
|---|---|---|
| 1 | Environnement immersif | Labyrinthe à l'échelle humaine (33 x 50 cases de 2,4 m), généré dans l'éditeur ; 5 salles à thème, modèles et textures Poly Haven, corps et monstres Mixamo, éclairage baké |
| 2 | Locomotion | Déplacement continu, course (joystick gauche enfoncé), vignette de confort et rotation par paliers réglables dans les options, fondu au noir quand la tête traverse un mur |
| 3 | Interactions (5) | Intégrées au labyrinthe : clé dans une serrure, levier, pierre sur plaque de pression, portes. Saisie à distance avec le rayon des manettes (XR Interaction Toolkit). Cylindre à symboles : **prototype seulement** (scène Sandbox), non intégré au labyrinthe |
| 4 | Retour utilisateur | Son (portes, pas selon le sol, ambiances, frayeurs), lumière (voyants, néons qui clignotent, porte de sortie verte), animation (portes, grilles, corps qui se balancent). Vibration des manettes : **non réalisée** |
| 5 | Interface immersive | Panneaux dans le monde (histoire, consignes de chaque salle, victoire), messages en jeu, menu pause en VR. La montre au poignet est devenue un **panneau d'inventaire au poignet** |
| 6 | Gestion des états | En jeu, pause (Reprendre, Rejouer, Options, Quitter), victoire, recommencer. Menu principal : script prêt mais **pas de scène de menu** dans le build (le jeu démarre directement dans le labyrinthe) |
| 7 | Fonctionnalité avancée | Audio spatial 3D de Unity, piloté par une carte audio du labyrinthe : ambiance et réverbération par salle, réverbération des couloirs, sons lointains atténués. Occlusion réelle par les murs et Meta XR Audio SDK : **non réalisés** |
| 8 | Stabilité Quest 3 | Build installé par câble USB-C (Build And Run) et testé dans le casque |
| 9 | Performance | Objectif 72 Hz : éclairage baké, textures limitées à 1024 px, décor statique, pas de MeshCollider. Mesures dans le casque : _à compléter_ |
 
## Captures d'écran

Images tirées de la vidéo de démonstration, filmée dans le casque Meta Quest 3.

| | |
|---|---|
| ![Salle 1 : panneau d'instructions, socle de la clé et manettes](docs/captures/1-salle-panneau.jpg) | ![Objet interactif mis en valeur par un cadre lumineux](docs/captures/2-objet-interactif.jpg) |
| Salle 1 : panneau d'instructions, socle interactif et manettes | Les objets interactifs sont mis en valeur |
| ![Levier à activer sur son boîtier](docs/captures/3-levier.jpg) | ![Couloir et ambiance de salle](docs/captures/4-ambiance-couloir.jpg) |
| Levier à activer | Chaque salle a sa propre ambiance |
| ![Écran de fin : BRAVO, sortie du labyrinthe](docs/captures/5-sortie-bravo.jpg) | |
| Sortie à 10/10 objectifs : écran de fin | |

## Version de Unity et packages XR
 
- Unity : **6000.6.7f1** (Universal Render Pipeline 17.6.0)
- OpenXR 1.18.0, Meta OpenXR 2.6.1, XR Interaction Toolkit 3.6.1, XR Hands 1.9.0, XR Management 4.7.0
- Input System 1.20.1 (utilisé aussi par le contrôleur de test PC)
- Meta XR Audio SDK : _non intégré_ (voir Limitations connues)
 
## Ouvrir et construire le projet
 
1. Installer Git LFS puis cloner : `git lfs install` puis `git clone <url>`.
2. Ouvrir le dossier avec Unity Hub (Add → Add project from disk), dans la version indiquée ci-dessus.
   Installer avec cette version le module **Android Build Support** (OpenJDK, Android SDK et NDK).
3. Build :
   1. Une seule fois : activer le **mode développeur** du casque dans l'application Meta Horizon (téléphone),
      puis redémarrer le casque. Si Windows ne reconnaît pas le casque, installer les **Oculus ADB Drivers**.
   2. Ouvrir `Assets/Scenes/SampleScene.unity`. Vérifier qu'un seul XR Origin est actif et que le joueur
      PC de test (`player`) est désactivé.
   3. Réglages déjà en place dans le projet : plateforme **Android**, **OpenXR** avec seulement le groupe
      **Meta Quest**, profils de manettes Meta Quest Touch Plus / Oculus Touch, **IL2CPP**, **ARM64**,
      Android 10 minimum.
   4. Brancher le casque avec un câble USB-C qui transfère les données, puis accepter « Autoriser le
      débogage USB » dans le casque.
   5. File → **Build Profiles** → Run Device → Refresh → choisir le Quest 3 → **Build And Run**.
   6. Dans le casque, relancer le jeu depuis Bibliothèque d'apps → **Sources inconnues**.
4. Tester sans casque, au choix :
   - **XR Interaction Simulator** (dans l'éditeur) : WASD pour se déplacer, `[` et `]` pour choisir la manette ;
   - **joueur PC** : désactiver `XR Origin (XR Rig)`, activer `player`, puis Play. WASD pour bouger, souris
     pour regarder, Maj pour courir, E pour saisir ou relâcher un objet.
5. Régénérer le niveau (seulement si l'environnement a changé), avec le menu **Labyrinthe** :
   - `1. Générer (éclairage baké - recommandé Quest)` ou `2. Générer (aperçu rapide - éclairage temps réel)`
   - `3. Valider la topologie` (vérifie que la sortie n'est atteignable qu'en passant par les 5 salles)
   - `4. Placer le joueur sur le spawn`
   - `5. Régénérer l'audio` (refait seulement les sons, sans toucher à l'éclairage)
   - `7. Ajouter « Rejouer » au menu pause`
 
   Enregistrer la scène (Ctrl+S) avant de lancer une génération.
 
L'APK final est publié dans les **Releases** GitHub.
 
## Organisation du dépôt
 
```
Labyrinthe-VR/
├── Assets/
│   ├── _Project/                    tout ce qui est créé ou intégré par l'équipe
│   │   ├── Audio/                   LabyrinthMixer.mixer
│   │   ├── Generated/               produit par le générateur (ne pas modifier à la main)
│   │   │   ├── Animations/          balancement des corps, chaînes, ventilateurs, lampes
│   │   │   ├── Corpses/             corps et monstres figés dans leur pose
│   │   │   ├── Materials/
│   │   │   ├── Meshes/
│   │   │   └── Textures/            sang, tags, tableaux, panneaux
│   │   ├── Materials/               matériaux de base (Mat_BR_*) et ThirdParty/ (PH_* : Poly Haven)
│   │   ├── Meshes/                  cubes à UV monde (CubeUV_*)
│   │   ├── Prefabs/
│   │   │   ├── Environment/
│   │   │   ├── Gameplay/            prototypes : clé, porte à clé, levier, pierre, plaque, cylindre
│   │   │   ├── Player/              XR Origin (XR Rig) Variant
│   │   │   └── UI/                  UI, PauseSystem, Gamesettings
│   │   ├── Scenes/
│   │   │   └── Sandboxes/           Sandbox_Interactions, Prefab_Test
│   │   ├── Scripts/
│   │   │   ├── LabyrinthGenerator*.cs   génération du niveau (+ .Audio, + .Habillage)
│   │   │   ├── LabyrinthProgress.cs     objectifs (10/10) et sortie
│   │   │   ├── LabyrinthInteractable.cs portes, levier, plaque, serrure, salles, fosse
│   │   │   ├── LeverActivation.cs, CylinderActivation.cs, CylinderSnap.cs, Doorunlock.cs
│   │   │   ├── SimplePlayerController.cs, VRSprint.cs, XRCameraGuard.cs
│   │   │   ├── Audio/               carte audio, pas, ambiances, frayeurs, portes
│   │   │   ├── EditorTools/         import des assets et des sons, habillage, menu Rejouer
│   │   │   ├── Locomotion/          HeadCollisionFade
│   │   │   ├── AI/  Core/  Interactions/   (vides pour l'instant)
│   │   ├── Textures/Custom/
│   │   └── ThirdParty/              ressources externes (voir CREDITS.md dans ce dossier)
│   │       ├── PolyHaven/           modèles et textures (CC0)
│   │       ├── Mixamo/              personnages (Adobe)
│   │       └── Audio/               sons
│   ├── scripts/UI/                  menus et interface : pause, options de confort, messages, inventaire
│   ├── Scenes/
│   │   └── SampleScene.unity        scène principale du jeu (seule scène du build)
│   ├── Samples/  XR/  XRI/  VRTemplateAssets/  CompositionLayers/  TextMesh Pro/  Settings/
│   │                                générés par Unity et les packages XR (ne pas modifier)
├── Packages/  ProjectSettings/      configuration Unity
├── docs/
│   ├── reunions/                    décisions de l'équipe (decisions.md), modèle, rapport de tests sur Quest 3
│   ├── journal-integration.md       intégrations dans main, PR par PR et par jalon
│   ├── CREDITS.md                   ressources externes et licences
│   └── IA.md                        utilisation de l'IA générative
├── inspiration.md                   moodboard Backrooms (Level 0)
├── .gitattributes                   règles Git LFS
└── .gitignore
```
 
Tout ce qui est dans `Assets/_Project/` est créé ou intégré par l'équipe. Les ressources externes sont
regroupées dans `Assets/_Project/ThirdParty/`. Leur liste détaillée et leurs licences sont dans
`Assets/_Project/ThirdParty/CREDITS.md`, et elles sont résumées dans [docs/CREDITS.md](docs/CREDITS.md).
 
## Règles de travail Git
 
- Une branche par tâche : `feature/<sujet>` (ex. `feature/levier`). Pas de commit direct sur `main`.
- Chacun ne modifie que **sa scène Sandbox**. La scène principale (`Assets/Scenes/SampleScene.unity`) est
  modifiée uniquement par l'intégrateur.
- On partage le travail sous forme de **prefabs**, qui sont déposés dans la scène principale le vendredi.
- Commits courts et descriptifs, liés à une issue : `Levier : ouverture de la grille (#12)`.
- Les fichiers lourds (`.fbx`, `.png`, `.jpg`, `.exr`, `.wav`, `.mp3`, `.ogg`) passent par **Git LFS**
  (règles dans `.gitattributes`). Ne jamais pousser de `.zip`, de `.apk` ni le dossier `Assets/_Recovery/`.
 
## Architecture
 
```
                       ┌──────────────────────────────┐
  Éditeur Unity        │  LabyrinthGenerator (Editor)  │  menu « Labyrinthe »
  (avant le jeu)       │  carte 33 x 50 → scène        │
                       └──────────────┬───────────────┘
                                      │ génère
                                      ▼
                       [Labyrinth_Root] dans SampleScene
   ┌──────────────┬──────────────┬────────────┴─┬────────────────┬────────────────┐
   │ Murs / sols  │ 5 salles     │ Lumières      │ Interactables   │ AudioSystem     │
   │ plafonds     │ (RoomVolume) │ bakées +      │ porte, levier,  │ carte audio,    │
   │ (layer walls)│ décor, corps │ temps réel    │ plaque, serrure │ ambiances, pas  │
   └──────────────┴──────┬───────┴───────────────┴───────┬────────┴────────────────┘
                         │ entrée dans une salle          │ interaction réussie
                         ▼                                ▼
                 ┌──────────────────────────────────────────────┐
  En jeu         │  LabyrinthProgress                            │
                 │  10 objectifs = 5 salles + 5 interactions     │
                 │  → déverrouille la sortie à 10/10             │
                 │  → onExitReached → panneau de victoire        │
                 └──────────────────────────────────────────────┘
                         ▲                                ▲
                         │ position du joueur             │ saisie / activation
   ┌─────────────────────┴──────────┐   ┌─────────────────┴──────────────────┐
   │ Joueur VR : XR Origin (XR Rig)  │   │ XR Interaction Toolkit (manettes,   │
   │ déplacement continu, VRSprint,  │   │ rayon) → LabyrinthInteractable      │
   │ HeadCollisionFade, XRCameraGuard│   │ Joueur PC : PcGrabber (touche E)    │
   │ Joueur PC (test) :              │   ├────────────────────────────────────┤
   │ SimplePlayerController          │   │ Interface : PauseMenu, Options de   │
   └─────────────────────────────────┘   │ confort, GameMessages, InventoryHUD │
                                         └────────────────────────────────────┘
```
 
- **Génération** : `LabyrinthGenerator` est un script d'éditeur en trois fichiers (géométrie et logique,
  `.Habillage` pour les assets Poly Haven et Mixamo, `.Audio` pour les sons). Il lit une carte texte fixe et
  construit tout sous `[Labyrinth_Root]`. Il vérifie par parcours en largeur (BFS) que la sortie n'est
  atteignable qu'en passant par les 5 salles. Il ne touche jamais aux objets hors de `[Labyrinth_Root]`
  (rig XR, caméra, scripts des coéquipiers).
- **Progression** : `LabyrinthProgress` compte les objectifs. `LabyrinthInteractable` est le composant commun
  des portes, mécanismes, salles (`RoomVolume`), de la fosse (`KillZone`, retour au point de contrôle), du
  spawn et de la sortie.
- **Audio** : `LabyrinthAudioMap` sait dans quelle case se trouve la tête du joueur. Les autres scripts audio
  (pas, ambiance de salle, fond global, frayeurs, portes) lisent cette information. Il n'y a ni raycast ni
  collider audio.
- **Joueur** : `XRCameraGuard` éteint la caméra du joueur PC quand un casque est actif, pour éviter deux
  caméras en même temps.
 
## Limitations connues
 
- **Idées non réalisées** :
  - le Gardien aveugle qui chasse au son (le dossier `Scripts/AI/` est vide ; il reste un gardien décoratif) ;
  - l'occlusion du son par les murs et l'intégration du Meta XR Audio SDK ;
  - le cylindre à symboles dans le labyrinthe (il existe seulement en prototype dans la Sandbox) ;
  - la vibration des manettes ;
  - un menu principal dans une scène séparée (le jeu démarre directement dans le labyrinthe) ;
  - la montre au poignet, remplacée par un panneau d'inventaire.
- Le labyrinthe est généré **dans l'éditeur**, pas pendant le jeu : la carte est la même à chaque partie.
  La modifier demande de régénérer puis de rebaker l'éclairage (plusieurs minutes).
- La sortie ne s'ouvre qu'à **10/10 objectifs**, et il n'y a pas de raccourci de débogage pour la tester
  directement.
- Le paramètre **Active Input Handling** est encore sur *Both* (ancien et nouveau Input System).
- Quest Link ne fonctionne pas sur notre PC : chaque test dans le casque passe par un build USB.
- Les performances dans le casque n'ont pas encore été mesurées précisément.
- Les personnages Mixamo sont lourds (jusqu'à environ 115 Mo par fichier source) et passent par Git LFS,
  dont le quota gratuit est limité.
- Le contrôleur PC (`SimplePlayerController`, `PcGrabber`) sert seulement aux tests et ne reproduit pas toutes
  les interactions VR.
- Quelques fichiers sont encore hors de l'organisation prévue : `Assets/scripts/` (minuscule, interface de
  l'équipe), `Assets/scripts/keylock.cs`, `Assets/New Material.mat`, et la scène principale qui s'appelle
  encore `SampleScene` (dans `Assets/Scenes/` au lieu de `Assets/_Project/Scenes/MainScene.unity`).
- Ambiance horreur avec du sang et des cadavres : contenu déconseillé aux joueurs sensibles.
