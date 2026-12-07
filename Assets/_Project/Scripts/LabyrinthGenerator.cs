#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// ============================================================================
// LABYRINTHE D'ÉCHO - Générateur d'environnement (v3)
// Emplacement : Assets/_Project/Scripts (ou Scripts/Editor) - script d'éditeur
// Menus : Labyrinthe > 1. Générer (baké) | 2. Générer (aperçu) | 3. Valider la topologie
//
// v3 - seul ce fichier change ; les scripts d'exécution (LabyrinthInteractable, LabyrinthProgress...) sont inchangés.
//  - Salles et objets interactifs : mêmes cases, même fonctionnement qu'avant.
//  - Carte : 27 culs-de-sac (10 avant) et une boucle autour de chacune des 5 salles.
//  - Décor : cadavres humains et créatures (sans collision), 16 tableaux, 8 inscriptions,
//    ossements, housses, une mise en scène macabre différente par cul-de-sac, fausses sorties.
//  - Mouvement : pendus, chaînes, crochets, néon qui pend, ventilateurs, lampes suspendues.
//    Ce sont des clips d'animation créés par le générateur : aucun script d'exécution ajouté.
//  - Narration : panneau de scénario devant le spawn, panneau de félicitations à la sortie.
//  - Lisibilité : contour lumineux au sol et éclairage ciblé sur chaque objet interactif.
//  - Éclairage : salles bien éclairées (salle 5 comprise), chemin principal normal,
//    couloirs secondaires (boucles, culs-de-sac) plus sombres avec quelques néons morts.
//  - Un panneau d'instructions par salle (ce qu'il faut faire pour avancer).
//  - Conserve l'ajout du rôle 3 : murs, sols et plafonds sur le layer "walls" (HeadCollisionFade).
//  - Ne touche à rien hors de [Labyrinth_Root] : ni caméra, ni rig XR, ni joueur, ni sélection.
//    (Placer le joueur au spawn : menu Labyrinthe > 4, à lancer seulement si on le veut.)
// ============================================================================
public static partial class LabyrinthGenerator
{
    // ===================== DIMENSIONS (mètres) =====================
    private const float TILE = 2.4f;
    private const float WALL_H = 3.0f;
    private const float WALL_T = 0.2f;
    private const float SLAB_T = 0.2f;
    private const float PIT_DEPTH = 4.0f;
    private const float BRIDGE_W = 1.0f;
    private const float UV_DENSITY = 1f / TILE;

    private const float BASEBOARD_H = 0.10f, BASEBOARD_D = 0.015f;
    private const float RAIL_Y = 0.95f, RAIL_H = 0.06f, RAIL_D = 0.04f;
    private const float PARTITION_H = 1.1f, PARTITION_T = 0.15f;
    private const float DECOR_PILLAR = 0.6f;
    private const float DECAL_GAP = 0.005f; // écart des décalcomanies par rapport au support (évite le Z-fighting)

    // ===================== ÉCLAIRAGE (plus sombre qu'en V4) =====================
    private static readonly Color LIGHT_COLOR = new Color(1.0f, 0.88f, 0.68f); // fluorescent jauni, maladif
    private const float BAKED_INTENSITY = 0.85f, BAKED_RANGE = 5.5f;      // couloirs du chemin principal
    private const float ROOM_INTENSITY = 1.2f, ROOM_RANGE = 6.0f;         // salles : bien éclairées
    private const float DIM_INTENSITY = 0.45f, DIM_RANGE = 4.5f;          // couloirs secondaires : plus sombres
    private const float REALTIME_INTENSITY = 1.4f, REALTIME_RANGE = 7.0f;
    private const float DEAD_PANEL_CHANCE = 0.3f; // néons morts : seulement dans les couloirs secondaires

    private const string ROOT_NAME = "[Labyrinth_Root]";
    private const string GEN_DIR = "Assets/_Project/Generated";
    private const string CUSTOM_TEX_DIR = "Assets/_Project/Textures/Custom";

    // ========================================================================
    // CARTE : 50 rangées x 33 colonnes, 1 case = 2,4 m. Le Nord est en haut (+Z).
    // '#' plein          '.' sol
    // 'I' spawn          'K' niche de la clé       'S' serrure        '1' porte D1
    // 'A' cul-de-sac A   'F' fausse porte condamnée                    'X' cul-de-sac macabre (mise en scène automatique)
    // '2' levier         'B' cul-de-sac B (effondrement)              'G' grille D2
    // '3' plaque         'R' pierre               'C' cul-de-sac C    'H' grille D3
    // 'T' carrefour en T 'D' cul-de-sac D (stèle + lanterne)
    // '4' cylindre       'P' porte D4
    // 'O' fosse          '=' passerelle            '5' autel          'E' sortie
    // Progression imposée : Zone 1 (clé) -> D1 -> Zone 2 (levier) -> D2 -> Zone 3 (pierre sur la plaque)
    // -> D3 -> lanterne (cul-de-sac D) -> Zone 4 (cylindre) -> D4 -> Zone 5 (autel) -> sortie.
    // ========================================================================
    private static readonly string[] Map =
    {
        "#################################", // 00
        "##############..I.....X##########", // 01 Salle 1 - spawn
        "############K......#.############", // 02 niche de la clé (K)
        "##############..S....X###########", // 03 serrure (S)
        "##########X........##############", // 04
        "################1################", // 05 Porte D1
        "################.################", // 06
        "###A.....................F#######", // 07 couloir transversal : A | F
        "######.########.######.##########", // 08
        "######..........######...X#######", // 09
        "###X...###X####....X##.##########", // 10
        "######.########.######.##########", // 11
        "###........####........##########", // 12 Salle 2 (piliers)
        "###........####.###.#############", // 13
        "###.............###X#############", // 14
        "###....2...######################", // 15 levier (2)
        "#B.........######################", // 16 cul-de-sac B
        "###........############X#########", // 17
        "######.##.#############.#########", // 18
        "######G##X#####X###........######", // 19 Grille D2 | Salle 3 (bureaux)
        "######.########.###........H.####", // 20 Grille D3 (H)
        "######.....................#.####", // 21
        "########.###.######....3...#..X##", // 22 plaque (3)
        "########.###.######........#.####", // 23
        "#####X...###.######R.......#.####", // 24 pierre (R)
        "########.###.#########.#####..X##", // 25
        "########...............#####.####", // 26
        "##########.#####.###.###X###.####", // 27
        "##########X#####C###X###.###.####", // 28 cul-de-sac C
        "########################.###.####", // 29
        "##################D.........T####", // 30 cul-de-sac D (lanterne) | carrefour T
        "####################.##.####.####", // 31
        "####################X##.####.####", // 32
        "######################........###", // 33 Salle 4 (chaises, crochets)
        "######################..........#", // 34
        "######################....4...#.#", // 35 cylindre (4)
        "###################X..........#.#", // 36
        "######################..........#", // 37
        "######################........###", // 38
        "#########################P#######", // 39 Porte D4
        "#########################.#######", // 40
        "###################X.........####", // 41 Salle 5 - checkpoint
        "######################.......####", // 42
        "######################OOO=OOO####", // 43 fosse + passerelle
        "######################OOO=OOO####", // 44
        "####################.........####", // 45
        "####################.#...5....X##", // 46 autel (5)
        "####################.........####", // 47
        "#########################E#######", // 48 Sortie
        "#################################"  // 49
    };

    private const string DEAD_END_CHARS = "ABCDKFX";
    private const string GATE_CHARS = "1GHP";

    // ===================== THÈMES =====================
    private enum Theme { Classic, PillarHall, OfficePartitions, ChairHall, AmberDark }

    private class Room
    {
        public readonly string name, label; public readonly Theme theme;
        public readonly int rMin, rMax, cMin, cMax;
        public Room(string n, string l, Theme t, int r0, int r1, int c0, int c1) { name = n; label = l; theme = t; rMin = r0; rMax = r1; cMin = c0; cMax = c1; }
        public bool Contains(int r, int c) { return r >= rMin && r <= rMax && c >= cMin && c <= cMax; }
    }

    private static readonly Room[] Rooms =
    {
        new Room("Zone1_ChambreInitiale",    "Salle 1 - Chambre initiale",  Theme.Classic,           1,  4, 14, 18),
        new Room("Zone2_SalleAPiliers",      "Salle 2 - Salle à piliers",   Theme.PillarHall,       12, 17,  3, 10),
        new Room("Zone3_Bureaux",            "Salle 3 - Bureaux",           Theme.OfficePartitions, 19, 24, 19, 26),
        new Room("Zone4_SalleDesCrochets",   "Salle 4 - Salle des chaises", Theme.ChairHall,        33, 38, 22, 29),
        new Room("Zone5_Fosse",              "Salle 5 - Fosse",             Theme.AmberDark,        41, 47, 22, 28),
    };

    // Piliers décoratifs sur des SOMMETS de la grille (rangée de sommet, colonne de sommet)
    private static readonly Vector2Int[] DecorPillars =
    {
        new Vector2Int(14, 5), new Vector2Int(14, 7), new Vector2Int(14, 9),
        new Vector2Int(16, 5), new Vector2Int(16, 7), new Vector2Int(16, 9),
        new Vector2Int(46, 23), new Vector2Int(46, 28),
    };

    private struct Partition
    {
        public bool horizontal; public int line, from, to;
        public Partition(bool h, int l, int f, int t) { horizontal = h; line = l; from = f; to = t; }
    }
    private static readonly Partition[] Partitions =
    {
        new Partition(true, 23, 19, 21),  // accrochée au mur Ouest
        new Partition(true, 23, 25, 27),  // accrochée au mur Est
        new Partition(false, 24, 23, 25), // accrochée au mur Sud
    };

    private struct Spot
    {
        public int r, c; public Vector3 offset; public float yaw;
        public Spot(int r, int c, Vector3 o, float y) { this.r = r; this.c = c; offset = o; yaw = y; }
    }
    private static readonly Spot[] Chairs =
    {
        new Spot(34, 29, new Vector3( 0.8f, 0f, 0f), -90f),
        new Spot(37, 22, new Vector3(-0.8f, 0f, 0f),  90f),
        new Spot(38, 28, new Vector3(0f, 0f, -0.8f),   0f),
        new Spot(33, 25, new Vector3(0f, 0f,  0.8f), 180f),
    };
    private static readonly Spot[] Hooks =
    {
        new Spot(34, 22, new Vector3(-0.5f, 0f, 0.4f), 20f),
        new Spot(36, 29, new Vector3( 0.5f, 0f, 0f), -35f),
        new Spot(38, 23, new Vector3(0f, 0f, -0.5f),  70f),
        new Spot(35, 23, new Vector3(0.4f, 0f, 0.5f), 110f),
        new Spot(37, 27, new Vector3(-0.3f, 0f, -0.4f), 200f),
    };
    private static readonly Spot[] BodyBags =
    {
        new Spot(47, 27, new Vector3(0.3f, 0f, -0.55f), 90f),
        new Spot(13,  9, new Vector3(0.4f, 0f,  0.3f), 35f),
        new Spot(23, 21, new Vector3(0.3f, 0f, -0.3f), 20f),
    };

    // ----- Cadavres (jamais de collision) -----
    // Allongés : yaw = direction de la tête.
    private static readonly Spot[] HumansLying =
    {
        new Spot(13,  4, new Vector3( 0.3f, 0f,  0.2f),  40f),
        new Spot(20, 22, new Vector3( 0.0f, 0f,  0.3f), 110f),
        new Spot(24, 25, new Vector3(-0.2f, 0f, -0.3f), 200f),
        new Spot(36, 24, new Vector3( 0.2f, 0f,  0.0f),  75f),
        new Spot(42, 27, new Vector3( 0.0f, 0f,  0.2f), 310f),
        new Spot(47, 23, new Vector3( 0.0f, 0f, -0.4f),  95f),
        new Spot( 7, 10, new Vector3( 0.0f, 0f, -0.6f),  90f),
        new Spot(21, 14, new Vector3( 0.0f, 0f,  0.6f), 270f),
        new Spot(26, 17, new Vector3( 0.0f, 0f, -0.6f),  80f),
        new Spot(30, 22, new Vector3( 0.0f, 0f,  0.6f), 260f),
        new Spot( 9, 12, new Vector3( 0.0f, 0f,  0.6f),  95f),
    };
    // Adossés à un mur : yaw = direction du regard (le mur est derrière).
    private static readonly Spot[] HumansSitting =
    {
        new Spot( 2, 18, Vector3.zero, 270f),
        new Spot(17, 10, Vector3.zero,   0f),
        new Spot(35, 29, Vector3.zero, 270f),
        new Spot(19, 19, Vector3.zero,  90f),
        new Spot( 7, 24, Vector3.zero,   0f),
        new Spot(30, 26, Vector3.zero, 180f),
    };
    // Pendus (animés) : décalés vers un mur pour laisser le passage libre.
    private static readonly Spot[] HumansHanging =
    {
        new Spot(14, 13, new Vector3(0.0f, 0f,  0.7f), 180f),
        new Spot(33, 27, new Vector3(0.0f, 0f,  0.8f), 180f),
        new Spot(12, 10, new Vector3(0.7f, 0f,  0.7f), 225f),
        new Spot(26, 14, new Vector3(0.0f, 0f,  0.7f), 180f),
        new Spot(47, 28, new Vector3(0.7f, 0f, -0.7f), 315f),
    };
    // Monstres rampants morts au sol : yaw = direction de la tête.
    private static readonly Spot[] MonstersCrawling =
    {
        new Spot(16,  8, new Vector3(-0.3f, 0f, -0.4f),  30f),
        new Spot(22, 20, new Vector3( 0.0f, 0f,  0.3f),  80f),
        new Spot(38, 27, new Vector3( 0.0f, 0f,  0.0f), 200f),
        new Spot(21, 10, new Vector3( 0.0f, 0f, -0.4f),  90f),
        new Spot(30, 25, new Vector3( 0.0f, 0f,  0.4f), 270f),
    };
    // Grands monstres affaissés contre un mur : yaw = direction du regard.
    private static readonly Spot[] MonstersSlumped =
    {
        new Spot(45, 28, Vector3.zero, 270f),
        new Spot(12,  3, Vector3.zero,  90f),
        new Spot(24, 26, Vector3.zero, 270f),
    };
    // Monstres pendus par les pattes (animés).
    private static readonly Spot[] MonstersHanging =
    {
        new Spot(19, 26, new Vector3( 0.6f, 0f, 0.6f), 225f),
        new Spot(42, 22, new Vector3(-0.6f, 0f, 0.0f),  90f),
        new Spot(33, 29, new Vector3( 0.6f, 0f, 0.6f), 225f),
    };
    // Mécanismes animés : ventilateurs de plafond et lampes suspendues qui se balancent.
    private static readonly Spot[] Fans =
    {
        new Spot(21, 22, Vector3.zero, 0f), new Spot(14, 7, Vector3.zero, 0f), new Spot(35, 24, Vector3.zero, 0f),
    };
    private static readonly Spot[] SwingLamps =
    {
        new Spot(36, 27, Vector3.zero, 0f), new Spot(21, 12, Vector3.zero, 0f),
        new Spot( 7,  6, Vector3.zero, 0f), new Spot(30, 23, Vector3.zero, 0f),
    };

    // Mises en scène des culs-de-sac 'X' (attribuées dans l'ordre de la carte)
    private const int STAGINGS = 7;   // 0 pendu, 1 adossé, 2 monstre, 3 ossements, 4 fausse sortie, 5 monstre pendu, 6 lutte
    private const int FALSE_EXIT = 4;

    // Inscriptions en lettres de sang. Chaque cul-de-sac 'X' en reçoit une automatiquement ;
    // la liste ci-dessous ajoute celles des salles et des couloirs (mur Nord de la case).
    private static readonly string[] Messages =
    {
        "PAS ICI", "IL TE VOIT", "SORS", "NE TE\nRETOURNE PAS",
        "FUIS", "TROP TARD", "ILS ONT FAIM", "DERRIERE TOI",
    };
    private struct Writing { public int r, c, message; public Writing(int r, int c, int m) { this.r = r; this.c = c; message = m; } }
    private static readonly Writing[] Writings =
    {
        new Writing(7, 3, 0), new Writing(28, 16, 2),      // culs-de-sac A et C
        new Writing(1, 16, 7),                              // derrière le joueur, au spawn
        new Writing(12, 5, 4), new Writing(19, 21, 6), new Writing(33, 26, 5), new Writing(41, 23, 3), // salles 2 à 5
        new Writing(7, 12, 5), new Writing(21, 9, 6), new Writing(30, 21, 4), new Writing(26, 15, 2), // couloirs
    };

    // Texte du panneau de départ et du panneau de fin (majuscules sans accents : police tracée par le générateur)
    private static readonly string[] StoryLines =
    {
        "TU TE REVEILLES ICI, SEUL.",
        "PERSONNE N'EN EST SORTI.",
        "",
        "POUR T'ECHAPPER :",
        "1. PORTE LA CLE A LA SERRURE",
        "2. ABAISSE LE LEVIER",
        "3. LA PIERRE SUR LA PLAQUE",
        "4. PRENDS LA LANTERNE",
        "5. TOURNE LE CYLINDRE",
        "6. LA LANTERNE SUR L'AUTEL",
        "",
        "TRAVERSE LES 5 SALLES.",
        "SUIS LES TRAINEES DE SANG.",
        "",
        "NE TE RETOURNE PAS.",
    };
    // Panneau d'instructions de chaque salle : case contre un mur, direction du mur (rangée, colonne), titre, lignes.
    // Majuscules sans accents (police tracée par le générateur).
    private struct RoomSign
    {
        public int r, c, wallDr, wallDc; public string title; public string[] lines;
        public RoomSign(int r, int c, int dr, int dc, string t, params string[] l) { this.r = r; this.c = c; wallDr = dr; wallDc = dc; title = t; lines = l; }
    }
    private static readonly RoomSign[] RoomSigns =
    {
        new RoomSign( 3, 14, 0, -1, "SALLE 1 - LE REVEIL",
            "LA PORTE DU SUD EST", "VERROUILLEE.", "", "LA CLE EST DANS LA NICHE", "A L'OUEST, SOUS LE NEON.", "", "POSE-LA SUR LE SOCLE", "DE LA SERRURE."),
        new RoomSign(12,  7, -1, 0, "SALLE 2 - LES PILIERS",
            "TROUVE LE PUPITRE AU", "MILIEU DE LA SALLE.", "", "ABAISSE LE LEVIER :", "LA GRILLE DU SUD", "REMONTERA."),
        new RoomSign(19, 24, -1, 0, "SALLE 3 - LES BUREAUX",
            "LA GRILLE A L'EST NE", "RESTE OUVERTE QUE SI LA", "PLAQUE EST CHARGEE.", "", "POUSSE LA PIERRE DU COIN", "SUD-OUEST SUR LA PLAQUE."),
        new RoomSign(35, 22, 0, -1, "SALLE 4 - LES CROCHETS",
            "AS-TU PRIS LA LANTERNE ?", "ELLE EST A L'OUEST DU", "CARREFOUR. GARDE-LA.", "", "TOURNE LE CYLINDRE :", "LA PORTE DU SUD S'OUVRE."),
        new RoomSign(41, 26, -1, 0, "SALLE 5 - LA FOSSE",
            "NE TOMBE PAS : SUIS", "LA PASSERELLE.", "", "POSE LA LANTERNE", "SUR L'AUTEL.", "", "LA SORTIE S'OUVRE QUAND", "LES 10 LAMPES SONT VERTES."),
    };
    private static readonly HashSet<Vector2Int> _signCells = new HashSet<Vector2Int>();
    private static readonly HashSet<Vector2Int> _mainPath = new HashSet<Vector2Int>();   // chemin le plus court spawn -> sortie

    private static readonly string[] BravoLines =
    {
        "TU ES SORTI DU",
        "LABYRINTHE D'ECHO",
        "",
        "5 SALLES TRAVERSEES",
        "5 EPREUVES REUSSIES",
        "",
        "TU AS SURVECU.",
    };

    // ===================== ÉTAT INTERNE =====================
    private class Kit { public Theme theme; public Material wall, floor, ceiling, trim; public bool rail, outlets; }
    private enum Kind { Structure, Detail, Dynamic }

    private static float _xOrigin, _zOrigin;
    private static System.Random _rng;
    private static readonly Dictionary<string, Mesh> _meshCache = new Dictionary<string, Mesh>();
    private static readonly Dictionary<Transform, Dictionary<string, Transform>> _groups = new Dictionary<Transform, Dictionary<string, Transform>>();
    private static readonly Dictionary<string, int> _portraitCount = new Dictionary<string, int>();
    private static readonly Dictionary<string, AnimationClip> _clips = new Dictionary<string, AnimationClip>();
    private static readonly Dictionary<Vector2Int, int> _xIndex = new Dictionary<Vector2Int, int>();     // numéro de chaque cul-de-sac 'X'
    private static readonly HashSet<Vector2Int> _writingNorth = new HashSet<Vector2Int>();               // cases dont le mur Nord porte une inscription
    private static Transform _decorRoot, _lightsRoot;
    private static bool _baked;
    private static Dictionary<Theme, Kit> _kits;
    private static bool[,] _hW, _vW; private static int[,] _hS, _vS;
    private static Material _matProp, _matDoor, _matGrille, _matSpawn, _matExit, _matIndicator,
        _matPanelOn, _matPanelOff, _matRail, _matOutlet, _matChairWood, _matChairSeat, _matStripe, _matStone,
        _matDecal, _matWriting, _matPortrait, _matFrame, _matBlood, _matChain, _matBag,
        _matSkin, _matCloth, _matShirt, _matMonster, _matBone, _matEye, _matRope, _matHighlight, _matStoneGlow,
        _matStory, _matBravo, _matSign;
    private static Material[] _roomSignMats;

    // Atlas de décalcomanies 4 x 4 (index : 0-3 éclaboussures, 4-5 coulures, 6-7 mains, 8-9 traînées,
    // 10-11 flaques, 12 griffures, 13 crasse, 14-15 éclaboussures fines)
    private const int DECAL_COLS = 4;

    private static int Rows { get { return Map.Length; } }
    private static int Cols { get { return Map[0].Length; } }

    // ========================================================================
    // MENUS
    // ========================================================================
    [MenuItem("Labyrinthe/1. Générer (éclairage baké - recommandé Quest)", false, 1)]
    public static void GenerateBaked() { Build(true); }

    [MenuItem("Labyrinthe/2. Générer (aperçu rapide - éclairage temps réel)", false, 2)]
    public static void GeneratePreview() { Build(false); }

    [MenuItem("Labyrinthe/4. Placer le joueur sur le spawn", false, 21)]
    public static void PlacePlayerMenu()
    {
        GameObject spawn = GameObject.Find("Entry_Spawn_Zone");
        if (spawn == null)
        {
            EditorUtility.DisplayDialog("Labyrinthe", "Génère d'abord le labyrinthe : le spawn (Entry_Spawn_Zone) est introuvable.", "OK");
            return;
        }
        PlacePlayerAtSpawn(spawn.transform.position, spawn.transform.rotation);
    }

    [MenuItem("Labyrinthe/3. Valider la topologie", false, 20)]
    public static void ValidateMenu() { RunTopologyChecks(true); }

    // ========================================================================
    // GÉNÉRATION
    // ========================================================================
    private static void Build(bool baked)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Labyrinthe", "Arrête le mode Play avant de générer : tout ce qui est fait en Play est annulé à l'arrêt.", "OK");
            return;
        }
        if (!RunTopologyChecks(false))
        {
            EditorUtility.DisplayDialog("Labyrinthe", "La carte contient des erreurs (détail dans la Console).\nGénération annulée.", "OK");
            return;
        }

        _meshCache.Clear();
        _groups.Clear();
        _portraitCount.Clear();
        _clips.Clear();
        _baked = baked;
        _xIndex.Clear();
        for (int r = 0; r < Rows; r++)
            for (int c = 0; c < Cols; c++)
                if (Map[r][c] == 'X') _xIndex[new Vector2Int(r, c)] = _xIndex.Count;
        _mainPath.Clear();
        foreach (Vector2Int p in ShortestPath(FindCell('I'), FindCell('E'))) _mainPath.Add(p);
        _signCells.Clear();
        foreach (RoomSign rs in RoomSigns) _signCells.Add(new Vector2Int(rs.r, rs.c));
        _writingNorth.Clear();
        foreach (Writing w in Writings)
            if (DEAD_END_CHARS.IndexOf(Map[w.r][w.c]) < 0) _writingNorth.Add(new Vector2Int(w.r, w.c));
        _rng = new System.Random(4900); // graine fixe : même décor à chaque génération
        _xOrigin = -(Cols * TILE) * 0.5f + TILE * 0.5f;
        _zOrigin = (Rows * TILE) * 0.5f - TILE * 0.5f;

        List<Camera> camerasBefore = CamerasOutside(FindRootIncludingInactive());
        GameObject existing = FindRootIncludingInactive();
        if (existing != null)
        {
            RescuePlayerObjects(existing.transform); // un rig ou une caméra rangé par erreur dans le niveau n'est jamais effacé
            Undo.DestroyObjectImmediate(existing);
        }

        EnsureFolder(GEN_DIR + "/Textures");
        EnsureFolder(GEN_DIR + "/Materials");
        EnsureFolder(GEN_DIR + "/Meshes");
        EnsureFolder(GEN_DIR + "/Animations");
        EnsureFolder(CUSTOM_TEX_DIR);
        CreateMaterials();
        ApplyAssetMaterials(); // Poly Haven : surfaces par salle, portes, métal rouillé (habillage, voir LabyrinthGenerator.Habillage.cs)

        GameObject root = new GameObject(ROOT_NAME);
        Undo.RegisterCreatedObjectUndo(root, "Générer Labyrinthe v3");
        Transform walls = Group("Walls", root.transform);
        Transform floors = Group("Floors", root.transform);
        Transform ceilings = Group("Ceilings", root.transform);
        Transform decor = Group("Decor", root.transform);
        Transform gore = Group("Gore", root.transform);
        Transform lights = Group("Lights", root.transform);
        Transform triggers = Group("Triggers", root.transform);
        _decorRoot = decor;
        _lightsRoot = lights;

        LabyrinthInteractable doorD1 = null, grilleD2 = null, grilleD3 = null, doorD4 = null;
        LabyrinthInteractable lockZ1 = null, leverZ2 = null, plateZ3 = null, cylinderZ4 = null, altarZ5 = null, exitZone = null;
        Transform exitRoot = null;

        // ---------------- PASSE 1 : cases ----------------
        for (int r = 0; r < Rows; r++)
        {
            for (int c = 0; c < Cols; c++)
            {
                if (!IsWalkable(r, c)) continue;

                char ch = Map[r][c];
                string zone = ZoneName(r, c);
                Kit kit = KitAt(r, c);
                Vector3 cc = CellCenter(r, c);
                Transform dG = Sub(decor, zone);
                Transform gG = Sub(gore, zone);

                if (ch == '=')
                    CreateBox($"Bridge_{r}_{c}", cc + new Vector3(0f, -SLAB_T * 0.5f, 0f), new Vector3(BRIDGE_W, SLAB_T, TILE), Sub(floors, zone), _matProp, Kind.Structure);
                else if (ch != 'O')
                    CreateBox($"Floor_{r}_{c}", cc + new Vector3(0f, -SLAB_T * 0.5f, 0f), new Vector3(TILE, SLAB_T, TILE), Sub(floors, zone), kit.floor, Kind.Structure);

                CreateBox($"Ceiling_{r}_{c}", cc + new Vector3(0f, WALL_H + SLAB_T * 0.5f, 0f), new Vector3(TILE, SLAB_T, TILE), Sub(ceilings, zone), kit.ceiling, Kind.Structure);

                BuildCeilingLight(r, c, ch, cc, kit, Sub(lights, zone), baked);

                // Flaques de sang éparses (davantage dans les culs-de-sac)
                bool deadEnd = DEAD_END_CHARS.IndexOf(ch) >= 0;
                if (ch != 'O' && ch != '=' && GATE_CHARS.IndexOf(ch) < 0 && _rng.NextDouble() < (deadEnd ? 0.8 : 0.10))
                {
                    float s = 0.8f + (float)_rng.NextDouble() * 0.9f;
                    Vector3 off = new Vector3((float)(_rng.NextDouble() - 0.5) * 1.0f, 0f, (float)(_rng.NextDouble() - 0.5) * 1.0f);
                    FloorDecal($"Flaque_{r}_{c}", cc + off, RandomFlatDir(), s, s, 10 + _rng.Next(2), gG);
                }

                switch (ch)
                {
                    case 'I': BuildSpawn(cc, triggers); break;
                    case 'E': exitZone = BuildExit(r, c, cc, triggers); exitRoot = exitZone.transform; break;
                    case 'K': BuildKeyNiche(r, c, cc, dG, triggers); break;
                    case 'S': lockZ1 = BuildReceptacle("Zone1_Serrure", "Zone1", cc + new Vector3(-0.75f, 0f, 0f), "Key", triggers); break;
                    case '1': doorD1 = BuildDoorway("Porte_D1", "Zone1", r, c, cc, Sub(walls, zone), triggers, false, lights, baked); break;
                    case 'G': grilleD2 = BuildDoorway("Grille_D2", "Zone2", r, c, cc, Sub(walls, zone), triggers, true, lights, baked); break;
                    case 'H': grilleD3 = BuildDoorway("Grille_D3", "Zone3", r, c, cc, Sub(walls, zone), triggers, true, lights, baked); break;
                    case 'P': doorD4 = BuildDoorway("Porte_D4", "Zone4", r, c, cc, Sub(walls, zone), triggers, false, lights, baked); break;
                    case 'A': BuildRubble(r, c, cc, dG); break;
                    case 'F': BuildSealedDoor(r, c, cc, dG); break;
                    case 'B': BuildCollapse(r, c, cc, dG, kit); break;
                    case 'C':
                        Vector3 backC = DeadEndBackDirection(r, c);
                        BuildChair("CulDeSacC_Chaise_FaceAuMur", cc + backC * 0.6f, Quaternion.LookRotation(backC).eulerAngles.y, dG);
                        BuildNoose("CulDeSacC_Noeud_Coulant", cc + backC * 0.6f, gG);
                        break;
                    case 'X': BuildMacabreDeadEnd(r, c, cc, gG); break;
                    case 'D': BuildSteleAndLantern(r, c, cc, dG, triggers); break;
                    case '2': leverZ2 = BuildLever("Zone2_Levier", "Zone2", cc, triggers, false); break;
                    case '3': plateZ3 = BuildPlate(cc, triggers); break;
                    case 'R': BuildStone(cc, triggers); break;
                    case '4': cylinderZ4 = BuildLever("Zone4_Cylindre", "Zone4", cc, triggers, true); break;
                    case '5': altarZ5 = BuildReceptacle("Zone5_Autel_Lanterne", "Zone5", cc + new Vector3(-0.7f, 0f, 0f), "Lanterne", triggers); break;
                }
            }
        }

        // Chaînage : chaque interrupteur ouvre SON obstacle. L'autel ne touche pas la sortie :
        // c'est LabyrinthProgress qui l'ouvre quand TOUT est fait.
        if (lockZ1 != null) lockZ1.linkedTarget = doorD1;
        if (leverZ2 != null) leverZ2.linkedTarget = grilleD2;
        if (plateZ3 != null) plateZ3.linkedTarget = grilleD3;
        if (cylinderZ4 != null) cylinderZ4.linkedTarget = doorD4;

        // ---------------- PASSE 2 : murs + gore mural + portraits ----------------
        ComputeWallEdges();
        BuildWalls(walls, gore, decor);

        // ---------------- PASSE 3 : décor des salles ----------------
        BuildDecorPillars(decor);
        BuildPartitions(decor);
        DressRooms(decor, walls, floors, lights); // meubles et objets Poly Haven des 5 salles
        DressCorridors(decor);                    // caméras de surveillance sur le chemin principal
        for (int i = 0; i < Chairs.Length; i++)
        {
            Spot s = Chairs[i];
            if (!DressChair(s, i, Sub(decor, ZoneName(s.r, s.c))))
                BuildChair($"Chaise_{s.r}_{s.c}", CellCenter(s.r, s.c) + s.offset, s.yaw, Sub(decor, ZoneName(s.r, s.c)));
        }
        foreach (Writing w in Writings) BuildWriting(w, Sub(gore, ZoneName(w.r, w.c)));
        for (int i = 0; i < RoomSigns.Length; i++) BuildRoomSign(i);
        foreach (Spot s in BodyBags) BuildBodyBag($"Housse_{s.r}_{s.c}", CellCenter(s.r, s.c) + s.offset, s.yaw, Sub(gore, ZoneName(s.r, s.c)));

        // Cadavres (aucune collision) et objets animés
        for (int i = 0; i < Hooks.Length; i++) BuildHook(Hooks[i], Sub(gore, ZoneName(Hooks[i].r, Hooks[i].c)), i);
        for (int i = 0; i < HumansLying.Length; i++)
        {
            Spot s = HumansLying[i];
            BuildLyingHuman($"Cadavre_Allonge_{i}", CellCenter(s.r, s.c) + s.offset, Quaternion.Euler(0f, s.yaw, 0f) * Vector3.forward, i % 3 == 1, Sub(gore, ZoneName(s.r, s.c)), i);
        }
        for (int i = 0; i < HumansSitting.Length; i++)
        {
            Spot s = HumansSitting[i];
            Vector3 fwd = Quaternion.Euler(0f, s.yaw, 0f) * Vector3.forward;
            if (SpecialSitting(i, Sub(gore, ZoneName(s.r, s.c)))) continue; // sur le canapé (salle 1), sur un bureau (salle 3)
            BuildSittingHuman($"Cadavre_Adosse_{i}", CellCenter(s.r, s.c) - fwd * 0.98f + s.offset, s.yaw, Sub(gore, ZoneName(s.r, s.c)), i);
        }
        for (int i = 0; i < HumansHanging.Length; i++)
        {
            Spot s = HumansHanging[i];
            BuildHangingHuman($"Pendu_{i}", CellCenter(s.r, s.c) + s.offset, s.yaw, Sub(gore, ZoneName(s.r, s.c)), i);
        }
        for (int i = 0; i < MonstersCrawling.Length; i++)
        {
            Spot s = MonstersCrawling[i];
            float scale = RoomAt(s.r, s.c) != null ? 1f : 0.75f; // plus petits dans les couloirs : le passage reste dégagé
            if (i == 0 && LivingCrawler($"Monstre_Rampant_Vivant_{i}", CellCenter(s.r, s.c) + s.offset, Sub(gore, ZoneName(s.r, s.c)))) continue; // salle 2 : rampe entre les piliers
            BuildMonsterCrawler($"Monstre_Rampant_{i}", CellCenter(s.r, s.c) + s.offset, s.yaw, scale, Sub(gore, ZoneName(s.r, s.c)), i);
        }
        for (int i = 0; i < MonstersSlumped.Length; i++)
        {
            Spot s = MonstersSlumped[i];
            Vector3 fwd = Quaternion.Euler(0f, s.yaw, 0f) * Vector3.forward;
            BuildMonsterSlumped($"Monstre_Adosse_{i}", CellCenter(s.r, s.c) - fwd * 0.98f + s.offset, s.yaw, Sub(gore, ZoneName(s.r, s.c)));
        }
        for (int i = 0; i < MonstersHanging.Length; i++)
        {
            Spot s = MonstersHanging[i];
            BuildHangingMonster($"Monstre_Pendu_{i}", CellCenter(s.r, s.c) + s.offset, s.yaw, Sub(gore, ZoneName(s.r, s.c)), i);
        }
        for (int i = 0; i < Fans.Length; i++)
            BuildFan($"Ventilateur_{i}", CellCenter(Fans[i].r, Fans[i].c), Sub(decor, ZoneName(Fans[i].r, Fans[i].c)), i);
        for (int i = 0; i < SwingLamps.Length; i++)
            BuildSwingLamp($"Lampe_Suspendue_{i}", CellCenter(SwingLamps[i].r, SwingLamps[i].c), Sub(lights, ZoneName(SwingLamps[i].r, SwingLamps[i].c)), i);
        BuildPathCues(Group("Indices_Sortie", gore));

        // ---------------- PASSE 4 : progression, fosse, environnement ----------------
        BuildProgress(triggers, exitZone, exitRoot, lockZ1, leverZ2, plateZ3, cylinderZ4, altarZ5);
        BuildPit(Sub(walls, "Zone5_Fosse"), triggers);
        BuildLightProbes(lights);
        ConfigureEnvironment(baked);
        ApplyAmbiance();
        AddTeleportationArea(floors);
        BuildAudio(root.transform); // sons : pas, portes, ambiances, frayeurs (LabyrinthGenerator.Audio.cs)

        // Murs, sols et plafonds sur le layer "walls" (utilisé par HeadCollisionFade, rôle 3)
        int wallsLayer = LayerMask.NameToLayer("walls");
        if (wallsLayer >= 0)
        {
            foreach (string groupName in new[] { "Walls", "Floors", "Ceilings" })
            {
                Transform group = root.transform.Find(groupName);
                if (group == null) continue;
                foreach (Transform t in group.GetComponentsInChildren<Transform>(true))
                    t.gameObject.layer = wallsLayer;
            }
        }
        else
        {
            Debug.LogWarning("[Labyrinthe] Layer 'walls' introuvable : le fondu au noir ne fonctionnera pas.");
        }

        ReportCameras(camerasBefore);

        if (!Application.isPlaying)
        {
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(root.scene);
        }

        Debug.Log("<color=cyan>[Labyrinthe v3] Génération terminée" +
                  (baked ? " - lance maintenant Window > Rendering > Lighting > Generate Lighting." : " (aperçu temps réel, ne pas utiliser pour le build Quest).") +
                  "</color>");
    }

    // ========================================================================
    // PROGRESSION : volumes de salle + objectifs + lampes sur l'arche de sortie
    // ========================================================================
    private static void BuildProgress(Transform triggers, LabyrinthInteractable exitZone, Transform exitRoot,
        LabyrinthInteractable lockZ1, LabyrinthInteractable leverZ2, LabyrinthInteractable plateZ3,
        LabyrinthInteractable cylinderZ4, LabyrinthInteractable altarZ5)
    {
        GameObject go = new GameObject("Labyrinth_Progress");
        go.transform.SetParent(triggers);
        LabyrinthProgress progress = go.AddComponent<LabyrinthProgress>();
        progress.exitZone = exitZone;

        Vector2Int spawn = FindCell('I');
        foreach (Room room in Rooms)
        {
            GameObject vol = new GameObject($"Volume_{room.name}");
            vol.transform.SetParent(go.transform);
            Vector3 a = CellCenter(room.rMin, room.cMin), b = CellCenter(room.rMax, room.cMax);
            vol.transform.position = (a + b) * 0.5f;
            BoxCollider box = vol.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(0f, 1.4f, 0f);
            box.size = new Vector3((room.cMax - room.cMin + 1) * TILE - 0.4f, 2.8f, (room.rMax - room.rMin + 1) * TILE - 0.4f);
            LabyrinthInteractable li = vol.AddComponent<LabyrinthInteractable>();
            li.role = InteractableRole.RoomVolume;
            li.zoneIdentifier = room.name;
            li.isActivated = room.Contains(spawn.x, spawn.y); // le joueur apparaît dans la salle 1
            progress.objectives.Add(new LabyrinthProgress.Objective { label = "Traverser : " + room.label, source = li });
        }

        progress.objectives.Add(new LabyrinthProgress.Objective { label = "Poser la clé dans la serrure (salle 1)", source = lockZ1 });
        progress.objectives.Add(new LabyrinthProgress.Objective { label = "Abaisser le levier (salle 2)", source = leverZ2 });
        progress.objectives.Add(new LabyrinthProgress.Objective { label = "Lester la plaque avec la pierre (salle 3)", source = plateZ3 });
        progress.objectives.Add(new LabyrinthProgress.Objective { label = "Aligner le cylindre (salle 4)", source = cylinderZ4 });
        progress.objectives.Add(new LabyrinthProgress.Objective { label = "Déposer la lanterne sur l'autel (salle 5)", source = altarZ5 });

        // Une lampe par objectif sous le bandeau de l'arche, face au joueur qui arrive
        if (exitRoot == null) return;
        Vector2Int e = FindCell('E');
        Vector3 back = DeadEndBackDirection(e.x, e.y);
        bool acrossX = Mathf.Abs(back.z) > 0.5f;
        Vector3 cc = exitRoot.position;
        int n = progress.objectives.Count;
        float step = 0.17f, start = -step * (n - 1) * 0.5f;
        CreateBox("Progression_Panneau", cc + Vector3.up * 2.24f - back * 0.03f, acrossX ? new Vector3(1.9f, 0.14f, 0.04f) : new Vector3(0.04f, 0.14f, 1.9f), exitRoot, _matProp, Kind.Dynamic, false);
        for (int i = 0; i < n; i++)
        {
            float along = start + i * step;
            Vector3 pos = cc + Vector3.up * 2.24f - back * 0.06f + (acrossX ? new Vector3(along, 0f, 0f) : new Vector3(0f, 0f, along));
            GameObject lamp = CreateBox($"Progression_Lampe_{i + 1}", pos, new Vector3(0.09f, 0.07f, 0.09f), exitRoot, _matIndicator, Kind.Dynamic, false);
            progress.objectives[i].lamp = lamp.GetComponent<Renderer>();
        }
    }

    // ========================================================================
    // INDICES : traînées de sang au sol sur le chemin le plus court vers la sortie,
    // uniquement aux carrefours et aux sorties de salle (discret, mais cohérent).
    // ========================================================================
    private static void BuildPathCues(Transform parent)
    {
        List<Vector2Int> path = ShortestPath(FindCell('I'), FindCell('E'));
        for (int i = 0; i < path.Count - 1; i++)
        {
            Vector2Int cur = path[i], next = path[i + 1];
            Room here = RoomAt(cur.x, cur.y);
            bool junction = here == null && PassableNeighbourCount(cur.x, cur.y) >= 3;
            bool leavingRoom = here != null && RoomAt(next.x, next.y) != here;
            if (!junction && !leavingRoom) continue;

            Vector3 dir = new Vector3(next.y - cur.y, 0f, -(next.x - cur.x)); // rangée +1 = Sud = -Z
            Vector3 side = Vector3.Cross(Vector3.up, dir) * ((float)(_rng.NextDouble() - 0.5) * 0.5f);
            FloorDecal($"Indice_Trainee_{cur.x}_{cur.y}", CellCenter(cur.x, cur.y) + dir * 0.55f + side, dir, 0.45f, 1.5f, 8 + _rng.Next(2), parent);
        }
    }

    private static List<Vector2Int> ShortestPath(Vector2Int start, Vector2Int goal)
    {
        Dictionary<Vector2Int, Vector2Int> prev = new Dictionary<Vector2Int, Vector2Int>();
        Queue<Vector2Int> q = new Queue<Vector2Int>();
        q.Enqueue(start);
        prev[start] = start;
        while (q.Count > 0)
        {
            Vector2Int cur = q.Dequeue();
            if (cur == goal) break;
            foreach (Vector2Int n in Neighbours(cur))
                if (IsPassable(n.x, n.y) && !prev.ContainsKey(n)) { prev[n] = cur; q.Enqueue(n); }
        }
        List<Vector2Int> path = new List<Vector2Int>();
        if (!prev.ContainsKey(goal)) return path;
        for (Vector2Int p = goal; p != start; p = prev[p]) path.Add(p);
        path.Add(start);
        path.Reverse();
        return path;
    }

    private static int PassableNeighbourCount(int r, int c)
    {
        int n = 0;
        foreach (Vector2Int p in Neighbours(new Vector2Int(r, c))) if (IsPassable(p.x, p.y)) n++;
        return n;
    }

    // ========================================================================
    // ÉCLAIRAGE DES CASES
    // ========================================================================
    private static void BuildCeilingLight(int r, int c, char ch, Vector3 cc, Kit kit, Transform group, bool baked)
    {
        bool isDoor = GATE_CHARS.IndexOf(ch) >= 0;
        bool deadEnd = DEAD_END_CHARS.IndexOf(ch) >= 0;
        bool panelHere = deadEnd || (((r + c) % 2 == 0) && !isDoor);
        if (!panelHere) return;

        // Culs-de-sac 'X' : 0 = néon qui vacille (temps réel), 1 = veilleuse rouge (bakée), 2 = lueur verte de fausse sortie
        int mode = 0;
        if (ch == 'X')
        {
            int i = _xIndex[new Vector2Int(r, c)];
            mode = i % STAGINGS == FALSE_EXIT ? 2 : (i % 3 == 0 ? 0 : 1);
        }

        // Salles : toujours éclairées. Chemin principal : éclairé. Couloirs secondaires : plus sombres, quelques néons morts.
        bool inRoom = RoomAt(r, c) != null;
        bool dimCorridor = !inRoom && !deadEnd && !_mainPath.Contains(new Vector2Int(r, c));
        bool dead = mode == 1 || (dimCorridor && _rng.NextDouble() < DEAD_PANEL_CHANCE);
        Vector3 panelPos = cc + new Vector3(0f, WALL_H - 0.005f, 0.3f);
        CeilingPanel(r, c, panelPos, group, dead); // néon Poly Haven (dalle procédurale si absent)

        if (mode == 1)
        {
            // Veilleuse de secours rouge en haut du mur du fond (bakée : aucun coût pendant le jeu)
            Vector3 back = DeadEndBackDirection(r, c);
            Vector3 lampPos = cc + back * (TILE * 0.5f - WALL_T * 0.5f - 0.05f) + Vector3.up * 2.62f;
            CreateBox($"Veilleuse_{r}_{c}", lampPos, new Vector3(0.14f, 0.08f, 0.14f), group, _matIndicator, Kind.Detail, false);
            NewLight($"Light_{r}_{c}", lampPos - back * 0.3f + Vector3.down * 0.2f, group, new Color(1f, 0.14f, 0.08f), 0.8f, 4.5f, baked);
            return;
        }
        if (dead) return;
        if (!baked && !deadEnd && (r + c) % 4 != 0) return; // aperçu : une lumière sur deux

        Vector3 lightPos = panelPos + Vector3.down * 0.3f;
        if (!deadEnd)
        {
            float intensity = (inRoom ? ROOM_INTENSITY : dimCorridor ? DIM_INTENSITY : BAKED_INTENSITY) * RoomLightFactor(r, c);
            float range = inRoom ? ROOM_RANGE : dimCorridor ? DIM_RANGE : BAKED_RANGE;
            if (!baked) { intensity *= REALTIME_INTENSITY / BAKED_INTENSITY; range += 1f; }
            NewLight($"Light_{r}_{c}", lightPos, group, inRoom ? RoomLightColor(r, c) : LIGHT_COLOR, intensity, range, baked);
            return;
        }

        // Cul-de-sac : lumière temps réel qui vacille
        Light l = NewLight($"Light_{r}_{c}", lightPos, group, mode == 2 ? new Color(0.25f, 1f, 0.4f) : LIGHT_COLOR, mode == 2 ? 1.2f : 0.9f, 5.0f, false);
        LabyrinthInteractable flicker = l.gameObject.AddComponent<LabyrinthInteractable>();
        flicker.role = InteractableRole.FlickeringLight;
        flicker.zoneIdentifier = ZoneName(r, c);
        flicker.associatedLight = l;
    }

    // ========================================================================
    // MURS : longs pans fusionnés + piliers d'angle + plinthes / rampes / prises + gore + portraits
    // ========================================================================
    private static void ComputeWallEdges()
    {
        _hW = new bool[Rows + 1, Cols]; _hS = new int[Rows + 1, Cols];
        for (int vr = 0; vr <= Rows; vr++)
            for (int c = 0; c < Cols; c++)
            {
                bool n = IsWalkable(vr - 1, c), s = IsWalkable(vr, c);
                if (n != s) { _hW[vr, c] = true; _hS[vr, c] = n ? 1 : -1; }
            }

        _vW = new bool[Rows, Cols + 1]; _vS = new int[Rows, Cols + 1];
        for (int r = 0; r < Rows; r++)
            for (int vc = 0; vc <= Cols; vc++)
            {
                bool w = IsWalkable(r, vc - 1), e = IsWalkable(r, vc);
                if (w != e) { _vW[r, vc] = true; _vS[r, vc] = e ? 1 : -1; }
            }
    }

    private static void BuildWalls(Transform wallsRoot, Transform goreRoot, Transform decorRoot)
    {
        Dictionary<Vector2Int, Vector2Int> pillars = new Dictionary<Vector2Int, Vector2Int>();

        // --- Pans horizontaux (orientés Est-Ouest) ---
        for (int vr = 0; vr <= Rows; vr++)
        {
            int c = 0;
            while (c < Cols)
            {
                if (!_hW[vr, c]) { c++; continue; }
                int side = _hS[vr, c];
                int cellRow = side > 0 ? vr - 1 : vr;
                string zone = ZoneName(cellRow, c);
                bool pit = IsPit(cellRow, c);
                int start = c;
                Kit runKit = KitAt(cellRow, c);
                while (c < Cols && _hW[vr, c] && _hS[vr, c] == side && ZoneName(cellRow, c) == zone && IsPit(cellRow, c) == pit && KitAt(cellRow, c) == runKit) c++;
                int end = c;

                Kit kit = KitAt(cellRow, start);
                float x0 = VX(start), x1 = VX(end), z = VZ(vr);
                CreateBox($"Wall_H_{vr}_{start}-{end}", new Vector3((x0 + x1) * 0.5f, WALL_H * 0.5f, z),
                    new Vector3(x1 - x0 - WALL_T, WALL_H, WALL_T), Sub(wallsRoot, zone), kit.wall, Kind.Structure);

                AddPillar(pillars, vr, start, cellRow, start);
                AddPillar(pillars, vr, end, cellRow, end - 1);
                if (pit) continue;

                int typeS = HorizontalEndType(vr, start, side, true);
                int typeE = HorizontalEndType(vr, end, side, false);
                float faceZ = z + side * WALL_T * 0.5f;
                Transform g = Sub(wallsRoot, zone);
                AddTrimH(g, kit.trim, x0, x1, typeS, typeE, faceZ, side, BASEBOARD_H * 0.5f, BASEBOARD_H, BASEBOARD_D, $"Baseboard_H_{vr}_{start}");
                if (kit.rail) AddTrimH(g, _matRail, x0, x1, typeS, typeE, faceZ, side, RAIL_Y, RAIL_H, RAIL_D, $"Rail_H_{vr}_{start}");

                Vector3 normal = new Vector3(0f, 0f, side);
                for (int k = start; k < end; k++)
                {
                    float segMid = VX(k) + TILE * 0.5f;
                    Func<float, Vector3> at = along => new Vector3(along, 0f, faceZ);
                    DecorateWallSegment(cellRow, k, zone, kit, segMid, x0 + WALL_T * 0.5f, x1 - WALL_T * 0.5f, at, normal, Sub(goreRoot, zone), Sub(decorRoot, zone), true);
                }
            }
        }

        // --- Pans verticaux (orientés Nord-Sud) ---
        for (int vc = 0; vc <= Cols; vc++)
        {
            int r = 0;
            while (r < Rows)
            {
                if (!_vW[r, vc]) { r++; continue; }
                int side = _vS[r, vc];
                int cellCol = side > 0 ? vc : vc - 1;
                string zone = ZoneName(r, cellCol);
                bool pit = IsPit(r, cellCol);
                int start = r;
                Kit runKit = KitAt(r, cellCol);
                while (r < Rows && _vW[r, vc] && _vS[r, vc] == side && ZoneName(r, cellCol) == zone && IsPit(r, cellCol) == pit && KitAt(r, cellCol) == runKit) r++;
                int end = r;

                Kit kit = KitAt(start, cellCol);
                float zTop = VZ(start), zBot = VZ(end), x = VX(vc);
                CreateBox($"Wall_V_{vc}_{start}-{end}", new Vector3(x, WALL_H * 0.5f, (zTop + zBot) * 0.5f),
                    new Vector3(WALL_T, WALL_H, zTop - zBot - WALL_T), Sub(wallsRoot, zone), kit.wall, Kind.Structure);

                AddPillar(pillars, start, vc, start, cellCol);
                AddPillar(pillars, end, vc, end - 1, cellCol);
                if (pit) continue;

                int typeT = VerticalEndType(start, vc, side, true);
                int typeB = VerticalEndType(end, vc, side, false);
                float faceX = x + side * WALL_T * 0.5f;
                Transform g = Sub(wallsRoot, zone);
                AddTrimV(g, kit.trim, zTop, zBot, typeT, typeB, faceX, side, BASEBOARD_H * 0.5f, BASEBOARD_H, BASEBOARD_D, $"Baseboard_V_{vc}_{start}");
                if (kit.rail) AddTrimV(g, _matRail, zTop, zBot, typeT, typeB, faceX, side, RAIL_Y, RAIL_H, RAIL_D, $"Rail_V_{vc}_{start}");

                Vector3 normal = new Vector3(side, 0f, 0f);
                for (int k = start; k < end; k++)
                {
                    float segMid = VZ(k) - TILE * 0.5f;
                    Func<float, Vector3> at = along => new Vector3(faceX, 0f, along);
                    DecorateWallSegment(k, cellCol, zone, kit, segMid, zBot + WALL_T * 0.5f, zTop - WALL_T * 0.5f, at, normal, Sub(goreRoot, zone), Sub(decorRoot, zone), false);
                }
            }
        }

        foreach (KeyValuePair<Vector2Int, Vector2Int> p in pillars)
        {
            Vector2Int cell = p.Value;
            CreateBox($"Corner_{p.Key.x}_{p.Key.y}", new Vector3(VX(p.Key.y), WALL_H * 0.5f, VZ(p.Key.x)),
                new Vector3(WALL_T, WALL_H, WALL_T), Sub(wallsRoot, ZoneName(cell.x, cell.y)), KitAt(cell.x, cell.y).wall, Kind.Structure);
        }
    }

    // Habille un segment de mur d'une case : prise, portrait, éclaboussure, coulure, empreinte, crasse.
    // 'along' est la coordonnée le long du mur (X pour un pan horizontal, Z pour un pan vertical),
    // bornée par [minAlong, maxAlong] pour qu'aucune décalcomanie ne dépasse du mur.
    private static void DecorateWallSegment(int cellR, int cellC, string zone, Kit kit, float segMid, float minAlong, float maxAlong,
        Func<float, Vector3> at, Vector3 normal, Transform goreG, Transform decorG, bool horizontal)
    {
        Room room = RoomAt(cellR, cellC);
        bool deadEnd = DEAD_END_CHARS.IndexOf(Map[cellR][cellC]) >= 0;
        float goreBoost = room != null ? 1.3f : deadEnd ? 1.8f : 1f;
        string id = $"{cellR}_{cellC}_{(horizontal ? "H" : "V")}{(normal.x + normal.z > 0 ? "p" : "m")}";

        // Murs réservés : les culs-de-sac 'X' ont leur propre mise en scène, et un mur qui porte une inscription reste lisible
        if (Map[cellR][cellC] == 'X') return;
        if (_signCells.Contains(new Vector2Int(cellR, cellC))) return; // le panneau de la salle cache ce mur
        if (horizontal && normal.z < -0.5f && _writingNorth.Contains(new Vector2Int(cellR, cellC))) return;

        // Prise électrique (Level 0)
        if (kit.outlets && _rng.NextDouble() < 0.10)
        {
            float a = Clamp(segMid + R(-0.6f, 0.6f), minAlong, maxAlong, 0.08f);
            if (!float.IsNaN(a))
                CreateBox($"Prise_{id}", at(a) + Vector3.up * 0.32f + normal * 0.006f, horizontal ? new Vector3(0.08f, 0.12f, 0.012f) : new Vector3(0.012f, 0.12f, 0.08f), decorG, _matOutlet, Kind.Detail, false);
        }

        // Tableaux : jusqu'à 5 par salle (6 dans la salle 5), et quelques-uns dans les couloirs
        _portraitCount.TryGetValue(zone, out int count);
        int max = room == null ? int.MaxValue : room.theme == Theme.AmberDark ? 6 : 5;
        if (!deadEnd && count < max && _rng.NextDouble() < (room == null ? 0.05 : 0.30))
        {
            float a = Clamp(segMid, minAlong, maxAlong, 0.75f);
            if (!float.IsNaN(a))
            {
                _portraitCount[zone] = count + 1;
                BuildPortrait($"Portrait_{id}", at(a), normal, horizontal, decorG, goreG);
                return; // pas d'autre décor sur ce segment : le tableau reste lisible
            }
        }

        // Éclaboussure
        if (_rng.NextDouble() < 0.16 * goreBoost)
        {
            float s = R(0.7f, 1.4f);
            float a = Clamp(segMid + R(-0.5f, 0.5f), minAlong, maxAlong, s * 0.5f);
            if (!float.IsNaN(a))
            {
                int idx = _rng.NextDouble() < 0.7 ? _rng.Next(4) : 14 + _rng.Next(2);
                WallDecal($"Eclaboussure_{id}", at(a) + Vector3.up * R(0.6f, 2.1f), normal, R(-25f, 25f), s, s, idx, goreG);
            }
        }

        // Coulures depuis le plafond
        if (_rng.NextDouble() < 0.10 * goreBoost)
        {
            float w = R(0.5f, 0.9f), h = R(1.0f, 1.6f);
            float a = Clamp(segMid + R(-0.5f, 0.5f), minAlong, maxAlong, w * 0.5f);
            if (!float.IsNaN(a))
                WallDecal($"Coulure_{id}", at(a) + Vector3.up * (WALL_H - 0.03f - h * 0.5f), normal, 0f, w, h, 4 + _rng.Next(2), goreG);
        }

        // Empreinte de main ensanglantée
        if (_rng.NextDouble() < 0.09 * goreBoost)
        {
            float a = Clamp(segMid + R(-0.7f, 0.7f), minAlong, maxAlong, 0.2f);
            if (!float.IsNaN(a))
                WallDecal($"Main_{id}", at(a) + Vector3.up * R(0.9f, 1.6f), normal, R(-35f, 35f), 0.3f, 0.38f, 6 + _rng.Next(2), goreG);
        }

        // Griffures (rares)
        if (_rng.NextDouble() < 0.05 * goreBoost)
        {
            float a = Clamp(segMid, minAlong, maxAlong, 0.35f);
            if (!float.IsNaN(a))
                WallDecal($"Griffures_{id}", at(a) + Vector3.up * R(1.0f, 1.7f), normal, R(-20f, 20f), 0.6f, 0.6f, 12, goreG);
        }

        // Crasse au pied du mur
        if (_rng.NextDouble() < 0.25)
        {
            float a = Clamp(segMid + R(-0.4f, 0.4f), minAlong, maxAlong, 0.65f);
            if (!float.IsNaN(a))
                WallDecal($"Crasse_{id}", at(a) + Vector3.up * 0.32f, normal, 0f, 1.3f, 0.6f, 13, goreG);
        }
    }

    // Centre d'un objet de demi-largeur 'half' le long d'un mur [min, max] ; NaN si le mur est trop court
    private static float Clamp(float v, float min, float max, float half)
    {
        float lo = Mathf.Min(min, max) + half, hi = Mathf.Max(min, max) - half;
        if (lo > hi) return float.NaN;
        return Mathf.Clamp(v, lo, hi);
    }

    private static float R(float a, float b) { return a + (float)_rng.NextDouble() * (b - a); }

    private static Vector3 RandomFlatDir()
    {
        float a = (float)_rng.NextDouble() * Mathf.PI * 2f;
        return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
    }

    private static void AddPillar(Dictionary<Vector2Int, Vector2Int> pillars, int vr, int vc, int cellR, int cellC)
    {
        Vector2Int key = new Vector2Int(vr, vc);
        if (!pillars.ContainsKey(key)) pillars[key] = new Vector2Int(cellR, cellC);
    }

    private static int HorizontalEndType(int vr, int vc, int side, bool isStart)
    {
        int nextEdge = isStart ? vc - 1 : vc;
        if (nextEdge >= 0 && nextEdge < Cols && _hW[vr, nextEdge] && _hS[vr, nextEdge] == side) return 0;
        int rowOnSide = side > 0 ? vr - 1 : vr;
        if (rowOnSide >= 0 && rowOnSide < Rows && _vW[rowOnSide, vc]) return 1;
        return 2;
    }

    private static int VerticalEndType(int vr, int vc, int side, bool isStart)
    {
        int nextEdge = isStart ? vr - 1 : vr;
        if (nextEdge >= 0 && nextEdge < Rows && _vW[nextEdge, vc] && _vS[nextEdge, vc] == side) return 0;
        int colOnSide = side > 0 ? vc : vc - 1;
        if (colOnSide >= 0 && colOnSide < Cols && _hW[vr, colOnSide]) return 1;
        return 2;
    }

    private static void AddTrimH(Transform g, Material mat, float x0, float x1, int typeS, int typeE,
        float faceZ, int side, float yCenter, float h, float d, string name)
    {
        float xs = x0 + (typeS == 1 ? WALL_T * 0.5f + d : typeS == 2 ? -WALL_T * 0.5f : 0f);
        float xe = x1 - (typeE == 1 ? WALL_T * 0.5f + d : typeE == 2 ? -WALL_T * 0.5f : 0f);
        if (xe - xs < 0.02f) return;
        CreateBox(name, new Vector3((xs + xe) * 0.5f, yCenter, faceZ + side * d * 0.5f), new Vector3(xe - xs, h, d), g, mat, Kind.Detail, false);
    }

    private static void AddTrimV(Transform g, Material mat, float zTop, float zBot, int typeT, int typeB,
        float faceX, int side, float yCenter, float h, float d, string name)
    {
        float zt = zTop + (typeT == 1 ? -WALL_T * 0.5f : typeT == 2 ? WALL_T * 0.5f : 0f);
        float zb = zBot - (typeB == 1 ? -WALL_T * 0.5f : typeB == 2 ? WALL_T * 0.5f : 0f);
        if (zt - zb < 0.02f) return;
        CreateBox(name, new Vector3(faceX + side * d * 0.5f, yCenter, (zt + zb) * 0.5f), new Vector3(d, h, zt - zb), g, mat, Kind.Detail, false);
    }

    // ========================================================================
    // DÉCOR MACABRE : tableaux, inscriptions, mises en scène des culs-de-sac
    // ========================================================================
    private static void BuildPortrait(string name, Vector3 wallPoint, Vector3 normal, bool horizontal, Transform decor, Transform gore)
    {
        // Cadre en bois sombre + toile (atlas de 16 portraits : 8 humains, 8 créatures), 3 tailles, parfois de travers
        float s = 0.75f + 0.25f * _rng.Next(3);
        float roll = _rng.NextDouble() < 0.4 ? R(-7f, 7f) : 0f;
        Quaternion tilt = Quaternion.AngleAxis(roll, normal);
        Vector3 center = wallPoint + Vector3.up * 1.62f;
        CreateBox(name + "_Cadre", center + normal * 0.025f,
            horizontal ? new Vector3(0.72f * s, 0.92f * s, 0.05f) : new Vector3(0.05f, 0.92f * s, 0.72f * s), decor, _matFrame, Kind.Detail, false, tilt);
        Decal(name + "_Toile", center + normal * (0.05f + DECAL_GAP), normal, tilt * Vector3.up, 0.58f * s, 0.78f * s, _rng.Next(16), 4, 4, _matPortrait, decor);
        if (_rng.NextDouble() < 0.55)
            WallDecal(name + "_Saigne", wallPoint + Vector3.up * (1.62f - 0.46f * s - 0.33f), normal, 0f, 0.4f, 0.7f, 4 + _rng.Next(2), gore);
    }

    private static void BuildWriting(Writing w, Transform parent)
    {
        // Sur le mur du fond d'un cul-de-sac, sinon sur le mur Nord de la case.
        // Atlas : 2 colonnes x 4 rangées, message 0 en haut à gauche.
        Vector3 cc = CellCenter(w.r, w.c);
        Vector3 back = DEAD_END_CHARS.IndexOf(Map[w.r][w.c]) >= 0 ? DeadEndBackDirection(w.r, w.c) : Vector3.forward;
        Vector3 wallPoint = cc + back * (TILE * 0.5f - WALL_T * 0.5f);
        int m = w.message % Messages.Length;
        int index = (3 - m / 2) * 2 + m % 2;
        Decal($"Inscription_{w.r}_{w.c}", wallPoint + Vector3.up * 1.72f - back * DECAL_GAP * 3.5f, -back, Vector3.up,
            2.1f, 1.05f, index, 2, 4, _matWriting, parent);
        if (Messages[m].Contains("\n")) WallDecal($"Inscription_{w.r}_{w.c}_Coulure", wallPoint + Vector3.up * 0.75f, -back, 0f, 0.6f, 1.1f, 5, parent);
    }

    // Chaque cul-de-sac 'X' reçoit une mise en scène différente, explicite et sans aucune collision.
    private static void BuildMacabreDeadEnd(int r, int c, Vector3 cc, Transform g)
    {
        Vector3 back = DeadEndBackDirection(r, c);
        Vector3 side = Vector3.Cross(Vector3.up, back);
        Vector3 wallPoint = cc + back * (TILE * 0.5f - WALL_T * 0.5f);
        float yawOut = Quaternion.LookRotation(-back).eulerAngles.y; // regard vers l'entrée du cul-de-sac
        int i = _xIndex[new Vector2Int(r, c)];
        string id = $"{r}_{c}";

        switch (i % STAGINGS)
        {
            case 0: // Pendu qui se balance, devant une inscription
                BuildHangingHuman($"X_Pendu_{id}", cc + back * 0.35f, yawOut, g, i);
                BuildWriting(new Writing(r, c, i), g);
                break;

            case 1: // Corps adossé au mur du fond, mains ensanglantées qui ont glissé sur le mur latéral
                BuildSittingHuman($"X_Adosse_{id}", cc + back * 0.98f, yawOut, g, i);
                for (int k = 0; k < 4; k++)
                    WallDecal($"X_Main_{id}_{k}", cc + side * 1.1f + back * (-0.5f + k * 0.4f) + Vector3.up * (1.5f - k * 0.3f), -side, 15f + k * 14f, 0.3f, 0.38f, 6 + k % 2, g);
                BuildWriting(new Writing(r, c, i), g);
                break;

            case 2: // Créature rampante morte, griffures sur les trois murs
                BuildMonsterCrawler($"X_Monstre_{id}", cc + back * 0.15f, yawOut + R(-25f, 25f), 0.85f, g, i);
                WallDecal($"X_Griffures_{id}_0", wallPoint + Vector3.up * 1.3f, -back, R(-20f, 20f), 0.9f, 0.9f, 12, g);
                WallDecal($"X_Griffures_{id}_1", cc + side * 1.1f + Vector3.up * 1.1f, -side, R(-20f, 20f), 0.8f, 0.8f, 12, g);
                WallDecal($"X_Griffures_{id}_2", cc - side * 1.1f + back * 0.3f + Vector3.up * 1.4f, side, R(-20f, 20f), 0.8f, 0.8f, 12, g);
                WallDecal($"X_Eclaboussure_{id}", wallPoint + Vector3.up * 0.9f, -back, R(-20f, 20f), 1.5f, 1.5f, _rng.Next(4), g);
                break;

            case 3: // Tas d'ossements sous des chaînes qui oscillent
                BuildBonePile($"X_Ossements_{id}", cc + back * 0.5f, g, i);
                for (int k = -1; k <= 1; k++)
                    BuildHangingChain($"X_Chaine_{id}_{k + 1}", cc + back * (0.45f + 0.15f * k) + side * (k * 0.55f), 1.0f + 0.25f * (k + 1), k != 0, g, i + k + 1);
                BuildWriting(new Writing(r, c, i), g);
                break;

            case FALSE_EXIT: // Piège visuel : une « sortie » verte qui n'est qu'une porte peinte, avec ceux qui y ont cru
                BuildFalseExit(id, cc, back, side, wallPoint, g, i);
                break;

            case 5: // Créature pendue par les pattes, qui goutte encore
                BuildHangingMonster($"X_MonstrePendu_{id}", cc + back * 0.3f, yawOut, g, i);
                WallDecal($"X_Coulure_{id}", wallPoint + Vector3.up * (WALL_H - 0.03f - 0.8f), -back, 0f, 0.9f, 1.6f, 4, g);
                WallDecal($"X_Eclaboussure_{id}", wallPoint + Vector3.up * 1.0f, -back, R(-20f, 20f), 1.4f, 1.4f, _rng.Next(4), g);
                break;

            default: // Traces de lutte : chaise renversée, corps traîné, mains sur le mur, housse au fond
                BuildChair($"X_Chaise_{id}", cc - back * 0.2f + side * 0.3f, yawOut + 40f, g, true);
                FloorDecal($"X_Trainee_{id}_0", cc - back * 0.4f, back, 0.6f, 2.0f, 8, g);
                FloorDecal($"X_Trainee_{id}_1", cc + back * 0.5f + side * 0.2f, back, 0.5f, 1.2f, 9, g);
                for (int k = 0; k < 4; k++)
                    WallDecal($"X_Main_{id}_{k}", cc + side * 1.1f + back * (-0.6f + k * 0.4f) + Vector3.up * (1.45f - k * 0.3f), -side, 20f + k * 15f, 0.3f, 0.38f, 6 + k % 2, g);
                WallDecal($"X_Griffures_{id}", cc - side * 1.1f + back * 0.2f + Vector3.up * 1.2f, side, R(-20f, 20f), 0.8f, 0.8f, 12, g);
                BuildBodyBag($"X_Housse_{id}", cc + back * 0.72f, Quaternion.LookRotation(side).eulerAngles.y, g);
                BuildWriting(new Writing(r, c, i), g);
                break;
        }

        DressDeadEnd(cc, back, side, g, i, id); // béquilles, tabouret, canette rouillée

        // Commun à tous : crasse au pied des murs latéraux et éclaboussure sur l'un d'eux
        WallDecal($"X_Crasse_{id}_0", cc + side * 1.1f + Vector3.up * 0.32f, -side, 0f, 1.3f, 0.6f, 13, g);
        WallDecal($"X_Crasse_{id}_1", cc - side * 1.1f + Vector3.up * 0.32f, side, 0f, 1.3f, 0.6f, 13, g);
        WallDecal($"X_Jet_{id}", cc - side * 1.1f - back * 0.35f + Vector3.up * R(1.0f, 1.8f), side, R(-25f, 25f), 1.0f, 1.0f, 14 + _rng.Next(2), g);
    }

    private static void BuildFalseExit(string id, Vector3 cc, Vector3 back, Vector3 side, Vector3 wallPoint, Transform g, int i)
    {
        bool alongZ = Mathf.Abs(back.z) > 0.5f;
        Vector3 S(float across, float h, float thick) { return alongZ ? new Vector3(across, h, thick) : new Vector3(thick, h, across); }

        CreateBox($"X_FausseSortie_Porte_{id}", wallPoint - back * 0.03f + Vector3.up * 1.05f, S(1.1f, 2.1f, 0.06f), g, _matDoor, Kind.Detail, false);
        CreateBox($"X_FausseSortie_Barre_{id}", wallPoint - back * 0.085f + Vector3.up * 1.0f, S(0.9f, 0.06f, 0.05f), g, _matProp, Kind.Detail, false);
        Decal($"X_FausseSortie_Panneau_{id}", wallPoint - back * 0.02f + Vector3.up * 2.38f, -back, Vector3.up, 0.9f, 0.225f, 1, 1, 4, _matSign, g);

        Vector3 doorFace = wallPoint - back * 0.062f;
        WallDecal($"X_FausseSortie_Griffures_{id}_0", doorFace + Vector3.up * 1.2f + side * 0.2f, -back, 10f, 0.7f, 0.7f, 12, g);
        WallDecal($"X_FausseSortie_Griffures_{id}_1", doorFace + Vector3.up * 0.7f - side * 0.25f, -back, -15f, 0.6f, 0.6f, 12, g);
        WallDecal($"X_FausseSortie_Main_{id}_0", doorFace + Vector3.up * 1.5f - side * 0.3f, -back, -20f, 0.3f, 0.38f, 6, g);
        WallDecal($"X_FausseSortie_Main_{id}_1", doorFace + Vector3.up * 1.0f + side * 0.35f, -back, 25f, 0.3f, 0.38f, 7, g);

        // Celui qui y a cru : face contre terre, bras tendus vers la porte
        BuildLyingHuman($"X_FausseSortie_Corps_{id}", cc - back * 0.15f, back, true, g, i);
        FloorDecal($"X_FausseSortie_Trainee_{id}", cc - back * 0.7f, back, 0.6f, 1.6f, 9, g);
    }

    // Crochet de boucher suspendu (animé) : chaîne, crochet, lambeau ensanglanté, flaque dessous
    private static void BuildHook(Spot s, Transform parent, int variant)
    {
        Vector3 p = CellCenter(s.r, s.c) + s.offset;
        Transform swing = BuildHangingChain($"Crochet_{s.r}_{s.c}", p, 1.1f, true, parent, variant);
        HookCorpse(swing, variant); // salle 4 : civils accrochés aux crochets 0 et 2
        Part(swing, "Lambeau", new Vector3(0.1f, -1.55f, 0f), new Vector3(0.3f, 0.55f, 0.05f), _matBlood, Kind.Dynamic, Quaternion.Euler(0f, 0f, 8f));
        swing.parent.rotation = Quaternion.Euler(0f, s.yaw, 0f);
        FloorDecal($"Crochet_Flaque_{s.r}_{s.c}", p, RandomFlatDir(), 0.9f, 0.9f, 10, parent);
    }

    // Housse mortuaire allongée, flaque sombre en dessous (sans collision)
    private static void BuildBodyBag(string name, Vector3 floorPos, float yaw, Transform parent)
    {
        GameObject bag = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        bag.name = name;
        Object.DestroyImmediate(bag.GetComponent<Collider>());
        bag.transform.SetParent(parent);
        bag.transform.position = floorPos + Vector3.up * 0.18f;
        bag.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(90f, 0f, 0f); // allongée
        bag.transform.localScale = new Vector3(0.55f, 0.95f, 0.36f);
        MeshRenderer mr = bag.GetComponent<MeshRenderer>();
        mr.sharedMaterial = _matBag;
        ApplyKind(bag, mr, Kind.Detail);
        FloorDecal(name + "_Flaque", floorPos + new Vector3(0.2f, 0f, 0.1f), RandomFlatDir(), 1.4f, 1.4f, 11, parent);
    }

    // Nœud coulant vide qui se balance au-dessus de la chaise du cul-de-sac C
    private static void BuildNoose(string name, Vector3 floorPos, Transform parent)
    {
        Transform swing = NewSwing(name, floorPos, 0f, parent);
        Part(swing, "Corde", new Vector3(0f, -0.45f, 0f), new Vector3(0.03f, 0.9f, 0.03f), _matRope, Kind.Dynamic);
        Part(swing, "Boucle_Haut", new Vector3(0f, -0.915f, 0f), new Vector3(0.26f, 0.03f, 0.03f), _matRope, Kind.Dynamic);
        Part(swing, "Boucle_Bas", new Vector3(0f, -1.215f, 0f), new Vector3(0.26f, 0.03f, 0.03f), _matRope, Kind.Dynamic);
        for (int sx = -1; sx <= 1; sx += 2)
            Part(swing, "Boucle_Cote", new Vector3(sx * 0.115f, -1.065f, 0f), new Vector3(0.03f, 0.3f, 0.03f), _matRope, Kind.Dynamic);
        Animate(swing.gameObject, GetSwingClip(Vector3.forward, 5f, 3.2f, 0.8f));
    }

    // Tas d'ossements : crânes et os longs (sans collision)
    private static void BuildBonePile(string name, Vector3 floorPos, Transform parent, int variant)
    {
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent);
        root.transform.SetPositionAndRotation(floorPos, Quaternion.Euler(0f, variant * 37f, 0f));
        Transform t = root.transform;

        Vector3[] skulls = { new Vector3(-0.25f, 0.1f, 0.1f), new Vector3(0.2f, 0.1f, -0.15f), new Vector3(0.02f, 0.27f, 0f) };
        for (int k = 0; k < skulls.Length; k++)
        {
            SpherePart(t, "Crane", skulls[k], 0.2f, _matBone, Kind.Detail);
            for (int sx = -1; sx <= 1; sx += 2)
                Part(t, "Orbite", skulls[k] + new Vector3(sx * 0.045f, 0.02f, 0.088f), new Vector3(0.045f, 0.045f, 0.03f), _matBag, Kind.Detail);
        }
        for (int k = 0; k < 9; k++)
            Part(t, "Os", new Vector3(R(-0.5f, 0.5f), 0.03f + (k % 3) * 0.035f, R(-0.4f, 0.4f)),
                new Vector3(0.05f, 0.05f, k % 2 == 0 ? 0.42f : 0.3f), _matBone, Kind.Detail, Quaternion.Euler(R(-12f, 12f), R(0f, 180f), 0f));
        for (int k = 0; k < 4; k++)
            Part(t, "Cote", new Vector3(0.32f, 0.07f + k * 0.07f, 0.3f), new Vector3(0.36f, 0.03f, 0.03f), _matBone, Kind.Detail, Quaternion.Euler(0f, 30f, 0f));
        FloorDecal(name + "_Flaque", floorPos, RandomFlatDir(), 1.5f, 1.5f, 11, parent);
    }

    // ========================================================================
    // CADAVRES : formes simples, jamais de collision (on ne peut pas rester coincé)
    // ========================================================================
    // Boîte placée en coordonnées LOCALES de son parent, sans collider
    private static GameObject Part(Transform parent, string name, Vector3 localCenter, Vector3 size, Material mat, Kind kind, Quaternion? localRot = null)
    {
        GameObject go = CreateBox(name, Vector3.zero, size, parent, mat, kind, false);
        go.transform.localPosition = localCenter;
        go.transform.localRotation = localRot ?? Quaternion.identity;
        return go;
    }

    private static GameObject SpherePart(Transform parent, string name, Vector3 localCenter, float diameter, Material mat, Kind kind)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localCenter;
        go.transform.localScale = Vector3.one * diameter;
        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        ApplyKind(go, mr, kind);
        return go;
    }

    // Corps humain debout : pieds à l'origine locale, tête vers +Y, visage vers +Z.
    private static void HumanStanding(Transform t, Kind kind, float armSpread, int variant)
    {
        Material shirt = variant % 2 == 0 ? _matShirt : _matCloth;
        for (int sx = -1; sx <= 1; sx += 2)
        {
            Part(t, "Jambe", new Vector3(sx * 0.11f, 0.4f, 0f), new Vector3(0.14f, 0.8f, 0.14f), _matCloth, kind);
            Quaternion armRot = Quaternion.Euler(0f, 0f, sx * armSpread);
            Vector3 shoulder = new Vector3(sx * 0.27f, 1.36f, 0f);
            Part(t, "Bras", shoulder + armRot * new Vector3(0f, -0.3f, 0f), new Vector3(0.11f, 0.6f, 0.11f), shirt, kind, armRot);
            Part(t, "Main", shoulder + armRot * new Vector3(0f, -0.66f, 0f), new Vector3(0.09f, 0.11f, 0.09f), _matSkin, kind, armRot);
        }
        Part(t, "Torse", new Vector3(0f, 1.1f, 0f), new Vector3(0.42f, 0.6f, 0.22f), shirt, kind);
        Part(t, "Plaie", new Vector3(0.04f, 1.12f, 0.112f), new Vector3(0.22f, 0.28f, 0.012f), _matBlood, kind);
        SpherePart(t, "Tete", new Vector3(0f, 1.55f, 0f), 0.23f, _matSkin, kind);
    }

    private static void BuildLyingHuman(string name, Vector3 floorPos, Vector3 headDir, bool faceDown, Transform parent, int variant)
    {
        if (MixamoLying(name, floorPos, headDir, faceDown, parent))
        {
            FloorDecal(name + "_Flaque", floorPos + headDir * 0.15f, RandomFlatDir(), 1.3f, 1.3f, 10 + variant % 2, parent);
            return;
        }
        Quaternion rot = Quaternion.LookRotation(faceDown ? Vector3.down : Vector3.up, headDir); // +Y local = vers la tête
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent);
        root.transform.SetPositionAndRotation(floorPos + Vector3.up * 0.12f - headDir * 0.85f, rot);
        HumanStanding(root.transform, Kind.Detail, faceDown ? 150f : 25f + (variant % 3) * 25f, variant);
        FloorDecal(name + "_Flaque", floorPos + headDir * 0.15f, RandomFlatDir(), 1.3f, 1.3f, 10 + variant % 2, parent);
    }

    // floorAtWall = point au sol contre le mur ; yaw = direction du regard (dos au mur)
    private static void BuildSittingHuman(string name, Vector3 floorAtWall, float yaw, Transform parent, int variant)
    {
        Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
        Vector3 fwd = rot * Vector3.forward;
        if (MixamoSitting(name, floorAtWall, yaw, parent))
        {
            WallDecal(name + "_Glissade", floorAtWall - fwd * 0.12f + Vector3.up * 0.95f, fwd, 0f, 0.5f, 1.1f, 4 + variant % 2, parent);
            FloorDecal(name + "_Flaque", floorAtWall + fwd * 0.45f, fwd, 1.2f, 1.2f, 10, parent);
            return;
        }
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent);
        root.transform.SetPositionAndRotation(floorAtWall, rot);
        Transform t = root.transform;
        Kind k = Kind.Detail;
        Material shirt = variant % 2 == 0 ? _matShirt : _matCloth;
        Quaternion lean = Quaternion.Euler(-10f, 0f, 0f);

        Part(t, "Torse", new Vector3(0f, 0.42f, 0.03f), new Vector3(0.42f, 0.6f, 0.22f), shirt, k, lean);
        Part(t, "Plaie", new Vector3(0.03f, 0.45f, 0.146f), new Vector3(0.24f, 0.3f, 0.012f), _matBlood, k, lean);
        SpherePart(t, "Tete", new Vector3(variant % 2 == 0 ? 0.05f : -0.05f, 0.8f, 0.09f), 0.23f, _matSkin, k);
        for (int sx = -1; sx <= 1; sx += 2)
        {
            Part(t, "Jambe", new Vector3(sx * 0.12f, 0.07f, 0.52f), new Vector3(0.14f, 0.14f, 0.8f), _matCloth, k, Quaternion.Euler(0f, sx * 8f, 0f));
            Part(t, "Bras", new Vector3(sx * 0.29f, 0.3f, 0.1f), new Vector3(0.11f, 0.55f, 0.11f), shirt, k, Quaternion.Euler(-20f, 0f, sx * 12f));
            Part(t, "Main", new Vector3(sx * 0.35f, 0.05f, 0.22f), new Vector3(0.09f, 0.09f, 0.11f), _matSkin, k);
        }
        // Le corps a glissé le long du mur
        WallDecal(name + "_Glissade", floorAtWall - fwd * 0.12f + Vector3.up * 0.95f, fwd, 0f, 0.5f, 1.1f, 4 + variant % 2, parent);
        FloorDecal(name + "_Flaque", floorAtWall + fwd * 0.45f, fwd, 1.2f, 1.2f, 10, parent);
    }

    private static void BuildHangingHuman(string name, Vector3 floorPos, float yaw, Transform parent, int variant)
    {
        Transform swing = NewSwing(name, floorPos, yaw, parent);
        Part(swing, "Corde", new Vector3(0f, -0.36f, 0f), new Vector3(0.03f, 0.72f, 0.03f), _matRope, Kind.Dynamic);
        if (!MixamoHanging("Corps", swing, 0.72f, LabyrinthDressing.Who.Civil, LabyrinthDressing.Pose.Hanging))
        {
            GameObject body = new GameObject("Corps");
            body.transform.SetParent(swing, false);
            body.transform.localPosition = new Vector3(0f, -2.38f, 0f); // tête sous la corde, pieds à environ 0,6 m du sol
            HumanStanding(body.transform, Kind.Dynamic, 6f, variant);
        }
        Animate(swing.gameObject, GetSwingClip(Vector3.forward, 4f + variant % 3, 3.6f + (variant % 4) * 0.5f, (variant % 4) * 1.5f));
        FloorDecal(name + "_Flaque", floorPos, RandomFlatDir(), 1.1f, 1.1f, 11, parent);
    }

    // Créature rampante morte au sol : corps bas, 6 pattes repliées, mâchoire ouverte
    private static void BuildMonsterCrawler(string name, Vector3 floorPos, float yaw, float scale, Transform parent, int variant)
    {
        if (MixamoCrawler(name, floorPos, yaw, scale, parent))
        {
            FloorDecal(name + "_Flaque", floorPos, RandomFlatDir(), 2.0f * scale, 2.0f * scale, 10 + variant % 2, parent);
            return;
        }
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent);
        root.transform.SetPositionAndRotation(floorPos, Quaternion.Euler(0f, yaw, 0f));
        root.transform.localScale = Vector3.one * scale;
        Transform t = root.transform;
        Kind k = Kind.Detail;

        Part(t, "Corps", new Vector3(0f, 0.26f, 0f), new Vector3(0.5f, 0.34f, 1.4f), _matMonster, k, Quaternion.Euler(0f, 0f, 6f));
        for (int i = 0; i < 5; i++)
            Part(t, "Epine", new Vector3(0f, 0.47f, -0.52f + i * 0.26f), new Vector3(0.07f, 0.14f, 0.12f), _matBone, k, Quaternion.Euler(-20f, 0f, 0f));
        Part(t, "Tete", new Vector3(0f, 0.24f, 0.9f), new Vector3(0.4f, 0.28f, 0.42f), _matMonster, k, Quaternion.Euler(0f, 12f, 0f));
        Part(t, "Machoire", new Vector3(0f, 0.07f, 1.0f), new Vector3(0.36f, 0.07f, 0.44f), _matMonster, k, Quaternion.Euler(14f, 12f, 0f));
        for (int i = -2; i <= 2; i++)
            Part(t, "Dent", new Vector3(i * 0.07f, 0.13f, 1.19f), new Vector3(0.035f, 0.08f, 0.035f), _matBone, k);
        for (int sx = -1; sx <= 1; sx += 2)
        {
            Part(t, "Oeil", new Vector3(sx * 0.12f, 0.39f, 1.02f), new Vector3(0.05f, 0.03f, 0.05f), _matEye, k);
            Part(t, "Oeil", new Vector3(sx * 0.17f, 0.39f, 0.9f), new Vector3(0.04f, 0.03f, 0.04f), _matEye, k);
            for (int j = -1; j <= 1; j++)
            {
                float z = j * 0.45f;
                float bend = (variant + j + sx + 4) % 2 == 0 ? 1f : 0.6f; // pattes plus ou moins repliées
                Part(t, "Patte_Haut", new Vector3(sx * 0.48f, 0.42f, z), new Vector3(0.58f, 0.09f, 0.09f), _matMonster, k, Quaternion.Euler(0f, j * 14f, sx * 32f * bend));
                Part(t, "Patte_Bas", new Vector3(sx * 0.78f, 0.28f, z + j * 0.08f), new Vector3(0.08f, 0.58f, 0.08f), _matMonster, k, Quaternion.Euler(0f, 0f, sx * -14f));
                Part(t, "Griffe", new Vector3(sx * 0.86f, 0.03f, z + j * 0.08f + 0.07f), new Vector3(0.04f, 0.04f, 0.18f), _matBone, k);
            }
        }
        FloorDecal(name + "_Flaque", floorPos, RandomFlatDir(), 2.0f * scale, 2.0f * scale, 10 + variant % 2, parent);
    }

    // Grande créature affaissée contre un mur : bras et jambes démesurés, cornes, côtes apparentes
    private static void BuildMonsterSlumped(string name, Vector3 floorAtWall, float yaw, Transform parent)
    {
        Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
        Vector3 fwd = rot * Vector3.forward;
        if (MixamoSlumped(name, floorAtWall, yaw, parent))
        {
            WallDecal(name + "_Glissade", floorAtWall - fwd * 0.12f + Vector3.up * 1.2f, fwd, 0f, 0.8f, 1.6f, 4, parent);
            FloorDecal(name + "_Flaque", floorAtWall + fwd * 0.6f, fwd, 1.9f, 1.9f, 11, parent);
            return;
        }
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent);
        root.transform.SetPositionAndRotation(floorAtWall, rot);
        Transform t = root.transform;
        Kind k = Kind.Detail;
        Quaternion lean = Quaternion.Euler(-8f, 0f, 0f);

        Part(t, "Torse", new Vector3(0f, 0.62f, 0.05f), new Vector3(0.5f, 0.95f, 0.28f), _matMonster, k, lean);
        for (int i = 0; i < 4; i++)
            Part(t, "Cote", new Vector3(0f, 0.4f + i * 0.17f, 0.2f - i * 0.02f), new Vector3(0.44f, 0.035f, 0.03f), _matBone, k, lean);
        Part(t, "Tete", new Vector3(0f, 1.3f, 0.12f), new Vector3(0.26f, 0.44f, 0.28f), _matMonster, k, Quaternion.Euler(28f, 0f, 6f));
        Part(t, "Machoire", new Vector3(0f, 1.05f, 0.27f), new Vector3(0.2f, 0.2f, 0.08f), _matBone, k, Quaternion.Euler(35f, 0f, 0f));
        for (int sx = -1; sx <= 1; sx += 2)
        {
            Part(t, "Corne", new Vector3(sx * 0.15f, 1.62f, 0.02f), new Vector3(0.05f, 0.42f, 0.05f), _matBone, k, Quaternion.Euler(-15f, 0f, sx * -24f));
            Part(t, "Oeil", new Vector3(sx * 0.07f, 1.36f, 0.27f), new Vector3(0.04f, 0.04f, 0.02f), _matEye, k);
            Part(t, "Jambe", new Vector3(sx * 0.15f, 0.09f, 0.82f), new Vector3(0.16f, 0.16f, 1.35f), _matMonster, k, Quaternion.Euler(0f, sx * 10f, 0f));
            Part(t, "Bras", new Vector3(sx * 0.46f, 0.07f, 0.5f), new Vector3(0.1f, 0.1f, 1.15f), _matMonster, k, Quaternion.Euler(0f, sx * 22f, 0f));
            for (int g = -1; g <= 1; g++)
                Part(t, "Griffe", new Vector3(sx * 0.68f + g * 0.05f, 0.04f, 1.14f), new Vector3(0.03f, 0.03f, 0.22f), _matBone, k, Quaternion.Euler(0f, sx * 22f + g * 12f, 0f));
        }
        WallDecal(name + "_Glissade", floorAtWall - fwd * 0.12f + Vector3.up * 1.2f, fwd, 0f, 0.8f, 1.6f, 4, parent);
        FloorDecal(name + "_Flaque", floorAtWall + fwd * 0.6f, fwd, 1.9f, 1.9f, 11, parent);
    }

    // Créature pendue par les pattes au plafond (animée) : cornes et bras pendent vers le sol
    private static void BuildHangingMonster(string name, Vector3 floorPos, float yaw, Transform parent, int variant)
    {
        Transform swing = NewSwing(name, floorPos, yaw, parent);
        Kind k = Kind.Dynamic;
        Part(swing, "Chaine", new Vector3(0f, -0.25f, 0f), new Vector3(0.035f, 0.5f, 0.035f), _matChain, k);
        bool warrok = name == "Monstre_Pendu_2"; // salle 4 : un Warrok teinté (ensanglanté) pendu par les pattes
        if (MixamoHanging("Corps", swing, 0.5f, LabyrinthDressing.Who.Monster, LabyrinthDressing.Pose.HangingUpsideDown, 1f, warrok ? "Warrok" : null, warrok ? 3 : -1))
        {
            Animate(swing.gameObject, GetSwingClip(Vector3.right, 3f + variant % 3, 4.4f + (variant % 3) * 0.6f, (variant % 5) * 1.2f));
            FloorDecal(name + "_Flaque", floorPos, RandomFlatDir(), 1.7f, 1.7f, 10, parent);
            return;
        }
        Part(swing, "Torse", new Vector3(0f, -1.75f, 0f), new Vector3(0.46f, 0.7f, 0.26f), _matMonster, k);
        for (int i = 0; i < 3; i++)
            Part(swing, "Cote", new Vector3(0f, -1.55f - i * 0.17f, 0.135f), new Vector3(0.4f, 0.03f, 0.02f), _matBone, k);
        Part(swing, "Tete", new Vector3(0f, -2.3f, 0.02f), new Vector3(0.28f, 0.38f, 0.3f), _matMonster, k, Quaternion.Euler(0f, 0f, 8f));
        for (int sx = -1; sx <= 1; sx += 2)
        {
            Part(swing, "Jambe", new Vector3(sx * 0.1f, -0.95f, 0f), new Vector3(0.13f, 0.9f, 0.13f), _matMonster, k);
            Part(swing, "Corne", new Vector3(sx * 0.16f, -2.6f, 0f), new Vector3(0.05f, 0.3f, 0.05f), _matBone, k, Quaternion.Euler(0f, 0f, sx * 20f));
            Part(swing, "Oeil", new Vector3(sx * 0.07f, -2.34f, 0.175f), new Vector3(0.045f, 0.045f, 0.02f), _matEye, k);
            Part(swing, "Bras", new Vector3(sx * 0.3f, -2.42f, 0f), new Vector3(0.09f, 0.85f, 0.09f), _matMonster, k, Quaternion.Euler(0f, 0f, sx * -6f));
            Part(swing, "Griffe", new Vector3(sx * 0.34f, -2.9f, 0f), new Vector3(0.03f, 0.14f, 0.03f), _matBone, k);
        }
        Part(swing, "Filet_Sang", new Vector3(0f, -2.62f, 0.1f), new Vector3(0.02f, 0.28f, 0.02f), _matBlood, k);
        Animate(swing.gameObject, GetSwingClip(Vector3.right, 3f + variant % 3, 4.4f + (variant % 3) * 0.6f, (variant % 5) * 1.2f));
        FloorDecal(name + "_Flaque", floorPos, RandomFlatDir(), 1.7f, 1.7f, 10, parent);
    }

    // ========================================================================
    // OBJETS ANIMÉS : clips d'animation créés par le générateur (aucun script d'exécution en plus)
    // ========================================================================
    // Point d'accroche au plafond (orienté par yaw) + enfant "Balancier" que l'animation fait osciller
    private static Transform NewSwing(string name, Vector3 floorPos, float yaw, Transform parent)
    {
        GameObject holder = new GameObject(name);
        holder.transform.SetParent(parent);
        holder.transform.SetPositionAndRotation(new Vector3(floorPos.x, WALL_H, floorPos.z), Quaternion.Euler(0f, yaw, 0f));
        GameObject swing = new GameObject("Balancier");
        swing.transform.SetParent(holder.transform, false);
        return swing.transform;
    }

    // Chaîne (avec ou sans crochet) qui oscille. Retourne le balancier pour y accrocher autre chose.
    private static Transform BuildHangingChain(string name, Vector3 floorPos, float length, bool hook, Transform parent, int variant)
    {
        Transform swing = NewSwing(name, floorPos, variant * 47f, parent);
        Part(swing, "Chaine", new Vector3(0f, -length * 0.5f, 0f), new Vector3(0.03f, length, 0.03f), _matChain, Kind.Dynamic);
        if (hook)
        {
            Part(swing, "Crochet_Tige", new Vector3(0f, -length - 0.06f, 0f), new Vector3(0.025f, 0.18f, 0.025f), _matChain, Kind.Dynamic);
            Part(swing, "Crochet_Courbe", new Vector3(0.05f, -length - 0.14f, 0f), new Vector3(0.12f, 0.025f, 0.025f), _matChain, Kind.Dynamic);
            Part(swing, "Crochet_Pointe", new Vector3(0.1f, -length - 0.1f, 0f), new Vector3(0.025f, 0.09f, 0.025f), _matChain, Kind.Dynamic);
        }
        Animate(swing.gameObject, GetSwingClip(variant % 2 == 0 ? Vector3.forward : Vector3.right, 4f + variant % 4, 2.8f + (variant % 3) * 0.6f, (variant % 5) * 1.1f));
        return swing;
    }

    // Ventilateur de plafond qui tourne lentement (pales à 2,7 m : au-dessus de la tête)
    private static void BuildFan(string name, Vector3 cellCenter, Transform parent, int variant)
    {
        GameObject holder = new GameObject(name);
        holder.transform.SetParent(parent);
        holder.transform.position = new Vector3(cellCenter.x, WALL_H, cellCenter.z);
        Part(holder.transform, "Tige", new Vector3(0f, -0.13f, 0f), new Vector3(0.04f, 0.26f, 0.04f), _matProp, Kind.Detail);

        GameObject rotor = new GameObject("Rotor");
        rotor.transform.SetParent(holder.transform, false);
        rotor.transform.localPosition = new Vector3(0f, -0.28f, 0f);
        Part(rotor.transform, "Moyeu", Vector3.zero, new Vector3(0.18f, 0.07f, 0.18f), _matProp, Kind.Dynamic);
        for (int b = 0; b < 4; b++)
        {
            Quaternion q = Quaternion.Euler(0f, b * 90f, 0f);
            Part(rotor.transform, "Pale", q * new Vector3(0.4f, 0f, 0f), new Vector3(0.62f, 0.015f, 0.15f), b == 0 ? _matBlood : _matProp, Kind.Dynamic, q * Quaternion.Euler(12f, 0f, 0f));
        }
        Animate(rotor, GetSpinClip(5f + variant * 1.5f));
    }

    // Lampe suspendue qui se balance : sa lumière (temps réel, vacillante) se déplace avec elle
    private static void BuildSwingLamp(string name, Vector3 cellCenter, Transform parent, int variant)
    {
        Transform swing = NewSwing(name, cellCenter, variant * 50f, parent);
        Part(swing, "Fil", new Vector3(0f, -0.4f, 0f), new Vector3(0.015f, 0.8f, 0.015f), _matProp, Kind.Dynamic);
        Part(swing, "Abat_Jour", new Vector3(0f, -0.83f, 0f), new Vector3(0.3f, 0.1f, 0.3f), _matProp, Kind.Dynamic);
        SpherePart(swing, "Ampoule", new Vector3(0f, -0.9f, 0f), 0.1f, _matPanelOn, Kind.Dynamic);

        Light l = NewLight("Lumiere", Vector3.zero, swing, LIGHT_COLOR, 1.3f, 5.5f, false);
        l.transform.localPosition = new Vector3(0f, -0.98f, 0f);
        LabyrinthInteractable flicker = l.gameObject.AddComponent<LabyrinthInteractable>();
        flicker.role = InteractableRole.FlickeringLight;
        flicker.zoneIdentifier = "Lampe_Suspendue";
        flicker.associatedLight = l;

        Animate(swing.gameObject, GetSwingClip(Vector3.forward, 7f, 3.1f + variant * 0.4f, variant * 1.3f));
    }

    private static void Animate(GameObject go, AnimationClip clip)
    {
        Animation anim = go.AddComponent<Animation>();
        anim.AddClip(clip, clip.name);
        anim.clip = clip;
        anim.playAutomatically = true;
        anim.wrapMode = WrapMode.Loop;
        anim.cullingType = AnimationCullingType.BasedOnRenderers; // aucun calcul quand l'objet est hors champ
    }

    private static AnimationClip GetSwingClip(Vector3 axis, float amplitudeDeg, float period, float phase)
    {
        string key = $"Balancement_{(axis.x > 0.5f ? "X" : axis.y > 0.5f ? "Y" : "Z")}_{K(amplitudeDeg)}_{K(period)}_{K(phase)}";
        return GetRotationClip(key, period, 16, u => AxisAngle(axis, amplitudeDeg * Mathf.Sin(u * Mathf.PI * 2f + phase)));
    }

    private static AnimationClip GetSpinClip(float period)
    {
        return GetRotationClip($"Rotation_Y_{K(period)}", period, 24, u => AxisAngle(Vector3.up, u * 360f));
    }

    // Clip "legacy" en boucle : 4 courbes de quaternion échantillonnées sur une période
    private static AnimationClip GetRotationClip(string key, float period, int keys, Func<float, Quaternion> pose)
    {
        if (_clips.TryGetValue(key, out AnimationClip cached) && cached != null) return cached;
        string path = $"{GEN_DIR}/Animations/{key}.anim";
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null)
        {
            clip = new AnimationClip { name = key, legacy = true, wrapMode = WrapMode.Loop };
            AnimationCurve cx = new AnimationCurve(), cy = new AnimationCurve(), cz = new AnimationCurve(), cw = new AnimationCurve();
            for (int i = 0; i <= keys; i++)
            {
                float u = i / (float)keys;
                Quaternion q = pose(u);
                cx.AddKey(u * period, q.x); cy.AddKey(u * period, q.y); cz.AddKey(u * period, q.z); cw.AddKey(u * period, q.w);
            }
            for (int i = 0; i <= keys; i++)
            {
                cx.SmoothTangents(i, 0f); cy.SmoothTangents(i, 0f); cz.SmoothTangents(i, 0f); cw.SmoothTangents(i, 0f);
            }
            clip.SetCurve("", typeof(Transform), "localRotation.x", cx);
            clip.SetCurve("", typeof(Transform), "localRotation.y", cy);
            clip.SetCurve("", typeof(Transform), "localRotation.z", cz);
            clip.SetCurve("", typeof(Transform), "localRotation.w", cw);
            AssetDatabase.CreateAsset(clip, path);
        }
        _clips[key] = clip;
        return clip;
    }

    private static Quaternion AxisAngle(Vector3 axis, float degrees)
    {
        float half = degrees * Mathf.Deg2Rad * 0.5f, s = Mathf.Sin(half);
        return new Quaternion(axis.x * s, axis.y * s, axis.z * s, Mathf.Cos(half));
    }

    private static string K(float v) { return F(v).Replace('.', 'p').Replace('-', 'm'); }

    // ========================================================================
    // REPÈRES ET NARRATION
    // ========================================================================
    private static Light NewLight(string name, Vector3 pos, Transform parent, Color color, float intensity, float range, bool bakeIt)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent);
        go.transform.position = pos;
        Light l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.intensity = intensity;
        l.range = range;
        l.lightmapBakeType = bakeIt ? LightmapBakeType.Baked : LightmapBakeType.Realtime;
        l.shadows = bakeIt ? LightShadows.Soft : LightShadows.None;
        return l;
    }

    // Mise en valeur discrète d'un objet interactif : fin contour lumineux au sol + éclairage ciblé au-dessus
    private static void Highlight(string name, Vector3 floorPos, float size)
    {
        Transform g = Sub(_decorRoot, "Reperes_Interactifs");
        float h = size * 0.5f;
        for (int s = -1; s <= 1; s += 2)
        {
            CreateBox($"{name}_Contour_Z{s}", floorPos + new Vector3(0f, 0.006f, s * h), new Vector3(size + 0.03f, 0.012f, 0.03f), g, _matHighlight, Kind.Detail, false);
            CreateBox($"{name}_Contour_X{s}", floorPos + new Vector3(s * h, 0.006f, 0f), new Vector3(0.03f, 0.012f, size - 0.03f), g, _matHighlight, Kind.Detail, false);
        }
        NewLight(name + "_Eclairage", floorPos + Vector3.up * 2.5f, Sub(_lightsRoot, "Reperes_Interactifs"),
            new Color(0.72f, 0.9f, 1f), _baked ? 1.1f : 0.8f, 3.4f, _baked);
    }

    // Panneau sur pied devant le spawn : explique le scénario et les 6 étapes (sans collision)
    private static void BuildStoryPanel(Vector3 spawn)
    {
        Vector3 basePos = spawn + new Vector3(1.25f, 0f, -2.3f); // devant le joueur, légèrement à sa gauche
        Vector3 normal = spawn - basePos;
        normal.y = 0f;
        normal.Normalize();
        Quaternion rot = Quaternion.LookRotation(normal);
        Vector3 right = rot * Vector3.right;

        GameObject root = new GameObject("Panneau_Scenario");
        root.transform.SetParent(Sub(_decorRoot, "Narration"));
        root.transform.position = basePos;
        CreateBox("Panneau_Fond", basePos + Vector3.up * 1.45f, new Vector3(1.5f, 1.5f, 0.04f), root.transform, _matProp, Kind.Detail, false, rot);
        for (int s = -1; s <= 1; s += 2)
            CreateBox("Panneau_Pied", basePos + right * (s * 0.62f) + Vector3.up * 0.35f, new Vector3(0.06f, 0.7f, 0.06f), root.transform, _matProp, Kind.Detail, false, rot);
        Decal("Panneau_Texte", basePos + Vector3.up * 1.45f + normal * 0.024f, normal, Vector3.up, 1.42f, 1.42f, 0, 1, 1, _matStory, root.transform);
        FloorDecal("Panneau_Sang", basePos + normal * 0.5f, normal, 0.9f, 0.9f, 14, root.transform);
        NewLight("Panneau_Eclairage", basePos + normal * 1.0f + Vector3.up * 2.2f, Sub(_lightsRoot, "Reperes_Interactifs"),
            new Color(1f, 0.9f, 0.75f), _baked ? 1.0f : 0.8f, 3.6f, _baked);
    }

    // Panneau d'instructions d'une salle, debout contre un mur (sans collision, lisible dans le noir)
    private static void BuildRoomSign(int i)
    {
        RoomSign rs = RoomSigns[i];
        Vector3 toWall = new Vector3(rs.wallDc, 0f, -rs.wallDr); // rangée +1 = Sud = -Z
        Vector3 normal = -toWall;
        Vector3 basePos = CellCenter(rs.r, rs.c) + toWall * (TILE * 0.5f - WALL_T * 0.5f - 0.22f);
        Quaternion rot = Quaternion.LookRotation(normal);
        Vector3 right = rot * Vector3.right;

        GameObject root = new GameObject($"Panneau_Salle_{i + 1}");
        root.transform.SetParent(Sub(_decorRoot, "Narration"));
        root.transform.position = basePos;
        CreateBox("Panneau_Fond", basePos + Vector3.up * 1.45f, new Vector3(1.4f, 1.4f, 0.04f), root.transform, _matProp, Kind.Detail, false, rot);
        for (int s = -1; s <= 1; s += 2)
            CreateBox("Panneau_Pied", basePos + right * (s * 0.58f) + Vector3.up * 0.37f, new Vector3(0.06f, 0.75f, 0.06f), root.transform, _matProp, Kind.Detail, false, rot);
        Decal("Panneau_Texte", basePos + Vector3.up * 1.45f + normal * 0.024f, normal, Vector3.up, 1.32f, 1.32f, 0, 1, 1, _roomSignMats[i], root.transform);
        NewLight("Panneau_Eclairage", basePos + normal * 1.0f + Vector3.up * 2.3f, Sub(_lightsRoot, "Reperes_Interactifs"),
            new Color(1f, 0.92f, 0.78f), _baked ? 0.9f : 0.7f, 3.2f, _baked);
    }

    // Panneau de félicitations sur le mur du fond de la sortie : caché, affiché par l'événement onExitReached
    private static void BuildBravoPanel(LabyrinthInteractable exit, Vector3 cc, Vector3 back)
    {
        GameObject bravo = new GameObject("Fin_Felicitations");
        bravo.transform.SetParent(exit.transform);
        bravo.transform.position = cc;
        Vector3 wallPoint = cc + back * (TILE * 0.5f - WALL_T * 0.5f);
        Decal("Bravo_Panneau", wallPoint + Vector3.up * 1.5f - back * 0.03f, -back, Vector3.up, 1.7f, 1.7f, 0, 1, 1, _matBravo, bravo.transform, Kind.Dynamic);
        NewLight("Bravo_Lumiere", wallPoint - back * 0.6f + Vector3.up * 1.6f, bravo.transform, new Color(0.3f, 1f, 0.5f), 1.6f, 5f, false);
        bravo.SetActive(false);
        // Branchement enregistré dans la scène : quand la sortie est franchie, le panneau s'affiche
        if (exit.onExitReached == null) exit.onExitReached = new UnityEvent();
        UnityEventTools.AddBoolPersistentListener(exit.onExitReached, new UnityAction<bool>(bravo.SetActive), true);
        EditorUtility.SetDirty(exit);
    }

    // ========================================================================
    // DÉCOR DES SALLES
    // ========================================================================
    private static void BuildDecorPillars(Transform decor)
    {
        foreach (Vector2Int v in DecorPillars)
        {
            Kit kit = KitAt(v.x, v.y);
            Transform g = Sub(decor, ZoneName(v.x, v.y));
            Vector3 p = new Vector3(VX(v.y), 0f, VZ(v.x));
            CreateBox($"Pilier_{v.x}_{v.y}", p + Vector3.up * (WALL_H * 0.5f), new Vector3(DECOR_PILLAR, WALL_H, DECOR_PILLAR), g, kit.wall, Kind.Structure);
            float s = DECOR_PILLAR + 2f * BASEBOARD_D;
            CreateBox($"Pilier_{v.x}_{v.y}_Plinthe", p + Vector3.up * (BASEBOARD_H * 0.5f), new Vector3(s, BASEBOARD_H, s), g, kit.trim, Kind.Detail, false);
            // une main ensanglantée sur une face sur deux
            if (_rng.NextDouble() < 0.5)
            {
                Vector3 face = _rng.NextDouble() < 0.5 ? Vector3.forward : Vector3.right;
                WallDecal($"Pilier_{v.x}_{v.y}_Main", p + face * (DECOR_PILLAR * 0.5f) + Vector3.up * 1.3f, face, R(-30f, 30f), 0.28f, 0.36f, 6, g);
            }
        }
    }

    private static void BuildPartitions(Transform decor)
    {
        foreach (Partition p in Partitions)
        {
            float a = p.horizontal ? VX(p.from) : VZ(p.from);
            float b = p.horizontal ? VX(p.to) : VZ(p.to);
            float dir = Mathf.Sign(b - a);
            if (VertexHasWall(p.horizontal ? p.line : p.from, p.horizontal ? p.from : p.line)) a += dir * WALL_T * 0.5f;
            if (VertexHasWall(p.horizontal ? p.line : p.to, p.horizontal ? p.to : p.line)) b -= dir * WALL_T * 0.5f;
            float len = Mathf.Abs(b - a), mid = (a + b) * 0.5f;
            float fixedCoord = p.horizontal ? VZ(p.line) : VX(p.line);

            int refR = p.horizontal ? p.line : Mathf.Min(p.from, p.to);
            int refC = p.horizontal ? Mathf.Min(p.from, p.to) : p.line;
            Kit kit = KitAt(refR, refC);
            Transform g = Sub(decor, ZoneName(refR, refC));
            string n = $"Cloison_{(p.horizontal ? "H" : "V")}_{p.line}_{p.from}";

            Vector3 Pos(float along, float y, float across) { return p.horizontal ? new Vector3(along, y, fixedCoord + across) : new Vector3(fixedCoord + across, y, along); }
            Vector3 Size(float along, float h, float thick) { return p.horizontal ? new Vector3(along, h, thick) : new Vector3(thick, h, along); }

            CreateBox(n, Pos(mid, PARTITION_H * 0.5f, 0f), Size(len, PARTITION_H, PARTITION_T), g, kit.wall, Kind.Detail);
            CreateBox(n + "_Rebord", Pos(mid, PARTITION_H + 0.02f, 0f), Size(len, 0.04f, PARTITION_T + 0.06f), g, _matRail, Kind.Detail, false);
            for (int s = -1; s <= 1; s += 2)
            {
                float off = s * (PARTITION_T * 0.5f + 0.003f);
                CreateBox(n + "_Filet" + s, Pos(mid, 0.75f, off), Size(len, 0.03f, 0.006f), g, _matStripe, Kind.Detail, false);
                CreateBox(n + "_Plinthe" + s, Pos(mid, BASEBOARD_H * 0.5f, s * (PARTITION_T * 0.5f + BASEBOARD_D * 0.5f)), Size(len, BASEBOARD_H, BASEBOARD_D), g, kit.trim, Kind.Detail, false);
            }
            // une éclaboussure sur une face de la cloison
            Vector3 nrm = p.horizontal ? Vector3.forward : Vector3.right;
            WallDecal(n + "_Sang", Pos(mid, 0.6f, PARTITION_T * 0.5f), nrm, R(-20f, 20f), 0.7f, 0.7f, _rng.Next(4), g);
        }
    }

    private static bool VertexHasWall(int vr, int vc)
    {
        bool h = (vc < Cols && vr <= Rows && _hW[vr, vc]) || (vc > 0 && vr <= Rows && _hW[vr, vc - 1]);
        bool v = (vr < Rows && vc <= Cols && _vW[vr, vc]) || (vr > 0 && vc <= Cols && _vW[vr - 1, vc]);
        return h || v;
    }

    // Chaise en bois, sans collision (petit décor : ne doit jamais bloquer le joueur). tipped = renversée sur le côté.
    private static void BuildChair(string name, Vector3 floorPos, float yaw, Transform parent, bool tipped = false)
    {
        GameObject chair = new GameObject(name);
        chair.transform.SetParent(parent);
        chair.transform.position = floorPos;
        Transform t = chair.transform;
        Vector3 o = floorPos;

        CreateBox("Assise", o + new Vector3(0f, 0.45f, 0f), new Vector3(0.44f, 0.05f, 0.42f), t, _matChairSeat, Kind.Detail, false);
        for (int sx = -1; sx <= 1; sx += 2)
            for (int sz = -1; sz <= 1; sz += 2)
                CreateBox("Pied", o + new Vector3(sx * 0.19f, 0.215f, sz * 0.18f), new Vector3(0.04f, 0.43f, 0.04f), t, _matChairWood, Kind.Detail, false);
        for (int sx = -1; sx <= 1; sx += 2)
            CreateBox("Montant", o + new Vector3(sx * 0.19f, 0.72f, -0.19f), new Vector3(0.04f, 0.5f, 0.04f), t, _matChairWood, Kind.Detail, false);
        CreateBox("Barreau_1", o + new Vector3(0f, 0.75f, -0.19f), new Vector3(0.42f, 0.05f, 0.03f), t, _matChairWood, Kind.Detail, false);
        CreateBox("Barreau_2", o + new Vector3(0f, 0.92f, -0.19f), new Vector3(0.42f, 0.05f, 0.03f), t, _matChairWood, Kind.Detail, false);
        Decal("Assise_Sang", o + new Vector3(0f, 0.475f + DECAL_GAP, 0f), Vector3.up, Vector3.forward, 0.36f, 0.36f, 14, DECAL_COLS, DECAL_COLS, _matDecal, t);

        GameObjectUtility.SetStaticEditorFlags(chair, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI);

        chair.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * (tipped ? Quaternion.Euler(0f, 0f, 90f) : Quaternion.identity);
        if (tipped) chair.transform.position += Vector3.up * 0.23f;
    }

    // ========================================================================
    // GAMEPLAY
    // ========================================================================
    private static void BuildSpawn(Vector3 cc, Transform parent)
    {
        Quaternion rot = Quaternion.Euler(0f, 180f, 0f);
        GameObject root = new GameObject("Entry_Spawn_Zone");
        root.transform.SetParent(parent);
        root.transform.SetPositionAndRotation(cc, rot);

        CreateBox("Spawn_Pad", cc + new Vector3(0f, 0.008f, 0f), new Vector3(1.4f, 0.016f, 1.4f), root.transform, _matSpawn, Kind.Detail, false);
        CreateBox("Spawn_Fleche", cc + new Vector3(0f, 0.02f, -0.45f), new Vector3(0.25f, 0.01f, 0.6f), root.transform, _matSpawn, Kind.Detail, false);

        LabyrinthInteractable comp = root.AddComponent<LabyrinthInteractable>();
        comp.role = InteractableRole.SpawnPointZone;
        comp.zoneIdentifier = "Zone1_Spawn";

        BuildStoryPanel(cc);
    }

    private static void PlacePlayerAtSpawn(Vector3 pos, Quaternion rot)
    {
        Transform xr = FindXROrigin();
        if (xr != null)
        {
            Undo.RecordObject(xr, "Placer le XR Origin");
            xr.SetPositionAndRotation(pos, rot);
            Debug.Log($"[Labyrinthe] XR Origin placé au spawn {pos}.");
        }

        SimplePlayerController pc = Object.FindAnyObjectByType<SimplePlayerController>();
        if (pc != null)
        {
            CharacterController cc = pc.GetComponent<CharacterController>();
            float lift = cc != null ? cc.height * 0.5f - cc.center.y + cc.skinWidth : 1f;
            Undo.RecordObject(pc.transform, "Placer le joueur PC");
            pc.transform.SetPositionAndRotation(pos + Vector3.up * lift, rot);
            Debug.Log("[Labyrinthe] Joueur PC (SimplePlayerController) placé au spawn.");
        }

        if (xr == null && pc == null)
            Debug.LogWarning("[Labyrinthe] Aucun XR Origin ni SimplePlayerController dans la scène : ajoute-en un puis régénère (voir le guide).");
    }

    private static LabyrinthInteractable BuildExit(int r, int c, Vector3 cc, Transform parent)
    {
        GameObject root = new GameObject("Exit_Goal_Zone");
        root.transform.SetParent(parent);
        root.transform.position = cc;

        Vector3 back = DeadEndBackDirection(r, c);
        bool acrossX = Mathf.Abs(back.z) > 0.5f;
        Vector3 Across(float v) { return acrossX ? new Vector3(v, 0f, 0f) : new Vector3(0f, 0f, v); }
        Vector3 SizeA(float along, float h, float thick) { return acrossX ? new Vector3(along, h, thick) : new Vector3(thick, h, along); }

        CreateBox("Exit_Pad", cc + new Vector3(0f, 0.01f, 0f), new Vector3(1.8f, 0.02f, 1.8f), root.transform, _matExit, Kind.Detail, false);
        CreateBox("Exit_Arche_G", cc + Across(-0.9f) + Vector3.up * 1.2f, SizeA(0.15f, 2.4f, 0.15f), root.transform, _matProp, Kind.Detail);
        CreateBox("Exit_Arche_D", cc + Across(0.9f) + Vector3.up * 1.2f, SizeA(0.15f, 2.4f, 0.15f), root.transform, _matProp, Kind.Detail);
        GameObject header = CreateBox("Exit_Arche_Bandeau", cc + Vector3.up * 2.49f, SizeA(1.95f, 0.18f, 0.16f), root.transform, _matIndicator, Kind.Dynamic, false);

        GameObject lightObj = new GameObject("Exit_Beacon_Light");
        lightObj.transform.SetParent(root.transform);
        lightObj.transform.position = cc + Vector3.up * 2.2f;
        Light exitLight = lightObj.AddComponent<Light>();
        exitLight.type = LightType.Point;
        exitLight.lightmapBakeType = LightmapBakeType.Realtime;
        exitLight.color = new Color(0.2f, 1.0f, 0.4f);
        exitLight.intensity = 2.2f;
        exitLight.range = 6.0f;
        exitLight.shadows = LightShadows.None;
        exitLight.enabled = false;

        BoxCollider trig = root.AddComponent<BoxCollider>();
        trig.isTrigger = true;
        trig.center = new Vector3(0f, 1.1f, 0f);
        trig.size = new Vector3(1.8f, 2.2f, 1.8f);

        LabyrinthInteractable comp = root.AddComponent<LabyrinthInteractable>();
        comp.role = InteractableRole.ExitGoalZone;
        comp.zoneIdentifier = "Zone5_Sortie";
        comp.associatedLight = exitLight;
        comp.statusIndicatorRenderer = header.GetComponent<Renderer>();
        comp.isActivated = false; // déverrouillée par LabyrinthProgress uniquement

        BuildBravoPanel(comp, cc, back);
        return comp;
    }

    private static LabyrinthInteractable BuildDoorway(string doorName, string zoneId, int r, int c, Vector3 cc,
        Transform wallGroup, Transform parent, bool grille, Transform lights, bool baked)
    {
        bool eastWest = IsEastWestPassage(r, c);
        Func<Vector3, Vector3> O = v => eastWest ? new Vector3(v.z, v.y, v.x) : v;

        CreateBox($"{doorName}_Chambranle_G", cc + O(new Vector3(-0.85f, 1.5f, 0f)), O(new Vector3(0.5f, WALL_H, WALL_T)), wallGroup, KitAt(r, c).wall, Kind.Structure);
        CreateBox($"{doorName}_Chambranle_D", cc + O(new Vector3(0.85f, 1.5f, 0f)), O(new Vector3(0.5f, WALL_H, WALL_T)), wallGroup, KitAt(r, c).wall, Kind.Structure);
        CreateBox($"{doorName}_Linteau", cc + O(new Vector3(0f, 2.6f, 0f)), O(new Vector3(1.2f, 0.8f, WALL_T)), wallGroup, KitAt(r, c).wall, Kind.Structure);

        // Empreintes de mains de part et d'autre de l'ouverture : quelqu'un a essayé de forcer le passage
        for (int s = -1; s <= 1; s += 2)
            WallDecal($"{doorName}_Main{s}", cc + O(new Vector3(-0.82f, 1.25f, s * (WALL_T * 0.5f))), O(new Vector3(0f, 0f, s)), s * 18f, 0.28f, 0.36f, 6 + (s > 0 ? 1 : 0), wallGroup);

        // Lumière de secours rouge (bakée) au-dessus de chaque porte
        if (baked)
        {
            GameObject emergency = new GameObject($"{doorName}_LumiereSecours");
            emergency.transform.SetParent(lights);
            emergency.transform.position = cc + Vector3.up * 2.55f;
            Light el = emergency.AddComponent<Light>();
            el.type = LightType.Point;
            el.lightmapBakeType = LightmapBakeType.Baked;
            el.color = new Color(1f, 0.12f, 0.06f);
            el.intensity = 0.9f;
            el.range = 3.5f;
            el.shadows = LightShadows.Soft;
        }

        GameObject holder = new GameObject($"{doorName}_Interactive");
        holder.transform.SetParent(parent);
        holder.transform.position = cc;

        GameObject lamp = CreateBox($"{doorName}_Voyant", cc + O(new Vector3(0f, 2.35f, 0.12f)), O(new Vector3(0.35f, 0.12f, 0.06f)), holder.transform, _matIndicator, Kind.Dynamic, false);
        GameObject leaf = CreateBox($"{doorName}_Battant", cc + O(new Vector3(0f, 1.1f, 0f)), O(new Vector3(1.2f, 2.2f, 0.1f)), holder.transform, grille ? _matGrille : _matDoor, Kind.Dynamic);

        AudioSource audio = leaf.AddComponent<AudioSource>();
        audio.playOnAwake = false;
        audio.loop = false;
        audio.spatialBlend = 1.0f;
        audio.rolloffMode = AudioRolloffMode.Logarithmic;
        audio.minDistance = 1.0f;
        audio.maxDistance = 7.0f;
        audio.dopplerLevel = 0f;
        audio.spatialize = !string.IsNullOrEmpty(AudioSettings.GetSpatializerPluginName());

        LabyrinthInteractable ctrl = holder.AddComponent<LabyrinthInteractable>();
        ctrl.role = InteractableRole.SlidingDoor;
        ctrl.zoneIdentifier = zoneId;
        ctrl.movingPart = leaf.transform;
        ctrl.statusIndicatorRenderer = lamp.GetComponent<Renderer>();
        ctrl.spatialAudioSource = audio;
        ctrl.transitionDuration = 1.6f;
        ctrl.closedLocalPosition = new Vector3(0f, 1.1f, 0f);
        ctrl.openLocalPosition = grille ? new Vector3(0f, 3.35f, 0f) : O(new Vector3(1.25f, 1.1f, 0f));
        return ctrl;
    }

    private static LabyrinthInteractable BuildLever(string name, string zoneId, Vector3 pos, Transform parent, bool cylinder)
    {
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent);
        root.transform.position = pos;

        BoxCollider trig = root.AddComponent<BoxCollider>();
        trig.isTrigger = true;
        trig.center = new Vector3(0f, 0.9f, 0f);
        trig.size = new Vector3(1.4f, 1.8f, 1.4f);

        LabyrinthInteractable ctrl = root.AddComponent<LabyrinthInteractable>();
        ctrl.role = InteractableRole.LeverSwitch;
        ctrl.zoneIdentifier = zoneId;
        ctrl.transitionDuration = 0.6f;

        GameObject desk = CreateBox("Pupitre", pos + new Vector3(0f, 0.45f, 0f), new Vector3(0.6f, 0.9f, 0.5f), root.transform, _matProp, Kind.Detail);
        GameObject led = CreateBox("Voyant", pos + new Vector3(0f, 0.92f, 0.2f), new Vector3(0.15f, 0.05f, 0.08f), root.transform, _matIndicator, Kind.Dynamic, false);
        DressLeverBase(desk, led, pos, root.transform); // boîtier power_box_01 (la boîte reste comme collider)

        GameObject pivot = new GameObject(cylinder ? "Cylindre_Pivot" : "Levier_Pivot");
        pivot.transform.SetParent(root.transform);
        pivot.transform.localPosition = new Vector3(0f, cylinder ? 1.1f : 0.9f, cylinder ? -0.05f : 0f);
        pivot.transform.localRotation = Quaternion.identity;

        if (cylinder)
        {
            GameObject drum = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            drum.name = "Cylindre_Tambour";
            drum.transform.SetParent(pivot.transform, false);
            drum.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            drum.transform.localScale = new Vector3(0.3f, 0.25f, 0.3f);
            drum.GetComponent<Renderer>().sharedMaterial = _matDoor;
            CreateBox("Cylindre_Repere", pivot.transform.position + new Vector3(0f, 0.15f, 0f), new Vector3(0.52f, 0.03f, 0.05f), pivot.transform, _matSpawn, Kind.Dynamic, false);
        }
        else
        {
            CreateBox("Levier_Manche", pivot.transform.position + new Vector3(0f, 0.22f, 0f), new Vector3(0.06f, 0.45f, 0.06f), pivot.transform, _matProp, Kind.Dynamic, false);
            CreateBox("Levier_Pommeau", pivot.transform.position + new Vector3(0f, 0.47f, 0f), new Vector3(0.11f, 0.11f, 0.11f), pivot.transform, _matIndicator, Kind.Dynamic, false);
        }
        pivot.transform.localRotation = Quaternion.Euler(-35f, 0f, 0f);

        // Le pupitre est maculé de sang : on comprend qu'il "fonctionne" et qu'on doit s'en approcher
        Decal("Pupitre_Sang", pos + new Vector3(0f, 0.9f + DECAL_GAP, -0.1f), Vector3.up, Vector3.forward, 0.35f, 0.3f, 15, DECAL_COLS, DECAL_COLS, _matDecal, root.transform);

        ctrl.movingPart = pivot.transform;
        ctrl.statusIndicatorRenderer = led.GetComponent<Renderer>();
        ctrl.closedLocalEuler = new Vector3(-35f, 0f, 0f);
        ctrl.openLocalEuler = new Vector3(35f, 0f, 0f);
        Highlight(name, pos, 1.0f);
        return ctrl;
    }

    private static LabyrinthInteractable BuildPlate(Vector3 pos, Transform parent)
    {
        GameObject root = new GameObject("Zone3_PlaquePression");
        root.transform.SetParent(parent);
        root.transform.position = pos;

        BoxCollider trig = root.AddComponent<BoxCollider>();
        trig.isTrigger = true;
        trig.center = new Vector3(0f, 0.25f, 0f);
        trig.size = new Vector3(1.0f, 0.5f, 1.0f);

        LabyrinthInteractable ctrl = root.AddComponent<LabyrinthInteractable>();
        ctrl.role = InteractableRole.PressurePlate;
        ctrl.zoneIdentifier = "Zone3";
        ctrl.minimumMass = 5f;
        ctrl.transitionDuration = 0.3f;

        CreateBox("Plaque_Cadre", pos + new Vector3(0f, 0.02f, 0f), new Vector3(1.1f, 0.04f, 1.1f), root.transform, _matProp, Kind.Detail);
        GameObject pad = CreateBox("Plaque_Dalle", pos + new Vector3(0f, 0.06f, 0f), new Vector3(0.9f, 0.06f, 0.9f), root.transform, _matIndicator, Kind.Dynamic);

        ctrl.movingPart = pad.transform;
        ctrl.statusIndicatorRenderer = pad.GetComponent<Renderer>();
        ctrl.closedLocalPosition = new Vector3(0f, 0.06f, 0f);
        ctrl.openLocalPosition = new Vector3(0f, 0.02f, 0f);
        Highlight("Zone3_PlaquePression", pos, 1.4f);
        return ctrl;
    }

    private static void BuildStone(Vector3 cc, Transform parent)
    {
        GameObject stone = CreateBox("Prop_Pierre_Interactive", cc + new Vector3(0f, 0.235f, 0f), new Vector3(0.45f, 0.45f, 0.45f), parent, _matStoneGlow, Kind.Dynamic);
        Highlight("Prop_Pierre", cc, 0.8f);
        Rigidbody rb = stone.AddComponent<Rigidbody>();
        rb.mass = 8f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        AddGrab(stone);
        FloorDecal("Pierre_Trainee", cc + new Vector3(0.5f, 0f, 0f), Vector3.right, 0.45f, 1.0f, 9, parent); // la pierre a été traînée ici
    }

    private static LabyrinthInteractable BuildReceptacle(string name, string zoneId, Vector3 pos, string keyword, Transform parent)
    {
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent);
        root.transform.position = pos;

        BoxCollider trig = root.AddComponent<BoxCollider>();
        trig.isTrigger = true;
        trig.center = new Vector3(0f, 1.1f, 0f);
        trig.size = new Vector3(0.6f, 0.5f, 0.6f);

        LabyrinthInteractable ctrl = root.AddComponent<LabyrinthInteractable>();
        ctrl.role = InteractableRole.KeyReceptacle;
        ctrl.zoneIdentifier = zoneId;
        ctrl.requiredItemKeyword = keyword;
        ctrl.transitionDuration = 0.6f;

        CreateBox("Socle", pos + new Vector3(0f, 0.45f, 0f), new Vector3(0.5f, 0.9f, 0.5f), root.transform, _matProp, Kind.Detail);
        GameObject core = CreateBox("Socle_Coeur", pos + new Vector3(0f, 0.98f, 0f), new Vector3(0.22f, 0.16f, 0.22f), root.transform, _matIndicator, Kind.Dynamic);

        ctrl.movingPart = core.transform;
        ctrl.statusIndicatorRenderer = core.GetComponent<Renderer>();
        ctrl.closedLocalPosition = new Vector3(0f, 0.98f, 0f);
        ctrl.openLocalPosition = new Vector3(0f, 0.89f, 0f);
        Highlight(name, pos, 0.95f);
        return ctrl;
    }

    private static void BuildKeyNiche(int r, int c, Vector3 cc, Transform decor, Transform triggers)
    {
        Vector3 back = DeadEndBackDirection(r, c);
        CreateBox("Niche_Socle", cc + back * 0.75f + Vector3.up * 0.45f, new Vector3(0.4f, 0.9f, 0.4f), decor, _matProp, Kind.Detail);
        Decal("Niche_Socle_Sang", cc + back * 0.75f + Vector3.up * (0.9f + DECAL_GAP), Vector3.up, Vector3.forward, 0.36f, 0.36f, 14, DECAL_COLS, DECAL_COLS, _matDecal, decor);

        GameObject key = CreateBox("Prop_Key_Cle_Interactive", cc + back * 0.75f + Vector3.up * 0.925f, new Vector3(0.06f, 0.04f, 0.22f), triggers, _matSpawn, Kind.Dynamic);
        Rigidbody rb = key.AddComponent<Rigidbody>();
        rb.mass = 0.3f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        AddGrab(key);
        Highlight("Prop_Cle", cc + back * 0.75f, 0.66f);
    }

    private static void BuildSteleAndLantern(int r, int c, Vector3 cc, Transform decor, Transform triggers)
    {
        Vector3 back = DeadEndBackDirection(r, c);
        bool alongZ = Mathf.Abs(back.z) > 0.5f;
        CreateBox("Stele_Inscriptions", cc + back * 1.05f + Vector3.up * 1.4f, alongZ ? new Vector3(1.4f, 1.6f, 0.1f) : new Vector3(0.1f, 1.6f, 1.4f), decor, _matStone, Kind.Detail);
        WallDecal("Stele_Coulures", cc + back * 1.0f + Vector3.up * 1.5f, -back, 0f, 1.2f, 1.4f, 4, decor);
        CreateBox("Lanterne_Socle", cc + back * 0.55f + Vector3.up * 0.45f, new Vector3(0.45f, 0.9f, 0.45f), decor, _matProp, Kind.Detail);

        GameObject lantern = CreateBox("Prop_Lanterne_Interactive", cc + back * 0.55f + Vector3.up * 1.065f, new Vector3(0.22f, 0.32f, 0.22f), triggers, _matPanelOn, Kind.Dynamic);
        Rigidbody rb = lantern.AddComponent<Rigidbody>();
        rb.mass = 1.5f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        AddGrab(lantern);
        DressLantern(lantern); // modèle Lantern_01 (la boîte garde le collider et le nom attendu par l'autel)
        Highlight("Prop_Lanterne", cc + back * 0.55f, 0.75f);

        GameObject lightObj = new GameObject("Lanterne_Light");
        lightObj.transform.SetParent(lantern.transform);
        lightObj.transform.position = lantern.transform.position;
        Light l = lightObj.AddComponent<Light>();
        l.type = LightType.Point;
        l.lightmapBakeType = LightmapBakeType.Realtime;
        l.color = new Color(1.0f, 0.72f, 0.40f);
        l.intensity = 1.6f;
        l.range = 5.0f;
        l.shadows = LightShadows.None;
    }

    private static void BuildRubble(int r, int c, Vector3 cc, Transform g)
    {
        Vector3 back = DeadEndBackDirection(r, c);
        Vector3 basePos = cc + back * 0.5f;
        CreateBox("Gravats_1", basePos + new Vector3(-0.3f, 0.35f, 0.2f), new Vector3(0.9f, 0.7f, 0.9f), g, _matStone, Kind.Detail, true, Quaternion.Euler(0f, 17f, 6f));
        CreateBox("Gravats_2", basePos + new Vector3(0.45f, 0.25f, -0.25f), new Vector3(0.7f, 0.5f, 0.7f), g, _matStone, Kind.Detail, true, Quaternion.Euler(4f, -28f, 0f));
        CreateBox("Gravats_3", basePos + new Vector3(0.1f, 0.12f, 0.6f), new Vector3(0.4f, 0.24f, 0.35f), g, _matStone, Kind.Detail, false, Quaternion.Euler(0f, 40f, 0f));

        // Un bras dépasse des gravats (sans collision)
        bool alongZ = Mathf.Abs(back.z) > 0.5f;
        CreateBox("Gravats_Bras", cc - back * 0.25f + Vector3.up * 0.07f, alongZ ? new Vector3(0.11f, 0.11f, 0.55f) : new Vector3(0.55f, 0.11f, 0.11f), g, _matShirt, Kind.Detail, false);
        CreateBox("Gravats_Main", cc - back * 0.57f + Vector3.up * 0.06f, new Vector3(0.1f, 0.09f, 0.1f), g, _matSkin, Kind.Detail, false);
        FloorDecal("Gravats_Flaque", cc - back * 0.4f, back, 1.3f, 1.3f, 10, g);
    }

    private static void BuildSealedDoor(int r, int c, Vector3 cc, Transform g)
    {
        Vector3 back = DeadEndBackDirection(r, c);
        bool alongZ = Mathf.Abs(back.z) > 0.5f;
        Vector3 S(float across, float h, float thick) { return alongZ ? new Vector3(across, h, thick) : new Vector3(thick, h, across); }
        Vector3 side = alongZ ? Vector3.right : Vector3.forward;

        CreateBox("FaussePorte_Battant", cc + back * 1.06f + Vector3.up * 1.1f, S(1.2f, 2.2f, 0.08f), g, _matDoor, Kind.Detail);
        CreateBox("FaussePorte_Planche_1", cc + back * 1.0f + Vector3.up * 1.25f, S(1.4f, 0.12f, 0.03f), g, _matChairWood, Kind.Detail, false, Quaternion.AngleAxis(18f, back));
        CreateBox("FaussePorte_Planche_2", cc + back * 1.0f + Vector3.up * 1.75f, S(1.4f, 0.12f, 0.03f), g, _matChairWood, Kind.Detail, false, Quaternion.AngleAxis(-14f, back));
        CreateBox("FaussePorte_SerrureBrisee", cc + back * 1.0f + side * 0.42f + Vector3.up * 1.05f, S(0.12f, 0.2f, 0.06f), g, _matProp, Kind.Detail, false);
        WallDecal("FaussePorte_Griffures", cc + back * (1.02f - DECAL_GAP) + Vector3.up * 0.9f - side * 0.2f, -back, 0f, 0.6f, 0.6f, 12, g);
        // Mort en essayant de l'ouvrir : face contre terre, bras tendus vers la porte
        BuildLyingHuman("FaussePorte_Corps", cc - back * 0.15f, back, true, g, 1);
        FloorDecal("FaussePorte_Trainee", cc - back * 0.7f, back, 0.6f, 1.6f, 8, g);
    }

    private static void BuildCollapse(int r, int c, Vector3 cc, Transform g, Kit kit)
    {
        Vector3 back = DeadEndBackDirection(r, c);
        Vector3 p = cc + back * 0.45f;
        CreateBox("Effondrement_Tas", p + new Vector3(0f, 0.45f, 0f), new Vector3(1.4f, 0.9f, 1.4f), g, _matStone, Kind.Detail, true, Quaternion.Euler(0f, 12f, 0f));
        CreateBox("Effondrement_Dalle_1", p + new Vector3(0.2f, 1.2f, 0.1f), new Vector3(1.2f, 0.04f, 0.6f), g, kit.ceiling, Kind.Detail, true, Quaternion.Euler(28f, 20f, 10f));
        CreateBox("Effondrement_Dalle_2", p + new Vector3(-0.5f, 0.95f, -0.3f), new Vector3(0.6f, 0.04f, 0.6f), g, kit.ceiling, Kind.Detail, true, Quaternion.Euler(-35f, -15f, 5f));

        // Le néon arraché pend par un bord et se balance
        GameObject hinge = new GameObject("Effondrement_Neon_Charniere");
        hinge.transform.SetParent(g);
        hinge.transform.SetPositionAndRotation(cc + new Vector3(0.47f, 2.92f, 0.3f), Quaternion.Euler(0f, 0f, 38f));
        GameObject swing = new GameObject("Balancier");
        swing.transform.SetParent(hinge.transform, false);
        Part(swing.transform, "Neon", new Vector3(-0.6f, 0f, 0f), new Vector3(1.2f, 0.03f, 0.6f), _matPanelOff, Kind.Dynamic);
        Animate(swing, GetSwingClip(Vector3.forward, 4f, 2.6f, 0f));

        // Des jambes dépassent de l'éboulis (sans collision)
        Vector3 side = Vector3.Cross(Vector3.up, back);
        bool alongZ = Mathf.Abs(back.z) > 0.5f;
        for (int s = -1; s <= 1; s += 2)
            CreateBox("Effondrement_Jambe", cc - back * 0.55f + side * (s * 0.12f) + Vector3.up * 0.07f,
                alongZ ? new Vector3(0.14f, 0.14f, 0.75f) : new Vector3(0.75f, 0.14f, 0.14f), g, _matCloth, Kind.Detail, false);
        FloorDecal("Effondrement_Flaque", cc - back * 0.5f, back, 1.5f, 1.5f, 11, g);
    }

    // ========================================================================
    // FOSSE (Zone 5)
    // ========================================================================
    private static void BuildPit(Transform wallGroup, Transform triggers)
    {
        Vector2Int bridge = FindCell('=');
        if (bridge.x < 0) return;

        GameObject checkpoint = new GameObject("Zone5_Checkpoint");
        checkpoint.transform.SetParent(triggers);
        checkpoint.transform.SetPositionAndRotation(CellCenter(bridge.x - 1, bridge.y), Quaternion.Euler(0f, 180f, 0f));

        int[] dr = { -1, 1, 0, 0 };
        int[] dc = { 0, 0, -1, 1 };
        Kit kit = _kits[Theme.AmberDark];

        for (int r = 0; r < Rows; r++)
            for (int c = 0; c < Cols; c++)
            {
                if (!IsPit(r, c)) continue;
                Vector3 cc = CellCenter(r, c);

                CreateBox($"Fosse_Fond_{r}_{c}", cc + new Vector3(0f, -PIT_DEPTH - SLAB_T * 0.5f, 0f), new Vector3(TILE, SLAB_T, TILE), wallGroup, _matStone, Kind.Structure);
                if (_rng.NextDouble() < 0.6)
                    FloorDecal($"Fosse_Sang_{r}_{c}", cc + Vector3.down * PIT_DEPTH, RandomFlatDir(), 1.8f, 1.8f, 10 + _rng.Next(2), wallGroup);

                for (int d = 0; d < 4; d++)
                {
                    int nr = r + dr[d], nc = c + dc[d];
                    if (IsPit(nr, nc)) continue;
                    float top = IsWalkable(nr, nc) ? -SLAB_T : 0f;
                    float height = top + PIT_DEPTH;
                    Vector3 dir = new Vector3(dc[d], 0f, -dr[d]);
                    Vector3 pos = cc + dir * (TILE * 0.5f) + Vector3.up * (-PIT_DEPTH + height * 0.5f);
                    Vector3 size = dr[d] != 0 ? new Vector3(TILE + WALL_T, height, WALL_T) : new Vector3(WALL_T, height, TILE + WALL_T);
                    CreateBox($"Fosse_Paroi_{r}_{c}_{d}", pos, size, wallGroup, kit.wall, Kind.Structure);
                }

                GameObject kill = new GameObject($"Fosse_KillZone_{r}_{c}");
                kill.transform.SetParent(triggers);
                kill.transform.position = cc + Vector3.up * (-PIT_DEPTH * 0.6f);
                BoxCollider col = kill.AddComponent<BoxCollider>();
                col.isTrigger = true;
                col.size = new Vector3(TILE, 1.5f, TILE);
                LabyrinthInteractable kz = kill.AddComponent<LabyrinthInteractable>();
                kz.role = InteractableRole.KillZone;
                kz.zoneIdentifier = "Zone5_Fosse";
                kz.respawnPoint = checkpoint.transform;
            }
    }

    // ========================================================================
    // ENVIRONNEMENT
    // ========================================================================
    private static void BuildLightProbes(Transform lights)
    {
        List<Vector3> pts = new List<Vector3>();
        for (int r = 0; r < Rows; r++)
            for (int c = 0; c < Cols; c++)
            {
                if (!IsWalkable(r, c)) continue;
                Vector3 cc = CellCenter(r, c);
                pts.Add(cc + Vector3.up * 0.6f);
                pts.Add(cc + Vector3.up * 2.2f);
            }
        GameObject go = new GameObject("LightProbes");
        go.transform.SetParent(lights);
        go.transform.position = Vector3.zero;
        go.AddComponent<LightProbeGroup>().probePositions = pts.ToArray();
    }

    private static void ConfigureEnvironment(bool baked)
    {
        RenderSettings.ambientMode = AmbientMode.Trilight;
        float k = baked ? 0.8f : 1.0f; // ambiance claire : on voit bien où l'on va
        RenderSettings.ambientSkyColor = new Color(0.38f, 0.34f, 0.26f) * k;
        RenderSettings.ambientEquatorColor = new Color(0.30f, 0.22f, 0.16f) * k;
        RenderSettings.ambientGroundColor = new Color(0.16f, 0.10f, 0.08f) * k;

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.16f, 0.14f, 0.10f);   // brume jaunâtre (Backrooms), pas noire
        RenderSettings.fogDensity = 0.012f;  // brume légère, seulement au fond des très longs couloirs

        // La caméra du joueur n'est jamais modifiée (elle appartient au rôle 3) : le brouillard suffit à fermer la vue.

        if (!baked) return;

        string path = GEN_DIR + "/Labyrinth_LightingSettings.lighting";
        LightingSettings ls = AssetDatabase.LoadAssetAtPath<LightingSettings>(path);
        if (ls == null)
        {
            ls = new LightingSettings { name = "Labyrinth_LightingSettings" };
            AssetDatabase.CreateAsset(ls, path);
        }
        ls.bakedGI = true;
        ls.realtimeGI = false;
        ls.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
        ls.lightmapResolution = 8f;
        ls.lightmapMaxSize = 2048;
        ls.directionalityMode = LightmapsMode.NonDirectional;
        ls.ao = true;
        ls.aoMaxDistance = 1.0f;
        EditorUtility.SetDirty(ls);
        Lightmapping.lightingSettings = ls;
    }

    private static void AddTeleportationArea(Transform floors)
    {
        Type t = FindType("UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.TeleportationArea")
              ?? FindType("UnityEngine.XR.Interaction.Toolkit.TeleportationArea");
        if (t == null)
        {
            Debug.LogWarning("[Labyrinthe] XR Interaction Toolkit introuvable : TeleportationArea non ajoutée sur 'Floors'.");
            return;
        }
        floors.gameObject.AddComponent(t);
        Debug.Log("[Labyrinthe] TeleportationArea ajoutée sur 'Floors'.");
    }

    // Saisie XRI ajoutée par le générateur : le travail du rôle 2 n'est pas perdu à chaque regénération.
    // (Réglages par défaut d'XR Grab Interactable ; pour les changer, modifier cette méthode.)
    private static void AddGrab(GameObject item)
    {
        Type t = FindType("UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable") // XRI 3.x
              ?? FindType("UnityEngine.XR.Interaction.Toolkit.XRGrabInteractable");             // XRI 2.x
        if (t == null) return; // XRI pas encore installé : l'objet reste un simple Rigidbody
        if (item.GetComponent(t) == null) item.AddComponent(t);
    }

    private static GameObject FindRootIncludingInactive()
    {
        foreach (GameObject go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            if (go.name == ROOT_NAME) return go;
        return null;
    }

    // Le générateur ne crée ni caméra, ni joueur, ni rig XR : s'il en trouve sous l'ancien niveau,
    // c'est qu'ils y ont été déplacés par erreur. On les remet à la racine de la scène avant l'effacement.
    private static void RescuePlayerObjects(Transform levelRoot)
    {
        Type xrOrigin = FindType("Unity.XR.CoreUtils.XROrigin");
        List<Transform> targets = new List<Transform>();
        foreach (Transform t in levelRoot.GetComponentsInChildren<Transform>(true))
        {
            bool isPlayerThing = t.GetComponent<Camera>() != null || t.GetComponent<CharacterController>() != null
                                 || (xrOrigin != null && t.GetComponent(xrOrigin) != null);
            if (!isPlayerThing) continue;

            // On remonte jusqu'au rig XR ou au joueur qui contient cet objet
            Transform top = t;
            for (Transform p = t.parent; p != null && p != levelRoot; p = p.parent)
                if ((xrOrigin != null && p.GetComponent(xrOrigin) != null) || p.GetComponent<CharacterController>() != null) top = p;
            if (!targets.Contains(top)) targets.Add(top);
        }
        foreach (Transform t in targets)
        {
            if (!t.IsChildOf(levelRoot)) continue; // déjà sorti avec son parent
            Undo.SetTransformParent(t, null, "Sortir le joueur du labyrinthe");
            Debug.LogWarning($"[Labyrinthe] '{t.name}' était rangé dans {ROOT_NAME} : il a été remis à la racine de la scène pour ne pas être effacé.");
        }
    }

    // Toutes les caméras de la scène qui ne sont pas dans le labyrinthe (actives ou non)
    private static List<Camera> CamerasOutside(GameObject levelRoot)
    {
        List<Camera> list = new List<Camera>();
        foreach (Camera cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (levelRoot == null || !cam.transform.IsChildOf(levelRoot.transform)) list.Add(cam);
        return list;
    }

    // Vérifie après la génération que toutes les caméras du joueur sont toujours là, et signale les conflits
    private static void ReportCameras(List<Camera> before)
    {
        foreach (Camera cam in before)
            if (cam == null) Debug.LogError("[Labyrinthe] Une caméra a disparu pendant la génération : fais Ctrl+Z et envoie ce message.");

        List<string> active = new List<string>();
        foreach (Camera cam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
            if (cam.isActiveAndEnabled) active.Add(cam.transform.root.name + "/" + cam.name);

        if (active.Count == 0)
            Debug.LogWarning("[Labyrinthe] Aucune caméra active : active le XR Origin (XR Rig) ou le joueur PC 'player', sinon l'écran reste noir en Play.");
        else if (active.Count > 1)
            Debug.LogWarning("[Labyrinthe] Plusieurs caméras actives (" + string.Join(", ", active) + ") : une seule s'affiche dans la vue Game. Désactive le XR Origin pour tester au clavier, ou 'player' pour tester en VR.");
        else
            Debug.Log("[Labyrinthe] Caméra active : " + active[0] + " (aucune caméra n'a été modifiée).");
    }

    private static Transform FindXROrigin()
    {
        GameObject go = GameObject.Find("XR Origin (XR Rig)");
        if (go == null) go = GameObject.Find("XR Origin");
        if (go != null) return go.transform;
        Type t = FindType("Unity.XR.CoreUtils.XROrigin");
        if (t != null && Object.FindAnyObjectByType(t) is Component comp) return comp.transform;
        return null;
    }

    private static Type FindType(string fullName)
    {
        // TypeCache (API éditeur) : liste les scripts chargés sans parcourir les assemblies à la main
        foreach (Type t in TypeCache.GetTypesDerivedFrom<MonoBehaviour>())
            if (t.FullName == fullName) return t;
        return null;
    }

    // ========================================================================
    // VALIDATION DE LA TOPOLOGIE
    // ========================================================================
    public static bool RunTopologyChecks(bool showDialog)
    {
        StringBuilder report = new StringBuilder();
        int errors = 0;
        void Check(bool ok, string msg)
        {
            report.AppendLine((ok ? "[OK]     " : "[ERREUR] ") + msg);
            if (!ok) { errors++; Debug.LogError("[Validation Labyrinthe] " + msg); }
        }

        bool rectangular = true;
        foreach (string row in Map) if (row.Length != Cols) rectangular = false;
        Check(rectangular, "Toutes les rangées de la carte ont la même longueur");
        if (!rectangular) return Finish(report, errors, showDialog);

        foreach (char ch in "IKS1G2H3R4P5E=D")
            Check(FindCell(ch).x >= 0, $"Le repère '{ch}' existe dans la carte");

        // Progression stricte
        Check(CanReach('I', 'E', "", null), "La sortie (E) est atteignable");
        foreach (char gate in "1GHP=")
            Check(!CanReach('I', 'E', gate.ToString(), null), $"'{gate}' est obligatoire (aucun contournement)");
        foreach (Room room in Rooms)
        {
            if (room.Contains(FindCell('I').x, FindCell('I').y)) continue; // salle de départ
            HashSet<Vector2Int> cells = new HashSet<Vector2Int>();
            for (int r = room.rMin; r <= room.rMax; r++) for (int c = room.cMin; c <= room.cMax; c++) cells.Add(new Vector2Int(r, c));
            Check(!CanReach('I', 'E', "", cells), $"Traverser {room.label} est obligatoire");
        }
        Check(CanReach('I', 'K', "1", null), "La clé (K) est accessible avant D1");
        Check(CanReach('I', 'R', "H", null) && !CanReach('I', 'R', "G", null), "La pierre est entre D2 et D3");
        Check(CanReach('I', 'D', "P", null) && !CanReach('I', 'D', "H", null), "La lanterne est entre D3 et D4");
        Check(!CanReach('I', '4', "H", null) && !CanReach('I', '5', "P", null), "Cylindre après D3, autel après D4");

        // Aucune zone isolée
        List<string> isolated = new List<string>();
        bool[,] seen = Flood(FindCell('I'));
        for (int r = 0; r < Rows; r++)
            for (int c = 0; c < Cols; c++)
                if (IsWalkable(r, c) && !seen[r, c] && isolated.Count < 5) isolated.Add($"({r},{c})");
        Check(isolated.Count == 0, "Aucune zone isolée" + (isolated.Count > 0 ? " -> " + string.Join(" ", isolated) : ""));

        // Impasses : uniquement les culs-de-sac scénarisés, et au moins 8
        List<string> badDeadEnds = new List<string>();
        int deadEnds = 0;
        for (int r = 0; r < Rows; r++)
            for (int c = 0; c < Cols; c++)
            {
                if (!IsPassable(r, c) || PassableNeighbourCount(r, c) > 1) continue;
                if (DEAD_END_CHARS.IndexOf(Map[r][c]) >= 0) deadEnds++;
                else if (Map[r][c] != 'E') badDeadEnds.Add($"({r},{c})");
            }
        Check(badDeadEnds.Count == 0, "Aucune impasse non scénarisée" + (badDeadEnds.Count > 0 ? " -> " + string.Join(" ", badDeadEnds) : ""));
        Check(deadEnds >= 20, $"Au moins 20 culs-de-sac ({deadEnds})");

        // Boucles : une salle dont deux ouvertures se rejoignent par l'extérieur sans franchir de porte
        int loops = 0;
        foreach (Room room in Rooms) if (RoomHasLoop(room)) loops++;
        Check(loops >= 5, $"Une boucle ramène vers chacune des 5 salles ({loops}/5)");

        foreach (char door in GATE_CHARS)
        {
            Vector2Int p = FindCell(door);
            bool ok = p.x >= 0 && (IsNorthSouthPassage(p.x, p.y) || IsEastWestPassage(p.x, p.y));
            Check(ok, $"La porte '{door}' relie deux zones praticables (passage droit)");
        }

        foreach (Room room in Rooms)
        {
            bool full = true;
            for (int r = room.rMin; r <= room.rMax; r++)
                for (int c = room.cMin; c <= room.cMax; c++)
                    if (!IsWalkable(r, c)) full = false;
            Check(full, $"{room.label} est un rectangle praticable");
        }
        foreach (Vector2Int v in DecorPillars)
        {
            Room a = RoomAt(v.x - 1, v.y - 1);
            bool inside = a != null && a == RoomAt(v.x, v.y) && a == RoomAt(v.x - 1, v.y) && a == RoomAt(v.x, v.y - 1)
                          && !IsPit(v.x - 1, v.y - 1) && !IsPit(v.x, v.y) && !IsPit(v.x - 1, v.y) && !IsPit(v.x, v.y - 1);
            Check(inside, $"Le pilier décoratif ({v.x},{v.y}) est à l'intérieur d'une salle");
        }
        foreach (Spot s in Chairs) Check(IsWalkable(s.r, s.c) && Map[s.r][s.c] == '.', $"La chaise ({s.r},{s.c}) est sur une case libre");
        Check(AllFree(Hooks) && AllFree(BodyBags), "Les crochets et les housses sont sur des cases libres");
        Check(AllFree(HumansLying) && AllFree(HumansHanging), "Les cadavres allongés et pendus sont sur des cases libres");
        Check(AllFree(MonstersCrawling) && AllFree(MonstersHanging), "Les créatures sont sur des cases libres");
        Check(AllFree(Fans) && AllFree(SwingLamps), "Les ventilateurs et les lampes suspendues sont sur des cases libres");
        foreach (RoomSign rs in RoomSigns)
            Check(IsWalkable(rs.r, rs.c) && Map[rs.r][rs.c] == '.' && !IsWalkable(rs.r + rs.wallDr, rs.c + rs.wallDc) && RoomAt(rs.r, rs.c) != null,
                $"Le panneau « {rs.title} » est dans sa salle, contre un mur");
        Check(AllBackedByWall(HumansSitting) && AllBackedByWall(MonstersSlumped), "Les corps adossés ont bien un mur derrière eux");
        foreach (Writing w in Writings) Check(IsWalkable(w.r, w.c), $"L'inscription ({w.r},{w.c}) est sur une case praticable");

        return Finish(report, errors, showDialog);
    }

    private static bool AllFree(Spot[] spots)
    {
        foreach (Spot s in spots) if (!IsWalkable(s.r, s.c) || Map[s.r][s.c] != '.') return false;
        return true;
    }

    // Un corps adossé regarde vers 'yaw' : la case située derrière lui doit être pleine
    private static bool AllBackedByWall(Spot[] spots)
    {
        foreach (Spot s in spots)
        {
            Vector3 f = Quaternion.Euler(0f, s.yaw, 0f) * Vector3.forward;
            int br = s.r + Mathf.RoundToInt(f.z), bc = s.c - Mathf.RoundToInt(f.x); // rangée +1 = Sud = -Z
            if (!IsWalkable(s.r, s.c) || Map[s.r][s.c] != '.' || IsWalkable(br, bc)) return false;
        }
        return true;
    }

    private static bool RoomHasLoop(Room room)
    {
        List<Vector2Int> outs = new List<Vector2Int>();
        for (int r = room.rMin; r <= room.rMax; r++)
            for (int c = room.cMin; c <= room.cMax; c++)
                foreach (Vector2Int n in Neighbours(new Vector2Int(r, c)))
                    if (IsPassable(n.x, n.y) && !room.Contains(n.x, n.y) && GATE_CHARS.IndexOf(Map[n.x][n.y]) < 0 && !outs.Contains(n))
                        outs.Add(n);

        foreach (Vector2Int o in outs)
        {
            HashSet<Vector2Int> seen = new HashSet<Vector2Int> { o };
            Queue<Vector2Int> q = new Queue<Vector2Int>();
            q.Enqueue(o);
            while (q.Count > 0)
            {
                Vector2Int cur = q.Dequeue();
                foreach (Vector2Int n in Neighbours(cur))
                {
                    if (!IsPassable(n.x, n.y) || room.Contains(n.x, n.y) || GATE_CHARS.IndexOf(Map[n.x][n.y]) >= 0 || seen.Contains(n)) continue;
                    seen.Add(n);
                    q.Enqueue(n);
                }
            }
            foreach (Vector2Int other in outs) if (other != o && seen.Contains(other)) return true;
        }
        return false;
    }

    private static bool Finish(StringBuilder report, int errors, bool showDialog)
    {
        string summary = errors == 0 ? "Topologie valide." : $"{errors} erreur(s) de topologie.";
        Debug.Log($"[Validation Labyrinthe] {summary}\n{report}");
        if (showDialog) EditorUtility.DisplayDialog("Validation du labyrinthe", summary + "\n\n" + report, "OK");
        return errors == 0;
    }

    private static bool CanReach(char from, char to, string blocked, HashSet<Vector2Int> blockedCells)
    {
        Vector2Int start = FindCell(from), goal = FindCell(to);
        if (start.x < 0 || goal.x < 0) return false;
        bool[,] seen = new bool[Rows, Cols];
        Queue<Vector2Int> q = new Queue<Vector2Int>();
        q.Enqueue(start);
        seen[start.x, start.y] = true;
        while (q.Count > 0)
        {
            Vector2Int cur = q.Dequeue();
            if (cur == goal) return true;
            foreach (Vector2Int n in Neighbours(cur))
            {
                if (!IsPassable(n.x, n.y) || seen[n.x, n.y] || blocked.IndexOf(Map[n.x][n.y]) >= 0) continue;
                if (blockedCells != null && blockedCells.Contains(n)) continue;
                seen[n.x, n.y] = true;
                q.Enqueue(n);
            }
        }
        return false;
    }

    private static bool[,] Flood(Vector2Int start)
    {
        bool[,] seen = new bool[Rows, Cols];
        if (start.x < 0) return seen;
        Queue<Vector2Int> q = new Queue<Vector2Int>();
        q.Enqueue(start);
        seen[start.x, start.y] = true;
        while (q.Count > 0)
        {
            Vector2Int cur = q.Dequeue();
            foreach (Vector2Int n in Neighbours(cur))
            {
                if (!IsWalkable(n.x, n.y) || seen[n.x, n.y]) continue;
                seen[n.x, n.y] = true;
                q.Enqueue(n);
            }
        }
        return seen;
    }

    private static IEnumerable<Vector2Int> Neighbours(Vector2Int p)
    {
        yield return new Vector2Int(p.x - 1, p.y);
        yield return new Vector2Int(p.x + 1, p.y);
        yield return new Vector2Int(p.x, p.y - 1);
        yield return new Vector2Int(p.x, p.y + 1);
    }

    // ========================================================================
    // UTILITAIRES DE CARTE
    // ========================================================================
    private static bool IsWalkable(int r, int c) { return r >= 0 && r < Rows && c >= 0 && c < Cols && Map[r][c] != '#'; }
    private static bool IsPassable(int r, int c) { return IsWalkable(r, c) && Map[r][c] != 'O'; }
    private static bool IsPit(int r, int c) { return IsWalkable(r, c) && (Map[r][c] == 'O' || Map[r][c] == '='); }

    private static bool IsNorthSouthPassage(int r, int c)
    {
        return IsPassable(r - 1, c) && IsPassable(r + 1, c) && !IsWalkable(r, c - 1) && !IsWalkable(r, c + 1);
    }

    private static bool IsEastWestPassage(int r, int c)
    {
        return IsPassable(r, c - 1) && IsPassable(r, c + 1) && !IsWalkable(r - 1, c) && !IsWalkable(r + 1, c);
    }

    private static Vector2Int FindCell(char ch)
    {
        for (int r = 0; r < Rows; r++)
        {
            int c = Map[r].IndexOf(ch);
            if (c >= 0) return new Vector2Int(r, c);
        }
        return new Vector2Int(-1, -1);
    }

    private static Vector3 DeadEndBackDirection(int r, int c)
    {
        if (IsPassable(r - 1, c)) return Vector3.back;
        if (IsPassable(r + 1, c)) return Vector3.forward;
        if (IsPassable(r, c - 1)) return Vector3.right;
        return Vector3.left;
    }

    private static Room RoomAt(int r, int c)
    {
        foreach (Room room in Rooms) if (room.Contains(r, c)) return room;
        return null;
    }

    private static string ZoneName(int r, int c)
    {
        Room room = RoomAt(r, c);
        if (room != null) return room.name;
        return IsWalkable(r, c) && DEAD_END_CHARS.IndexOf(Map[r][c]) >= 0 ? "CulsDeSac" : "Couloirs";
    }

    private static Kit KitAt(int r, int c)
    {
        Room room = RoomAt(r, c);
        return room != null ? _kits[room.theme] : CorridorKit(r, c); // couloir principal ou secondaire
    }

    private static Vector3 CellCenter(int r, int c) { return new Vector3(c * TILE + _xOrigin, 0f, -r * TILE + _zOrigin); }
    private static float VX(int vc) { return _xOrigin - TILE * 0.5f + vc * TILE; }
    private static float VZ(int vr) { return _zOrigin + TILE * 0.5f - vr * TILE; }

    private static Transform Group(string name, Transform parent)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent);
        go.transform.localPosition = Vector3.zero;
        return go.transform;
    }

    private static Transform Sub(Transform parent, string zone)
    {
        // Un dictionnaire de sous-groupes par parent (plus besoin de GetInstanceID, obsolète en Unity 6.3+)
        if (!_groups.TryGetValue(parent, out Dictionary<string, Transform> children))
        {
            children = new Dictionary<string, Transform>();
            _groups[parent] = children;
        }
        if (!children.TryGetValue(zone, out Transform t) || t == null)
        {
            t = Group(zone, parent);
            children[zone] = t;
        }
        return t;
    }

    // ========================================================================
    // GÉOMÉTRIE : boîtes à UV monde + décalcomanies (quads en atlas)
    // ========================================================================
    private static GameObject CreateBox(string name, Vector3 center, Vector3 size, Transform parent, Material mat,
        Kind kind, bool collider = true, Quaternion? rotation = null)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent);
        go.transform.position = center;
        if (rotation.HasValue) go.transform.rotation = rotation.Value;

        go.AddComponent<MeshFilter>().sharedMesh = GetBoxMesh(size);
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;

        if (collider) go.AddComponent<BoxCollider>().size = size;
        ApplyKind(go, mr, kind);
        return go;
    }

    private static void ApplyKind(GameObject go, MeshRenderer mr, Kind kind)
    {
        switch (kind)
        {
            case Kind.Structure:
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI |
                    StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
                break;
            case Kind.Detail:
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI |
                    StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
                mr.receiveGI = ReceiveGI.LightProbes;
                break;
        }
    }

    // Décalcomanie murale : 'roll' fait pivoter le motif dans le plan du mur
    private static void WallDecal(string name, Vector3 wallPoint, Vector3 normal, float roll, float w, float h, int index, Transform parent)
    {
        Vector3 up = Quaternion.AngleAxis(roll, normal) * Vector3.up;
        Decal(name, wallPoint + normal * LayerGap(index), normal, up, w, h, index, DECAL_COLS, DECAL_COLS, _matDecal, parent);
    }

    // Décalcomanie au sol : 'dir' = direction du "haut" du motif (sens de la traînée)
    private static void FloorDecal(string name, Vector3 floorPoint, Vector3 dir, float w, float h, int index, Transform parent)
    {
        Vector3 p = new Vector3(floorPoint.x, floorPoint.y + LayerGap(index), floorPoint.z);
        Decal(name, p, Vector3.up, dir.normalized, w, h, index, DECAL_COLS, DECAL_COLS, _matDecal, parent);
    }

    // Chaque type de motif a sa propre "couche" : deux motifs qui se chevauchent ne scintillent pas
    private static float LayerGap(int index) { return DECAL_GAP * (1f + (index % 5) * 0.45f); }

    private static void Decal(string name, Vector3 center, Vector3 normal, Vector3 up, float w, float h,
        int index, int cols, int rows, Material mat, Transform parent, Kind kind = Kind.Detail)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent);
        go.transform.SetPositionAndRotation(center, Quaternion.LookRotation(-normal, up)); // la face visible regarde 'normal'
        go.AddComponent<MeshFilter>().sharedMesh = GetQuadMesh(w, h, index, cols, rows);
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        ApplyKind(go, mr, kind);
    }

    private static Mesh GetQuadMesh(float w, float h, int index, int cols, int rows)
    {
        string key = $"Quad_{F(w)}x{F(h)}_{index}_{cols}x{rows}";
        if (_meshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;
        string path = $"{GEN_DIR}/Meshes/{key}.asset";
        Mesh disk = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (disk != null) { _meshCache[key] = disk; return disk; }

        float cx = index % cols, cy = index / cols;
        float u0 = cx / cols, u1 = (cx + 1) / cols, v0 = cy / rows, v1 = (cy + 1) / rows;
        float hw = w * 0.5f, hh = h * 0.5f;
        Mesh mesh = new Mesh { name = key };
        // Quad dans le plan XY local, face visible vers -Z (même convention que la face -Z des boîtes)
        mesh.vertices = new[] { new Vector3(-hw, -hh, 0f), new Vector3(hw, -hh, 0f), new Vector3(hw, hh, 0f), new Vector3(-hw, hh, 0f) };
        mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
        mesh.uv = new[] { new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u1, v1), new Vector2(u0, v1) };
        mesh.triangles = new[] { 0, 3, 2, 0, 2, 1 };
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        Unwrapping.GenerateSecondaryUVSet(mesh);
        AssetDatabase.CreateAsset(mesh, path);
        _meshCache[key] = mesh;
        return mesh;
    }

    private static Mesh GetBoxMesh(Vector3 size)
    {
        string key = "Box_" + F(size.x) + "x" + F(size.y) + "x" + F(size.z);
        if (_meshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

        string path = $"{GEN_DIR}/Meshes/{key}.asset";
        Mesh disk = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (disk != null) { _meshCache[key] = disk; return disk; }

        Vector3 h = size * 0.5f;
        Vector3[,] faces =
        {
            { Vector3.right,   Vector3.forward, Vector3.up },
            { Vector3.left,    Vector3.back,    Vector3.up },
            { Vector3.forward, Vector3.left,    Vector3.up },
            { Vector3.back,    Vector3.right,   Vector3.up },
            { Vector3.up,      Vector3.right,   Vector3.forward },
            { Vector3.down,    Vector3.left,    Vector3.forward },
        };

        List<Vector3> verts = new List<Vector3>(24);
        List<Vector3> norms = new List<Vector3>(24);
        List<Vector2> uvs = new List<Vector2>(24);
        List<int> tris = new List<int>(36);

        for (int f = 0; f < 6; f++)
        {
            Vector3 n = faces[f, 0], u = faces[f, 1], v = faces[f, 2];
            float hn = Mathf.Abs(Vector3.Dot(h, n)), hu = Mathf.Abs(Vector3.Dot(h, u)), hv = Mathf.Abs(Vector3.Dot(h, v));
            bool side = Mathf.Abs(n.y) < 0.5f;
            int baseIndex = verts.Count;
            for (int k = 0; k < 4; k++)
            {
                float su = (k == 1 || k == 2) ? 1f : -1f;
                float sv = (k >= 2) ? 1f : -1f;
                Vector3 p = n * hn + u * (su * hu) + v * (sv * hv);
                verts.Add(p);
                norms.Add(n);
                float uu = Vector3.Dot(p, u) * UV_DENSITY;
                float vv = side ? (p.y + h.y) * UV_DENSITY : Vector3.Dot(p, v) * UV_DENSITY;
                uvs.Add(new Vector2(uu, vv));
            }
            tris.Add(baseIndex); tris.Add(baseIndex + 3); tris.Add(baseIndex + 2);
            tris.Add(baseIndex); tris.Add(baseIndex + 2); tris.Add(baseIndex + 1);
        }

        Mesh mesh = new Mesh { name = key };
        mesh.SetVertices(verts);
        mesh.SetNormals(norms);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        Unwrapping.GenerateSecondaryUVSet(mesh);

        AssetDatabase.CreateAsset(mesh, path);
        _meshCache[key] = mesh;
        return mesh;
    }

    private static string F(float v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

    // ========================================================================
    // MATÉRIAUX
    // ========================================================================
    private static void CreateMaterials()
    {
        Texture2D chevron = GetTexture("Wall_Chevron", GenChevron, 3f, out Texture2D chevronN);
        Texture2D plain = GetTexture("Wall_Plain", GenPlainCream, 2f, out Texture2D plainN);
        Texture2D stripes = GetTexture("Wall_Stripes", GenAmberStripes, 2.5f, out Texture2D stripesN);
        Texture2D carpet = GetTexture("Carpet", GenCarpet, 4f, out Texture2D carpetN);
        Texture2D ceiling = GetTexture("Ceiling_Tiles", GenCeiling, 3f, out Texture2D ceilingN);

        Material trimLight = Lit("Mat_Plinthe_Claire", null, new Color(0.70f, 0.66f, 0.55f), 0.3f);
        _kits = new Dictionary<Theme, Kit>
        {
            [Theme.Classic] = new Kit { theme = Theme.Classic, outlets = true, trim = trimLight,
                wall = Lit("Mat_Classic_Mur", chevron, new Color(0.9f, 0.88f, 0.8f), 0.12f, chevronN),
                floor = Lit("Mat_Classic_Moquette", carpet, new Color(0.50f, 0.44f, 0.26f), 0.04f, carpetN),
                ceiling = Lit("Mat_Classic_Plafond", ceiling, new Color(0.85f, 0.82f, 0.74f), 0.08f, ceilingN) },
            [Theme.PillarHall] = new Kit { theme = Theme.PillarHall, outlets = true, trim = trimLight,
                wall = Lit("Mat_Piliers_Mur", chevron, new Color(0.88f, 0.86f, 0.76f), 0.12f, chevronN),
                floor = Lit("Mat_Piliers_Moquette", carpet, new Color(0.52f, 0.45f, 0.26f), 0.04f, carpetN),
                ceiling = Lit("Mat_Piliers_Plafond", ceiling, new Color(0.85f, 0.82f, 0.74f), 0.08f, ceilingN) },
            [Theme.OfficePartitions] = new Kit { theme = Theme.OfficePartitions, outlets = true,
                trim = Lit("Mat_Bureaux_Plinthe", null, new Color(0.62f, 0.55f, 0.42f), 0.3f),
                wall = Lit("Mat_Bureaux_Mur", plain, new Color(0.88f, 0.85f, 0.78f), 0.15f, plainN),
                floor = Lit("Mat_Bureaux_Moquette", carpet, new Color(0.62f, 0.56f, 0.44f), 0.04f, carpetN),
                ceiling = Lit("Mat_Bureaux_Plafond", ceiling, new Color(0.88f, 0.85f, 0.78f), 0.08f, ceilingN) },
            [Theme.ChairHall] = new Kit { theme = Theme.ChairHall, outlets = false, rail = true, trim = trimLight,
                wall = Lit("Mat_Chaises_Mur", chevron, new Color(0.80f, 0.74f, 0.60f), 0.12f, chevronN),
                floor = Lit("Mat_Chaises_Moquette", carpet, new Color(0.62f, 0.54f, 0.34f), 0.04f, carpetN),
                ceiling = Lit("Mat_Chaises_Plafond", ceiling, new Color(0.78f, 0.74f, 0.64f), 0.08f, ceilingN) },
            [Theme.AmberDark] = new Kit { theme = Theme.AmberDark, outlets = false,
                trim = Lit("Mat_Ambre_Plinthe", null, new Color(0.24f, 0.16f, 0.09f), 0.3f),
                wall = Lit("Mat_Ambre_Mur", stripes, new Color(0.85f, 0.8f, 0.72f), 0.1f, stripesN),
                floor = Lit("Mat_Ambre_Moquette", carpet, new Color(0.34f, 0.24f, 0.13f), 0.03f, carpetN),
                ceiling = Lit("Mat_Ambre_Plafond", ceiling, new Color(0.62f, 0.55f, 0.42f), 0.06f, ceilingN) },
        };

        _matProp = Lit("Mat_Acier_Sombre", null, new Color(0.24f, 0.24f, 0.26f), 0.45f);
        _matStone = Lit("Mat_Pierre", null, new Color(0.36f, 0.34f, 0.30f), 0.1f);
        _matDoor = Lit("Mat_Porte_Bois", null, new Color(0.32f, 0.20f, 0.11f), 0.3f);
        _matGrille = Lit("Mat_Grille_Acier", null, new Color(0.18f, 0.19f, 0.21f), 0.6f);
        _matRail = Lit("Mat_Bois_Rampe", null, new Color(0.38f, 0.22f, 0.11f), 0.45f);
        _matOutlet = Lit("Mat_Prise", null, new Color(0.80f, 0.78f, 0.72f), 0.4f);
        _matChairWood = Lit("Mat_Chaise_Bois", null, new Color(0.36f, 0.09f, 0.06f), 0.35f);
        _matChairSeat = Lit("Mat_Chaise_Assise", null, new Color(0.10f, 0.20f, 0.13f), 0.2f);
        _matStripe = Lit("Mat_Filet_Brun", null, new Color(0.28f, 0.16f, 0.08f), 0.3f);
        _matFrame = Lit("Mat_Cadre_Portrait", null, new Color(0.16f, 0.10f, 0.06f), 0.5f);
        _matBlood = Lit("Mat_Sang_Lambeau", null, new Color(0.28f, 0.02f, 0.02f), 0.65f);
        _matChain = Lit("Mat_Chaine_Rouillee", null, new Color(0.20f, 0.13f, 0.09f), 0.55f);
        _matBag = Lit("Mat_Housse_Mortuaire", null, new Color(0.05f, 0.05f, 0.06f), 0.75f);
        _matPanelOff = Lit("Mat_Dalle_Eteinte", null, new Color(0.40f, 0.38f, 0.34f), 0.5f);
        _matPanelOn = Emissive("Mat_Dalle_Lumineuse", new Color(1.0f, 0.93f, 0.78f), 1.8f, true);
        _matSpawn = Emissive("Mat_Zone_Spawn", new Color(0.1f, 0.75f, 0.95f), 1.6f, false);
        _matExit = Emissive("Mat_Zone_Sortie", new Color(0.15f, 0.95f, 0.35f), 2.2f, false);
        _matIndicator = Emissive("Mat_Voyant", new Color(0.9f, 0.15f, 0.1f), 2.0f, false);

        _matDecal = Cutout("Mat_Decals_Gore", GetAtlas("Atlas_Gore", 512, GenGoreAtlas), 0.55f);
        _matWriting = Cutout("Mat_Inscriptions", GetAtlas("Atlas_Inscriptions_V3", 1024, GenWritingAtlas), 0.6f);
        _matPortrait = Lit("Mat_Portraits", GetAtlas("Atlas_Portraits_V3", 1024, GenPortraitAtlas), Color.white, 0.35f);

        // Cadavres
        _matSkin = Lit("Mat_Cadavre_Peau", null, new Color(0.60f, 0.56f, 0.50f), 0.25f);
        _matCloth = Lit("Mat_Cadavre_Tissu_Sombre", null, new Color(0.11f, 0.12f, 0.15f), 0.15f);
        _matShirt = Lit("Mat_Cadavre_Tissu_Clair", null, new Color(0.40f, 0.37f, 0.33f), 0.15f);
        _matMonster = Lit("Mat_Creature_Peau", null, new Color(0.09f, 0.12f, 0.09f), 0.6f);
        _matBone = Lit("Mat_Os", null, new Color(0.76f, 0.72f, 0.60f), 0.3f);
        _matRope = Lit("Mat_Corde", null, new Color(0.34f, 0.27f, 0.17f), 0.1f);
        _matEye = Emissive("Mat_Creature_Oeil", new Color(0.9f, 0.78f, 0.2f), 0.9f, false);

        // Repères des objets interactifs et panneaux de narration
        _matHighlight = Emissive("Mat_Repere_Interactif", new Color(0.2f, 0.85f, 1f), 1.1f, false);
        _matStoneGlow = Emissive("Mat_Pierre_Interactive", new Color(0.50f, 0.42f, 0.30f), 0.35f, false);
        _matStory = EmissiveTextured("Mat_Panneau_Scenario", GetAtlas("Panneau_Scenario_V3", 1024, GenStoryPanel), new Color(0.9f, 0.85f, 0.7f) * 0.9f);
        _matBravo = EmissiveTextured("Mat_Panneau_Bravo", GetAtlas("Panneau_Bravo_V3", 1024, GenBravoPanel), new Color(0.6f, 1f, 0.7f) * 1.6f);
        _roomSignMats = new Material[RoomSigns.Length];
        for (int i = 0; i < RoomSigns.Length; i++)
        {
            RoomSign rs = RoomSigns[i];
            _roomSignMats[i] = EmissiveTextured($"Mat_Panneau_Salle_{i + 1}",
                GetAtlas($"Panneau_Salle_{i + 1}_V3", 1024, () => GenRoomSign(rs.title, rs.lines, 200 + i)), new Color(0.9f, 0.85f, 0.7f) * 0.9f);
        }
        _matSign = EmissiveTextured("Mat_Panneau_Sortie", GetAtlas("Panneau_Sortie_V3", 512, GenSignTexture), new Color(0.5f, 1f, 0.6f) * 1.8f);
    }

    private static Shader LitShader()
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit");
        return s != null ? s : Shader.Find("Standard");
    }

    private static Material LoadOrCreateMat(string name)
    {
        string path = $"{GEN_DIR}/Materials/{name}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) { mat = new Material(LitShader()); AssetDatabase.CreateAsset(mat, path); }
        mat.shader = LitShader();
        return mat;
    }

    private static Material Lit(string name, Texture2D tex, Color tint, float smoothness, Texture2D normal = null, float bump = 1f)
    {
        Material mat = LoadOrCreateMat(name);
        mat.SetColor("_BaseColor", tint);
        mat.SetColor("_Color", tint);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetTexture("_BaseMap", tex);
        mat.SetTexture("_MainTex", tex);
        mat.SetTexture("_BumpMap", normal);
        mat.SetFloat("_BumpScale", bump);
        if (normal != null) mat.EnableKeyword("_NORMALMAP"); else mat.DisableKeyword("_NORMALMAP");
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material Emissive(string name, Color color, float intensity, bool bakedEmission)
    {
        Material mat = LoadOrCreateMat(name);
        mat.SetColor("_BaseColor", color);
        mat.SetColor("_Color", color);
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", color * intensity);
        mat.globalIlluminationFlags = bakedEmission ? MaterialGlobalIlluminationFlags.BakedEmissive : MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // Matériau texturé qui émet sa propre texture : un panneau reste lisible dans le noir
    private static Material EmissiveTextured(string name, Texture2D tex, Color emission)
    {
        Material mat = Lit(name, tex, Color.white, 0.2f);
        mat.EnableKeyword("_EMISSION");
        mat.SetTexture("_EmissionMap", tex);
        mat.SetColor("_EmissionColor", emission);
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // Matériau "découpé" (alpha clipping) : opaque, donc compatible static batching et peu coûteux sur Quest
    private static Material Cutout(string name, Texture2D tex, float smoothness)
    {
        Material mat = LoadOrCreateMat(name);
        mat.SetTexture("_BaseMap", tex);
        mat.SetTexture("_MainTex", tex);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Smoothness", smoothness); // sang humide, légèrement brillant
        mat.SetFloat("_AlphaClip", 1f);
        mat.SetFloat("_Cutoff", 0.5f);
        mat.EnableKeyword("_ALPHATEST_ON");
        mat.SetOverrideTag("RenderType", "TransparentCutout");
        mat.renderQueue = (int)RenderQueue.AlphaTest;
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ========================================================================
    // TEXTURES (procédurales ; les tiennes dans _Project/Textures/Custom sont prioritaires)
    // ========================================================================
    private const int TEX = 256;

    private static Texture2D GetTexture(string name, Func<Color[]> generator, float normalStrength, out Texture2D normal)
    {
        normal = null;
        foreach (string ext in new[] { ".png", ".jpg" })
        {
            Texture2D custom = AssetDatabase.LoadAssetAtPath<Texture2D>($"{CUSTOM_TEX_DIR}/{name}{ext}");
            if (custom == null) continue;
            normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{CUSTOM_TEX_DIR}/{name}_Normal{ext}");
            return custom;
        }

        string path = $"{GEN_DIR}/Textures/Tex_{name}.png";
        string pathN = $"{GEN_DIR}/Textures/Tex_{name}_N.png";
        Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        Texture2D existingN = AssetDatabase.LoadAssetAtPath<Texture2D>(pathN);
        if (existing != null && existingN != null) { normal = existingN; return existing; }

        Color[] px = generator();
        Texture2D albedo = SaveTexture(px, TEX, path, false, false);
        normal = SaveTexture(NormalFromHeight(px, TEX, normalStrength), TEX, pathN, true, false);
        return albedo;
    }

    private static Texture2D GetAtlas(string name, int size, Func<Color[]> generator)
    {
        string path = $"{GEN_DIR}/Textures/Tex_{name}.png";
        Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing != null) return existing;
        return SaveTexture(generator(), size, path, false, true);
    }

    private static Texture2D SaveTexture(Color[] px, int size, string path, bool isNormal, bool alpha)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        tex.SetPixels(px);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);

        AssetDatabase.ImportAsset(path);
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.wrapMode = alpha ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 4;
            importer.mipmapEnabled = true;
            importer.alphaIsTransparency = alpha;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // Normal map tirée de la luminance (relief : joints, motifs, fibres de moquette)
    private static Color[] NormalFromHeight(Color[] src, int size, float strength)
    {
        Color[] dst = new Color[src.Length];
        float H(int x, int y) { Color c = src[((y + size) % size) * size + ((x + size) % size)]; return c.r * 0.3f + c.g * 0.59f + c.b * 0.11f; }
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (H(x + 1, y) - H(x - 1, y)) * strength;
                float dy = (H(x, y + 1) - H(x, y - 1)) * strength;
                Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                dst[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            }
        return dst;
    }

    // Bruit de valeur répétable (tileable), pour les taches et l'usure
    private static float[,] NoiseGrid(System.Random rng, int g)
    {
        float[,] grid = new float[g, g];
        for (int i = 0; i < g; i++) for (int j = 0; j < g; j++) grid[i, j] = (float)rng.NextDouble();
        return grid;
    }

    private static float SampleNoise(float[,] grid, int g, float u, float v)
    {
        float gx = u * g, gy = v * g;
        int x0 = Mathf.FloorToInt(gx), y0 = Mathf.FloorToInt(gy);
        float tx = Mathf.SmoothStep(0f, 1f, gx - x0), ty = Mathf.SmoothStep(0f, 1f, gy - y0);
        int x1 = (x0 + 1) % g, y1 = (y0 + 1) % g; x0 %= g; y0 %= g;
        return Mathf.Lerp(Mathf.Lerp(grid[x0, y0], grid[x1, y0], tx), Mathf.Lerp(grid[x0, y1], grid[x1, y1], tx), ty);
    }

    // Vieillissement : taches d'humidité brunes et assombrissement irrégulier
    private static void Age(Color[] px, int seed, float amount)
    {
        System.Random rng = new System.Random(seed);
        float[,] g1 = NoiseGrid(rng, 4), g2 = NoiseGrid(rng, 16);
        Color stain = new Color(0.55f, 0.42f, 0.25f);
        for (int y = 0; y < TEX; y++)
            for (int x = 0; x < TEX; x++)
            {
                float u = x / (float)TEX, v = y / (float)TEX;
                float n = SampleNoise(g1, 4, u, v) * 0.7f + SampleNoise(g2, 16, u, v) * 0.3f;
                float t = Mathf.SmoothStep(0.55f, 0.85f, n) * amount;
                int i = y * TEX + x;
                Color c = Color.Lerp(px[i], px[i] * stain, t);
                c *= 1f - 0.12f * amount * SampleNoise(g2, 16, v, u);
                c.a = 1f;
                px[i] = c;
            }
    }

    private static Color[] GenChevron()
    {
        System.Random rng = new System.Random(11);
        Color[] px = new Color[TEX * TEX];
        Color baseC = new Color(0.84f, 0.83f, 0.50f), lineC = new Color(0.66f, 0.71f, 0.70f), edgeC = new Color(0.73f, 0.76f, 0.64f);
        for (int y = 0; y < TEX; y++)
            for (int x = 0; x < TEX; x++)
            {
                int lx = x % 32, d = Mathf.Abs(lx - 16);
                bool edge = lx <= 1;
                bool chevron = d <= 11 && ((y + d) % 32) < 3;
                Color c = edge ? edgeC : chevron ? lineC : baseC;
                float n = ((float)rng.NextDouble() - 0.5f) * 0.035f;
                px[y * TEX + x] = new Color(c.r + n, c.g + n, c.b + n, 1f);
            }
        Age(px, 21, 0.9f);
        return px;
    }

    private static Color[] GenPlainCream()
    {
        System.Random rng = new System.Random(12);
        Color[] px = new Color[TEX * TEX];
        for (int y = 0; y < TEX; y++)
            for (int x = 0; x < TEX; x++)
            {
                float stripe = (x / 4) % 2 == 0 ? 0.012f : -0.012f;
                float n = ((float)rng.NextDouble() - 0.5f) * 0.03f + stripe;
                px[y * TEX + x] = new Color(0.90f + n, 0.85f + n, 0.66f + n, 1f);
            }
        Age(px, 22, 1f);
        return px;
    }

    private static Color[] GenAmberStripes()
    {
        System.Random rng = new System.Random(13);
        float[] streak = new float[TEX];
        for (int x = 0; x < TEX; x++) streak[x] = ((float)rng.NextDouble() - 0.5f) * 0.05f;
        Color[] px = new Color[TEX * TEX];
        for (int y = 0; y < TEX; y++)
            for (int x = 0; x < TEX; x++)
            {
                bool dark = (x % 16) < 2;
                float n = streak[x] + ((float)rng.NextDouble() - 0.5f) * 0.03f;
                Color c = dark ? new Color(0.50f, 0.40f, 0.18f) : new Color(0.62f, 0.50f, 0.24f);
                px[y * TEX + x] = new Color(c.r + n, c.g + n, c.b + n * 0.5f, 1f);
            }
        Age(px, 23, 1.2f);
        return px;
    }

    private static Color[] GenCarpet()
    {
        System.Random rng = new System.Random(14);
        float[,] grid = NoiseGrid(rng, 8);
        Color[] px = new Color[TEX * TEX];
        for (int y = 0; y < TEX; y++)
            for (int x = 0; x < TEX; x++)
            {
                float blotch = SampleNoise(grid, 8, x / (float)TEX, y / (float)TEX);
                float v = (0.82f + (float)rng.NextDouble() * 0.18f) * (0.85f + blotch * 0.15f);
                px[y * TEX + x] = new Color(v, v, v, 1f);
            }
        return px;
    }

    private static Color[] GenCeiling()
    {
        System.Random rng = new System.Random(15);
        Color[] px = new Color[TEX * TEX];
        Vector3[] stains = new Vector3[4];
        for (int i = 0; i < stains.Length; i++) stains[i] = new Vector3(rng.Next(TEX), rng.Next(TEX), 14 + rng.Next(18));
        Color stainC = new Color(0.70f, 0.55f, 0.36f);
        for (int y = 0; y < TEX; y++)
            for (int x = 0; x < TEX; x++)
            {
                Color c = new Color(0.88f, 0.85f, 0.76f);
                if (rng.NextDouble() < 0.07) c *= 0.84f;
                foreach (Vector3 s in stains)
                {
                    float dx = Mathf.Abs(x - s.x); dx = Mathf.Min(dx, TEX - dx);
                    float dy = Mathf.Abs(y - s.y); dy = Mathf.Min(dy, TEX - dy);
                    float t = 1f - Mathf.Sqrt(dx * dx + dy * dy) / s.z;
                    if (t > 0f) c = Color.Lerp(c, c * stainC, Mathf.SmoothStep(0f, 0.8f, t));
                }
                if (x % 64 < 2 || y % 64 < 2) c *= 0.58f;
                c.a = 1f;
                px[y * TEX + x] = c;
            }
        return px;
    }

    // ----- Atlas gore 512 px (4 x 4 cases de 128) -----
    private static Color[] GenGoreAtlas()
    {
        const int S = 512, CELL = 128;
        Color[] px = new Color[S * S];
        for (int i = 0; i < px.Length; i++) px[i] = new Color(0.3f, 0.02f, 0.02f, 0f);
        System.Random rng = new System.Random(66);

        void Dot(int cell, float x, float y, float radius, Color col)
        {
            int ox = (cell % 4) * CELL, oy = (cell / 4) * CELL;
            int r = Mathf.CeilToInt(radius);
            for (int j = -r; j <= r; j++)
                for (int i = -r; i <= r; i++)
                {
                    int px0 = Mathf.RoundToInt(x) + i, py0 = Mathf.RoundToInt(y) + j;
                    if (px0 < 1 || py0 < 1 || px0 >= CELL - 1 || py0 >= CELL - 1) continue; // marge : rien ne déborde sur la case voisine
                    if (i * i + j * j > radius * radius) continue;
                    px[(oy + py0) * S + ox + px0] = col;
                }
        }
        Color Blood(float dark) { float v = (float)rng.NextDouble() * 0.08f; return new Color(0.34f + v - dark, 0.015f, 0.02f, 1f); }
        void Line(int cell, Vector2 a, Vector2 b, float r0, float r1, Color col)
        {
            float len = Vector2.Distance(a, b);
            int steps = Mathf.Max(2, Mathf.CeilToInt(len));
            for (int k = 0; k <= steps; k++) { float t = k / (float)steps; Dot(cell, Mathf.Lerp(a.x, b.x, t), Mathf.Lerp(a.y, b.y, t), Mathf.Lerp(r0, r1, t), col); }
        }

        // 0-3, 14-15 : éclaboussures
        foreach (int cell in new[] { 0, 1, 2, 3, 14, 15 })
        {
            bool fine = cell >= 14;
            for (int k = 0; k < (fine ? 4 : 9); k++)
                Dot(cell, 64 + (float)(rng.NextDouble() - 0.5) * 30, 64 + (float)(rng.NextDouble() - 0.5) * 30, (fine ? 6 : 12) + (float)rng.NextDouble() * (fine ? 8 : 16), Blood(0.05f));
            for (int k = 0; k < (fine ? 40 : 26); k++)
            {
                float a = (float)(rng.NextDouble() * Math.PI * 2), d = 25 + (float)rng.NextDouble() * 34;
                Vector2 end = new Vector2(64 + Mathf.Cos(a) * d, 64 + Mathf.Sin(a) * d);
                if (rng.NextDouble() < 0.4) Line(cell, new Vector2(64 + Mathf.Cos(a) * 20, 64 + Mathf.Sin(a) * 20), end, 3f, 1f, Blood(0f));
                else Dot(cell, end.x, end.y, 1.5f + (float)rng.NextDouble() * 3.5f, Blood(0f));
            }
        }
        // 4-5 : coulures (bande en haut, filets qui descendent, goutte au bout)
        foreach (int cell in new[] { 4, 5 })
        {
            for (int x = 6; x < 122; x += 3) Dot(cell, x, 118 - (float)rng.NextDouble() * 6, 5 + (float)rng.NextDouble() * 4, Blood(0.06f));
            for (int k = 0; k < 9; k++)
            {
                float x = 10 + (float)rng.NextDouble() * 108, len = 30 + (float)rng.NextDouble() * 80, w = 2 + (float)rng.NextDouble() * 2.5f;
                Line(cell, new Vector2(x, 116), new Vector2(x + (float)(rng.NextDouble() - 0.5) * 4, 116 - len), w, w * 0.6f, Blood(0.03f));
                Dot(cell, x, 116 - len, w * 1.4f, Blood(0.06f));
            }
        }
        // 6-7 : empreintes de mains (paume + doigts + pouce), imprimées irrégulièrement
        foreach (int cell in new[] { 6, 7 })
        {
            float[,] holes = NoiseGrid(rng, 16);
            Color c = Blood(0.04f);
            for (int k = 0; k < 14; k++) Dot(cell, 64 + (float)(rng.NextDouble() - 0.5) * 22, 46 + (float)(rng.NextDouble() - 0.5) * 22, 13, c);
            float[] fx = { 44, 57, 70, 83 }, fl = { 30, 38, 36, 28 };
            for (int f = 0; f < 4; f++) Line(cell, new Vector2(fx[f], 66), new Vector2(fx[f] + (f - 1.5f) * 4, 66 + fl[f]), 6.5f, 5f, c);
            Line(cell, new Vector2(84, 44), new Vector2(104, 64), 7f, 5.5f, c);
            int ox = (cell % 4) * CELL, oy = (cell / 4) * CELL;
            for (int y = 0; y < CELL; y++)
                for (int x = 0; x < CELL; x++)
                    if (SampleNoise(holes, 16, x / 128f, y / 128f) < 0.28f) px[(oy + y) * S + ox + x].a = 0f; // manques : effet "tampon"
        }
        // 8-9 : traînées (le "haut" du quad = sens de la traînée)
        foreach (int cell in new[] { 8, 9 })
        {
            for (int k = 0; k < 7; k++)
            {
                float x = 40 + k * 8 + (float)(rng.NextDouble() - 0.5) * 6;
                Line(cell, new Vector2(x, 8), new Vector2(x + (float)(rng.NextDouble() - 0.5) * 10, 116 - (float)rng.NextDouble() * 30), 5f - k * 0.3f, 1.5f, Blood(0.08f));
            }
            Dot(cell, 64, 16, 16, Blood(0.1f));
        }
        // 10-11 : flaques
        foreach (int cell in new[] { 10, 11 })
        {
            for (int k = 0; k < 10; k++)
                Dot(cell, 64 + (float)(rng.NextDouble() - 0.5) * 50, 64 + (float)(rng.NextDouble() - 0.5) * 50, 14 + (float)rng.NextDouble() * 16, Blood(0.12f));
        }
        // 12 : griffures
        for (int k = 0; k < 4; k++)
            Line(12, new Vector2(30 + k * 16, 110), new Vector2(46 + k * 16, 18), 2.5f, 1f, new Color(0.18f, 0.06f, 0.04f, 1f));
        // 13 : crasse brune au pied des murs
        {
            float[,] g = NoiseGrid(rng, 8);
            int ox = (13 % 4) * CELL, oy = (13 / 4) * CELL;
            for (int y = 1; y < CELL - 1; y++)
                for (int x = 1; x < CELL - 1; x++)
                {
                    float fade = 1f - y / 128f; // plus dense vers le bas
                    if (SampleNoise(g, 8, x / 128f, y / 128f) * fade > 0.32f)
                        px[(oy + y) * S + ox + x] = new Color(0.16f, 0.11f, 0.06f, 1f);
                }
        }
        return px;
    }

    // ----- Atlas portraits 1024 px (4 x 4) : 8 visages humains livides (0-7) et 8 créatures (8-15) -----
    private static Color[] GenPortraitAtlas()
    {
        const int S = 1024, CELL = 256;
        Color[] px = new Color[S * S];
        System.Random rng = new System.Random(77);
        Color blood = new Color(0.38f, 0.02f, 0.02f);
        for (int v = 0; v < 16; v++)
        {
            int ox = (v % 4) * CELL, oy = (v / 4) * CELL;
            float[,] grain = NoiseGrid(rng, 32);
            bool monster = v >= 8;
            float headRx = 48 + (v % 4) * 6, headRy = 74 - (v % 3) * 6;
            float mouthW = monster ? 26 + (v % 3) * 8 : 12 + (v % 5) * 6;
            float mouthH = monster ? 10 + (v % 4) * 5 : 4 + (v % 4) * 7;
            int eyes = monster ? 2 + (v % 3) * 2 : 2; // les créatures ont 2, 4 ou 6 yeux
            Color skin = monster ? new Color(0.24f, 0.29f, 0.22f) : new Color(0.62f, 0.58f, 0.50f);
            Color backdrop = v % 3 == 0 ? new Color(0.10f, 0.08f, 0.05f) : v % 3 == 1 ? new Color(0.05f, 0.09f, 0.07f) : new Color(0.13f, 0.04f, 0.03f);
            float headTop = 140f + headRy;

            for (int y = 0; y < CELL; y++)
                for (int x = 0; x < CELL; x++)
                {
                    float u = x - 128f, w = y - 128f;
                    float noise = SampleNoise(grain, 32, x / 256f, y / 256f);
                    float vignette = 1f - Mathf.Clamp01((u * u + w * w) / (150f * 150f));
                    Color c = backdrop * (0.35f + 0.65f * vignette);

                    // Épaules sombres
                    float shx = u / (monster ? 125f : 115f), shy = (y - 10f) / 70f;
                    if (shx * shx + shy * shy < 1f) c = new Color(0.03f, 0.025f, 0.02f);

                    // Cornes (une créature sur deux)
                    if (monster && v % 2 == 0 && y > headTop - 14f && y < headTop + 46f)
                        for (int e = -1; e <= 1; e += 2)
                            if (Mathf.Abs(u - e * 30f - (y - headTop) * e * 0.25f) < (headTop + 46f - y) * 0.2f)
                                c = new Color(0.08f, 0.07f, 0.06f);

                    // Visage, ombré sur un côté
                    float hx = u / headRx, hy = (y - 140f) / headRy;
                    if (hx * hx + hy * hy < 1f)
                    {
                        float shade = 0.55f + 0.45f * Mathf.Clamp01(0.5f - u / (headRx * 2f));
                        c = skin * shade;

                        for (int k = 0; k < eyes; k++)
                        {
                            int e = k % 2 == 0 ? -1 : 1, row = k / 2;
                            float exC = e * (22f - row * 6f), eyC = 158f + row * 20f;
                            float ex = (u - exC) / (monster ? 7f : 13f), ey = (y - eyC) / (monster ? 6f : 10f);
                            if (ex * ex + ey * ey < 1f) c = monster ? new Color(0.85f, 0.75f, 0.2f) : new Color(0.01f, 0.01f, 0.01f);
                            // Larmes de sang (humains)
                            if (!monster && Mathf.Abs(u - exC) < 2.5f + (y < 120 ? 1f : 0f) && y < 150 && y > 70 + (v % 4) * 8) c = blood;
                        }

                        // Bouche béante ; les créatures ont des dents
                        float mx = u / mouthW, my = (y - 100f) / mouthH;
                        if (mx * mx + my * my < 1f)
                        {
                            c = new Color(0.04f, 0f, 0f);
                            if (monster && Mathf.Abs(my) > 0.45f && ((int)(u + 200f) / 5) % 2 == 0) c = new Color(0.8f, 0.78f, 0.65f);
                        }
                    }

                    // Altérations : toile griffée, yeux barrés au sang, éclaboussure en travers
                    if (v % 4 == 2 && Mathf.Abs((x + y * 0.4f) % 37f) < 1.5f && y > 60 && y < 220) c = new Color(0.55f, 0.50f, 0.42f);
                    if (v % 4 == 3 && Mathf.Abs(y - 158f) < 5f && Mathf.Abs(u) < 50f) c = new Color(0.30f, 0.01f, 0.01f);
                    if (v % 8 == 5 && noise > 0.7f && Mathf.Abs(u + w * 0.5f) < 60f) c = new Color(0.30f, 0.02f, 0.02f);

                    c *= 0.85f + 0.15f * noise; // craquelures du vernis
                    c.a = 1f;
                    px[(oy + y) * S + ox + x] = c;
                }
        }
        return px;
    }

    // ----- Police tracée : segments (x0,y0,x1,y1) sur une grille 4 x 6, y vers le haut -----
    private static readonly Dictionary<char, float[]> Glyphs = new Dictionary<char, float[]>
    {
        ['A'] = new float[] { 0,0,2,6, 2,6,4,0, 1,3,3,3 },
        ['B'] = new float[] { 0,0,0,6, 0,6,3,6, 3,6,4,5, 4,5,3,3, 3,3,0,3, 3,3,4,2, 4,2,4,1, 4,1,3,0, 3,0,0,0 },
        ['C'] = new float[] { 4,6,0,6, 0,6,0,0, 0,0,4,0 },
        ['D'] = new float[] { 0,0,0,6, 0,6,3,6, 3,6,4,4, 4,4,4,2, 4,2,3,0, 3,0,0,0 },
        ['E'] = new float[] { 4,6,0,6, 0,6,0,0, 0,0,4,0, 0,3,3,3 },
        ['F'] = new float[] { 0,0,0,6, 0,6,4,6, 0,3,3,3 },
        ['G'] = new float[] { 4,6,0,6, 0,6,0,0, 0,0,4,0, 4,0,4,3, 4,3,2,3 },
        ['H'] = new float[] { 0,0,0,6, 4,0,4,6, 0,3,4,3 },
        ['I'] = new float[] { 2,0,2,6 },
        ['J'] = new float[] { 4,6,4,0, 4,0,0,0, 0,0,0,2 },
        ['K'] = new float[] { 0,0,0,6, 4,6,0,3, 0,3,4,0 },
        ['L'] = new float[] { 0,6,0,0, 0,0,4,0 },
        ['M'] = new float[] { 0,0,0,6, 0,6,2,3, 2,3,4,6, 4,6,4,0 },
        ['N'] = new float[] { 0,0,0,6, 0,6,4,0, 4,0,4,6 },
        ['O'] = new float[] { 0,0,4,0, 4,0,4,6, 4,6,0,6, 0,6,0,0 },
        ['P'] = new float[] { 0,0,0,6, 0,6,4,6, 4,6,4,3, 4,3,0,3 },
        ['Q'] = new float[] { 0,0,4,0, 4,0,4,6, 4,6,0,6, 0,6,0,0, 2,2,4,0 },
        ['R'] = new float[] { 0,0,0,6, 0,6,4,6, 4,6,4,3, 4,3,0,3, 1,3,4,0 },
        ['S'] = new float[] { 4,6,0,6, 0,6,0,3, 0,3,4,3, 4,3,4,0, 4,0,0,0 },
        ['T'] = new float[] { 0,6,4,6, 2,6,2,0 },
        ['U'] = new float[] { 0,6,0,0, 0,0,4,0, 4,0,4,6 },
        ['V'] = new float[] { 0,6,2,0, 2,0,4,6 },
        ['W'] = new float[] { 0,6,1,0, 1,0,2,3, 2,3,3,0, 3,0,4,6 },
        ['X'] = new float[] { 0,0,4,6, 0,6,4,0 },
        ['Y'] = new float[] { 0,6,2,3, 4,6,2,3, 2,3,2,0 },
        ['Z'] = new float[] { 0,6,4,6, 4,6,0,0, 0,0,4,0 },
        ['0'] = new float[] { 0,0,4,0, 4,0,4,6, 4,6,0,6, 0,6,0,0 },
        ['1'] = new float[] { 1,4,2,6, 2,6,2,0 },
        ['2'] = new float[] { 0,6,4,6, 4,6,4,3, 4,3,0,3, 0,3,0,0, 0,0,4,0 },
        ['3'] = new float[] { 0,6,4,6, 4,6,4,0, 4,0,0,0, 1,3,4,3 },
        ['4'] = new float[] { 0,6,0,3, 0,3,4,3, 4,6,4,0 },
        ['5'] = new float[] { 4,6,0,6, 0,6,0,3, 0,3,4,3, 4,3,4,0, 4,0,0,0 },
        ['6'] = new float[] { 4,6,0,6, 0,6,0,0, 0,0,4,0, 4,0,4,3, 4,3,0,3 },
        ['7'] = new float[] { 0,6,4,6, 4,6,2,0 },
        ['8'] = new float[] { 0,0,4,0, 4,0,4,6, 4,6,0,6, 0,6,0,0, 0,3,4,3 },
        ['9'] = new float[] { 4,0,4,6, 4,6,0,6, 0,6,0,3, 0,3,4,3 },
        ['.'] = new float[] { 2,0,2,0.4f },
        [','] = new float[] { 2,0.6f,1.5f,-0.7f },
        ['!'] = new float[] { 2,6,2,2, 2,0,2,0.4f },
        ['\''] = new float[] { 2,6,2,4.6f },
        ['-'] = new float[] { 1,3,3,3 },
        [':'] = new float[] { 2,1,2,1.4f, 2,4,2,4.4f },
        ['?'] = new float[] { 0,5,1,6, 1,6,3,6, 3,6,4,5, 4,5,4,4, 4,4,2,3, 2,3,2,2, 2,0,2,0.4f },
    };

    // Trace du texte dans une zone (ax, ay, aw, ah) d'une texture carrée.
    // blood = lettres peintes au sang, tremblées, avec coulures ; sinon lettres nettes de couleur 'ink'.
    private static void DrawText(Color[] px, int texSize, int ax, int ay, int aw, int ah, string[] lines,
        System.Random rng, Color ink, bool blood, bool center)
    {
        int longest = 1;
        foreach (string l in lines) longest = Mathf.Max(longest, l.Length);
        float unit = Mathf.Min((aw - 24f) / (longest * 5.5f), (ah - 16f) / (lines.Length * 6f + (lines.Length - 1) * 2f));
        float brush = blood ? unit * 0.42f : Mathf.Max(1.4f, unit * 0.3f);
        float totalH = (lines.Length * 6f + (lines.Length - 1) * 2f) * unit;

        void Dot(float x, float y, float radius, Color col)
        {
            int rr = Mathf.CeilToInt(radius);
            for (int j = -rr; j <= rr; j++)
                for (int i = -rr; i <= rr; i++)
                {
                    int xx = Mathf.RoundToInt(x) + i, yy = Mathf.RoundToInt(y) + j;
                    if (xx < ax + 2 || xx >= ax + aw - 2 || yy < ay + 2 || yy >= ay + ah - 2 || i * i + j * j > radius * radius) continue;
                    px[yy * texSize + xx] = col;
                }
        }

        for (int li = 0; li < lines.Length; li++)
        {
            string line = lines[li];
            float lineW = (line.Length * 5.5f - 1.5f) * unit;
            float x0 = center ? ax + (aw - lineW) * 0.5f : ax + 12f;
            float y0 = ay + (ah + totalH) * 0.5f - (li + 1) * 6f * unit - li * 2f * unit;
            for (int k = 0; k < line.Length; k++)
            {
                if (!Glyphs.TryGetValue(line[k], out float[] seg)) continue; // espace ou caractère inconnu
                float gx = x0 + k * 5.5f * unit + (blood ? (float)(rng.NextDouble() - 0.5) * unit * 0.4f : 0f);
                float gy = y0 + (blood ? (float)(rng.NextDouble() - 0.5) * unit * 0.5f : 0f);
                for (int s = 0; s + 3 < seg.Length; s += 4)
                {
                    Vector2 a = new Vector2(gx + seg[s] * unit, gy + seg[s + 1] * unit);
                    Vector2 b = new Vector2(gx + seg[s + 2] * unit, gy + seg[s + 3] * unit);
                    int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b)));
                    for (int t = 0; t <= steps; t++)
                    {
                        Vector2 p = Vector2.Lerp(a, b, t / (float)steps);
                        if (blood)
                            Dot(p.x, p.y, brush - (float)rng.NextDouble() * brush * 0.35f, new Color(0.36f + (float)rng.NextDouble() * 0.06f, 0.015f, 0.02f, 1f));
                        else
                            Dot(p.x, p.y, brush, ink);
                    }
                    if (blood && rng.NextDouble() < 0.35) // coulure sous certains traits
                    {
                        Vector2 start = Vector2.Lerp(a, b, (float)rng.NextDouble());
                        float len = unit * (1f + (float)rng.NextDouble() * 3f);
                        for (int t = 0; t < len; t++) Dot(start.x, start.y - t, Mathf.Lerp(brush * 0.45f, 1f, t / len), new Color(0.32f, 0.01f, 0.02f, 1f));
                    }
                }
            }
        }
    }

    // ----- Atlas inscriptions 1024 px : 2 colonnes x 4 rangées de 512 x 256, message 0 en haut à gauche -----
    private static Color[] GenWritingAtlas()
    {
        const int S = 1024;
        Color[] px = new Color[S * S];
        for (int i = 0; i < px.Length; i++) px[i] = new Color(0.3f, 0.02f, 0.02f, 0f);
        System.Random rng = new System.Random(88);
        for (int m = 0; m < Messages.Length && m < 8; m++)
            DrawText(px, S, (m % 2) * 512, (3 - m / 2) * 256, 512, 256, Messages[m].Split('\n'), rng, Color.white, true, true);
        return px;
    }

    // Fond de panneau : sombre, légèrement nuagé, avec une bordure
    private static Color[] PanelBackground(int size, Color fill, Color border, System.Random rng)
    {
        Color[] px = new Color[size * size];
        float[,] grain = NoiseGrid(rng, 32);
        int edge = Mathf.Max(4, size / 72);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                bool onBorder = x < edge || y < edge || x >= size - edge || y >= size - edge;
                Color c = onBorder ? border : fill * (0.8f + 0.4f * SampleNoise(grain, 32, x / (float)size, y / (float)size));
                c.a = 1f;
                px[y * size + x] = c;
            }
        return px;
    }

    // ----- Panneau de départ : titre au sang + scénario et étapes -----
    private static Color[] GenStoryPanel()
    {
        const int S = 1024;
        System.Random rng = new System.Random(101);
        Color[] px = PanelBackground(S, new Color(0.07f, 0.065f, 0.055f), new Color(0.30f, 0.22f, 0.12f), rng);
        DrawText(px, S, 30, 850, 964, 150, new[] { "LE LABYRINTHE D'ECHO" }, rng, Color.white, true, true);
        DrawText(px, S, 40, 40, 944, 800, StoryLines, rng, new Color(0.86f, 0.82f, 0.68f, 1f), false, false);
        return px;
    }

    // ----- Panneau d'instructions d'une salle -----
    private static Color[] GenRoomSign(string title, string[] lines, int seed)
    {
        const int S = 1024;
        System.Random rng = new System.Random(seed);
        Color[] px = PanelBackground(S, new Color(0.07f, 0.065f, 0.055f), new Color(0.30f, 0.22f, 0.12f), rng);
        DrawText(px, S, 30, 840, 964, 160, new[] { title }, rng, Color.white, true, true);
        DrawText(px, S, 40, 50, 944, 770, lines, rng, new Color(0.88f, 0.84f, 0.70f, 1f), false, true);
        return px;
    }

    // ----- Panneau de fin : félicitations -----
    private static Color[] GenBravoPanel()
    {
        const int S = 1024;
        System.Random rng = new System.Random(102);
        Color[] px = PanelBackground(S, new Color(0.02f, 0.07f, 0.03f), new Color(0.15f, 0.6f, 0.25f), rng);
        DrawText(px, S, 30, 760, 964, 230, new[] { "BRAVO !" }, rng, new Color(0.45f, 1f, 0.55f, 1f), false, true);
        DrawText(px, S, 40, 60, 944, 660, BravoLines, rng, new Color(0.75f, 0.95f, 0.78f, 1f), false, true);
        return px;
    }

    // ----- Panneau « SORTIE » des fausses sorties : bande 512 x 128 (rangée 1 sur 4) -----
    private static Color[] GenSignTexture()
    {
        const int S = 512;
        System.Random rng = new System.Random(103);
        Color[] px = PanelBackground(S, new Color(0.02f, 0.10f, 0.04f), new Color(0.02f, 0.10f, 0.04f), rng);
        DrawText(px, S, 0, 128, 512, 128, new[] { "SORTIE" }, rng, new Color(0.55f, 1f, 0.6f, 1f), false, true);
        return px;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
#endif