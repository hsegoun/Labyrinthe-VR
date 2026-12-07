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
| | | | | | |

## Jean Régis Kabeya — Locomotion, ergonomie et interface

| Date | Membre | Outil / version | Objectif | Prompt important (résumé) | Vérification et modifications faites par l'équipe |
|---|---|---|---|---|---|
| | | | | | |
