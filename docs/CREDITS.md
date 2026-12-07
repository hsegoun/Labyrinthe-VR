# Crédits et licences

Toutes les ressources qui ne sont pas créées par l'équipe sont regroupées dans `Assets/_Project/ThirdParty/`.
La liste détaillée, asset par asset, avec l'endroit où chacun est utilisé dans le niveau, se trouve dans
[Assets/_Project/ThirdParty/CREDITS.md](../Assets/_Project/ThirdParty/CREDITS.md). Ce fichier en donne le résumé.

## Ressources externes

| Ressource | Type | Source (lien) | Licence | Où dans le projet |
|---|---|---|---|---|
| Poly Haven : 18 textures (murs, sols, plafonds, portes, métal rouillé) | Textures | https://polyhaven.com | CC0 (domaine public) | `Assets/_Project/ThirdParty/PolyHaven/`, matériaux `PH_*` dans `Assets/_Project/Materials/ThirdParty/` |
| Poly Haven : 29 modèles (mobilier, caisses, néons, caméras, lanternes, boîtier des leviers, grillage…) | Modèles 3D | https://polyhaven.com | CC0 (domaine public) | `Assets/_Project/ThirdParty/PolyHaven/` |
| Mixamo : Ch10, Ch15, Ch33, Parasite L Starkie, Warrok W Kurniawan | Personnages | https://www.mixamo.com | Conditions d'utilisation d'Adobe (utilisation libre dans un projet, redistribution des fichiers bruts interdite) | `Assets/_Project/ThirdParty/Mixamo/`, poses figées dans `Assets/_Project/Generated/Corpses/` |
| Sons : 5 ambiances de salle, 5 bruits de pas, 5 bruits de portes, 3 cris et murmures | Audio | [Freesound](https://freesound.org) | Licences Creative Commons choisies par chaque auteur (CC0, CC BY ou CC BY-NC selon le son) ; l'auteur et la licence de chaque son sont indiqués sur sa page Freesound | `Assets/_Project/ThirdParty/Audio/` |
| Échantillons XR Interaction Toolkit (Starter Assets, Hands Interaction Demo, XR Interaction Simulator) | Prefabs, scripts, modèles de manettes | Unity, Package Manager | Unity Companion License | `Assets/Samples/XR Interaction Toolkit/` |
| VR Template de Unity | Prefabs, matériaux, vidéo d'accueil | Unity, modèle de projet VR | Unity Companion License | `Assets/VRTemplateAssets/` |
| TextMesh Pro | Polices et shaders | Unity | Unity Companion License | `Assets/TextMesh Pro/` |

## Packages Unity utilisés

Installés par le Package Manager (voir `Packages/manifest.json`), sous licence Unity Companion License :

- XR Interaction Toolkit 3.6.1, XR Hands 1.9.0, XR Management 4.7.0, XR Core Utilities 2.6.0
- OpenXR 1.18.0, Meta OpenXR 2.6.1, Android XR OpenXR 1.4.0, AR Foundation 6.6.2, Composition Layers 2.6.0
- Universal Render Pipeline 17.6.0, Input System 1.20.1

## Ce qui est créé par l'équipe

Tout le reste de `Assets/_Project/` : les scripts (génération du labyrinthe, interactions, progression, audio,
locomotion, interface), les prefabs, les matériaux de base `Mat_BR_*`, les textures de `Textures/Custom/` et le
contenu produit par notre générateur dans `Generated/`. L'interface (pause, options de confort, messages, inventaire)
est dans `Assets/scripts/UI/`.
