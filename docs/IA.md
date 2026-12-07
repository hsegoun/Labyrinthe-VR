# Utilisation de l'IA générative

Une entrée par usage important, regroupées par membre. Chaque membre complète sa propre section.

**Ajouter ses usages** : sur GitHub, ouvrir ce fichier, cliquer sur le crayon (*Edit this file*), remplir une
ligne par usage dans sa section, puis *Commit changes* → *Create a new branch* → *Propose changes* pour ouvrir
une pull request. L'intégrateur la fusionne.

## Mohamed Souley.K — Environnement et systèmes

| Date | Membre | Outil / version | Objectif | Prompt important (résumé) | Vérification et modifications faites par l'équipe |
|---|---|---|---|---|---|
| nov. 2026 | Mohamed Souley.K | Claude (claude.ai), Claude Opus 5.5 | Comprendre le rôle 4 et planifier le travail sur l'environnement | « Voici le projet et le plan du rôle 4 : donne-moi un chemin de travail et pose-moi des questions » | _à compléter (Mohamed)_ |
| nov. 2026 | Mohamed Souley.K | Claude (claude.ai), Claude Opus 5.5 | Écrire le générateur du labyrinthe (`LabyrinthGenerator.cs`, v0.1 à v3) | « Élimine les portes qui ne mènent nulle part, agrandis les salles selon les photos de référence, ajoute des culs-de-sac et des boucles, oblige à traverser chaque salle » | _à compléter (Mohamed)_ |
| nov. 2026 | Mohamed Souley.K | Claude (claude.ai), Claude Opus 5.5 | Écrire la progression et les interactions de base (`LabyrinthProgress.cs`, `LabyrinthInteractable.cs`) | « Rends le jeu finissable : 10 objectifs, la sortie ne s'ouvre qu'à 10/10 » | _à compléter (Mohamed)_ |
| nov. 2026 | Mohamed Souley.K | Claude (claude.ai), Claude Opus 5.5 | Créer un joueur de test PC (`SimplePlayerController.cs`) | « Le joueur ne bouge pas, il est trop grand, je vois à travers les murs : corrige le contrôleur PC » | _à compléter (Mohamed)_ |
| nov. 2026 | Mohamed Souley.K | Claude (claude.ai), Claude Opus 5.5 | Régler la perte de caméra et l'éclairage du générateur | « À chaque génération je perds la caméra et le rig XR ; les salles sont trop sombres » | _à compléter (Mohamed)_ |
| 2026-12-02 | Mohamed Souley.K | Claude (claude.ai), Claude Opus 5.5 | Choisir les assets Poly Haven et Mixamo à télécharger | « Dis-moi quels modèles et textures télécharger, salle par salle, sans que le projet soit trop lourd » | _à compléter (Mohamed)_ |
| 2026-12-03 | Mohamed Souley.K | Claude (claude.ai), Claude Opus 5.5 | Rédiger les consignes pour Claude Code | « Écris les consignes pour intégrer mes assets, avec un bon rendu qui tourne sur un PC moyen » | _à compléter (Mohamed)_ |
| 2026-12-03 | Mohamed Souley.K | Claude Code | Intégrer les assets et le son (`LabyrinthGenerator.Habillage.cs`, `LabyrinthGenerator.Audio.cs`, scripts `Audio/` et `EditorTools/`) | Consignes ci-dessus (`CONSIGNES_CLAUDE_CODE.md`) | _à compléter (Mohamed)_ |
| 2026-12-03 | Mohamed Souley.K | Claude Code | Corriger les bugs trouvés en test (`XRCameraGuard.cs`, `VRSprint.cs`) | « Deux caméras actives dans le casque ; permettre de courir en VR » | _à compléter (Mohamed)_ |
| 2026-12-05 | Mohamed Souley.K | Claude (claude.ai), Claude Opus 5.5 | Compléter le README à partir du dépôt | « Complète le README sans changer sa structure, avec l'organisation réelle du dépôt et les idées non réalisées » | _à compléter (Mohamed)_ |
| 2026-12-05 | Mohamed Souley.K | Claude (claude.ai), Claude Opus 5.5 | Préparer la démonstration et les présentations des rôles 4 et 5 | « Fais un texte de 3 minutes et deux PowerPoint, un par rôle » | _à compléter (Mohamed)_ |
| 2026-12-06 | Mohamed Souley.K | Claude (claude.ai), Claude Opus 5.5 | Monter une vidéo de démonstration de 1 à 2 minutes | « Coupe ma vidéo de 7 minutes pour montrer le jeu » | _à compléter (Mohamed)_ |

**Règles suivies**

- Le code généré est toujours relu, compilé et testé avant d'être poussé sur Git.
- Le générateur et les scripts générés ne modifient jamais le travail des autres membres (rig XR, locomotion,
  interactions, interface).
- Les ressources externes (Poly Haven, Mixamo) sont choisies par l'équipe et listées avec leur licence dans
  `CREDITS.md`.
- Chaque membre est capable d'expliquer et de modifier les scripts qu'il présente, qu'ils aient été générés ou
  écrits à la main.

## Henock SEGOUN — Gestion de projet et intégration

| Date | Membre | Outil / version | Objectif | Prompt important (résumé) | Vérification et modifications faites par l'équipe |
|---|---|---|---|---|---|
| nov. 2026 | Henock SEGOUN | Claude Code (application Claude), Claude Opus 5.5 | Comprendre les consignes et définir le sujet du projet | « Aide-moi à définir un sujet de labyrinthe VR simple et cohérent qui respecte les critères de la professeure » | J'ai vérifié le sujet proposé contre les 9 fonctionnalités obligatoires des consignes et demandé de passer de 3 à 5 interactions. Le sujet final a été discuté et validé par l'équipe en réunion. |
| 2026-11-11 | Henock SEGOUN | Claude Code (application Claude), Claude Opus 5.5 | Créer le dépôt GitHub : `.gitignore` Unity, Git LFS, arborescence `Assets/_Project`, Kanban, jalons et issues | « Aide-moi à créer le dépôt Git et tout ce qu'il faut pour mon rôle de gestionnaire de projet » | J'ai choisi le nom, l'emplacement et la visibilité du dépôt, je me suis connecté moi-même à GitHub et j'ai vérifié sur le site que le dépôt, les issues, les jalons et le Kanban étaient en place. Les membres ont été invités un par un après confirmation de leur compte. |
| 2026-11-18 | Henock SEGOUN | Claude Code (application Claude), Claude Opus 5.5 | Vérifier la PR #14 avant de la fusionner, puis corriger les images ajoutées sans Git LFS | « Mon ami a fait une pull request, vérifie-la et explique-moi comment fusionner » | J'ai contrôlé que la fusion n'écrasait pas le travail de Mohamed dans la scène, puis j'ai fusionné moi-même la PR #14 et la correction LFS (PR #15) sur GitHub. |
| 2026-12-05 | Henock SEGOUN | Claude Code (application Claude), Claude Opus 5.5 | Préparer ma partie de la présentation orale (rôle 1 : introduction, équipe, organisation) | « Rédige la partie de la présentation qu'on va projeter, ma partie » | J'ai relu les slides et le texte à dire, corrigé la répartition des rôles, retiré un membre qui n'a pas participé, puis importé les slides dans la présentation Canva de l'équipe. |
| 2026-12-06 | Henock SEGOUN | Claude Code (application Claude), Claude Opus 5.5 | Intégrer la version finale (PR #24) et préparer la remise : crédits, journal d'intégration, réunions et décisions, captures, Release v1.0 | « Regarde les consignes et comment on doit déposer, puis fais les tâches qui sont de ma responsabilité » | Mohamed m'a demandé de fusionner `feature/final` ; j'ai d'abord vérifié qu'elle contenait les quatre autres PR ouvertes et qu'elle n'avait pas de conflit. J'ai fourni l'horaire réel de nos réunions (lundi, mercredi et samedi, 19 h-22 h) au lieu de laisser inventer des dates, transmis la vidéo et les usages de l'IA des membres, et relu les documents sur GitHub. |

## Kenneth — Interactions VR

| Date | Membre | Outil / version | Objectif | Prompt important (résumé) | Vérification et modifications faites par l'équipe |
|---|---|---|---|---|---|
| Nov. 2026 | Kenneth Sodjahin | ChatGPT | Comprendre mon rôle | Expliquer les responsabilités du rôle 2 et les étapes nécessaires pour développer les interactions VR. | Analyse des responsabilités et organisation du travail en plusieurs étapes. |
| Nov. 2026 | Kenneth Sodjahin | ChatGPT | Configurer Unity pour la VR | Comment configurer Unity et le XR Interaction Toolkit pour développer des interactions avec le Meta Quest 3 ? | Vérification des composants XR et de leur configuration dans Unity. |
| Nov. 2026 | Kenneth Sodjahin | ChatGPT | Créer une scène de développement | Comment travailler sur mes interactions sans modifier le travail des autres membres ? | Création de la scène `Sandbox_Interactions` pour développer et tester les mécanismes séparément. |
| Nov. 2026 | Kenneth Sodjahin | ChatGPT | Configurer le joueur VR | Comment configurer le XR Origin et les contrôleurs pour manipuler les objets ? | Vérification du XR Origin et désactivation du rig supplémentaire dans la scène de test. |
| Nov. 2026 | Kenneth Sodjahin | ChatGPT | Créer une clé interactive | Comment permettre au joueur de saisir une clé avec les contrôleurs VR ? | Configuration du `Rigidbody`, du `Collider` et du `XR Grab Interactable`. |
| Nov. 2026 | Kenneth Sodjahin | ChatGPT | Créer une serrure | Comment permettre à la clé de se placer automatiquement dans une serrure ? | Configuration du `XR Socket Interactor` et vérification du placement de la clé. |
| Nov. 2026 | Kenneth Sodjahin | ChatGPT | Configurer les couches d'interaction | Comment empêcher les mauvais objets d'activer la serrure ou la plaque de pression ? | Création des couches d'interaction `Key` et `Stone` dans les paramètres du XR Interaction Toolkit. |
| Nov. 2026 | Kenneth Sodjahin | ChatGPT | Relier la clé à une porte | Comment faire disparaître une porte lorsque la bonne clé est placée dans la serrure ? | Configuration des événements du socket et vérification de l'activation de la porte. |
| Nov. 2026 | Kenneth Sodjahin | ChatGPT | Créer une pierre interactive | Comment permettre au joueur de saisir et de déplacer une pierre ? | Configuration des composants physiques et du `XR Grab Interactable`. |
| Nov. 2026 | Kenneth Sodjahin | ChatGPT | Créer une plaque de pression | Comment activer une porte lorsque le joueur dépose la pierre sur la plaque ? | Configuration du socket, des colliders et de la couche `Stone`, puis vérification du mécanisme. |
| Nov. 2026 | Kenneth Sodjahin | ChatGPT | Ajouter des indicateurs visuels | Comment afficher un voyant vert lorsqu'une énigme est résolue ? | Configuration des indicateurs et vérification de leur activation dans Unity. |
| Nov. 2026 | Kenneth Sodjahin | ChatGPT | Créer un levier interactif | Comment permettre au joueur de saisir et de faire pivoter un levier ? | Configuration des composants physiques et des contraintes de rotation du levier. |
| Nov. 2026 | Kenneth Sodjahin | ChatGPT | Développer `LeverActivation.cs` | Comment détecter l'angle du levier et activer la porte lorsqu'il atteint une certaine position ? | Utilisation de `Mathf.DeltaAngle` et vérification du seuil d'activation de -75 degrés. |
| Nov. 2026 | Kenneth Sodjahin | ChatGPT | Empêcher les activations répétées | Comment empêcher le levier d'activer plusieurs fois le même mécanisme ? | Utilisation de la variable booléenne `activated` et vérification du comportement du script. |
| Nov. 2026 | Kenneth Sodjahin | ChatGPT | Créer une énigme avec un cylindre | Comment créer un cylindre interactif que le joueur peut tourner pour choisir un symbole ? | Création du prototype avec quatre positions et configuration de la rotation. |
| Nov. 2026 | Kenneth Sodjahin | ChatGPT | Développer `CylinderSnap.cs` | Comment aligner automatiquement le cylindre au multiple de 90 degrés le plus proche ? | Vérification de l'alignement aux positions 0, 90, 180 et 270 degrés lorsque le joueur relâche le cylindre. |
| Nov. 2026 | Kenneth Sodjahin | ChatGPT | Développer `CylinderActivation.cs` | Comment vérifier si le joueur a sélectionné la bonne position du cylindre ? | Configuration de la solution à 270 degrés et vérification de l'activation avec une tolérance inférieure à un degré. |
| Nov. 2026 | Kenneth Sodjahin | ChatGPT | Améliorer la manipulation du cylindre | Comment rendre l'alignement du cylindre plus fluide après son relâchement ? | Vérification de l'alignement progressif et du comportement des quatre positions. |
| Nov. 2026 | Kenneth Sodjahin | ChatGPT | Configurer la saisie à distance | Comment permettre au joueur de saisir des objets sans devoir se déplacer directement vers eux ? | Vérification du fonctionnement du `Near-Far Interactor` dans la scène de test. |
| Nov. 2026 | Kenneth Sodjahin | ChatGPT | Résoudre les erreurs Unity | Comment corriger les erreurs liées aux composants MaterialPropertyBlockHelper et aux composants d'affordance ? | Identification et désactivation des composants problématiques dans la scène de test. |
| Nov. 2026 | Kenneth Sodjahin | ChatGPT | Comprendre les avertissements du simulateur | Pourquoi le simulateur XR affiche-t-il des avertissements concernant les vibrations des contrôleurs ? | Analyse des avertissements et poursuite des tests des interactions dans le simulateur. |
| Nov. 2026 | Kenneth Sodjahin | ChatGPT | Créer des prefabs réutilisables | Comment transformer mes prototypes en prefabs pour que les autres membres puissent les utiliser ? | Création de `Key_Prototype`, `KeyDoor_Prototype`, `Stone_Prototype`, `PressurePlateDoor_Prototype`, `Lever_Prototype` et `Cylinder_Prototype`. |
| Nov. 2026 | Kenneth Sodjahin | ChatGPT | Tester les prefabs indépendamment | Comment vérifier que les prefabs fonctionnent en dehors de leur scène d'origine ? | Création de la scène `Prefab_Test` et vérification des quatre mécanismes. |
| Nov. 2026 | Kenneth Sodjahin | ChatGPT | Préparer le partage du projet | Quels fichiers Unity faut-il transférer pour conserver les scripts, les prefabs et leurs références ? | Vérification des fichiers `.prefab`, `.cs`, `.unity` et `.meta` nécessaires aux interactions. |
| Nov. 2026 | Kenneth Sodjahin | ChatGPT | Vérifier la compatibilité des projets Unity | Comment éviter les problèmes de dépendances lors du transfert de mes interactions vers le dépôt du groupe ? | Comparaison des fichiers `manifest.json` et `packages-lock.json` ainsi que des versions des composants XR. |
| Nov. 2026 | Kenneth Sodjahin | ChatGPT | Corriger l'affichage des symboles | Pourquoi les symboles du cylindre apparaissent-ils sous forme de carrés après le transfert du projet ? | Remplacement des symboles par les lettres A, B, C et D avec une police disponible dans le projet. Vérification de la solution D. |
| Nov. 2026 | Kenneth Sodjahin | ChatGPT | Préparer les modifications Git | Comment ajouter uniquement les fichiers concernant mes interactions sans inclure les modifications inutiles ? | Vérification avec `git status` et `git diff`, puis sélection des 23 fichiers nécessaires. Exclusion des fichiers générés non nécessaires. |
| Nov. 2026 | Kenneth Sodjahin | ChatGPT | Partager les interactions sur GitHub | Comment créer une branche, effectuer un commit et envoyer mes modifications vers le dépôt du groupe ? | Utilisation de la branche `feature/vr-interactions` et vérification du commit `fd0e071`. Envoi réussi vers GitHub. |
| Nov. 2026 | Kenneth Sodjahin | ChatGPT | Créer une pull request | Comment soumettre mes interactions pour que le responsable de l'intégration puisse examiner mon travail ? | Création de la pull request no 18 avec une description des mécanismes, des fichiers ajoutés et des tests effectués. |
| Nov. 2026 | Kenneth Sodjahin | ChatGPT | Préparer une copie de vérification | Comment créer une copie indépendante du commit pour vérifier les fichiers réellement partagés ? | Création d'un worktree Git séparé. La vérification complète de cette copie n'a pas été confirmée. |
| Nov. 2026 | Kenneth Sodjahin | ChatGPT | Analyser la version V3 du labyrinthe | Comment adapter mes interactions à la nouvelle version de l'environnement développée par mon coéquipier ? | Analyse des scripts `LabyrinthInteractable` et `LabyrinthProgress` ainsi que des mécanismes de progression du labyrinthe. |
| Nov. 2026 | Kenneth Sodjahin | ChatGPT | Préparer l'intégration avec la V3 | Comment intégrer mes mécanismes sans supprimer le système de progression déjà développé ? | Création d'une branche de travail séparée et étude de l'utilisation de `SetState` pour communiquer avec les mécanismes existants. |
| Déc. 2026 | Kenneth Sodjahin | ChatGPT | Configurer le Meta Quest 3 | Comment connecter le casque à Unity pour effectuer des tests en réalité virtuelle ? | Vérification des paramètres OpenXR, des profils de contrôleurs et du runtime Meta Quest Link. |
| Déc. 2026 | Kenneth Sodjahin | ChatGPT | Étudier l'ajout d'une ambiance sonore | Comment jouer un son de piano inquiétant à intervalles réguliers dans le labyrinthe ? | Étude d'une solution avec `AudioSource` et `InvokeRepeating`. L'intégration personnelle de cette solution n'a pas été confirmée. |
| 2026-12-06 | Kenneth Sodjahin | ChatGPT (GPT-6.2) | Préparer la présentation orale | Comment expliquer mes interactions VR, mes scripts et mon utilisation de l'IA dans une présentation de trois minutes ? | Vérification et adaptation des explications techniques aux mécanismes développés. Préparation des diapositives Canva et du texte oral. |
| 2026-12-06 | Kenneth Sodjahin | ChatGPT (GPT-6.2) | Documenter mon utilisation de l'intelligence artificielle | Comment résumer les utilisations importantes de ChatGPT pendant le développement de mes interactions VR ? | Préparation de la documentation IA à partir des étapes du projet, des scripts, des configurations et des tests réalisés. |



## Jean Régis Kabeya — Locomotion, ergonomie et interface

| Date | Membre | Outil / version | Objectif | Prompt important (résumé) | Vérification et modifications faites par l'équipe |
|---|---|---|---|---|---|
| | | | | | |
