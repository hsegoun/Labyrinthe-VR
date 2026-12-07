# Réunions et décisions de l'équipe

## Note sur ce document

L'équipe s'est réunie régulièrement pendant tout le projet (notamment sur Teams), mais les comptes rendus
n'ont pas été rédigés au fur et à mesure. Plutôt que d'inventer des dates et des listes de présence, ce document
reconstitue après coup les **décisions importantes**, chacune datée et reliée à la trace GitHub qui la prouve
(pull request, issue, jalon ou fichier).

C'est une limite de notre gestion de projet : les traces de réunion auraient dû être consignées au fil des
semaines avec le modèle [MODELE.md](MODELE.md).

## Registre des décisions

| Date de la trace | Décision | Qui | Trace dans le dépôt |
|---|---|---|---|
| avant le 11 nov. | Sujet retenu : labyrinthe à clés avec audio spatial, cinq salles et cinq interactions (clé dans la serrure, levier, pierre sur la plaque, cylindre à symboles, saisie à distance). Le Gardien aveugle « Écho » est un bonus optionnel. | Toute l'équipe | README, section *Objectif et scénario d'utilisation* |
| avant le 11 nov. | Répartition des cinq rôles du cours entre les membres. | Toute l'équipe | README, section *Membres et rôles* |
| 11 nov. | Unity 6000.6.7f1 (version du laboratoire), URP, OpenXR et XR Interaction Toolkit 3.6. | Toute l'équipe | README, section *Version de Unity et packages XR* ; PR #9 |
| 11 nov. | Règles Git : une branche par tâche, pull request vers `main`, l'intégrateur fusionne, fichiers lourds dans Git LFS. | Henock | README, section *Règles de travail Git* ; issue #1 ; PR #10 |
| 11 nov. | Cinq jalons avec des échéances internes (14 nov., 21 nov., 28 nov., 3 déc., 6 déc.) et Kanban à quatre colonnes. | Henock, validé par l'équipe | Onglet Milestones ; issue #3 |
| 11 nov. | Chacun travaille dans sa propre scène Sandbox et partage son travail sous forme de prefabs. | Toute l'équipe | README ; `Assets/_Project/Scenes/Sandboxes/` |
| 18 nov. | Kenneth prend le rôle 2 (interactions VR) et Maxumm le rôle 5 (tests, build et performance). | Toute l'équipe | PR #16 |
| 18 nov. | Rappel de la règle Git LFS après la PR #14 : 111 images ajoutées sans LFS sont corrigées. | Henock | PR #15 |
| 2 déc. | Les tests dans le casque se font par build USB (*Build And Run*), car Quest Link ne fonctionne pas sur notre PC. | Mohamed, Régis | [rapport.md](rapport.md) |
| 3 déc. | Habillage des salles avec des ressources externes gratuites (Poly Haven en CC0, personnages Mixamo), regroupées dans `ThirdParty/` et créditées. | Mohamed | PR #21 ; [docs/CREDITS.md](../CREDITS.md) |
| 5 déc. | Conflit entre l'environnement v4 et v5 : on garde la v5 et on y ajoute les assets de la v4. | Régis, Mohamed | PR #23 |
| 6 déc. | Toutes les branches ouvertes sont regroupées dans `feature/final`, qui est fusionnée en une seule fois par l'intégrateur. | Mohamed, Henock | PR #24 |
| 6 déc. | Fonctionnalités abandonnées faute de temps et documentées : Gardien qui chasse au son, occlusion du son, cylindre dans le niveau final, vibration des manettes, menu dans une scène séparée. La scène principale reste `SampleScene` au lieu de `MainScene`. | Toute l'équipe | README, section *Limitations connues* |
| fin nov.–déc. | Présentation orale : chaque membre présente la partie liée à son rôle. | Toute l'équipe | Plan de présentation partagé sur Teams et Canva |

Le détail de l'intégration, PR par PR, est dans [docs/journal-integration.md](../journal-integration.md).
