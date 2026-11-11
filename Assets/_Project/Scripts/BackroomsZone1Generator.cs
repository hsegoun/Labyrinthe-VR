using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using System.IO;
#endif

// ============================================================================
// PARTIE 1 : COMPOSANT RUNTIME (ANIMATIONS LERP, TRIGGERS, LUMIÈRES, PORTES)
// ============================================================================
public enum InteractableRole
    {
        SlidingDoor,
        PivotingDoor,
        LeverSwitch,
        PressurePlate,
        KeyReceptacle,
        ExitGoalZone,
        SpawnPointZone,
        FlickeringLight
    }
public class LabyrinthInteractable : MonoBehaviour
{
    

    [Header("Configuration du Rôle")]
    public InteractableRole role = InteractableRole.SlidingDoor;
    public string zoneIdentifier = "Zone_1";

    [Header("Cibles et Liaisons")]
    public LabyrinthInteractable linkedTarget;
    public Transform movingPart;
    public Renderer statusIndicatorRenderer;
    public Light associatedLight;
    public AudioSource spatialAudioSource;

    [Header("Paramètres d'Animation (Lerp / Slerp)")]
    public float transitionDuration = 1.4f;
    public Vector3 closedLocalPosition;
    public Vector3 openLocalPosition;
    public Vector3 closedLocalEuler;
    public Vector3 openLocalEuler;

    [Header("État Runtime")]
    public bool isActivated = false;
    public bool autoTriggerOnPlayerEnter = true;

    private float _animProgress = 0f;
    private float _baseLightIntensity = 1.5f;
    private float _noiseOffset;
    private MaterialPropertyBlock _propBlock;

    private void Awake()
    {
        if (movingPart == null) movingPart = transform;
        _propBlock = new MaterialPropertyBlock();
        _noiseOffset = Random.Range(0f, 100f);

        if (associatedLight != null)
            _baseLightIntensity = associatedLight.intensity;

        UpdateVisualIndicator(isActivated);
    }

    private void Update()
    {
        // 1. Gestion du scintillement dynamique des néons (Culs-de-sac)
        if (role == InteractableRole.FlickeringLight && associatedLight != null)
        {
            float noise = Mathf.PerlinNoise(Time.time * 6.5f, _noiseOffset);
            float targetIntensity = (noise > 0.35f) ? _baseLightIntensity : _baseLightIntensity * 0.15f;
            associatedLight.intensity = Mathf.Lerp(associatedLight.intensity, targetIntensity, Time.deltaTime * 18f);
            return;
        }

        if (role == InteractableRole.SpawnPointZone || role == InteractableRole.ExitGoalZone)
            return;

        // 2. Interpolation fluide (Mathf.Lerp + SmoothStep) pour portes et mécanismes
        float target = isActivated ? 1f : 0f;
        if (!Mathf.Approximately(_animProgress, target))
        {
            float step = Time.deltaTime / Mathf.Max(0.01f, transitionDuration);
            _animProgress = Mathf.MoveTowards(_animProgress, target, step);
            float smoothT = Mathf.SmoothStep(0f, 1f, _animProgress);

            switch (role)
            {
                case InteractableRole.SlidingDoor:
                case InteractableRole.PressurePlate:
                case InteractableRole.KeyReceptacle:
                    movingPart.localPosition = Vector3.Lerp(closedLocalPosition, openLocalPosition, smoothT);
                    break;

                case InteractableRole.PivotingDoor:
                case InteractableRole.LeverSwitch:
                    Quaternion startRot = Quaternion.Euler(closedLocalEuler);
                    Quaternion endRot = Quaternion.Euler(openLocalEuler);
                    movingPart.localRotation = Quaternion.Slerp(startRot, endRot, smoothT);
                    break;
            }
        }
    }

    [ContextMenu("Tester Activation / Désactivation")]
    public void ToggleActivation()
    {
        SetState(!isActivated);
    }

    public void SetState(bool activeState)
    {
        if (isActivated == activeState) return;
        isActivated = activeState;

        UpdateVisualIndicator(isActivated);

        if (spatialAudioSource != null && spatialAudioSource.clip != null)
        {
            spatialAudioSource.pitch = isActivated ? 1.05f : 0.85f;
            spatialAudioSource.Play();
        }

        // Propagation de l'événement à la porte ou grille liée
        if (linkedTarget != null)
        {
            linkedTarget.SetState(isActivated);
        }

        Debug.Log($"[Labyrinthe - {zoneIdentifier}] '{gameObject.name}' -> État : {(isActivated ? "ACTIVÉ / OUVERT" : "FERMÉ")}");
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!autoTriggerOnPlayerEnter) return;

        bool isPlayerOrHand = other.CompareTag("Player") ||
                              other.CompareTag("MainCamera") ||
                              other.GetComponent<CharacterController>() != null ||
                              other.name.Contains("XR") ||
                              other.name.Contains("Controller") ||
                              other.name.Contains("Hand") ||
                              other.name.Contains("Pierre") ||
                              other.name.Contains("Key");

        if (!isPlayerOrHand) return;

        if (role == InteractableRole.ExitGoalZone)
        {
            if (!isActivated)
            {
                isActivated = true;
                if (associatedLight != null)
                {
                    associatedLight.color = Color.green;
                    associatedLight.intensity = 4.0f;
                }
                Debug.Log($"<color=green>[Labyrinthe] SORTIE ATTEINTE dans {zoneIdentifier} ! Temps : {Time.time:F1}s</color>");
            }
            return;
        }

        if (role == InteractableRole.LeverSwitch ||
            role == InteractableRole.PressurePlate ||
            role == InteractableRole.KeyReceptacle)
        {
            SetState(true);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (role == InteractableRole.PressurePlate && other.name.Contains("Pierre"))
        {
            SetState(false);
        }
    }

    private void UpdateVisualIndicator(bool active)
    {
        Color stateColor = active ? new Color(0.1f, 0.9f, 0.2f) : new Color(0.95f, 0.15f, 0.1f);

        if (statusIndicatorRenderer != null)
        {
            if (_propBlock == null) _propBlock = new MaterialPropertyBlock();
            statusIndicatorRenderer.GetPropertyBlock(_propBlock);
            _propBlock.SetColor("_BaseColor", stateColor);
            _propBlock.SetColor("_Color", stateColor);
            _propBlock.SetColor("_EmissionColor", stateColor * 2.0f);
            statusIndicatorRenderer.SetPropertyBlock(_propBlock);
        }

        if (associatedLight != null && role != InteractableRole.FlickeringLight && role != InteractableRole.ExitGoalZone)
        {
            associatedLight.color = stateColor;
        }
    }

    private void OnDrawGizmos()
    {
        if (role == InteractableRole.SpawnPointZone)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.5f, 0.5f);
            Gizmos.DrawRay(transform.position + Vector3.up * 0.5f, transform.forward * 1.5f);
        }
        else if (role == InteractableRole.ExitGoalZone)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireCube(transform.position + Vector3.up * 1.1f, new Vector3(1.8f, 2.2f, 1.8f));
        }
        else if (linkedTarget != null)
        {
            Gizmos.color = isActivated ? Color.green : Color.yellow;
            Gizmos.DrawLine(transform.position, linkedTarget.transform.position);
        }
    }
}

// ============================================================================
// PARTIE 2 : GÉNÉRATEUR D'ÉDITEUR (GÉOMÉTRIE ÉTANCHE, UV MONDE, ÉCLAIRAGE)
// ============================================================================
#if UNITY_EDITOR
public static class LabyrinthBuilderPro
{
    private const float TILE_SIZE = 2.4f;
    private const float WALL_HEIGHT = 3.0f;
    private const float WALL_THICKNESS = 0.2f;
    private const float FLOOR_THICKNESS = 0.2f;

    // Matrice de topologie 13x29 conforme au plan architectural
    // '#' = Vide/Mur extérieur | '.' = Couloir
    // 'I' = Entrée (Spawn) | 'S' = Serrure Z1 | '1' = Porte D1
    // 'A' = Cul-de-sac A | 'F' = Fausse Porte
    // '2' = Zone 2 (Levier) | '3' = Zone 3 (Plaque & Pierre)
    // 'B' = Cul-de-sac B | 'C' = Cul-de-sac C | 'G' = Grille D2 | 'H' = Grille D3
    // 'T' = Carrefour en T | 'D' = Cul-de-sac D
    // '4' = Zone 4 (Cylindre) | 'P' = Porte D4 | '5' = Zone 5 (Lanterne) | 'E' = Sortie Finale
    private static readonly string[] Map = new string[]
    {
        "#############", // 00
        "####..I..####", // 01 : Zone 1 - Point de Spawn Joueur (Entrée)
        "####..S..####", // 02 : Zone 1 - Salle de départ + Réceptacle Serrure
        "####.....####", // 03 : Zone 1 - Approche Porte D1
        "######1######", // 04 : Seuil Porte D1
        "##.........##", // 05 : Couloir transversal supérieur
        "##A...#...F##", // 06 : Cul-de-sac A (Ouest) | Couloir Central | Fausse porte (Est)
        "######.######", // 07 : Liaison centrale
        "##.........##", // 08 : Bifurcation Branches Ouest / Est
        "##.#######.##", // 09 : Couloirs d'accès Zones 2 & 3
        "##...###...##", // 10 : Salles Zones 2 & 3 (Nord)
        "##.2.###.3.##", // 11 : Zone 2 [Levier] (Ouest) | Zone 3 [Plaque] (Est)
        "##...###...##", // 12 : Salles Zones 2 & 3 (Sud)
        "##.#######.##", // 13 : Sorties Zones 2 & 3
        "#B.G#####H.C#", // 14 : Cul-de-sac B & Grille D2 | Grille D3 & Cul-de-sac C
        "###.#####.###", // 15 : Couloirs post-grilles
        "###.......###", // 16 : Convergence vers axe central
        "######.######", // 17 : Couloir vers Carrefour en T
        "######T######", // 18 : Carrefour en T
        "##.......####", // 19 : Branche Cul-de-sac D (Ouest) & Zone 4 (Est)
        "##D###...####", // 20 : Cul-de-sac D | Entrée Zone 4
        "######.4.####", // 21 : Zone 4 [Cylindre]
        "######...####", // 22 : Zone 4 (Sud)
        "#######P#####", // 23 : Seuil Porte D4
        "######...####", // 24 : Zone 5 (Nord)
        "######.5.####", // 25 : Zone 5 [Fosse & Lanterne]
        "######...####", // 26 : Zone 5 (Sud)
        "#######E#####", // 27 : Zone de Sortie Finale (Exit Trigger)
        "#############"  // 28
    };

    private static Dictionary<string, Mesh> _meshCache = new Dictionary<string, Mesh>();

    [MenuItem("Labyrinthe/Générer Labyrinthe Pro (V2 - Complet & Animé)")]
    public static void BuildLabyrinth()
    {
        _meshCache.Clear();

        // Nettoyage d'une instance précédente éventuelle
        GameObject existing = GameObject.Find("[Labyrinth_Root]");
        if (existing != null) Undo.DestroyObjectImmediate(existing);

        EnsureFoldersExist();

        // 1. Génération des textures procédurales et matériaux avec UV corrects
        Material matWall = CreateTexturedMaterial("Mat_BR_Wall", GenerateWallpaperTexture(), new Color(0.82f, 0.75f, 0.46f), 0.12f);
        Material matFloor = CreateTexturedMaterial("Mat_BR_Floor", GenerateCarpetTexture(), new Color(0.48f, 0.44f, 0.30f), 0.05f);
        Material matCeiling = CreateTexturedMaterial("Mat_BR_Ceiling", GenerateCeilingTexture(), new Color(0.75f, 0.75f, 0.72f), 0.1f);
        Material matDoor = CreateTexturedMaterial("Mat_BR_Door", GenerateHazardTexture(new Color(0.42f, 0.26f, 0.14f), new Color(0.30f, 0.18f, 0.09f)), Color.white, 0.35f);
        Material matGrille = CreateTexturedMaterial("Mat_BR_Grille", GenerateHazardTexture(new Color(0.25f, 0.27f, 0.30f), new Color(0.12f, 0.13f, 0.15f)), Color.white, 0.6f);
        Material matProp = CreateTexturedMaterial("Mat_BR_Prop", GenerateCarpetTexture(), new Color(0.28f, 0.30f, 0.34f), 0.4f);
        Material matSpawn = CreateEmissiveMaterial("Mat_Zone_Spawn", new Color(0.1f, 0.75f, 0.95f), 1.8f);
        Material matExit = CreateEmissiveMaterial("Mat_Zone_Exit", new Color(0.15f, 0.95f, 0.35f), 2.2f);
        Material matNeon = CreateEmissiveMaterial("Mat_BR_Neon", new Color(1.0f, 0.96f, 0.86f), 2.5f);
        Material matIndicator = CreateEmissiveMaterial("Mat_Indicator_Lamp", new Color(0.9f, 0.15f, 0.1f), 2.0f);

        // 2. Configuration de la luminosité globale de la scène
        ConfigureSceneLighting();

        // 3. Création de la hiérarchie stricte (Walls, Floors, Lights, Triggers)
        GameObject root = new GameObject("[Labyrinth_Root]");
        Undo.RegisterCreatedObjectUndo(root, "Générer Labyrinthe Pro V2");

        Transform wallsRoot = CreateGroup("Walls", root.transform);
        Transform floorsRoot = CreateGroup("Floors", root.transform);
        Transform lightsRoot = CreateGroup("Lights", root.transform);
        Transform triggersRoot = CreateGroup("Triggers", root.transform);

        int rows = Map.Length;
        int cols = Map[0].Length;

        float xOrigin = -(cols * TILE_SIZE) * 0.5f + (TILE_SIZE * 0.5f);
        float zOrigin = (rows * TILE_SIZE) * 0.5f - (TILE_SIZE * 0.5f);

        // Dictionnaires de sous-groupes par Zone pour garder une hiérarchie ordonnée
        Dictionary<string, Transform> wallZoneGroups = new Dictionary<string, Transform>();
        Dictionary<string, Transform> floorZoneGroups = new Dictionary<string, Transform>();
        Dictionary<string, Transform> lightZoneGroups = new Dictionary<string, Transform>();

        // Références pour chaîner les mécanismes (Interrupteur -> Porte)
        LabyrinthInteractable doorD1 = null, grilleD2 = null, grilleD3 = null, doorD4 = null;
        LabyrinthInteractable lockZ1 = null, leverZ2 = null, plateZ3 = null, cylinderZ4 = null;

        // ====================================================================
        // PASSE 1 : SOLS, PLAFONDS, ÉCLAIRAGES DYNAMIQUES & TRIGGERS PAR CELLULE
        // ====================================================================
        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < cols; c++)
            {
                if (!IsWalkable(r, c)) continue;

                char cell = Map[r][c];
                string zoneName = GetZoneNameForRow(r, c);
                Vector3 cellCenter = CellToWorld(r, c, xOrigin, zOrigin);

                Transform fGroup = GetOrCreateSubGroup(floorZoneGroups, floorsRoot, zoneName + "_Floors");
                Transform lGroup = GetOrCreateSubGroup(lightZoneGroups, lightsRoot, zoneName + "_Lights");

                // Sol (Surface supérieure exactement à Y = 0.0f)
                CreateWorldUVBox($"Floor_{r}_{c}",
                    cellCenter + new Vector3(0f, -FLOOR_THICKNESS * 0.5f, 0f),
                    new Vector3(TILE_SIZE, FLOOR_THICKNESS, TILE_SIZE),
                    fGroup, matFloor, true);

                // Plafond (Surface inférieure exactement à Y = 3.0f)
                CreateWorldUVBox($"Ceiling_{r}_{c}",
                    cellCenter + new Vector3(0f, WALL_HEIGHT + FLOOR_THICKNESS * 0.5f, 0f),
                    new Vector3(TILE_SIZE, FLOOR_THICKNESS, TILE_SIZE),
                    fGroup, matCeiling, true);

                // Éclairage dynamique (PointLights + Plafonniers)
                bool isKeyRoom = "IS2345TE".IndexOf(cell) >= 0;
                bool isDeadEnd = "ABCD".IndexOf(cell) >= 0;
                bool isCorridorLight = ((r + c) % 3 == 0) && ("1GHP".IndexOf(cell) < 0);

                if (isKeyRoom || isDeadEnd || isCorridorLight)
                {
                    CreateLightFixture($"Light_{zoneName}_{r}_{c}", cellCenter, lGroup, matNeon, isKeyRoom, isDeadEnd, zoneName);
                }

                // Instanciation des éléments de gameplay et points d'accès
                switch (cell)
                {
                    case 'I': // ZONE D'ENTRÉE (SPAWN DU JOUEUR)
                        BuildSpawnZone(cellCenter, triggersRoot, matSpawn);
                        break;

                    case 'E': // ZONE DE SORTIE (OBJECTIF FINAL)
                        BuildExitZone(cellCenter, triggersRoot, matExit);
                        break;

                    case 'S': // ZONE 1 : Réceptacle Serrure + Clé
                        lockZ1 = BuildSwitchMechanism("Zone1_Serrure_Trigger", "Zone1_Start",
                            cellCenter + new Vector3(-0.75f, 0f, 0f),
                            InteractableRole.KeyReceptacle, triggersRoot, matProp, matIndicator, matSpawn);
                        break;

                    case '1': // PORTE D1 (Verrouille la sortie de la Zone 1)
                        doorD1 = BuildDoorwayAssembly("Door_D1", "Zone1_Start", cellCenter,
                            GetOrCreateSubGroup(wallZoneGroups, wallsRoot, zoneName + "_Walls"),
                            triggersRoot, matWall, matDoor, matIndicator, false);
                        break;

                    case 'A': // Cul-de-sac A : Gravats
                        Transform wGroupA = GetOrCreateSubGroup(wallZoneGroups, wallsRoot, zoneName + "_Walls");
                        CreateWorldUVBox("Obstacle_Gravats_A1", cellCenter + new Vector3(-0.3f, 0.35f, 0.2f), new Vector3(0.9f, 0.7f, 0.9f), wGroupA, matProp, true);
                        CreateWorldUVBox("Obstacle_Gravats_A2", cellCenter + new Vector3(0.4f, 0.25f, -0.3f), new Vector3(0.7f, 0.5f, 0.7f), wGroupA, matProp, true);
                        break;

                    case 'F': // Fausse porte bloquée
                        Transform wGroupF = GetOrCreateSubGroup(wallZoneGroups, wallsRoot, zoneName + "_Walls");
                        CreateWorldUVBox("Prop_FaussePorte_Bloquee", cellCenter + new Vector3(0.95f, 1.1f, 0f), new Vector3(0.1f, 2.2f, 1.2f), wGroupF, matDoor, true);
                        break;

                    case '2': // ZONE 2 : Levier mécanique
                        leverZ2 = BuildSwitchMechanism("Zone2_Levier_Trigger", "Zone2_West",
                            cellCenter, InteractableRole.LeverSwitch, triggersRoot, matProp, matIndicator, null);
                        break;

                    case 'G': // GRILLE D2 (Commandée par le Levier Zone 2)
                        grilleD2 = BuildDoorwayAssembly("Grille_D2", "Zone2_West", cellCenter,
                            GetOrCreateSubGroup(wallZoneGroups, wallsRoot, zoneName + "_Walls"),
                            triggersRoot, matWall, matGrille, matIndicator, true);
                        break;

                    case '3': // ZONE 3 : Plaque de pression + Pierre déplaçable
                        plateZ3 = BuildSwitchMechanism("Zone3_PlaquePression_Trigger", "Zone3_East",
                            cellCenter, InteractableRole.PressurePlate, triggersRoot, matProp, matIndicator, matSpawn);
                        break;

                    case 'H': // GRILLE D3 (Commandée par la Plaque Zone 3)
                        grilleD3 = BuildDoorwayAssembly("Grille_D3", "Zone3_East", cellCenter,
                            GetOrCreateSubGroup(wallZoneGroups, wallsRoot, zoneName + "_Walls"),
                            triggersRoot, matWall, matGrille, matIndicator, true);
                        break;

                    case 'B': // Cul-de-sac B : Plafond effondré
                        Transform wGroupB = GetOrCreateSubGroup(wallZoneGroups, wallsRoot, zoneName + "_Walls");
                        CreateWorldUVBox("Obstacle_Effondrement_B", cellCenter + new Vector3(-0.2f, 0.6f, 0f), new Vector3(1.4f, 1.2f, 1.8f), wGroupB, matProp, true);
                        break;

                    case 'D': // Cul-de-sac D : Stèle piégée
                        Transform wGroupD = GetOrCreateSubGroup(wallZoneGroups, wallsRoot, zoneName + "_Walls");
                        CreateWorldUVBox("Prop_Stele_Inscriptions", cellCenter + new Vector3(-0.95f, 1.4f, 0f), new Vector3(0.1f, 1.6f, 1.4f), wGroupD, matIndicator, true);
                        break;

                    case '4': // ZONE 4 : Cylindre rotatif
                        cylinderZ4 = BuildSwitchMechanism("Zone4_Cylindre_Trigger", "Zone4_Objective",
                            cellCenter, InteractableRole.LeverSwitch, triggersRoot, matProp, matIndicator, null);
                        break;

                    case 'P': // PORTE D4 (Commandée par le Cylindre Zone 4)
                        doorD4 = BuildDoorwayAssembly("Door_D4", "Zone4_Objective", cellCenter,
                            GetOrCreateSubGroup(wallZoneGroups, wallsRoot, zoneName + "_Walls"),
                            triggersRoot, matWall, matDoor, matIndicator, false);
                        break;

                    case '5': // ZONE 5 : Fosse & Lanterne
                        BuildSwitchMechanism("Zone5_Lanterne_Autel", "Zone5_Exit",
                            cellCenter + new Vector3(-0.6f, 0f, 0f), InteractableRole.KeyReceptacle, triggersRoot, matProp, matExit, null);
                        break;
                }
            }
        }

        // Liaison automatique des interrupteurs vers leurs portes respectives
        if (lockZ1 != null && doorD1 != null) lockZ1.linkedTarget = doorD1;
        if (leverZ2 != null && grilleD2 != null) leverZ2.linkedTarget = grilleD2;
        if (plateZ3 != null && grilleD3 != null) plateZ3.linkedTarget = grilleD3;
        if (cylinderZ4 != null && doorD4 != null) cylinderZ4.linkedTarget = doorD4;

        // ====================================================================
        // PASSE 2 : MURS CONTINUS & PILIERS D'ANGLES (ZÉRO ÉCART / ZÉRO DOUBLON)
        // ====================================================================
        bool[,] hWalls = new bool[rows + 1, cols];
        bool[,] vWalls = new bool[rows, cols + 1];

        // 2A. Détection et création des cloisons horizontales (Nord/Sud)
        for (int vr = 0; vr <= rows; vr++)
        {
            for (int c = 0; c < cols; c++)
            {
                bool northWalkable = IsWalkable(vr - 1, c);
                bool southWalkable = IsWalkable(vr, c);

                if (northWalkable != southWalkable)
                {
                    hWalls[vr, c] = true;
                    int refRow = southWalkable ? vr : vr - 1;
                    string zoneName = GetZoneNameForRow(refRow, c);
                    Transform wGroup = GetOrCreateSubGroup(wallZoneGroups, wallsRoot, zoneName + "_Walls");

                    Vector3 edgeCenter = new Vector3(
                        c * TILE_SIZE + xOrigin,
                        WALL_HEIGHT * 0.5f,
                        zOrigin + (TILE_SIZE * 0.5f) - vr * TILE_SIZE
                    );

                    CreateWorldUVBox($"Wall_H_{vr}_{c}", edgeCenter,
                        new Vector3(TILE_SIZE - WALL_THICKNESS, WALL_HEIGHT, WALL_THICKNESS),
                        wGroup, matWall, true);
                }
            }
        }

        // 2B. Détection et création des cloisons verticales (Ouest/Est)
        for (int r = 0; r < rows; r++)
        {
            for (int vc = 0; vc <= cols; vc++)
            {
                bool westWalkable = IsWalkable(r, vc - 1);
                bool eastWalkable = IsWalkable(r, vc);

                if (westWalkable != eastWalkable)
                {
                    vWalls[r, vc] = true;
                    int refCol = eastWalkable ? vc : vc - 1;
                    string zoneName = GetZoneNameForRow(r, refCol);
                    Transform wGroup = GetOrCreateSubGroup(wallZoneGroups, wallsRoot, zoneName + "_Walls");

                    Vector3 edgeCenter = new Vector3(
                        xOrigin - (TILE_SIZE * 0.5f) + vc * TILE_SIZE,
                        WALL_HEIGHT * 0.5f,
                        -r * TILE_SIZE + zOrigin
                    );

                    CreateWorldUVBox($"Wall_V_{r}_{vc}", edgeCenter,
                        new Vector3(WALL_THICKNESS, WALL_HEIGHT, TILE_SIZE - WALL_THICKNESS),
                        wGroup, matWall, true);
                }
            }
        }

        // 2C. Piliers de sommets (Scellent tous les coins rentrants/sortants au millimètre)
        for (int vr = 0; vr <= rows; vr++)
        {
            for (int vc = 0; vc <= cols; vc++)
            {
                bool hasIncidentWall =
                    (vc < cols && hWalls[vr, vc]) ||
                    (vc > 0 && hWalls[vr, vc - 1]) ||
                    (vr < rows && vWalls[vr, vc]) ||
                    (vr > 0 && vWalls[vr - 1, vc]);

                if (hasIncidentWall)
                {
                    int clampedR = Mathf.Clamp(vr, 0, rows - 1);
                    int clampedC = Mathf.Clamp(vc, 0, cols - 1);
                    string zoneName = GetZoneNameForRow(clampedR, clampedC);
                    Transform wGroup = GetOrCreateSubGroup(wallZoneGroups, wallsRoot, zoneName + "_Walls");

                    Vector3 pillarPos = new Vector3(
                        xOrigin - (TILE_SIZE * 0.5f) + vc * TILE_SIZE,
                        WALL_HEIGHT * 0.5f,
                        zOrigin + (TILE_SIZE * 0.5f) - vr * TILE_SIZE
                    );

                    CreateWorldUVBox($"CornerPillar_{vr}_{vc}", pillarPos,
                        new Vector3(WALL_THICKNESS, WALL_HEIGHT, WALL_THICKNESS),
                        wGroup, matWall, true);
                }
            }
        }

        AssetDatabase.SaveAssets();
        Selection.activeGameObject = root;
        Debug.Log("<color=cyan>[Labyrinthe Pro V2] Génération terminée : Murs étanches, UV monde, PointLights et Triggers animés opérationnels.</color>");
    }

    // ========================================================================
    // CONSTRUCTEURS DE ZONES (ENTRÉE, SORTIE, PORTES, INTERACTIONS, LUMIÈRES)
    // ========================================================================
    private static void BuildSpawnZone(Vector3 cellCenter, Transform triggersRoot, Material matSpawn)
    {
        GameObject spawnRoot = new GameObject("Entry_Spawn_Zone");
        spawnRoot.transform.SetParent(triggersRoot);
        spawnRoot.transform.position = cellCenter;
        spawnRoot.transform.rotation = Quaternion.Euler(0f, 180f, 0f); // Orienté vers le Sud (Porte D1)

        // Plateforme visuelle de Spawn au sol
        CreateWorldUVBox("Spawn_Visual_Pad", cellCenter + new Vector3(0f, 0.015f, 0f),
            new Vector3(1.4f, 0.03f, 1.4f), spawnRoot.transform, matSpawn, true);

        // Flèche directionnelle au sol indiquant le sens de départ
        CreateWorldUVBox("Spawn_Direction_Indicator", cellCenter + new Vector3(0f, 0.035f, -0.45f),
            new Vector3(0.25f, 0.02f, 0.6f), spawnRoot.transform, matSpawn, true);

        LabyrinthInteractable spawnComp = spawnRoot.AddComponent<LabyrinthInteractable>();
        spawnComp.role = InteractableRole.SpawnPointZone;
        spawnComp.zoneIdentifier = "Zone1_Start_Spawn";

        // Positionnement automatique du Rig VR ou de la Caméra sur le point d'entrée
        GameObject xrOrigin = GameObject.Find("XR Origin (XR Rig)") ?? GameObject.Find("XR Origin");
        if (xrOrigin != null)
        {
            xrOrigin.transform.SetPositionAndRotation(cellCenter, spawnRoot.transform.rotation);
        }
        else if (Camera.main != null)
        {
            Camera.main.transform.SetPositionAndRotation(cellCenter + new Vector3(0f, 1.65f, 0f), spawnRoot.transform.rotation);
        }

        Debug.Log($"[Labyrinthe] Point d'Entrée (Spawn) défini aux coordonnées Monde : {cellCenter}");
    }

    private static void BuildExitZone(Vector3 cellCenter, Transform triggersRoot, Material matExit)
    {
        GameObject exitRoot = new GameObject("Exit_Goal_Zone");
        exitRoot.transform.SetParent(triggersRoot);
        exitRoot.transform.position = cellCenter;

        // Arche et seuil lumineux de sortie
        CreateWorldUVBox("Exit_Floor_Pad", cellCenter + new Vector3(0f, 0.02f, 0f),
            new Vector3(1.8f, 0.04f, 1.8f), exitRoot.transform, matExit, true);
        CreateWorldUVBox("Exit_Beacon_Header", cellCenter + new Vector3(0f, 2.55f, 0f),
            new Vector3(1.6f, 0.35f, 0.15f), exitRoot.transform, matExit, true);

        // Lumière de balisage de la sortie
        GameObject exitLightObj = new GameObject("Exit_Beacon_Light");
        exitLightObj.transform.SetParent(exitRoot.transform);
        exitLightObj.transform.position = cellCenter + new Vector3(0f, 2.2f, 0f);
        Light exitLight = exitLightObj.AddComponent<Light>();
        exitLight.type = LightType.Point;
        exitLight.color = new Color(0.2f, 1.0f, 0.4f);
        exitLight.intensity = 2.2f;
        exitLight.range = 6.0f;

        // Trigger de détection de fin de parcours
        BoxCollider triggerCol = exitRoot.AddComponent<BoxCollider>();
        triggerCol.isTrigger = true;
        triggerCol.center = new Vector3(0f, 1.1f, 0f);
        triggerCol.size = new Vector3(1.8f, 2.2f, 1.8f);

        LabyrinthInteractable exitComp = exitRoot.AddComponent<LabyrinthInteractable>();
        exitComp.role = InteractableRole.ExitGoalZone;
        exitComp.zoneIdentifier = "Zone5_Exit_Goal";
        exitComp.associatedLight = exitLight;

        Debug.Log($"[Labyrinthe] Point de Sortie (Goal) défini aux coordonnées Monde : {cellCenter}");
    }

    private static LabyrinthInteractable BuildDoorwayAssembly(
        string doorName, string zoneId, Vector3 cellCenter,
        Transform wallGroup, Transform triggersRoot,
        Material matWall, Material matDoor, Material matIndicator, bool slideVertically)
    {
        // 1. Chambranles latéraux et linteau parfaitement jointifs (Largeur interne libre : 2.2m)
        // Montant gauche : couvre X de [-1.1m à -0.6m] (largeur 0.5m)
        CreateWorldUVBox($"{doorName}_Frame_L", cellCenter + new Vector3(-0.85f, 1.5f, 0f),
            new Vector3(0.5f, 3.0f, WALL_THICKNESS), wallGroup, matWall, true);

        // Montant droit : couvre X de [+0.6m à +1.1m] (largeur 0.5m)
        CreateWorldUVBox($"{doorName}_Frame_R", cellCenter + new Vector3(0.85f, 1.5f, 0f),
            new Vector3(0.5f, 3.0f, WALL_THICKNESS), wallGroup, matWall, true);

        // Linteau supérieur : couvre X de [-0.6m à +0.6m] (largeur 1.2m) et Y de [2.2m à 3.0m] (hauteur 0.8m)
        CreateWorldUVBox($"{doorName}_Lintel", cellCenter + new Vector3(0f, 2.6f, 0f),
            new Vector3(1.2f, 0.8f, WALL_THICKNESS), wallGroup, matWall, true);

        // 2. Conteneur dynamique dans Triggers
        GameObject doorHolder = new GameObject($"{doorName}_Interactive");
        doorHolder.transform.SetParent(triggersRoot);
        doorHolder.transform.position = cellCenter;

        // Voyant lumineux d'état (Rouge = Verrouillé, Vert = Ouvert)
        GameObject indicator = CreateWorldUVBox($"{doorName}_StatusLamp",
            cellCenter + new Vector3(0f, 2.35f, 0.12f),
            new Vector3(0.35f, 0.12f, 0.06f), doorHolder.transform, matIndicator, false);

        // Battant mobile : couvre exactement l'ouverture de 1.2m x 2.2m
        GameObject doorLeaf = CreateWorldUVBox($"{doorName}_Leaf",
            cellCenter + new Vector3(0f, 1.1f, 0f),
            new Vector3(1.2f, 2.2f, 0.1f), doorHolder.transform, matDoor, false);

        // Audio spatialisé 3D
        AudioSource audio = doorLeaf.AddComponent<AudioSource>();
        audio.playOnAwake = true;
        audio.loop = true;
        audio.spatialBlend = 1.0f;
        audio.rolloffMode = AudioRolloffMode.Logarithmic;
        audio.minDistance = 1.0f;
        audio.maxDistance = 7.0f;
        audio.dopplerLevel = 0f;
        audio.spatialize = true;

        // Configuration de l'animation fluide par Lerp
        LabyrinthInteractable doorCtrl = doorHolder.AddComponent<LabyrinthInteractable>();
        doorCtrl.role = InteractableRole.SlidingDoor;
        doorCtrl.zoneIdentifier = zoneId;
        doorCtrl.movingPart = doorLeaf.transform;
        doorCtrl.statusIndicatorRenderer = indicator.GetComponent<Renderer>();
        doorCtrl.spatialAudioSource = audio;
        doorCtrl.autoTriggerOnPlayerEnter = false;
        doorCtrl.transitionDuration = 1.6f;
        doorCtrl.closedLocalPosition = new Vector3(0f, 1.1f, 0f);
        doorCtrl.openLocalPosition = slideVertically
            ? new Vector3(0f, 3.15f, 0f)   // Les grilles remontent dans le plafond
            : new Vector3(1.15f, 1.1f, 0f); // Les portes coulissent latéralement

        return doorCtrl;
    }

    private static LabyrinthInteractable BuildSwitchMechanism(
        string name, string zoneId, Vector3 position,
        InteractableRole role, Transform triggersRoot,
        Material matBase, Material matIndicator, Material matAccent)
    {
        GameObject switchRoot = new GameObject(name);
        switchRoot.transform.SetParent(triggersRoot);
        switchRoot.transform.position = position;

        BoxCollider triggerZone = switchRoot.AddComponent<BoxCollider>();
        triggerZone.isTrigger = true;
        triggerZone.center = new Vector3(0f, 0.9f, 0f);
        triggerZone.size = new Vector3(1.4f, 1.8f, 1.4f);

        LabyrinthInteractable ctrl = switchRoot.AddComponent<LabyrinthInteractable>();
        ctrl.role = role;
        ctrl.zoneIdentifier = zoneId;
        ctrl.transitionDuration = 0.6f;

        if (role == InteractableRole.LeverSwitch)
        {
            // Socle + Bras de levier animé en Slerp
            CreateWorldUVBox("Pedestal_Base", position + new Vector3(0f, 0.45f, 0f),
                new Vector3(0.5f, 0.9f, 0.5f), switchRoot.transform, matBase, true);

            GameObject indicator = CreateWorldUVBox("Status_LED", position + new Vector3(0f, 0.92f, 0.2f),
                new Vector3(0.15f, 0.05f, 0.08f), switchRoot.transform, matIndicator, false);

            GameObject pivot = new GameObject("Lever_Pivot");
            pivot.transform.SetParent(switchRoot.transform);
            pivot.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            pivot.transform.localRotation = Quaternion.Euler(-35f, 0f, 0f);

            CreateWorldUVBox("Lever_Handle", pivot.transform.position + new Vector3(0f, 0.22f, 0f),
                new Vector3(0.08f, 0.45f, 0.08f), pivot.transform, matIndicator, false);

            ctrl.movingPart = pivot.transform;
            ctrl.statusIndicatorRenderer = indicator.GetComponent<Renderer>();
            ctrl.closedLocalEuler = new Vector3(-35f, 0f, 0f);
            ctrl.openLocalEuler = new Vector3(35f, 0f, 0f);
        }
        else if (role == InteractableRole.PressurePlate)
        {
            // Cadre fixe + Dalle mobile + Pierre déplaçable à proximité
            CreateWorldUVBox("Plate_Rim", position + new Vector3(0f, 0.02f, 0f),
                new Vector3(1.1f, 0.04f, 1.1f), switchRoot.transform, matBase, true);

            GameObject pad = CreateWorldUVBox("Plate_MovingPad", position + new Vector3(0f, 0.06f, 0f),
                new Vector3(0.9f, 0.06f, 0.9f), switchRoot.transform, matIndicator, false);

            ctrl.movingPart = pad.transform;
            ctrl.statusIndicatorRenderer = pad.GetComponent<Renderer>();
            ctrl.closedLocalPosition = new Vector3(0f, 0.06f, 0f);
            ctrl.openLocalPosition = new Vector3(0f, 0.02f, 0f);

            // Pierre physique à pousser ou saisir
            if (matAccent != null)
            {
                GameObject stone = CreateWorldUVBox("Prop_Pierre_Interactive", position + new Vector3(0.65f, 0.3f, 0.65f),
                    new Vector3(0.45f, 0.45f, 0.45f), switchRoot.transform, matAccent, false);
                Rigidbody rb = stone.AddComponent<Rigidbody>();
                rb.mass = 8f;
            }
        }
        else // KeyReceptacle
        {
            CreateWorldUVBox("Receptacle_Pedestal", position + new Vector3(0f, 0.45f, 0f),
                new Vector3(0.5f, 0.9f, 0.5f), switchRoot.transform, matBase, true);

            GameObject socketCore = CreateWorldUVBox("Receptacle_Core", position + new Vector3(0f, 0.98f, 0f),
                new Vector3(0.22f, 0.16f, 0.22f), switchRoot.transform, matIndicator, false);

            ctrl.movingPart = socketCore.transform;
            ctrl.statusIndicatorRenderer = socketCore.GetComponent<Renderer>();
            ctrl.closedLocalPosition = new Vector3(0f, 0.98f, 0f);
            ctrl.openLocalPosition = new Vector3(0f, 0.89f, 0f);
        }

        return ctrl;
    }

    private static void CreateLightFixture(
        string name, Vector3 cellCenter, Transform lightGroup,
        Material matNeon, bool isKeyRoom, bool isFlickering, string zoneId)
    {
        GameObject fixture = new GameObject(name);
        fixture.transform.SetParent(lightGroup);
        fixture.transform.position = cellCenter + new Vector3(0f, WALL_HEIGHT - 0.04f, 0f);

        // Tube néon visuel émissif
        CreateWorldUVBox("Neon_Tube_Mesh", fixture.transform.position,
            new Vector3(0.35f, 0.06f, 1.3f), fixture.transform, matNeon, true);

        // Source lumineuse dynamique PointLight
        GameObject lightObj = new GameObject("PointLight_Source");
        lightObj.transform.SetParent(fixture.transform);
        lightObj.transform.localPosition = new Vector3(0f, -0.22f, 0f);

        Light pointLight = lightObj.AddComponent<Light>();
        pointLight.type = LightType.Point;
        pointLight.color = new Color(1.0f, 0.95f, 0.82f);
        pointLight.range = isKeyRoom ? 8.0f : 6.5f;
        pointLight.intensity = isKeyRoom ? 1.9f : 1.25f;
        // Ombres douces activées sur les salles principales pour le relief sans saturer le GPU mobile
        pointLight.shadows = isKeyRoom ? LightShadows.Soft : LightShadows.None;

        if (isFlickering)
        {
            LabyrinthInteractable flicker = fixture.AddComponent<LabyrinthInteractable>();
            flicker.role = InteractableRole.FlickeringLight;
            flicker.zoneIdentifier = zoneId;
            flicker.associatedLight = pointLight;
        }
    }

    // ========================================================================
    // GÉNÉRATION DE MAILLAGES À UV MONDE (ZÉRO ÉTIREMENT DE TEXTURE)
    // ========================================================================
    private static GameObject CreateWorldUVBox(
        string name, Vector3 position, Vector3 scale,
        Transform parent, Material mat, bool isStatic)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent);
        go.transform.position = position;
        go.transform.localScale = scale;

        // Assignation d'un maillage partagé dont les UV sont calibrés aux dimensions réelles en mètres
        MeshFilter mf = go.GetComponent<MeshFilter>();
        if (mf != null)
        {
            mf.sharedMesh = GetOrCreateWorldScaledCubeMesh(scale);
        }

        if (mat != null)
        {
            Renderer rend = go.GetComponent<Renderer>();
            rend.sharedMaterial = mat;
        }

        // Le BoxCollider natif s'adapte exactement au localScale (1x1x1 base)
        BoxCollider col = go.GetComponent<BoxCollider>();
        if (col != null)
        {
            col.center = Vector3.zero;
            col.size = Vector3.one;
        }

        if (isStatic)
        {
            GameObjectUtility.SetStaticEditorFlags(go,
                StaticEditorFlags.BatchingStatic |
                StaticEditorFlags.OccluderStatic |
                StaticEditorFlags.OccludeeStatic);
        }

        return go;
    }

    private static Mesh GetOrCreateWorldScaledCubeMesh(Vector3 scale)
    {
        string key = $"CubeUV_{scale.x:F2}_{scale.y:F2}_{scale.z:F2}";
        if (_meshCache.TryGetValue(key, out Mesh cachedMesh) && cachedMesh != null)
            return cachedMesh;

        string assetPath = $"Assets/_project/Meshes/{key}.asset";
        Mesh diskMesh = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
        if (diskMesh != null)
        {
            _meshCache[key] = diskMesh;
            return diskMesh;
        }

        // Clonage de la primitive Cube d'Unity et recalcul des UV par face selon les mètres réels
        GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Mesh baseMesh = Object.Instantiate(temp.GetComponent<MeshFilter>().sharedMesh);
        Object.DestroyImmediate(temp);

        Vector3[] verts = baseMesh.vertices;
        Vector3[] norms = baseMesh.normals;
        Vector2[] uvs = new Vector2[verts.Length];

        const float tileDensity = 0.5f; // 1 répétition de texture tous les 2 mètres

        for (int i = 0; i < verts.Length; i++)
        {
            Vector3 n = norms[i];
            Vector3 v = verts[i] + new Vector3(0.5f, 0.5f, 0.5f); // Normalisé dans [0, 1]

            if (Mathf.Abs(n.x) > 0.5f)
            {
                // Faces Gauche / Droite : étendue selon Z (largeur) et Y (hauteur)
                uvs[i] = new Vector2(v.z * scale.z * tileDensity, v.y * scale.y * tileDensity);
            }
            else if (Mathf.Abs(n.y) > 0.5f)
            {
                // Faces Haut / Bas (Sol & Plafond) : étendue selon X et Z
                uvs[i] = new Vector2(v.x * scale.x * tileDensity, v.z * scale.z * tileDensity);
            }
            else
            {
                // Faces Avant / Arrière : étendue selon X (largeur) et Y (hauteur)
                uvs[i] = new Vector2(v.x * scale.x * tileDensity, v.y * scale.y * tileDensity);
            }
        }

        baseMesh.uv = uvs;
        baseMesh.name = key;
        AssetDatabase.CreateAsset(baseMesh, assetPath);
        _meshCache[key] = baseMesh;
        return baseMesh;
    }

    // ========================================================================
    // GÉNÉRATION DE TEXTURES PROCÉDURALES & MATÉRIAUX URP
    // ========================================================================
    private static Material CreateTexturedMaterial(string name, Texture2D tex, Color tint, float smoothness)
    {
        string path = $"Assets/_project/Materials/{name}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }

        mat.shader = shader;
        mat.SetColor("_BaseColor", tint);
        mat.SetColor("_Color", tint);
        mat.SetFloat("_Smoothness", smoothness);
        if (tex != null)
        {
            mat.SetTexture("_BaseMap", tex);
            mat.SetTexture("_MainTex", tex);
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material CreateEmissiveMaterial(string name, Color emissionColor, float intensity)
    {
        string path = $"Assets/_project/Materials/{name}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }

        mat.shader = shader;
        mat.SetColor("_BaseColor", emissionColor);
        mat.SetColor("_Color", emissionColor);
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", emissionColor * intensity);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Texture2D GenerateWallpaperTexture()
    {
        string path = "Assets/_project/Materials/Textures/Tex_BR_Wallpaper.png";
        Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing != null) return existing;

        int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                // Motif de bandes verticales + plinthe en bas + grain subtil
                bool stripe = (x % 16) < 3;
                bool baseboard = y < 8;
                float val = baseboard ? 0.65f : (stripe ? 0.90f : 0.98f);
                tex.SetPixel(x, y, new Color(val, val, val, 1f));
            }
        }
        return SaveAndLoadTexture(tex, path);
    }

    private static Texture2D GenerateCarpetTexture()
    {
        string path = "Assets/_project/Materials/Textures/Tex_BR_Carpet.png";
        Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing != null) return existing;

        int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float weave = ((x + y) % 4 == 0) ? 0.85f : 0.96f;
                float border = (x < 2 || y < 2) ? 0.78f : 1.0f;
                float c = weave * border;
                tex.SetPixel(x, y, new Color(c, c, c, 1f));
            }
        }
        return SaveAndLoadTexture(tex, path);
    }

    private static Texture2D GenerateCeilingTexture()
    {
        string path = "Assets/_project/Materials/Textures/Tex_BR_Ceiling.png";
        Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing != null) return existing;

        int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool gridFrame = (x % 64 < 3) || (y % 64 < 3);
                float c = gridFrame ? 0.65f : 0.95f;
                tex.SetPixel(x, y, new Color(c, c, c, 1f));
            }
        }
        return SaveAndLoadTexture(tex, path);
    }

    private static Texture2D GenerateHazardTexture(Color c1, Color c2)
    {
        string path = $"Assets/_project/Materials/Textures/Tex_Panel_{ColorUtility.ToHtmlStringRGB(c1)}.png";
        Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing != null) return existing;

        int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool frame = x < 6 || x > size - 7 || y < 6 || y > size - 7;
                tex.SetPixel(x, y, frame ? c2 : c1);
            }
        }
        return SaveAndLoadTexture(tex, path);
    }

    private static Texture2D SaveAndLoadTexture(Texture2D tex, string path)
    {
        byte[] bytes = tex.EncodeToPNG();
        File.WriteAllBytes(path, bytes);
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Bilinear;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ========================================================================
    // UTILITAIRES DE STRUCTURE, ZONAGE & ÉCLAIRAGE AMBIANT
    // ========================================================================
    private static void ConfigureSceneLighting()
    {
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.38f, 0.36f, 0.28f);
        RenderSettings.ambientEquatorColor = new Color(0.28f, 0.26f, 0.20f);
        RenderSettings.ambientGroundColor = new Color(0.15f, 0.14f, 0.12f);

        if (Camera.main != null)
        {
            Camera.main.clearFlags = CameraClearFlags.SolidColor;
            Camera.main.backgroundColor = new Color(0.05f, 0.05f, 0.04f);
        }
    }

    private static bool IsWalkable(int r, int c)
    {
        if (r < 0 || r >= Map.Length || c < 0 || c >= Map[0].Length) return false;
        return Map[r][c] != '#';
    }

    private static Vector3 CellToWorld(int r, int c, float xOrigin, float zOrigin)
    {
        return new Vector3(c * TILE_SIZE + xOrigin, 0f, -r * TILE_SIZE + zOrigin);
    }

    private static string GetZoneNameForRow(int r, int c)
    {
        if (r <= 4) return "Zone1_Start";
        if (r <= 8) return "Corridors_Intermediaires";
        if (r <= 15) return (c < 6) ? "Zone2_West_Lever" : "Zone3_East_Plate";
        if (r <= 19) return "Crossroad_T";
        if (r <= 23) return "Zone4_Objective_Cylinder";
        return "Zone5_Exit_Goal";
    }

    private static Transform CreateGroup(string name, Transform parent)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent);
        go.transform.localPosition = Vector3.zero;
        return go.transform;
    }

    private static Transform GetOrCreateSubGroup(Dictionary<string, Transform> dict, Transform parent, string name)
    {
        if (!dict.TryGetValue(name, out Transform group) || group == null)
        {
            group = CreateGroup(name, parent);
            dict[name] = group;
        }
        return group;
    }

    private static void EnsureFoldersExist()
    {
        if (!AssetDatabase.IsValidFolder("Assets/_project"))
            AssetDatabase.CreateFolder("Assets", "_project");
        if (!AssetDatabase.IsValidFolder("Assets/_project/Materials"))
            AssetDatabase.CreateFolder("Assets/_project", "Materials");
        if (!AssetDatabase.IsValidFolder("Assets/_project/Materials/Textures"))
            AssetDatabase.CreateFolder("Assets/_project/Materials", "Textures");
        if (!AssetDatabase.IsValidFolder("Assets/_project/Meshes"))
            AssetDatabase.CreateFolder("Assets/_project", "Meshes");
        if (!AssetDatabase.IsValidFolder("Assets/_project/Scripts"))
            AssetDatabase.CreateFolder("Assets/_project", "Scripts");
    }
}
#endif