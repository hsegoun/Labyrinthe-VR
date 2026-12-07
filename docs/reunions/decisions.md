# Réunions et décisions de l'équipe

## Rythme des réunions

Depuis la fin septembre, l'équipe se réunit **trois fois par semaine, de 19 h à 22 h** : le **lundi**, le
**mercredi** et le **samedi** soir. Pendant ces réunions, on fait le point sur l'avancement, on règle les
blocages, on travaille ensemble et on prend les décisions.

Nous n'avons pas rédigé de compte rendu après chaque réunion : on discutait et on décidait sur le moment. Ce
document rassemble donc après coup :

1. le **calendrier des réunions**, établi à partir de notre horaire fixe, avec l'avancement visible sur GitHub
   chaque semaine ;
2. le **registre des décisions importantes**, chacune datée et reliée à la trace GitHub qui la prouve
   (pull request, issue, jalon ou fichier).

**Présents** : Henock, Kenneth, Jean Régis et Mohamed. Maxumm n'a assisté à aucune réunion : le projet a été réalisé à quatre. Les éventuelles réunions annulées n'ont pas été notées. C'est une limite de notre gestion de
projet : les traces auraient dû être consignées au fil des semaines avec le modèle [MODELE.md](MODELE.md).

## Calendrier des réunions

Toutes les réunions ont lieu de 19 h à 22 h, soit 30 réunions et environ 90 heures de travail en équipe.

| Semaine | Lundi | Mercredi | Samedi | Avancement de la semaine |
|---|---|---|---|---|
| 1 | 28 sept. | 30 sept. | 3 oct. | Cadrage et prise en main (détail non consigné) |
| 2 | 5 oct. | 7 oct. | 10 oct. | Cadrage et prise en main (détail non consigné) |
| 3 | 12 oct. | 14 oct. | 17 oct. | Cadrage et prise en main (détail non consigné) |
| 4 | 19 oct. | 21 oct. | 24 oct. | Cadrage et prise en main (détail non consigné) |
| 5 | 26 oct. | 28 oct. | 31 oct. | Cadrage et prise en main (détail non consigné) |
| 6 | 2 nov. | 4 nov. | 7 nov. | Cadrage et prise en main (détail non consigné) |
| 7 | 9 nov. | 11 nov. | 14 nov. | Création du dépôt, Kanban et jalons ; PR #9, #10, #11 ; **fin du Jalon 1** |
| 8 | 16 nov. | 18 nov. | 21 nov. | Locomotion et environnement v2 ; rôles 2 et 5 attribués ; PR #12 à #16 ; **fin du Jalon 2** |
| 9 | 23 nov. | 25 nov. | 28 nov. | Interactions VR et énigmes, environnement v3 ; PR #18, #19 ; **fin du Jalon 3** |
| 10 | 30 nov. | 2 déc. | 5 déc. | Tests sur le Quest 3 (rapport n° 1), environnement v4 et v5, interface ; PR #21 à #23 ; **fin du Jalon 4** |

Le dimanche 6 décembre, la version finale a été intégrée dans `main` (PR #24) : **fin du Jalon 5**.

Pour les semaines 1 à 6, le dépôt n'existait pas encore. Ces semaines ont servi au cadrage (sujet, scénario,
fonctionnalités, rôles, choix techniques) et à la prise en main de Unity et du casque, sans trace GitHub.

## Registre des décisions

| Date de la trace | Décision | Qui | Trace dans le dépôt |
|---|---|---|---|
| avant le 11 nov. | Sujet retenu : labyrinthe à clés avec audio spatial, cinq salles et cinq interactions (clé dans la serrure, levier, pierre sur la plaque, cylindre à symboles, saisie à distance). Le Gardien aveugle « Écho » est un bonus optionnel. | Les quatre membres actifs | README, section *Objectif et scénario d'utilisation* |
| avant le 11 nov. | Répartition des cinq rôles du cours entre les membres. | Les quatre membres actifs | README, section *Membres et rôles* |
| 11 nov. | Unity 6000.6.7f1 (version du laboratoire), URP, OpenXR et XR Interaction Toolkit 3.6. | Les quatre membres actifs | README, section *Version de Unity et packages XR* ; PR #9 |
| 11 nov. | Règles Git : une branche par tâche, pull request vers `main`, l'intégrateur fusionne, fichiers lourds dans Git LFS. | Henock | README, section *Règles de travail Git* ; issue #1 ; PR #10 |
| 11 nov. | Cinq jalons avec des échéances internes (14 nov., 21 nov., 28 nov., 3 déc., 6 déc.) et Kanban à quatre colonnes. | Henock, validé par l'équipe | Onglet Milestones ; issue #3 |
| 11 nov. | Chacun travaille dans sa propre scène Sandbox et partage son travail sous forme de prefabs. | Les quatre membres actifs | README ; `Assets/_Project/Scenes/Sandboxes/` |
| 18 nov. | Kenneth prend le rôle 2 (interactions VR) et Maxumm le rôle 5 (tests, build et performance). | Les quatre membres actifs | PR #16 |
| 5 déc. | Maxumm n'ayant participé ni aux réunions ni au développement, le rôle 5 (tests, build et performance) est repris par Mohamed et Jean Régis. | Les quatre membres actifs | README, section *Membres et rôles* (modifiée le 5 déc.) ; [rapport.md](rapport.md) |
| 18 nov. | Rappel de la règle Git LFS après la PR #14 : 111 images ajoutées sans LFS sont corrigées. | Henock | PR #15 |
| 2 déc. | Les tests dans le casque se font par build USB (*Build And Run*), car Quest Link ne fonctionne pas sur notre PC. | Mohamed, Régis | [rapport.md](rapport.md) |
| 3 déc. | Habillage des salles avec des ressources externes gratuites (Poly Haven en CC0, personnages Mixamo), regroupées dans `ThirdParty/` et créditées. | Mohamed | PR #21 ; [docs/CREDITS.md](../CREDITS.md) |
| 5 déc. | Conflit entre l'environnement v4 et v5 : on garde la v5 et on y ajoute les assets de la v4. | Régis, Mohamed | PR #23 |
| 6 déc. | Toutes les branches ouvertes sont regroupées dans `feature/final`, qui est fusionnée en une seule fois par l'intégrateur. | Mohamed, Henock | PR #24 |
| 6 déc. | Fonctionnalités abandonnées faute de temps et documentées : Gardien qui chasse au son, occlusion du son, cylindre dans le niveau final, vibration des manettes, menu dans une scène séparée. La scène principale reste `SampleScene` au lieu de `MainScene`. | Les quatre membres actifs | README, section *Limitations connues* |
| fin nov.–déc. | Présentation orale : chaque membre présente la partie liée à son rôle. | Les quatre membres actifs | Plan de présentation partagé sur Teams et Canva |

Le détail de l'intégration, PR par PR, est dans [docs/journal-integration.md](../journal-integration.md).
