# Journal d'intégration

Suivi de l'intégration du travail de chacun dans `main`, tenu par le gestionnaire de projet et intégrateur.
Chaque ligne correspond à une pull request. Le détail de chaque PR (fichiers, commits, discussion) est
visible dans l'onglet **Pull requests** du dépôt.

## Méthode de travail

1. Chaque membre travaille sur sa propre branche (`feature/…`, `fix/…`, `docs/…`).
2. Il ouvre une pull request vers `main`.
3. Le travail est vérifié : contenu de la PR, conflits, fichiers lourds bien passés par Git LFS.
4. La PR est fusionnée dans `main`, puis la branche peut être supprimée.

Le tableau Kanban (GitHub Projects) a quatre colonnes : *À faire*, *En cours*, *Prêt à intégrer*,
*Validé sur casque*.

## Intégrations par jalon

### Jalon 1 : Cadrage (échéance interne : 14 novembre)

| Date | PR | Auteur | Contenu | Fusionnée par |
|---|---|---|---|---|
| 11 nov. | — | hsegoun | Création du dépôt, `.gitignore` Unity, Git LFS, arborescence `Assets/_Project`, Kanban, jalons et issues (#1 à #8) | — |
| 11 nov. | #9 | promomo722 | Projet Unity de base : scène, scripts, premier déplacement | hsegoun |
| 11 nov. | #10 | hsegoun | Configuration du dépôt après l'import du projet Unity | regis685 |
| 13 nov. | #11 | promomo722 | v1 : carte, salles, déplacement, objets saisissables | promomo722 |

### Jalon 2 : Prototype XR (échéance interne : 21 novembre)

| Date | PR | Auteur | Contenu | Fusionnée par |
|---|---|---|---|---|
| 15 nov. | #12 | regis685 | Locomotion VR et contrôles du joueur, premier test | promomo722 |
| 15 nov. | #13 | promomo722 | Environnement v2 | promomo722 |
| 18 nov. | #14 | regis685 | Locomotion (mise à jour des échantillons XRI 3.5.1 → 3.6.1) | hsegoun |
| 18 nov. | #15 | hsegoun | Correction : 111 images de la PR #14 passées dans Git LFS | hsegoun |
| 18 nov. | #16 | hsegoun | Répartition des rôles : Kenneth (rôle 2) et Maxumm (rôle 5) | hsegoun |

### Jalon 3 : Développement principal (échéance interne : 28 novembre)

| Date | PR | Auteur | Contenu | Fusionnée par |
|---|---|---|---|---|
| 26 nov. | #18 | MageMonarch | Interactions VR et énigmes (clé, levier, plaque, cylindre) | promomo722 |
| 27 nov. | #19 | promomo722 | Environnement v3 | promomo722 |

### Jalon 4 : Intégration et validation (échéance interne : 3 décembre)

| Date | PR | Auteur | Contenu | Fusionnée par |
|---|---|---|---|---|
| 3 déc. | #21 | promomo722 | Environnement v4 : assets Poly Haven et Mixamo, habillage des salles, éclairage, menu pause, rapport de tests n° 1 | promomo722 |

### Jalon 5 : Version finale (échéance interne : 6 décembre)

La branche `feature/final` regroupe les quatre PR encore ouvertes. Sa fusion les a intégrées en une fois.

| Date | PR | Auteur | Contenu | Fusionnée par |
|---|---|---|---|---|
| 6 déc. | #17 | regis685 | Clé, serrure, porte, téléportation et corrections | hsegoun (via #24) |
| 6 déc. | #20 | regis685 | Interface : pause, options de confort, messages, inventaire | hsegoun (via #24) |
| 6 déc. | #22 | promomo722 | Environnement v5 | hsegoun (via #24) |
| 6 déc. | #23 | regis685 | Matériaux manquants (conflits résolus avec la v5) | hsegoun (via #24) |
| 6 déc. | #24 | promomo722 | Version finale : audio, sprint VR, garde de caméra XR, corrections de bogues | hsegoun |
| 6 déc. | #25 | hsegoun | Préparation de la remise : crédits, journal d'intégration, nettoyage | hsegoun |

## Problèmes d'intégration rencontrés

- **Images hors Git LFS (PR #14)** : 111 fichiers `.png`, `.fbx`, etc. avaient été ajoutés sans LFS et
  apparaissaient comme modifiés chez tout le monde. Corrigé par la PR #15 (`git add --renormalize`).
- **Conflits entre l'environnement v4 et v5 (PR #22, #23)** : résolus dans `fix/materiaux-manquants` en gardant
  la version v5 et en ajoutant les assets de la v4, puis regroupés dans `feature/final`.
- **Fichiers de récupération de Unity** : les scènes de `Assets/_Recovery/` avaient été poussées par erreur.
  Retirées du dépôt et ajoutées au `.gitignore` (PR #25).
- **Fusions faites par les auteurs eux-mêmes** : le dépôt privé gratuit ne permet pas de protéger `main`.
  La règle d'équipe était que l'intégrateur fusionne ; elle n'a pas toujours été suivie (PR #11, #13, #19, #21).
