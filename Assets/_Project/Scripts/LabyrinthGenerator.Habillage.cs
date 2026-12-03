#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using DPose = LabyrinthDressing.Pose;
using Who = LabyrinthDressing.Who;

// ============================================================================
// LABYRINTHE D'ÉCHO - Habillage par assets (Poly Haven + Mixamo)
//
// Complète LabyrinthGenerator : matériaux de surface par salle, meubles, néons, caméras,
// corps Mixamo figés, deux monstres « vivants » (clips legacy, sans collider ni IA).
// Règle commune : si un asset manque, LabyrinthDressing renvoie null et on garde la version
// procédurale (un avertissement dans la Console, jamais d'exception).
//
// Colliders : BoxCollider sur les meubles uniquement. Petits objets, corps et monstres : aucun.
// Lumières ajoutées : bakées (mode « éclairage baké »), absentes en aperçu temps réel.
// ============================================================================
public static partial class LabyrinthGenerator
{
    private const int DRESSING_SEED = 4900;

    // Directions (le Nord est +Z : la rangée 0 est en haut de la carte)
    private static readonly Vector3 NORTH = Vector3.forward, SOUTH = Vector3.back, EAST = Vector3.right, WEST = Vector3.left;

    private static Kit _kitCorridor, _kitCorridorDim;
    private static Material _matNeonOff;
    private static readonly Dictionary<string, Material> _neonOn = new Dictionary<string, Material>();
    private static Vector3? _sofaSeat;
    private static float _sofaYaw;
    private static Vector3? _deskSeat;

    // ========================================================================
    // MATÉRIAUX
    // ========================================================================
    private static void ApplyAssetMaterials()
    {
        LabyrinthDressing.Reset(DRESSING_SEED);
        _neonOn.Clear();
        _sofaSeat = null;
        _deskSeat = null;

        Kit classic = _kits[Theme.Classic];
        Material ceiling = LabyrinthDressing.Surface("PH_Plafond", "ceiling_interior", new Color(0.92f, 0.90f, 0.84f), 1.2f);

        // Couloirs principaux : plâtre jaune pâle (Backrooms). Secondaires et culs-de-sac : béton plus sombre.
        // Le sol des couloirs reste la moquette procédurale.
        Material corridorWall = LabyrinthDressing.Surface("PH_Couloir_Mur", "grey_plaster_02", new Color(1.0f, 0.92f, 0.62f), 2.4f);
        Material dimWall = LabyrinthDressing.Surface("PH_Couloir_Secondaire_Mur", "concrete_wall_001", new Color(0.66f, 0.62f, 0.52f), 2.4f);
        _kitCorridor = new Kit { theme = Theme.Classic, outlets = true, trim = classic.trim, floor = classic.floor,
            wall = corridorWall ?? classic.wall, ceiling = ceiling ?? classic.ceiling };
        _kitCorridorDim = new Kit { theme = Theme.Classic, outlets = true, trim = classic.trim, floor = classic.floor,
            wall = dimWall ?? _kitCorridor.wall, ceiling = _kitCorridor.ceiling };

        // Salles
        SetKit(Theme.Classic, "grey_plaster_02", new Color(0.95f, 0.85f, 0.70f), "old_wood_floor", new Color(0.85f, 0.74f, 0.60f), ceiling, "Salle1");
        SetKit(Theme.PillarHall, "stone_wall_02", new Color(0.76f, 0.80f, 0.88f), "pebble_embedded_concrete_02", new Color(0.72f, 0.76f, 0.84f), ceiling, "Salle2");
        SetKit(Theme.OfficePartitions, "white_plaster_rough_01", new Color(0.90f, 0.95f, 0.90f), "tatami_mat_borderless", new Color(0.52f, 0.58f, 0.66f), ceiling, "Salle3");
        SetKit(Theme.ChairHall, "marble_tiles", new Color(0.82f, 0.79f, 0.72f), "anti_slip_concrete", new Color(0.78f, 0.78f, 0.76f), ceiling, "Salle4");
        SetKit(Theme.AmberDark, "patterned_clay_wall", new Color(0.78f, 0.60f, 0.44f), "forest_ground_06", new Color(0.70f, 0.60f, 0.50f), null, "Salle5");

        // Portes, grilles, métal des objets interactifs, chaînes et crochets
        _matDoor = LabyrinthDressing.Surface("PH_Porte_Bois", "rough_pine_door", new Color(0.85f, 0.78f, 0.70f), 2.4f) ?? _matDoor;
        _matGrille = LabyrinthDressing.Surface("PH_Metal_Rouille_Grille", "rusty_metal_04", new Color(0.80f, 0.76f, 0.72f), 1.2f) ?? _matGrille;
        _matProp = LabyrinthDressing.Surface("PH_Metal_Rouille_Boitier", "rusty_metal_03", new Color(0.62f, 0.60f, 0.58f), 1.2f) ?? _matProp;
        _matChain = LabyrinthDressing.Surface("PH_Metal_Rouille_Chaine", "rusty_metal_04", new Color(0.55f, 0.45f, 0.40f), 0.4f) ?? _matChain;

        // Néons (modèle mounted_fluorescent_lights) : éteints ou allumés, teinte par salle
        _matNeonOff = LabyrinthDressing.Variant("PH_Neon_Eteint", "mounted_fluorescent_lights", null, new Color(0.55f, 0.55f, 0.55f), false, Color.black);
    }

    private static void SetKit(Theme theme, string wallAsset, Color wallTint, string floorAsset, Color floorTint, Material ceiling, string id)
    {
        Kit k = _kits[theme];
        k.wall = LabyrinthDressing.Surface($"PH_{id}_Mur", wallAsset, wallTint, 2.4f) ?? k.wall;
        k.floor = LabyrinthDressing.Surface($"PH_{id}_Sol", floorAsset, floorTint, 2.4f) ?? k.floor;
        if (ceiling != null) k.ceiling = ceiling;
    }

    // Kit des cases hors salle : couloir principal, ou couloir secondaire / cul-de-sac (plus sombre)
    private static Kit CorridorKit(int r, int c)
    {
        if (_kitCorridor == null) return _kits[Theme.Classic];
        bool deadEnd = IsWalkable(r, c) && DEAD_END_CHARS.IndexOf(Map[r][c]) >= 0;
        return !deadEnd && _mainPath.Contains(new Vector2Int(r, c)) ? _kitCorridor : _kitCorridorDim;
    }

    // ========================================================================
    // AMBIANCE : couleur des lumières par salle
    // ========================================================================
    private static Color RoomLightColor(int r, int c)
    {
        Room room = RoomAt(r, c);
        if (room == null) return LIGHT_COLOR;
        switch (room.theme)
        {
            case Theme.Classic: return new Color(1.00f, 0.76f, 0.46f);          // ambre chaud
            case Theme.PillarHall: return new Color(0.66f, 0.78f, 1.00f);       // bleu-gris froid
            case Theme.OfficePartitions: return new Color(0.86f, 1.00f, 0.88f); // blanc-vert pâle
            case Theme.ChairHall: return new Color(1.00f, 0.97f, 0.94f);        // blanc cru
            default: return new Color(1.00f, 0.55f, 0.26f);                    // ambre-orangé sombre
        }
    }

    // Aucun reflet du ciel par défaut : le niveau est entièrement fermé. Sans ce réglage, le sang et les sols
    // vus en angle rasant reflètent un ciel bleu après le bake (vérifié sur rendu).
    private static void ApplyAmbiance()
    {
        RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture = null;
        RenderSettings.reflectionIntensity = 0f;
    }

    private static float RoomLightFactor(int r, int c)
    {
        Room room = RoomAt(r, c);
        return room != null && room.theme == Theme.AmberDark ? 0.75f : 1f;
    }

    // ========================================================================
    // NÉONS DE PLAFOND
    // ========================================================================
    private static void CeilingPanel(int r, int c, Vector3 panelPos, Transform group, bool dead)
    {
        GameObject neon = PlaceCeilingFixture(r, c, panelPos, group, dead);
        if (neon == null)
            CreateBox($"Panel_{r}_{c}", panelPos, new Vector3(1.2f, 0.02f, 0.6f), group, dead ? _matPanelOff : _matPanelOn, Kind.Detail, false);
    }

    private static GameObject PlaceCeilingFixture(int r, int c, Vector3 panelPos, Transform group, bool dead)
    {
        const string asset = "mounted_fluorescent_lights";
        const string part = "_a";
        Vector3 dims = LabyrinthDressing.ModelSize(asset, part);
        if (dims == Vector3.zero) return null;

        Material mat = dead ? _matNeonOff : NeonMaterial(r, c);
        if (mat == null) return null;
        bool alongZ = dims.z > dims.x;                // la longueur du néon suit l'axe X, comme l'ancienne dalle
        float length = Mathf.Max(dims.x, dims.z);
        float size = length > 1.6f || length < 0.8f ? 1.2f / length : 1f;
        float height = dims.y * size;
        Vector3 pos = new Vector3(panelPos.x, WALL_H - height, panelPos.z);
        GameObject g = LabyrinthDressing.Place(asset, $"Panel_{r}_{c}", group, pos, alongZ ? 90f : 0f, size, false, part, int.MaxValue, mat, true, 500);
        if (g != null)
            foreach (Renderer rd in g.GetComponentsInChildren<Renderer>())
                rd.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // plaqué au plafond : ombre inutile
        return g;
    }

    private static Material NeonMaterial(int r, int c)
    {
        Room room = RoomAt(r, c);
        string key = room != null ? room.name : "Couloirs";
        if (_neonOn.TryGetValue(key, out Material m)) return m;
        Color col = RoomLightColor(r, c);
        m = LabyrinthDressing.Variant($"PH_Neon_{key}", "mounted_fluorescent_lights", null, Color.white, true, col * 2.2f);
        _neonOn[key] = m;
        return m;
    }

    // ========================================================================
    // OUTILS DE POSE
    // ========================================================================
    // Pose un meuble contre le mur 'wall' (direction vers le mur) de la case (r, c).
    // along : décalage le long du mur (vers la droite quand on regarde le mur). Le meuble regarde la salle.
    private static GameObject AgainstWall(string asset, string name, int r, int c, Vector3 wall, float along, Transform parent,
        bool collider, float size = 1f, string part = null, Material mat = null, float extraYaw = 0f, int maxUses = int.MaxValue)
    {
        Vector3 dims = LabyrinthDressing.ModelSize(asset, part) * size;
        if (dims == Vector3.zero) return null;
        Vector3 side = Vector3.Cross(Vector3.up, wall);
        Vector3 pos = CellCenter(r, c) + wall * (TILE * 0.5f - WALL_T * 0.5f - 0.03f - dims.z * 0.5f) + side * along;
        float yaw = Quaternion.LookRotation(-wall).eulerAngles.y + extraYaw;
        return LabyrinthDressing.Place(asset, name, parent, pos, yaw, size, collider, part, maxUses, mat);
    }

    // Échelle qui donne au modèle la hauteur (ou la plus grande dimension au sol) voulue
    private static float FitHeight(string asset, float height, string part = null)
    {
        Vector3 d = LabyrinthDressing.ModelSize(asset, part);
        return d.y > 0.001f ? height / d.y : 1f;
    }

    private static float FitWidth(string asset, float width, string part = null)
    {
        Vector3 d = LabyrinthDressing.ModelSize(asset, part);
        float w = Mathf.Max(d.x, d.z);
        return w > 0.001f ? width / w : 1f;
    }

    private static float Top(GameObject g)
    {
        return g == null ? 0f : g.transform.position.y + LabyrinthDressing.LocalBounds(g.transform).max.y; // LocalBounds inclut l'échelle
    }

    // Objet animé : ni statique (le static batching le figerait), ni ombre portée
    private static void MakeDynamic(GameObject g)
    {
        foreach (Transform t in g.GetComponentsInChildren<Transform>(true))
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
        foreach (Renderer rd in g.GetComponentsInChildren<Renderer>(true))
            rd.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private static void BakedLight(string name, Vector3 pos, Transform parent, Color color, float intensity, float range)
    {
        if (!_baked) return; // en aperçu temps réel : pas de lumière de plus (budget de 4 lumières visibles)
        Light l = NewLight(name, pos, parent, color, intensity, range, true);
        l.shadows = LightShadows.None;
    }

    // ========================================================================
    // CORPS MIXAMO (remplacent les corps procéduraux quand les personnages sont importés)
    // ========================================================================
    private static bool MixamoLying(string name, Vector3 floorPos, Vector3 headDir, bool faceDown, Transform parent)
    {
        return LabyrinthDressing.Corpse(name, Who.Civil, faceDown ? DPose.LyingFront : DPose.LyingBack, parent, floorPos,
            Quaternion.LookRotation(headDir)) != null;
    }

    private static bool MixamoSitting(string name, Vector3 floorAtWall, float yaw, Transform parent)
    {
        Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        return LabyrinthDressing.Corpse(name, Who.Civil, DPose.SitWall, parent, floorAtWall + fwd * 0.03f, Quaternion.Euler(0f, yaw, 0f)) != null;
    }

    // Pendu sous le balancier (animé par le clip du balancier : le corps n'est pas statique)
    private static bool MixamoHanging(string name, Transform swing, float drop, Who who, DPose pose, float scaleMul = 1f, string character = null, int tint = -1)
    {
        GameObject g = LabyrinthDressing.Corpse(name, who, pose, swing, swing.position + Vector3.down * drop, swing.rotation, tint, character, scaleMul);
        if (g == null) return false;
        MakeDynamic(g);
        return true;
    }

    private static bool MixamoCrawler(string name, Vector3 floorPos, float yaw, float scale, Transform parent)
    {
        return LabyrinthDressing.Corpse(name, Who.Monster, DPose.Crawl, parent, floorPos, Quaternion.Euler(0f, yaw, 0f), -1, null, scale) != null;
    }

    private static bool MixamoSlumped(string name, Vector3 floorAtWall, float yaw, Transform parent)
    {
        Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        string character = name == "Monstre_Adosse_0" ? "Parasite" : null; // Salle 5 : un Parasite affaissé
        return LabyrinthDressing.Corpse(name, Who.Monster, DPose.SitWall, parent, floorAtWall + fwd * 0.03f, Quaternion.Euler(0f, yaw, 0f), -1, character) != null;
    }

    // Salle 1 : le premier corps « adossé » est assis sur le canapé. Salle 3 : le quatrième est affalé sur un bureau.
    private static bool SpecialSitting(int i, Transform parent)
    {
        if (i == 0 && _sofaSeat.HasValue)
            return LabyrinthDressing.Corpse("Cadavre_Canape", Who.Civil, DPose.SitChair, parent, _sofaSeat.Value, Quaternion.Euler(0f, _sofaYaw, 0f)) != null;
        if (i == 3 && _deskSeat.HasValue)
            return LabyrinthDressing.Corpse("Cadavre_Bureau", Who.Civil, DPose.SitDesk, parent, _deskSeat.Value, Quaternion.identity) != null;
        return false;
    }

    // Salle 4 : deux civils accrochés aux crochets 0 et 2
    private static void HookCorpse(Transform swing, int variant)
    {
        if (variant != 0 && variant != 2) return;
        MixamoHanging($"Crochet_Corps_{variant}", swing, 1.15f, Who.Civil, DPose.Hanging, 0.9f);
    }

    // ========================================================================
    // MONSTRES « VIVANTS » (2 au maximum) : clips legacy sur un parent, aucun collider, aucune IA
    // ========================================================================
    // Salle 2 : un Parasite qui rampe lentement en cercle entre les piliers
    private static bool LivingCrawler(string name, Vector3 floorPos, Transform parent)
    {
        GameObject anchor = new GameObject(name);
        anchor.transform.SetParent(parent);
        anchor.transform.position = floorPos;
        GameObject mover = new GameObject("Deplacement");
        mover.transform.SetParent(anchor.transform, false);
        GameObject body = LabyrinthDressing.Corpse(name + "_Corps", Who.Parasite, DPose.Crawl, mover.transform, floorPos, Quaternion.identity, 0, "Parasite");
        if (body == null) { Object.DestroyImmediate(anchor); return false; }
        MakeDynamic(anchor);
        Animate(mover, GetCrawlCircleClip(0.9f, 22f));
        return true;
    }

    // Salle 5 : le Warrok gardien au fond de la fosse, qui tourne lentement la tête et le buste
    private static void LivingGuardian(Transform parent)
    {
        Vector2Int bridge = FindCell('=');
        if (bridge.x < 0) return;
        Vector3 p = CellCenter(bridge.x + 1, bridge.y - 2) + Vector3.down * PIT_DEPTH;
        GameObject anchor = new GameObject("Fosse_Gardien");
        anchor.transform.SetParent(parent);
        anchor.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, 90f, 0f)); // regarde la passerelle
        GameObject mover = new GameObject("Respiration");
        mover.transform.SetParent(anchor.transform, false);
        GameObject body = LabyrinthDressing.Corpse("Fosse_Gardien_Corps", Who.Warrok, DPose.Guardian, mover.transform, p, anchor.transform.rotation, 0, "Warrok");
        if (body == null) { Object.DestroyImmediate(anchor); return; }
        MakeDynamic(anchor);
        Animate(mover, GetSwingClip(Vector3.up, 9f, 6.5f, 0f));
    }

    private static AnimationClip GetCrawlCircleClip(float radius, float period)
    {
        string key = $"Rampe_Cercle_{K(radius)}_{K(period)}";
        if (_clips.TryGetValue(key, out AnimationClip cached) && cached != null) return cached;
        string path = $"{GEN_DIR}/Animations/{key}.anim";
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null)
        {
            clip = new AnimationClip { name = key, legacy = true, wrapMode = WrapMode.Loop };
            const int keys = 32;
            AnimationCurve px = new AnimationCurve(), pz = new AnimationCurve();
            AnimationCurve qx = new AnimationCurve(), qy = new AnimationCurve(), qz = new AnimationCurve(), qw = new AnimationCurve();
            for (int i = 0; i <= keys; i++)
            {
                float u = i / (float)keys, t = u * period, a = u * Mathf.PI * 2f;
                px.AddKey(t, radius * Mathf.Cos(a));
                pz.AddKey(t, radius * Mathf.Sin(a));
                // La tête (+Z local) suit la tangente du cercle
                Quaternion q = AxisAngle(Vector3.up, -a * Mathf.Rad2Deg);
                qx.AddKey(t, q.x); qy.AddKey(t, q.y); qz.AddKey(t, q.z); qw.AddKey(t, q.w);
            }
            foreach (AnimationCurve cv in new[] { px, pz, qx, qy, qz, qw })
                for (int i = 0; i <= keys; i++) cv.SmoothTangents(i, 0f);
            clip.SetCurve("", typeof(Transform), "localPosition.x", px);
            clip.SetCurve("", typeof(Transform), "localPosition.z", pz);
            clip.SetCurve("", typeof(Transform), "localRotation.x", qx);
            clip.SetCurve("", typeof(Transform), "localRotation.y", qy);
            clip.SetCurve("", typeof(Transform), "localRotation.z", qz);
            clip.SetCurve("", typeof(Transform), "localRotation.w", qw);
            clip.EnsureQuaternionContinuity();
            AssetDatabase.CreateAsset(clip, path);
        }
        _clips[key] = clip;
        return clip;
    }

    // ========================================================================
    // OBJETS INTERACTIFS : socle du levier (power_box_01), lanterne (Lantern_01)
    // ========================================================================
    private static void DressLeverBase(GameObject desk, GameObject led, Vector3 pos, Transform root)
    {
        float size = FitHeight("power_box_01", 0.9f);
        GameObject box = LabyrinthDressing.Place("power_box_01", "Pupitre_Boitier", root, pos, 0f, size);
        if (box == null) return;
        Vector3 s = LabyrinthDressing.LocalBounds(box.transform).size;
        desk.GetComponent<MeshRenderer>().enabled = false;            // la boîte procédurale ne sert plus que de collider
        BoxCollider bc = desk.GetComponent<BoxCollider>();
        if (bc != null) bc.size = new Vector3(Mathf.Max(0.3f, s.x), 0.9f, Mathf.Max(0.2f, s.z));
        led.transform.position = new Vector3(led.transform.position.x, led.transform.position.y, pos.z + s.z * 0.5f + 0.03f);
    }

    private static void DressLantern(GameObject lantern)
    {
        const float height = 0.34f;
        float size = FitHeight("Lantern_01", height);
        Vector3 bottom = lantern.transform.position + Vector3.down * 0.16f;
        GameObject model = LabyrinthDressing.Place("Lantern_01", "Lanterne_Modele", lantern.transform, bottom, 0f, size);
        if (model == null) return;
        MakeDynamic(model); // portée par le joueur
        lantern.GetComponent<MeshRenderer>().enabled = false; // le collider de la boîte reste (prise en main, autel)
    }

    // ========================================================================
    // SALLES
    // ========================================================================
    private static void DressRooms(Transform decor, Transform walls, Transform floors, Transform lights)
    {
        DressRoom1(Sub(decor, "Zone1_ChambreInitiale"), walls, floors);
        DressRoom2(Sub(decor, "Zone2_SalleAPiliers"));
        DressRoom3(Sub(decor, "Zone3_Bureaux"));
        DressRoom4(Sub(decor, "Zone4_SalleDesCrochets"), Sub(lights, "Zone4_SalleDesCrochets"));
        DressRoom5(Sub(decor, "Zone5_Fosse"), Sub(lights, "Zone5_Fosse"));
    }

    // Salle 1 - ambre chaud : canapé (tissu), commode, lecteur de cassettes, carrelage d'entrée, mur d'accent en pierre
    private static void DressRoom1(Transform g, Transform walls, Transform floors)
    {
        Material fabric = LabyrinthDressing.Variant("PH_Canape_Tissu", "sofa_02", null, new Color(0.80f, 0.62f, 0.48f), false, Color.black, "fabric_pattern_05", 3f);
        GameObject sofa = AgainstWall("sofa_02", "Canape", 1, 14, NORTH, 1.2f, g, true, 1f, null, fabric);
        if (sofa != null)
        {
            _sofaYaw = 180f;
            _sofaSeat = sofa.transform.position + SOUTH * 0.08f;
        }

        GameObject cabinet = AgainstWall("painted_wooden_cabinet", "Commode", 4, 18, EAST, 0f, g, true);
        if (cabinet != null)
        {
            float s = FitWidth("portable_cassette_player", 0.34f);
            LabyrinthDressing.Place("portable_cassette_player", "Lecteur_Cassettes", g, new Vector3(cabinet.transform.position.x, Top(cabinet), cabinet.transform.position.z) + NORTH * 0.15f, 250f, s);
        }

        Material accent = LabyrinthDressing.Surface("PH_Salle1_Mur_Accent", "rock_wall_06", new Color(0.88f, 0.80f, 0.70f), 2.4f);
        if (accent != null)
            foreach (Transform t in Sub(walls, "Zone1_ChambreInitiale"))
                if (t.name.StartsWith("Wall_H_1_")) t.GetComponent<MeshRenderer>().sharedMaterial = accent;

        Material tiles = LabyrinthDressing.Surface("PH_Salle1_Carrelage", "floor_tiles_06", new Color(0.92f, 0.86f, 0.76f), 1.2f);
        if (tiles != null)
            foreach (Transform t in Sub(floors, "Zone1_ChambreInitiale"))
                if (t.name == "Floor_4_15" || t.name == "Floor_4_16" || t.name == "Floor_4_17") t.GetComponent<MeshRenderer>().sharedMaterial = tiles;
    }

    // Salle 2 - bleu froid : armoire électrique, caisses militaires, jerricans, bases de piliers rouillées
    private static void DressRoom2(Transform g)
    {
        AgainstWall("utility_box_01", "Armoire_Electrique", 17, 3, SOUTH, 0.2f, g, true);
        AgainstWall("old_military_crate", "Caisse_Militaire_1", 17, 4, SOUTH, 0f, g, true, 1f, "_a");
        AgainstWall("old_military_crate", "Caisse_Militaire_2", 17, 5, SOUTH, 0.1f, g, true, 1f, "_a", null, 12f);
        AgainstWall("plastic_jerrycan", "Jerrican_1", 17, 8, SOUTH, -0.55f, g, false);
        AgainstWall("plastic_jerrycan", "Jerrican_2", 17, 8, SOUTH, 0.0f, g, false, 1f, null, null, 18f);
        AgainstWall("plastic_jerrycan", "Jerrican_3", 17, 8, SOUTH, 0.55f, g, false, 1f, null, null, -25f);

        Material rust = _matProp;
        foreach (Transform t in g)
            if (t.name.StartsWith("Pilier_") && t.name.EndsWith("_Plinthe"))
            {
                t.GetComponent<MeshRenderer>().sharedMaterial = rust;
                t.localScale = new Vector3(1.05f, 4f, 1.05f);   // socle de 40 cm en métal rouillé
                t.position = new Vector3(t.position.x, BASEBOARD_H * 2f, t.position.z);
            }
    }

    // Salle 3 - blanc-vert pâle : bureaux (tables), tabourets, portables, lampe, console, bibliothèque
    private static void DressRoom3(Transform g)
    {
        float stool = FitHeight("metal_stool_03", 0.5f);
        // Bureau A : le corps affalé dessus (assis sur un tabouret)
        GameObject deskA = AgainstWall("industrial_coffee_table", "Bureau_A", 19, 20, NORTH, 0f, g, true, 1f, null, null, 0f, 2);
        if (deskA != null)
        {
            Vector3 seat = deskA.transform.position + SOUTH * 0.62f;
            LabyrinthDressing.Place("metal_stool_03", "Tabouret_A", g, seat, 15f, stool);
            _deskSeat = seat;
        }
        GameObject deskB = AgainstWall("industrial_coffee_table", "Bureau_B", 19, 22, NORTH, -0.2f, g, true, 1f, null, null, 0f, 2);
        PutOnDesk(deskB, "classic_laptop", "Portable_B", 0.34f, 175f, g);
        if (deskB != null) LabyrinthDressing.Place("metal_stool_03", "Tabouret_B", g, deskB.transform.position + SOUTH * 0.62f, -20f, stool);

        GameObject deskC = AgainstWall("WoodenTable_03", "Bureau_C", 19, 25, NORTH, 0.1f, g, true);
        PutOnDesk(deskC, "classic_laptop", "Portable_C", 0.34f, 190f, g, -0.2f);
        PutOnDesk(deskC, "industrial_pipe_lamp", "Lampe_Bureau_C", 0.3f, 200f, g, 0.45f);
        if (deskC != null) LabyrinthDressing.Place("metal_stool_03", "Tabouret_C", g, deskC.transform.position + SOUTH * 0.6f, 40f, stool);

        GameObject deskD = AgainstWall("WoodenTable_03", "Bureau_D", 24, 24, SOUTH, 0f, g, true);
        PutOnDesk(deskD, "classic_laptop", "Portable_D", 0.34f, -10f, g);
        if (deskD != null) LabyrinthDressing.Place("metal_stool_03", "Tabouret_D", g, deskD.transform.position + NORTH * 0.6f, -35f, stool);

        AgainstWall("wooden_bookshelf_worn", "Bibliotheque", 22, 26, EAST, 0f, g, true);
        AgainstWall("ClassicConsole_01", "Console", 23, 26, EAST, 0.1f, g, true);
    }

    private static void PutOnDesk(GameObject desk, string asset, string name, float width, float yaw, Transform g, float along = 0f)
    {
        if (desk == null) return;
        float s = FitWidth(asset, width);
        Vector3 p = new Vector3(desk.transform.position.x, Top(desk), desk.transform.position.z) + desk.transform.right * along;
        LabyrinthDressing.Place(asset, name, g, p, yaw, s);
    }

    // Salle 4 - blanc cru, touches rouges : poêle (lueur rouge), perceuse à colonne, établi, gravats
    private static void DressRoom4(Transform g, Transform lights)
    {
        GameObject stove = AgainstWall("barrel_stove", "Poele", 33, 22, NORTH, -0.65f, g, true);
        if (stove != null)
            BakedLight("Poele_Lueur", stove.transform.position + Vector3.up * 0.6f + SOUTH * 0.5f, lights, new Color(1f, 0.16f, 0.06f), 1.4f, 4f);
        AgainstWall("drill_press_01", "Perceuse_Colonne", 38, 24, SOUTH, 0.45f, g, true, 1f, null, null, 0f, 1);
        AgainstWall("WoodenTable_03", "Etabli", 38, 29, SOUTH, 0f, g, true);

        float rock = FitWidth("rock_07", 0.45f, "LOD2");
        Vector3[] rubble = { new Vector3(-0.9f, 0f, 0.8f), new Vector3(0.85f, 0f, -0.9f), new Vector3(-0.8f, 0f, -0.85f), new Vector3(0.9f, 0f, 0.7f) };
        Vector2Int[] cells = { new Vector2Int(36, 22), new Vector2Int(33, 28), new Vector2Int(38, 26), new Vector2Int(34, 24) };
        for (int i = 0; i < cells.Length; i++)
            LabyrinthDressing.Place("rock_07", $"Gravats_{i}", g, CellCenter(cells[i].x, cells[i].y) + rubble[i], i * 73f, rock * (0.8f + 0.15f * i), false, "LOD2");
    }

    // Chaises de la salle 4 : 3 chaises peintes et un rocking-chair (sans collision, comme les chaises procédurales)
    private static bool DressChair(Spot s, int i, Transform parent)
    {
        string asset = i == 3 ? "Rockingchair_01" : "painted_wooden_chair_02";
        float size = FitHeight(asset, i == 3 ? 1.05f : 0.95f);
        return LabyrinthDressing.Place(asset, $"Chaise_{s.r}_{s.c}", parent, CellCenter(s.r, s.c) + s.offset, s.yaw + (i == 1 ? 15f : 0f), size) != null;
    }

    // Salle 5 - ambre sombre : lanternes, caisse et étau, grillage autour de la fosse, parois rocheuses, gardien
    private static void DressRoom5(Transform g, Transform lights)
    {
        float lantern = FitHeight("Lantern_01", 0.36f);
        Vector3[] lanterns = { CellCenter(41, 24) + new Vector3(0f, 0f, 0.85f), CellCenter(45, 22) + new Vector3(-0.85f, 0f, -0.3f), CellCenter(47, 27) + new Vector3(0.6f, 0f, -0.85f) };
        for (int i = 0; i < lanterns.Length; i++)
            if (LabyrinthDressing.Place("Lantern_01", $"Lanterne_Deco_{i}", g, lanterns[i], i * 40f, lantern) != null)
                BakedLight($"Lanterne_Deco_{i}_Lueur", lanterns[i] + Vector3.up * 0.3f, lights, new Color(1f, 0.6f, 0.28f), 0.7f, 3.2f);

        GameObject crate = AgainstWall("wooden_military_crate", "Caisse_Bois", 41, 28, NORTH, 0.2f, g, true);
        if (crate != null)
            LabyrinthDressing.Place("bench_vice_01", "Etau", g, new Vector3(crate.transform.position.x, Top(crate), crate.transform.position.z), 160f, FitWidth("bench_vice_01", 0.3f));

        DressPit(g);
        LivingGuardian(g);
    }

    // Grillage le long des bords de la fosse (sauf la passerelle), parois rocheuses au fond, sondes de lumière
    private static void DressPit(Transform g)
    {
        Vector2Int bridge = FindCell('=');
        if (bridge.x < 0) return;
        Transform fence = Group("Fosse_Grillage", g);

        Vector3 dims = LabyrinthDressing.ModelSize("modular_chainlink_fence", "=modular_chainlink_fence");
        bool fenceOk = dims != Vector3.zero;
        float length = Mathf.Max(dims.x, dims.z);
        float size = fenceOk ? Mathf.Min(TILE / length, 1.1f / Mathf.Max(0.1f, dims.y)) : 1f;
        bool alongZ = dims.z > dims.x;

        for (int r = 0; r < Rows; r++)
            for (int c = 0; c < Cols; c++)
            {
                if (!IsPit(r, c) || Map[r][c] == '=') continue;
                for (int dr = -1; dr <= 1; dr += 2)
                {
                    int nr = r + dr;
                    if (!IsWalkable(nr, c) || IsPit(nr, c)) continue; // bord de fosse côté sol
                    Vector3 edge = CellCenter(r, c) + new Vector3(0f, 0f, -dr * TILE * 0.5f);
                    // Grillage visible (si le modèle existe) + collider fin : on ne tombe plus par accident
                    if (fenceOk)
                        LabyrinthDressing.Place("modular_chainlink_fence", $"Grillage_{r}_{c}", fence, edge, alongZ ? 90f : 0f, size, false, "=modular_chainlink_fence");
                    GameObject col = new GameObject($"Grillage_Collider_{r}_{c}");
                    col.transform.SetParent(fence);
                    col.transform.position = edge + Vector3.up * 0.55f;
                    col.AddComponent<BoxCollider>().size = new Vector3(TILE, 1.1f, 0.08f);
                }
            }

        // Parois rocheuses aux deux bouts de la fosse (sans collision : on ne peut pas les atteindre)
        float rock = FitHeight("rock_face_01", PIT_DEPTH * 0.8f);
        LabyrinthDressing.Place("rock_face_01", "Fosse_Roche_Ouest", g, CellCenter(bridge.x, bridge.y - 3) + new Vector3(-0.6f, -PIT_DEPTH, -TILE * 0.5f), 90f, rock, false, null, 2);
        LabyrinthDressing.Place("rock_face_01", "Fosse_Roche_Est", g, CellCenter(bridge.x, bridge.y + 3) + new Vector3(0.6f, -PIT_DEPTH, -TILE * 0.5f), -90f, rock, false, null, 2);

        // Sondes de lumière au fond de la fosse (corps et gardien correctement éclairés) + faible lueur bakée
        List<Vector3> pts = new List<Vector3>();
        for (int r = 0; r < Rows; r++)
            for (int c = 0; c < Cols; c++)
                if (IsPit(r, c))
                {
                    pts.Add(CellCenter(r, c) + Vector3.down * (PIT_DEPTH - 0.6f));
                    pts.Add(CellCenter(r, c) + Vector3.down * (PIT_DEPTH - 2.2f));
                }
        GameObject probes = new GameObject("LightProbes_Fosse");
        probes.transform.SetParent(_lightsRoot);
        probes.AddComponent<LightProbeGroup>().probePositions = pts.ToArray();
        BakedLight("Fosse_Lueur", CellCenter(bridge.x + 1, bridge.y - 2) + Vector3.down * (PIT_DEPTH - 1.5f), Sub(_lightsRoot, "Zone5_Fosse"), new Color(1f, 0.45f, 0.18f), 0.8f, 5f);
    }

    // ========================================================================
    // COULOIRS : caméras de surveillance (chemin principal), objets des culs-de-sac
    // ========================================================================
    private static void DressCorridors(Transform decor)
    {
        List<Vector2Int> path = ShortestPath(FindCell('I'), FindCell('E'));
        Transform g = Sub(decor, "Couloirs");
        int placed = 0;
        float[] marks = { 0.18f, 0.42f, 0.62f, 0.84f };
        foreach (float m in marks)
        {
            for (int k = Mathf.RoundToInt(m * (path.Count - 1)); k < path.Count && placed < 4; k++)
            {
                Vector2Int cell = path[k];
                if (RoomAt(cell.x, cell.y) != null || GATE_CHARS.IndexOf(Map[cell.x][cell.y]) >= 0) continue;
                Vector3 wall = SideWall(cell.x, cell.y);
                if (wall == Vector3.zero) continue;
                float yaw = Quaternion.LookRotation(-wall).eulerAngles.y + 35f;
                Vector3 pos = CellCenter(cell.x, cell.y) + wall * (TILE * 0.5f - WALL_T * 0.5f - 0.2f) + Vector3.up * 2.55f;
                if (LabyrinthDressing.Place("security_camera_02", $"Camera_Surveillance_{cell.x}_{cell.y}", g, pos, yaw, 1.3f) != null) placed++;
                break;
            }
        }
    }

    private static Vector3 SideWall(int r, int c)
    {
        if (!IsWalkable(r - 1, c)) return NORTH;
        if (!IsWalkable(r + 1, c)) return SOUTH;
        if (!IsWalkable(r, c + 1)) return EAST;
        if (!IsWalkable(r, c - 1)) return WEST;
        return Vector3.zero;
    }

    // Objets abandonnés dans les culs-de-sac : béquilles, tabouret, canette rouillée (petits : aucune collision)
    private static void DressDeadEnd(Vector3 cc, Vector3 back, Vector3 side, Transform g, int i, string id)
    {
        switch (i % 3)
        {
            case 0:
                LabyrinthDressing.Place("vintage_crutches_01", $"X_Bequilles_{id}", g, cc + side * 0.85f + back * 0.4f, Quaternion.LookRotation(back).eulerAngles.y + 80f, 1f, false, null, int.MaxValue, null, true, 2500);
                break;
            case 1:
                LabyrinthDressing.Place("wooden_stool_02", $"X_Tabouret_{id}", g, cc - side * 0.75f - back * 0.3f, i * 31f, FitHeight("wooden_stool_02", 0.45f));
                break;
            default:
                break;
        }
        LabyrinthDressing.Place("can_rusted", $"X_Canette_{id}", g, cc + side * (i % 2 == 0 ? -0.6f : 0.6f) - back * 0.55f, i * 57f, FitWidth("can_rusted", 0.12f));
    }
}
#endif
