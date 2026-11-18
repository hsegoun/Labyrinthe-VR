#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// ============================================================================
// LABYRINTHE D'ÉCHO - Générateur d'environnement (v0.1)
// Emplacement : Assets/_Project/Scripts/Editor/LabyrinthGenerator.cs
// Menus : Labyrinthe > 1. Générer (baké) | 2. Générer (aperçu) | 3. Valider la topologie
//
// v0.1 (couche 1 - structure) : carte 33 x 50, 5 salles à thème, 10 culs-de-sac, 3 boucles,
//   murs étanches à UV monde, éclairage baké, téléportation, objets saisissables (grab XRI).
//   Les portes sont OUVERTES et les pupitres / socles sont encore décoratifs : tout le niveau se
//   parcourt librement pour tester le déplacement (rôle 3) et la saisie des objets (rôle 2).
//   La fosse renvoie déjà au checkpoint en cas de chute.
// ============================================================================
public static class LabyrinthGenerator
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

    // ===================== ÉCLAIRAGE =====================
    private static readonly Color LIGHT_COLOR = new Color(1.0f, 0.94f, 0.78f); // fluorescent chaud
    private const float BAKED_INTENSITY = 0.9f, BAKED_RANGE = 5.5f;
    private const float REALTIME_INTENSITY = 1.5f, REALTIME_RANGE = 7.0f;

    private const string ROOT_NAME = "[Labyrinth_Root]";
    private const string GEN_DIR = "Assets/_Project/Generated";
    private const string CUSTOM_TEX_DIR = "Assets/_Project/Textures/Custom";

    // ========================================================================
    // CARTE : 50 rangées x 33 colonnes, 1 case = 2,4 m. Le Nord est en haut (+Z).
    // '#' plein          '.' sol
    // 'I' spawn          'K' niche de la clé       'S' serrure        '1' porte D1
    // 'A' cul-de-sac A   'F' fausse porte condamnée                    'X' cul-de-sac
    // '2' levier         'B' cul-de-sac B (effondrement)              'G' grille D2
    // '3' plaque         'R' pierre               'C' cul-de-sac C    'H' grille D3
    // 'T' carrefour en T 'D' cul-de-sac D (stèle + lanterne)
    // '4' cylindre       'P' porte D4
    // 'O' fosse          '=' passerelle            '5' autel          'E' sortie
    // Parcours prévu : Zone 1 (clé) -> D1 -> Zone 2 (levier) -> D2 -> Zone 3 (pierre sur la plaque)
    // -> D3 -> lanterne (cul-de-sac D) -> Zone 4 (cylindre) -> D4 -> Zone 5 (autel) -> sortie.
    // (En v0.1 les portes sont ouvertes : les mécanismes arrivent en v0.2.)
    // ========================================================================
    private static readonly string[] Map =
    {
        "#################################", // 00
        "##############..I..##############", // 01 Zone 1 - spawn
        "############K......##############", // 02 niche de la clé
        "##############..S....X###########", // 03 serrure | cul-de-sac X
        "##############.....##############", // 04
        "################1################", // 05 Porte D1
        "################.################", // 06
        "###A.....................F#######", // 07 couloir transversal : A | F
        "######.########.#################", // 08 deux descentes vers la Zone 2 (boucle)
        "######.########.#################", // 09
        "######.########....X#############", // 10 cul-de-sac X
        "######.########.#################", // 11
        "###........####.#################", // 12 Zone 2 (piliers)
        "###........####.#################", // 13
        "###.............#################", // 14 porte Est de la Zone 2 -> boucle
        "###....2...######################", // 15 levier
        "#B.........######################", // 16 cul-de-sac B
        "###........############X#########", // 17 cul-de-sac X (au Nord de la Zone 3)
        "######.################.#########", // 18
        "######G############........######", // 19 Grille D2 | Zone 3 (bureaux)
        "######.############........H.####", // 20 Grille D3
        "######.....................#.####", // 21
        "############.######....3...#.####", // 22 plaque
        "############.######........#.####", // 23
        "############.######R.......#.####", // 24 pierre
        "############.#########.#####..X##", // 25 boucle Sud de la Zone 3 | cul-de-sac X
        "############...........#####.####", // 26
        "################.###########.####", // 27
        "################C###########.####", // 28 cul-de-sac C
        "############################.####", // 29
        "##################D.........T####", // 30 cul-de-sac D (lanterne) | carrefour T
        "#######################.####.####", // 31 deux entrées de la Zone 4 (boucle)
        "#######################.####.####", // 32
        "######################........###", // 33 Zone 4 (chaises, crochets)
        "######################........###", // 34
        "######################....4...###", // 35 cylindre
        "######################........###", // 36
        "######################........###", // 37
        "######################........###", // 38
        "#########################P#######", // 39 Porte D4
        "#########################.#######", // 40
        "######################.......####", // 41 Zone 5 (ambrée, sombre) - checkpoint
        "######################.......####", // 42
        "######################OOO=OOO####", // 43 fosse + passerelle
        "######################OOO=OOO####", // 44
        "######################.......####", // 45
        "######################...5...####", // 46 autel
        "######################.......####", // 47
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
    // ===================== ÉTAT INTERNE =====================
    private class Kit { public Theme theme; public Material wall, floor, ceiling, trim; public bool rail, outlets; }
    private enum Kind { Structure, Detail, Dynamic }

    private static float _xOrigin, _zOrigin;
    private static System.Random _rng;
    private static readonly Dictionary<string, Mesh> _meshCache = new Dictionary<string, Mesh>();
    private static readonly Dictionary<Transform, Dictionary<string, Transform>> _groups = new Dictionary<Transform, Dictionary<string, Transform>>();
    private static Dictionary<Theme, Kit> _kits;
    private static bool[,] _hW, _vW; private static int[,] _hS, _vS;
    private static Material _matProp, _matDoor, _matGrille, _matSpawn, _matExit, _matIndicator,
        _matPanelOn, _matPanelOff, _matRail, _matOutlet, _matChairWood, _matChairSeat, _matStripe, _matStone;


    private static int Rows { get { return Map.Length; } }
    private static int Cols { get { return Map[0].Length; } }

    // ========================================================================
    // MENUS
    // ========================================================================
    [MenuItem("Labyrinthe/1. Générer (éclairage baké - recommandé Quest)", false, 1)]
    public static void GenerateBaked() { Build(true); }

    [MenuItem("Labyrinthe/2. Générer (aperçu rapide - éclairage temps réel)", false, 2)]
    public static void GeneratePreview() { Build(false); }

    [MenuItem("Labyrinthe/3. Valider la topologie", false, 20)]
    public static void ValidateMenu() { RunTopologyChecks(true); }

    // ========================================================================
    // GÉNÉRATION
    // ========================================================================
    private static void Build(bool baked)
    {
        if (!RunTopologyChecks(false))
        {
            EditorUtility.DisplayDialog("Labyrinthe", "La carte contient des erreurs (détail dans la Console).\nGénération annulée.", "OK");
            return;
        }

        _meshCache.Clear();
        _groups.Clear();
        _rng = new System.Random(4900); // graine fixe : même décor à chaque génération
        _xOrigin = -(Cols * TILE) * 0.5f + TILE * 0.5f;
        _zOrigin = (Rows * TILE) * 0.5f - TILE * 0.5f;

        GameObject existing = GameObject.Find(ROOT_NAME);
        if (existing != null) Undo.DestroyObjectImmediate(existing);

        EnsureFolder(GEN_DIR + "/Textures");
        EnsureFolder(GEN_DIR + "/Materials");
        EnsureFolder(GEN_DIR + "/Meshes");
        EnsureFolder(CUSTOM_TEX_DIR);
        CreateMaterials();

        GameObject root = new GameObject(ROOT_NAME);
        Undo.RegisterCreatedObjectUndo(root, "Générer Labyrinthe v0.1");
        Transform walls = Group("Walls", root.transform);
        Transform floors = Group("Floors", root.transform);
        Transform ceilings = Group("Ceilings", root.transform);
        Transform decor = Group("Decor", root.transform);
        Transform lights = Group("Lights", root.transform);
        Transform triggers = Group("Triggers", root.transform);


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

                if (ch == '=')
                    CreateBox($"Bridge_{r}_{c}", cc + new Vector3(0f, -SLAB_T * 0.5f, 0f), new Vector3(BRIDGE_W, SLAB_T, TILE), Sub(floors, zone), _matProp, Kind.Structure);
                else if (ch != 'O')
                    CreateBox($"Floor_{r}_{c}", cc + new Vector3(0f, -SLAB_T * 0.5f, 0f), new Vector3(TILE, SLAB_T, TILE), Sub(floors, zone), kit.floor, Kind.Structure);

                CreateBox($"Ceiling_{r}_{c}", cc + new Vector3(0f, WALL_H + SLAB_T * 0.5f, 0f), new Vector3(TILE, SLAB_T, TILE), Sub(ceilings, zone), kit.ceiling, Kind.Structure);

                BuildCeilingLight(r, c, ch, cc, kit, Sub(lights, zone), baked);

                switch (ch)
                {
                    case 'I': BuildSpawn(cc, triggers); break;
                    case 'E': BuildExit(r, c, cc, triggers); break;
                    case 'K': BuildKeyNiche(r, c, cc, dG, triggers); break;
                    case 'S': BuildReceptacle("Zone1_Serrure", "Zone1", cc + new Vector3(-0.75f, 0f, 0f), "Key", triggers); break;
                    case '1': BuildDoorway("Porte_D1", "Zone1", r, c, cc, Sub(walls, zone), triggers, false); break;
                    case 'G': BuildDoorway("Grille_D2", "Zone2", r, c, cc, Sub(walls, zone), triggers, true); break;
                    case 'H': BuildDoorway("Grille_D3", "Zone3", r, c, cc, Sub(walls, zone), triggers, true); break;
                    case 'P': BuildDoorway("Porte_D4", "Zone4", r, c, cc, Sub(walls, zone), triggers, false); break;
                    case 'A': BuildRubble(r, c, cc, dG); break;
                    case 'F': BuildSealedDoor(r, c, cc, dG); break;
                    case 'B': BuildCollapse(r, c, cc, dG, kit); break;
                    case 'C':
                        Vector3 backC = DeadEndBackDirection(r, c);
                        BuildChair("CulDeSacC_Chaise_FaceAuMur", cc + backC * 0.6f, Quaternion.LookRotation(backC).eulerAngles.y, dG);
                        break;
                    case 'D': BuildSteleAndLantern(r, c, cc, dG, triggers); break;
                    case '2': BuildLever("Zone2_Levier", "Zone2", cc, triggers, false); break;
                    case '3': BuildPlate(cc, triggers); break;
                    case 'R': BuildStone(cc, triggers); break;
                    case '4': BuildLever("Zone4_Cylindre", "Zone4", cc, triggers, true); break;
                    case '5': BuildReceptacle("Zone5_Autel_Lanterne", "Zone5", cc + new Vector3(-0.7f, 0f, 0f), "Lanterne", triggers); break;
                }
            }
        }

        // ---------------- PASSE 2 : murs, piliers d'angle, plinthes ----------------
        ComputeWallEdges();
        BuildWalls(walls, decor);

        // ---------------- PASSE 3 : décor des salles ----------------
        BuildDecorPillars(decor);
        BuildPartitions(decor);
        foreach (Spot s in Chairs) BuildChair($"Chaise_{s.r}_{s.c}", CellCenter(s.r, s.c) + s.offset, s.yaw, Sub(decor, ZoneName(s.r, s.c)));

        // ---------------- PASSE 4 : fosse, environnement ----------------
        BuildPit(Sub(walls, "Zone5_Fosse"), triggers);
        BuildLightProbes(lights);
        ConfigureEnvironment(baked);
        AddTeleportationArea(floors);
               // Murs, sols et plafonds sur le layer "walls" (utilisé par HeadCollisionFade)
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


                if (!Application.isPlaying)
        {
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(root.scene);
            Selection.activeGameObject = root;
        }

        Debug.Log("<color=cyan>[Labyrinthe v0.1] Génération terminée" +
                  (baked ? " - lance maintenant Window > Rendering > Lighting > Generate Lighting." : " (aperçu temps réel, ne pas utiliser pour le build Quest).") +
                  "</color>");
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

        bool dead = kit.theme == Theme.AmberDark; // Zone 5 : néons morts, la lanterne est la seule lumière
        Vector3 panelPos = cc + new Vector3(0f, WALL_H - 0.005f, 0.3f);
        CreateBox($"Panel_{r}_{c}", panelPos, new Vector3(1.2f, 0.02f, 0.6f), group, dead ? _matPanelOff : _matPanelOn, Kind.Detail, false);
        if (dead) return;

        if (!baked && !deadEnd && (r + c) % 4 != 0) return; // aperçu : une lumière sur deux

        GameObject lightObj = new GameObject($"Light_{r}_{c}");
        lightObj.transform.SetParent(group);
        lightObj.transform.position = panelPos + Vector3.down * 0.3f;
        Light l = lightObj.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = LIGHT_COLOR;

        if (baked && !deadEnd)
        {
            l.lightmapBakeType = LightmapBakeType.Baked;
            l.intensity = BAKED_INTENSITY;
            l.range = BAKED_RANGE;
            l.shadows = LightShadows.Soft;
        }
        else
        {
            l.lightmapBakeType = LightmapBakeType.Realtime;
            l.intensity = deadEnd ? 0.9f : REALTIME_INTENSITY;
            l.range = deadEnd ? 5.0f : REALTIME_RANGE;
            l.shadows = LightShadows.None;
        }

        if (deadEnd)
        {
            LabyrinthInteractable flicker = lightObj.AddComponent<LabyrinthInteractable>();
            flicker.role = InteractableRole.FlickeringLight;
            flicker.zoneIdentifier = ZoneName(r, c);
            flicker.associatedLight = l;
        }
    }

    // ========================================================================
    // MURS : longs pans fusionnés + piliers d'angle + plinthes / rampes / prises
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

    private static void BuildWalls(Transform wallsRoot, Transform decorRoot)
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
                while (c < Cols && _hW[vr, c] && _hS[vr, c] == side && ZoneName(cellRow, c) == zone && IsPit(cellRow, c) == pit) c++;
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

                if (kit.outlets)
                    for (int k = start; k < end; k++)
                        if (_rng.NextDouble() < 0.12)
                        {
                            float x = VX(k) + TILE * 0.5f + (float)(_rng.NextDouble() - 0.5) * 1.2f;
                            CreateBox($"Prise_H_{vr}_{k}", new Vector3(x, 0.32f, faceZ + side * 0.006f), new Vector3(0.08f, 0.12f, 0.012f), Sub(decorRoot, zone), _matOutlet, Kind.Detail, false);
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
                while (r < Rows && _vW[r, vc] && _vS[r, vc] == side && ZoneName(r, cellCol) == zone && IsPit(r, cellCol) == pit) r++;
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

                if (kit.outlets)
                    for (int k = start; k < end; k++)
                        if (_rng.NextDouble() < 0.12)
                        {
                            float zz = VZ(k) - TILE * 0.5f + (float)(_rng.NextDouble() - 0.5) * 1.2f;
                            CreateBox($"Prise_V_{vc}_{k}", new Vector3(faceX + side * 0.006f, 0.32f, zz), new Vector3(0.012f, 0.12f, 0.08f), Sub(decorRoot, zone), _matOutlet, Kind.Detail, false);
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
        }
    }

    private static bool VertexHasWall(int vr, int vc)
    {
        bool h = (vc < Cols && vr <= Rows && _hW[vr, vc]) || (vc > 0 && vr <= Rows && _hW[vr, vc - 1]);
        bool v = (vr < Rows && vc <= Cols && _vW[vr, vc]) || (vr > 0 && vc <= Cols && _vW[vr - 1, vc]);
        return h || v;
    }

    private static void BuildChair(string name, Vector3 floorPos, float yaw, Transform parent)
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

        BoxCollider col = chair.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 0.5f, 0f);
        col.size = new Vector3(0.46f, 1.0f, 0.46f);
        GameObjectUtility.SetStaticEditorFlags(chair, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI);

        chair.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
    }

    // ========================================================================
    // ÉLÉMENTS DE GAMEPLAY (décoratifs en v0.1 : la logique arrive en v0.2)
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

        PlacePlayerAtSpawn(cc, rot);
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

    private static void BuildExit(int r, int c, Vector3 cc, Transform parent)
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
        CreateBox("Exit_Arche_Bandeau", cc + Vector3.up * 2.49f, SizeA(1.95f, 0.18f, 0.16f), root.transform, _matExit, Kind.Detail, false);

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
    }

    // Porte ou grille OUVERTE (le battant est déjà dans sa position ouverte) : le niveau se parcourt librement
    private static void BuildDoorway(string doorName, string zoneId, int r, int c, Vector3 cc,
        Transform wallGroup, Transform parent, bool grille)
    {
        bool eastWest = IsEastWestPassage(r, c);
        Func<Vector3, Vector3> O = v => eastWest ? new Vector3(v.z, v.y, v.x) : v;

        CreateBox($"{doorName}_Chambranle_G", cc + O(new Vector3(-0.85f, 1.5f, 0f)), O(new Vector3(0.5f, WALL_H, WALL_T)), wallGroup, KitAt(r, c).wall, Kind.Structure);
        CreateBox($"{doorName}_Chambranle_D", cc + O(new Vector3(0.85f, 1.5f, 0f)), O(new Vector3(0.5f, WALL_H, WALL_T)), wallGroup, KitAt(r, c).wall, Kind.Structure);
        CreateBox($"{doorName}_Linteau", cc + O(new Vector3(0f, 2.6f, 0f)), O(new Vector3(1.2f, 0.8f, WALL_T)), wallGroup, KitAt(r, c).wall, Kind.Structure);

        GameObject holder = new GameObject($"{doorName}_Interactive");
        holder.transform.SetParent(parent);
        holder.transform.position = cc;
        Vector3 open = grille ? new Vector3(0f, 3.35f, 0f) : O(new Vector3(1.25f, 1.1f, 0f));
        CreateBox($"{doorName}_Battant", cc + open, O(new Vector3(1.2f, 2.2f, 0.1f)), holder.transform, grille ? _matGrille : _matDoor, Kind.Detail);
    }

    private static void BuildLever(string name, string zoneId, Vector3 pos, Transform parent, bool cylinder)
    {
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent);
        root.transform.position = pos;

        CreateBox("Pupitre", pos + new Vector3(0f, 0.45f, 0f), new Vector3(0.6f, 0.9f, 0.5f), root.transform, _matProp, Kind.Detail);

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
        pivot.transform.localRotation = Quaternion.Euler(-35f, 0f, 0f); // position de repos
    }

    private static void BuildPlate(Vector3 pos, Transform parent)
    {
        GameObject root = new GameObject("Zone3_PlaquePression");
        root.transform.SetParent(parent);
        root.transform.position = pos;
        CreateBox("Plaque_Cadre", pos + new Vector3(0f, 0.02f, 0f), new Vector3(1.1f, 0.04f, 1.1f), root.transform, _matProp, Kind.Detail);
        CreateBox("Plaque_Dalle", pos + new Vector3(0f, 0.06f, 0f), new Vector3(0.9f, 0.06f, 0.9f), root.transform, _matIndicator, Kind.Detail);
    }

    private static void BuildStone(Vector3 cc, Transform parent)
    {
        GameObject stone = CreateBox("Prop_Pierre_Interactive", cc + new Vector3(0f, 0.235f, 0f), new Vector3(0.45f, 0.45f, 0.45f), parent, _matStone, Kind.Dynamic);
        Rigidbody rb = stone.AddComponent<Rigidbody>();
        rb.mass = 8f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        AddGrab(stone);
    }

    private static void BuildReceptacle(string name, string zoneId, Vector3 pos, string keyword, Transform parent)
    {
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent);
        root.transform.position = pos;
        CreateBox("Socle", pos + new Vector3(0f, 0.45f, 0f), new Vector3(0.5f, 0.9f, 0.5f), root.transform, _matProp, Kind.Detail);
        CreateBox("Socle_Coeur", pos + new Vector3(0f, 0.98f, 0f), new Vector3(0.22f, 0.16f, 0.22f), root.transform, _matIndicator, Kind.Detail);
    }

    private static void BuildKeyNiche(int r, int c, Vector3 cc, Transform decor, Transform triggers)
    {
        Vector3 back = DeadEndBackDirection(r, c);
        CreateBox("Niche_Socle", cc + back * 0.75f + Vector3.up * 0.45f, new Vector3(0.4f, 0.9f, 0.4f), decor, _matProp, Kind.Detail);

        GameObject key = CreateBox("Prop_Key_Cle_Interactive", cc + back * 0.75f + Vector3.up * 0.925f, new Vector3(0.06f, 0.04f, 0.22f), triggers, _matSpawn, Kind.Dynamic);
        Rigidbody rb = key.AddComponent<Rigidbody>();
        rb.mass = 0.3f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        AddGrab(key);
    }

    private static void BuildSteleAndLantern(int r, int c, Vector3 cc, Transform decor, Transform triggers)
    {
        Vector3 back = DeadEndBackDirection(r, c);
        bool alongZ = Mathf.Abs(back.z) > 0.5f;
        CreateBox("Stele_Inscriptions", cc + back * 1.05f + Vector3.up * 1.4f, alongZ ? new Vector3(1.4f, 1.6f, 0.1f) : new Vector3(0.1f, 1.6f, 1.4f), decor, _matStone, Kind.Detail);
        CreateBox("Lanterne_Socle", cc + back * 0.55f + Vector3.up * 0.45f, new Vector3(0.45f, 0.9f, 0.45f), decor, _matProp, Kind.Detail);

        GameObject lantern = CreateBox("Prop_Lanterne_Interactive", cc + back * 0.55f + Vector3.up * 1.065f, new Vector3(0.22f, 0.32f, 0.22f), triggers, _matPanelOn, Kind.Dynamic);
        Rigidbody rb = lantern.AddComponent<Rigidbody>();
        rb.mass = 1.5f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        AddGrab(lantern);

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
        CreateBox("Gravats_3", basePos + new Vector3(0.1f, 0.12f, 0.6f), new Vector3(0.4f, 0.24f, 0.35f), g, _matStone, Kind.Detail, true, Quaternion.Euler(0f, 40f, 0f));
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
    }

    private static void BuildCollapse(int r, int c, Vector3 cc, Transform g, Kit kit)
    {
        Vector3 back = DeadEndBackDirection(r, c);
        Vector3 p = cc + back * 0.45f;
        CreateBox("Effondrement_Tas", p + new Vector3(0f, 0.45f, 0f), new Vector3(1.4f, 0.9f, 1.4f), g, _matStone, Kind.Detail, true, Quaternion.Euler(0f, 12f, 0f));
        CreateBox("Effondrement_Dalle_1", p + new Vector3(0.2f, 1.2f, 0.1f), new Vector3(1.2f, 0.04f, 0.6f), g, kit.ceiling, Kind.Detail, true, Quaternion.Euler(28f, 20f, 10f));
        CreateBox("Effondrement_Dalle_2", p + new Vector3(-0.5f, 0.95f, -0.3f), new Vector3(0.6f, 0.04f, 0.6f), g, kit.ceiling, Kind.Detail, true, Quaternion.Euler(-35f, -15f, 5f));
        CreateBox("Effondrement_NeonPendant", cc + new Vector3(0f, 2.55f, 0.3f), new Vector3(1.2f, 0.03f, 0.6f), g, _matPanelOff, Kind.Detail, false, Quaternion.Euler(0f, 0f, 38f));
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
        float k = baked ? 0.6f : 1f; // en baké, la lumière rebondie remplace une partie de l'ambiance
        RenderSettings.ambientSkyColor = new Color(0.38f, 0.36f, 0.28f) * k;
        RenderSettings.ambientEquatorColor = new Color(0.28f, 0.26f, 0.20f) * k;
        RenderSettings.ambientGroundColor = new Color(0.15f, 0.14f, 0.12f) * k;

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.16f, 0.15f, 0.10f);
        RenderSettings.fogDensity = 0.018f;

        if (Camera.main != null)
        {
            Camera.main.clearFlags = CameraClearFlags.SolidColor;
            Camera.main.backgroundColor = new Color(0.05f, 0.05f, 0.04f);
        }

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
        ls.aoMaxDistance = 0.8f;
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

        // Progression stricte (la carte est déjà définitive ; les portes deviennent bloquantes en v0.2)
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
        Check(deadEnds >= 8, $"Au moins 8 culs-de-sac ({deadEnds})");

        // Boucles : une salle dont deux ouvertures se rejoignent par l'extérieur sans franchir de porte
        int loops = 0;
        foreach (Room room in Rooms) if (RoomHasLoop(room)) loops++;
        Check(loops >= 3, $"Au moins 3 couloirs ramènent vers une salle déjà visitée ({loops})");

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

        return Finish(report, errors, showDialog);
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
        return _kits[room != null ? room.theme : Theme.Classic];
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
    // GÉOMÉTRIE : boîtes à UV monde (maillages en taille réelle, partagés et sauvegardés)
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
    // MATÉRIAUX ET TEXTURES (procédurales, ou les tiennes dans _Project/Textures/Custom)
    // ========================================================================
    private static void CreateMaterials()
    {
        Texture2D chevron = GetTexture("Wall_Chevron", GenChevron);
        Texture2D plain = GetTexture("Wall_Plain", GenPlainCream);
        Texture2D stripes = GetTexture("Wall_Stripes", GenAmberStripes);
        Texture2D carpet = GetTexture("Carpet", GenCarpet);
        Texture2D ceiling = GetTexture("Ceiling_Tiles", GenCeiling);

        Material trimLight = Lit("Mat_Plinthe_Claire", null, new Color(0.88f, 0.85f, 0.72f), 0.3f);
        _kits = new Dictionary<Theme, Kit>
        {
            [Theme.Classic] = new Kit { theme = Theme.Classic, outlets = true, trim = trimLight,
                wall = Lit("Mat_Classic_Mur", chevron, Color.white, 0.12f),
                floor = Lit("Mat_Classic_Moquette", carpet, new Color(0.62f, 0.56f, 0.32f), 0.04f),
                ceiling = Lit("Mat_Classic_Plafond", ceiling, Color.white, 0.08f) },
            [Theme.PillarHall] = new Kit { theme = Theme.PillarHall, outlets = true, trim = trimLight,
                wall = Lit("Mat_Piliers_Mur", chevron, new Color(1f, 1f, 0.94f), 0.12f),
                floor = Lit("Mat_Piliers_Moquette", carpet, new Color(0.68f, 0.62f, 0.36f), 0.04f),
                ceiling = Lit("Mat_Piliers_Plafond", ceiling, Color.white, 0.08f) },
            [Theme.OfficePartitions] = new Kit { theme = Theme.OfficePartitions, outlets = true,
                trim = Lit("Mat_Bureaux_Plinthe", null, new Color(0.80f, 0.74f, 0.60f), 0.3f),
                wall = Lit("Mat_Bureaux_Mur", plain, Color.white, 0.15f),
                floor = Lit("Mat_Bureaux_Moquette", carpet, new Color(0.82f, 0.76f, 0.60f), 0.04f),
                ceiling = Lit("Mat_Bureaux_Plafond", ceiling, new Color(1f, 0.98f, 0.92f), 0.08f) },
            [Theme.ChairHall] = new Kit { theme = Theme.ChairHall, outlets = false, rail = true, trim = trimLight,
                wall = Lit("Mat_Chaises_Mur", chevron, new Color(0.97f, 0.93f, 0.76f), 0.12f),
                floor = Lit("Mat_Chaises_Moquette", carpet, new Color(0.86f, 0.80f, 0.50f), 0.04f),
                ceiling = Lit("Mat_Chaises_Plafond", ceiling, new Color(0.92f, 0.90f, 0.80f), 0.08f) },
            [Theme.AmberDark] = new Kit { theme = Theme.AmberDark, outlets = false,
                trim = Lit("Mat_Ambre_Plinthe", null, new Color(0.30f, 0.22f, 0.12f), 0.3f),
                wall = Lit("Mat_Ambre_Mur", stripes, Color.white, 0.1f),
                floor = Lit("Mat_Ambre_Moquette", carpet, new Color(0.42f, 0.31f, 0.17f), 0.03f),
                ceiling = Lit("Mat_Ambre_Plafond", ceiling, new Color(0.75f, 0.68f, 0.52f), 0.06f) },
        };

        _matProp = Lit("Mat_Acier_Sombre", null, new Color(0.30f, 0.31f, 0.33f), 0.45f);
        _matStone = Lit("Mat_Pierre", null, new Color(0.45f, 0.43f, 0.38f), 0.1f);
        _matDoor = Lit("Mat_Porte_Bois", null, new Color(0.42f, 0.27f, 0.15f), 0.3f);
        _matGrille = Lit("Mat_Grille_Acier", null, new Color(0.22f, 0.24f, 0.27f), 0.6f);
        _matRail = Lit("Mat_Bois_Rampe", null, new Color(0.45f, 0.27f, 0.14f), 0.45f);
        _matOutlet = Lit("Mat_Prise", null, new Color(0.92f, 0.92f, 0.88f), 0.4f);
        _matChairWood = Lit("Mat_Chaise_Bois", null, new Color(0.42f, 0.12f, 0.08f), 0.35f);
        _matChairSeat = Lit("Mat_Chaise_Assise", null, new Color(0.13f, 0.27f, 0.17f), 0.2f);
        _matStripe = Lit("Mat_Filet_Brun", null, new Color(0.32f, 0.20f, 0.10f), 0.3f);
        _matPanelOff = Lit("Mat_Dalle_Eteinte", null, new Color(0.55f, 0.53f, 0.48f), 0.5f);
        _matPanelOn = Emissive("Mat_Dalle_Lumineuse", new Color(1.0f, 0.97f, 0.86f), 2.2f, true);
        _matSpawn = Emissive("Mat_Zone_Spawn", new Color(0.1f, 0.75f, 0.95f), 1.8f, false);
        _matExit = Emissive("Mat_Zone_Sortie", new Color(0.15f, 0.95f, 0.35f), 2.2f, false);
        _matIndicator = Emissive("Mat_Voyant", new Color(0.9f, 0.15f, 0.1f), 2.0f, false);
    }

    private static Shader LitShader()
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit");
        return s != null ? s : Shader.Find("Standard");
    }

    private static Material Lit(string name, Texture2D tex, Color tint, float smoothness)
    {
        string path = $"{GEN_DIR}/Materials/{name}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) { mat = new Material(LitShader()); AssetDatabase.CreateAsset(mat, path); }
        mat.shader = LitShader();
        mat.SetColor("_BaseColor", tint);
        mat.SetColor("_Color", tint);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetTexture("_BaseMap", tex);
        mat.SetTexture("_MainTex", tex);
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material Emissive(string name, Color color, float intensity, bool bakedEmission)
    {
        string path = $"{GEN_DIR}/Materials/{name}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) { mat = new Material(LitShader()); AssetDatabase.CreateAsset(mat, path); }
        mat.shader = LitShader();
        mat.SetColor("_BaseColor", color);
        mat.SetColor("_Color", color);
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", color * intensity);
        // Dalles lumineuses : leur émission participe au bake (halo réaliste autour des néons)
        mat.globalIlluminationFlags = bakedEmission ? MaterialGlobalIlluminationFlags.BakedEmissive : MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // Priorité : ta texture dans _project/Textures/Custom/<nom>.png|.jpg, sinon texture procédurale générée une fois
    private static Texture2D GetTexture(string name, Func<Color[]> generator)
    {
        foreach (string ext in new[] { ".png", ".jpg" })
        {
            Texture2D custom = AssetDatabase.LoadAssetAtPath<Texture2D>($"{CUSTOM_TEX_DIR}/{name}{ext}");
            if (custom != null) return custom;
        }

        string path = $"{GEN_DIR}/Textures/Tex_{name}.png";
        Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing != null) return existing;

        Texture2D tex = new Texture2D(TEX, TEX, TextureFormat.RGBA32, true);
        tex.SetPixels(generator());
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);

        AssetDatabase.ImportAsset(path);
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 4;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ----- Générateurs (256 px = 2,4 m, toutes les textures se répètent sans raccord) -----
    private const int TEX = 256;

    private static Color[] GenChevron()
    {
        // Papier peint jaune-vert à colonnes de chevrons gris-bleu (photos du Level 0)
        System.Random rng = new System.Random(11);
        Color[] px = new Color[TEX * TEX];
        Color baseC = new Color(0.86f, 0.86f, 0.54f), lineC = new Color(0.69f, 0.75f, 0.76f), edgeC = new Color(0.76f, 0.80f, 0.70f);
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
        return px;
    }

    private static Color[] GenPlainCream()
    {
        // Mur crème presque uni à fines rayures verticales (photo des bureaux)
        System.Random rng = new System.Random(12);
        Color[] px = new Color[TEX * TEX];
        for (int y = 0; y < TEX; y++)
            for (int x = 0; x < TEX; x++)
            {
                float stripe = (x / 4) % 2 == 0 ? 0.012f : -0.012f;
                float n = ((float)rng.NextDouble() - 0.5f) * 0.03f + stripe;
                px[y * TEX + x] = new Color(0.93f + n, 0.89f + n, 0.70f + n, 1f);
            }
        return px;
    }

    private static Color[] GenAmberStripes()
    {
        // Papier peint moutarde à rayures verticales, vieilli (photo de la salle ambrée)
        System.Random rng = new System.Random(13);
        float[] streak = new float[TEX];
        for (int x = 0; x < TEX; x++) streak[x] = ((float)rng.NextDouble() - 0.5f) * 0.05f;
        Color[] px = new Color[TEX * TEX];
        for (int y = 0; y < TEX; y++)
            for (int x = 0; x < TEX; x++)
            {
                bool dark = (x % 16) < 2;
                float n = streak[x] + ((float)rng.NextDouble() - 0.5f) * 0.03f;
                Color c = dark ? new Color(0.55f, 0.45f, 0.21f) : new Color(0.66f, 0.55f, 0.27f);
                px[y * TEX + x] = new Color(c.r + n, c.g + n, c.b + n * 0.5f, 1f);
            }
        return px;
    }

    private static Color[] GenCarpet()
    {
        // Moquette en niveaux de gris (teinte par salle via le matériau) : grain fin + taches d'usure
        System.Random rng = new System.Random(14);
        const int G = 8;
        float[,] grid = new float[G, G];
        for (int i = 0; i < G; i++) for (int j = 0; j < G; j++) grid[i, j] = (float)rng.NextDouble();
        Color[] px = new Color[TEX * TEX];
        for (int y = 0; y < TEX; y++)
            for (int x = 0; x < TEX; x++)
            {
                float gx = x * G / (float)TEX, gy = y * G / (float)TEX;
                int x0 = (int)gx, y0 = (int)gy;
                float tx = gx - x0, ty = gy - y0;
                float a = Mathf.Lerp(grid[x0 % G, y0 % G], grid[(x0 + 1) % G, y0 % G], tx);
                float b = Mathf.Lerp(grid[x0 % G, (y0 + 1) % G], grid[(x0 + 1) % G, (y0 + 1) % G], tx);
                float blotch = Mathf.Lerp(a, b, ty);
                float v = (0.86f + (float)rng.NextDouble() * 0.14f) * (0.92f + blotch * 0.08f);
                px[y * TEX + x] = new Color(v, v, v, 1f);
            }
        return px;
    }

    private static Color[] GenCeiling()
    {
        // Dalles acoustiques 0,6 m (4 x 4 par case), mouchetures et quelques auréoles d'humidité
        System.Random rng = new System.Random(15);
        Color[] px = new Color[TEX * TEX];
        Vector3[] stains = new Vector3[3];
        for (int i = 0; i < stains.Length; i++)
            stains[i] = new Vector3(rng.Next(TEX), rng.Next(TEX), 12 + rng.Next(14));
        Color stainC = new Color(0.78f, 0.68f, 0.48f);
        for (int y = 0; y < TEX; y++)
            for (int x = 0; x < TEX; x++)
            {
                Color c = new Color(0.90f, 0.88f, 0.80f);
                if (rng.NextDouble() < 0.07) c *= 0.86f;                 // mouchetures
                foreach (Vector3 s in stains)
                {
                    float dx = Mathf.Abs(x - s.x); dx = Mathf.Min(dx, TEX - dx);
                    float dy = Mathf.Abs(y - s.y); dy = Mathf.Min(dy, TEX - dy);
                    float t = 1f - Mathf.Sqrt(dx * dx + dy * dy) / s.z;
                    if (t > 0f) c = Color.Lerp(c, c * stainC, Mathf.SmoothStep(0f, 0.8f, t));
                }
                if (x % 64 < 2 || y % 64 < 2) c *= 0.62f;               // joints de la trame
                c.a = 1f;
                px[y * TEX + x] = c;
            }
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
