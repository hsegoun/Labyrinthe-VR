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
| | | | | | |

## Kenneth — Interactions VR

| Date | Membre | Outil / version | Objectif | Prompt important (résumé) | Vérification et modifications faites par l'équipe |
|---|---|---|---|---|---|
| | | | | | |

## Jean Régis Kabeya — Locomotion, ergonomie et interface

| Date | Membre | Outil / version | Objectif | Prompt important (résumé) | Vérification et modifications faites par l'équipe |
|---|---|---|---|---|---|
| | | | | | |
