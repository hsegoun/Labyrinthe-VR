# Crédits des assets tiers — Le Labyrinthe d'Écho

## Poly Haven — licence CC0 (domaine public)

Source : https://polyhaven.com — aucune attribution obligatoire, citée par courtoisie.
Textures importées en 1024 px au plus (512 px pour les petits objets), cartes de
déplacement, de rugosité et de métal non importées. Les fichiers .blend ne sont pas inclus.

| Catégorie | Asset | Type | Usage dans le niveau |
|---|---|---|---|
| Couloirs | grey_plaster_02 | texture | murs des couloirs principaux (jaune pâle), murs de la salle 1 (beige) |
| Couloirs | ceiling_interior | texture | plafonds (sauf salle 5) |
| Couloirs | concrete_wall_001 | texture | murs des couloirs secondaires et des culs-de-sac |
| Couloirs | mounted_fluorescent_lights | modèle | néons de plafond (variante « a ») |
| Couloirs | security_camera_02 | modèle | 4 caméras le long du chemin principal |
| Couloirs | vintage_crutches_01 | modèle | culs-de-sac |
| Couloirs | wooden_stool_02 | modèle | culs-de-sac |
| Couloirs | can_rusted | modèle | culs-de-sac |
| Salle 1 | old_wood_floor | texture | sol |
| Salle 1 | rock_wall_06 | texture | mur d'accent (mur nord) |
| Salle 1 | floor_tiles_06 | texture | carrelage de l'entrée |
| Salle 1 | fabric_pattern_05 | texture | tissu du canapé |
| Salle 1 | sofa_02 | modèle | canapé |
| Salle 1 | painted_wooden_cabinet | modèle | commode |
| Salle 1 | portable_cassette_player | modèle | lecteur de cassettes |
| Salle 2 | stone_wall_02 | texture | murs |
| Salle 2 | pebble_embedded_concrete_02 | texture | sol |
| Salle 2 | utility_box_01 | modèle | armoire électrique |
| Salle 2 | old_military_crate | modèle | 2 caisses |
| Salle 2 | plastic_jerrycan | modèle | 3 jerricans |
| Salle 3 | white_plaster_rough_01 | texture | murs |
| Salle 3 | tatami_mat_borderless | texture | sol (moquette gris-bleu) |
| Salle 3 | industrial_coffee_table | modèle | 2 bureaux |
| Salle 3 | metal_stool_03 | modèle | 4 tabourets |
| Salle 3 | classic_laptop | modèle | 3 ordinateurs portables |
| Salle 3 | industrial_pipe_lamp | modèle | lampe de bureau |
| Salle 3 | ClassicConsole_01 | modèle | console |
| Salle 3 | wooden_bookshelf_worn | modèle | bibliothèque |
| Salle 4 | marble_tiles | texture | murs (blanc sale) |
| Salle 4 | anti_slip_concrete | texture | sol |
| Salle 4 | barrel_stove | modèle | poêle (lueur rouge) |
| Salle 4 | drill_press_01 | modèle | perceuse à colonne |
| Salle 4 | WoodenTable_03 | modèle | établi (et 2 bureaux de la salle 3) |
| Salle 4 | painted_wooden_chair_02 | modèle | 3 chaises |
| Salle 4 | Rockingchair_01 | modèle | rocking-chair |
| Salle 4 | rock_07 | modèle | gravats |
| Salle 5 | patterned_clay_wall | texture | murs et parois de la fosse |
| Salle 5 | forest_ground_06 | texture | sol |
| Salle 5 | rock_face_01 | modèle | parois rocheuses au fond de la fosse |
| Salle 5 | Lantern_01 | modèle | lanternes (décor et lanterne interactive) |
| Salle 5 | wooden_military_crate | modèle | caisse |
| Salle 5 | bench_vice_01 | modèle | étau |
| Interactifs | power_box_01 | modèle | boîtier des leviers |
| Interactifs | rusty_metal_03 | texture | socles, boîtiers, métal des objets interactifs (dossier Partage) |
| Portes | rough_pine_door | texture | portes en bois |
| Portes | rusty_metal_04 | texture | grilles, chaînes et crochets |
| Portes | modular_chainlink_fence | modèle | grillage autour de la fosse |

Téléchargés mais non utilisés : `root_cluster_01` (225 000 triangles, trop lourd pour le Quest),
`utility_box_02` (importé, prévu pour les boutons et panneaux : le niveau n'en a aucun).

## Mixamo (Adobe) — personnages

Source : https://www.mixamo.com — utilisation libre de droits dans un projet (jeu, film…),
selon les conditions d'Adobe. Interdit : redistribuer les personnages seuls (fichiers bruts).

| Fichier | Personnage | Usage |
|---|---|---|
| Ch10_nonPBR.fbx | Ch10 | corps de civils |
| Ch15_nonPBR.fbx | Ch15 | corps de civils |
| Ch33_nonPBR.fbx | Ch33 | corps de civils |
| Parasite_L_Starkie.fbx | Parasite L Starkie | monstres (rampant, affaissé) |
| Warrok_W_Kurniawan.fbx | Warrok W Kurniawan | monstres (pendu, gardien de la fosse) |

Les corps sont figés dans une pose (HumanPoseHandler puis BakeMesh) et enregistrés dans
`Assets/_Project/Generated/Corpses/`.
