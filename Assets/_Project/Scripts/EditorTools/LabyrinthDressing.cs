#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// ============================================================================
// LABYRINTHE D'ÉCHO - Habillage par assets (Poly Haven + Mixamo), appelé par LabyrinthGenerator
//
// Principe : chaque fonction renvoie null quand l'asset attendu est introuvable. Le générateur
// garde alors sa version procédurale. Un seul avertissement par asset manquant, jamais d'exception.
//
//  - Surface(...)  : matériau URP/Simple Lit teinté pour un mur ou un sol (textures Poly Haven).
//  - Place(...)    : pose un modèle (statique, sans collider sauf demande, éclairé par light probes).
//  - Corpse(...)   : corps Mixamo figé dans une pose, puis réduit en un simple MeshRenderer.
//
// Les maillages trop lourds (plus de 20 000 triangles) sont allégés une fois pour toutes avec le
// générateur de LOD intégré à Unity 6 (MeshLodUtility) et enregistrés dans Generated/Meshes/Allegés.
// Les corps figés sont enregistrés dans Generated/Corpses (supprimer ce dossier pour les recalculer).
// ============================================================================
public static class LabyrinthDressing
{
    private const string GEN_DIR = "Assets/_Project/Generated";
    private const string LIGHT_DIR = GEN_DIR + "/Meshes/Alleges";
    private const string CORPSE_DIR = GEN_DIR + "/Corpses";
    private const string MAT_DIR = GEN_DIR + "/Materials/Assets";
    private const int HEAVY_TRIS = 20000;
    private const int POSE_VERSION = 4; // à incrémenter si les poses changent : les corps sont recalculés

    private static readonly Dictionary<string, GameObject> _models = new Dictionary<string, GameObject>();
    private static readonly Dictionary<string, Material> _mats = new Dictionary<string, Material>();
    private static readonly Dictionary<string, Mesh> _light = new Dictionary<string, Mesh>();
    private static readonly HashSet<string> _warned = new HashSet<string>();
    private static readonly Dictionary<string, int> _uses = new Dictionary<string, int>();
    private static readonly Dictionary<string, Vector3> _sizes = new Dictionary<string, Vector3>();
    private static System.Random _rng;

    public static int Placed { get; private set; }
    public static int CorpsesPlaced { get; private set; }

    public static void Reset(int seed)
    {
        _models.Clear();
        _mats.Clear();
        _light.Clear();
        _warned.Clear();
        _uses.Clear();
        _sizes.Clear();
        _usedCombos.Clear();
        _corpseMeshes.Clear();
        _rng = new System.Random(seed);
        Placed = 0;
        CorpsesPlaced = 0;
        LabyrinthAssetImporter.EnsureFolder(LIGHT_DIR);
        LabyrinthAssetImporter.EnsureFolder(CORPSE_DIR + "/Materials");
        LabyrinthAssetImporter.EnsureFolder(MAT_DIR);
    }

    public static void Warn(string key, string message)
    {
        if (_warned.Add(key)) Debug.LogWarning("[Labyrinthe] " + message);
    }

    // ========================================================================
    // MODÈLES POLY HAVEN
    // ========================================================================
    public static GameObject Model(string asset)
    {
        if (_models.TryGetValue(asset, out GameObject cached)) return cached;
        GameObject found = null;
        if (AssetDatabase.IsValidFolder(LabyrinthAssetImporter.POLYHAVEN))
            foreach (string guid in AssetDatabase.FindAssets(asset + " t:Model", new[] { LabyrinthAssetImporter.POLYHAVEN }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileName(Path.GetDirectoryName(p)) != asset) continue;
                found = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                break;
            }
        if (found == null) Warn("model_" + asset, $"Asset manquant « {asset} » : version procédurale conservée (Labyrinthe > 0. Importer les assets).");
        _models[asset] = found;
        return found;
    }

    public static bool Has(string asset) { return Model(asset) != null; }

    // Pose un modèle : 'pos' = point au sol (centre de l'emprise), 'yaw' en degrés, 'size' = échelle.
    // part : ne garder que les sous-objets dont le nom contient ce texte (ex. une variante parmi plusieurs).
    // maxUses : au-delà, renvoie null (modèle lourd).
    public static GameObject Place(string asset, string name, Transform parent, Vector3 pos, float yaw, float size = 1f,
        bool collider = false, string part = null, int maxUses = int.MaxValue, Material overrideMat = null, bool alignBottom = true, int triBudget = 0)
    {
        GameObject model = Model(asset);
        if (model == null) return null;
        string useKey = asset + "|" + part;
        _uses.TryGetValue(useKey, out int used);
        if (used >= maxUses) return null;
        _uses[useKey] = used + 1;

        GameObject holder = new GameObject(name);
        holder.transform.SetParent(parent);
        holder.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        holder.transform.localScale = Vector3.one * size;

        GameObject inst = (GameObject)Object.Instantiate(model);
        inst.name = asset;
        inst.transform.SetParent(holder.transform, false); // garde la rotation d'import (modèles Z-up)
        inst.transform.localPosition = Vector3.zero;

        // part : sous-objets dont le nom contient ce texte ; "=nom" : nom exact (ex. un seul module de grillage)
        bool exact = part != null && part.StartsWith("=");
        string partName = exact ? part.Substring(1) : part;
        List<Renderer> kept = new List<Renderer>();
        foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
        {
            MeshFilter mf = r.GetComponent<MeshFilter>();
            bool empty = mf == null || mf.sharedMesh == null || Tris(mf.sharedMesh) == 0;
            bool wrongPart = part != null && (exact ? r.name != partName : !r.name.Contains(partName));
            if (empty || wrongPart) { Object.DestroyImmediate(r.gameObject.GetComponent<MeshFilter>()); Object.DestroyImmediate(r); continue; }
            kept.Add(r);
        }

        // Budget de triangles selon la taille réelle de l'objet : un petit objet n'a pas besoin de 12 000 triangles
        // (environ 7 000 triangles par mètre de sa plus grande dimension, entre 1 500 et 12 000).
        Bounds raw = LocalBounds(holder.transform);
        int total = kept.Sum(r => Tris(r.GetComponent<MeshFilter>().sharedMesh));
        int budget = Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(raw.size.x, Mathf.Max(raw.size.y, raw.size.z)) * 7000f), 1500, 12000);
        if (triBudget > 0) budget = triBudget; // budget imposé (objets répétés partout : néons, béquilles)
        foreach (Renderer r in kept)
        {
            MeshFilter mf = r.GetComponent<MeshFilter>();
            int own = Tris(mf.sharedMesh);
            if (total > budget * 1.3f && own > 600)
                mf.sharedMesh = Lighter(mf.sharedMesh, Mathf.Max(300, (int)((long)budget * own / total)), 0);
            else
                mf.sharedMesh = Lighter(mf.sharedMesh, 12000);
            if (overrideMat != null) r.sharedMaterials = Enumerable.Repeat(overrideMat, r.sharedMaterials.Length).ToArray();
            r.shadowCastingMode = ShadowCastingMode.On;
            if (r is MeshRenderer mrr) mrr.receiveGI = ReceiveGI.LightProbes;
            r.lightProbeUsage = LightProbeUsage.BlendProbes;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.allowOcclusionWhenDynamic = true;
        }

        // Le point de pose est le bas de l'objet, centré sur son emprise
        Bounds b = LocalBounds(holder.transform);
        if (b.size == Vector3.zero) { Object.DestroyImmediate(holder); return null; }
        inst.transform.localPosition = new Vector3(-b.center.x, alignBottom ? -b.min.y : 0f, -b.center.z);

        if (collider)
        {
            Bounds lb = LocalBounds(holder.transform);
            BoxCollider bc = holder.AddComponent<BoxCollider>();
            bc.center = lb.center;
            bc.size = lb.size;
        }
        SetStatic(holder);
        Placed++;
        return holder;
    }

    // Dimensions d'un objet posé, dans le repère de 'root' (sans son échelle)
    public static Bounds LocalBounds(Transform root)
    {
        Bounds b = new Bounds();
        bool first = true;
        Matrix4x4 toRoot = Matrix4x4.TRS(root.position, root.rotation, Vector3.one).inverse;
        foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null || mf.GetComponent<Renderer>() == null) continue;
            Bounds mb = mf.sharedMesh.bounds;
            Matrix4x4 m = toRoot * mf.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = m.MultiplyPoint3x4(corner);
                if (first) { b = new Bounds(p, Vector3.zero); first = false; } else b.Encapsulate(p);
            }
        }
        return b;
    }

    // Taille d'un modèle posé à l'échelle 1 (sans le poser) : pour adapter l'échelle à une taille voulue
    public static Vector3 ModelSize(string asset, string part = null)
    {
        string key = asset + "|" + part;
        if (_sizes.TryGetValue(key, out Vector3 known)) return known;
        GameObject g = Place(asset, "_Mesure", null, Vector3.zero, 0f, 1f, false, part);
        Vector3 s = Vector3.zero;
        if (g != null)
        {
            s = LocalBounds(g.transform).size;
            Object.DestroyImmediate(g);
            Placed--;
            _uses[key]--;
        }
        _sizes[key] = s;
        return s;
    }

    public static void SetStatic(GameObject root)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI |
                StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
    }

    public static int Tris(Mesh m)
    {
        long n = 0;
        for (int s = 0; s < m.subMeshCount; s++) n += m.GetIndexCount(s);
        return (int)(n / 3);
    }

    // ========================================================================
    // MATÉRIAUX (URP/Simple Lit, partagés)
    // ========================================================================
    // Matériau de surface Poly Haven teinté. metersPerRepeat : largeur couverte par une répétition de la texture.
    // Les boîtes du générateur ont des UV « monde » de 1 unité = 2,4 m (une case).
    public static Material Surface(string matName, string asset, Color tint, float metersPerRepeat)
    {
        string key = "surf_" + matName;
        if (_mats.TryGetValue(key, out Material cached)) return cached;
        string dir = AssetDir(asset);
        Texture2D diff = dir == null ? null : LabyrinthAssetImporter.FindMap(dir, asset, "_diff", "_col_01", "_diffA");
        if (diff == null)
        {
            Warn("surf_" + asset, $"Texture manquante « {asset} » : matériau procédural conservé.");
            _mats[key] = null;
            return null;
        }
        Texture2D nor = LabyrinthAssetImporter.FindMap(dir, asset, "_nor_gl");
        Material mat = LoadOrCreate($"{MAT_DIR}/{matName}.mat");
        LabyrinthAssetImporter.ConfigureSimpleLit(mat, diff, nor, tint, false);
        float tiling = 2.4f / Mathf.Max(0.1f, metersPerRepeat);
        mat.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));
        mat.SetTextureScale("_MainTex", new Vector2(tiling, tiling));
        mat.enableInstancing = true;
        EditorUtility.SetDirty(mat);
        _mats[key] = mat;
        return mat;
    }

    // Variante teintée d'un matériau Poly Haven de modèle (ex. néon éteint, canapé recouvert de tissu)
    public static Material Variant(string matName, string asset, string set, Color tint, bool emission, Color emissionColor, string fabricAsset = null, float fabricRepeat = 1f)
    {
        string key = "var_" + matName;
        if (_mats.TryGetValue(key, out Material cached)) return cached;
        string dir = AssetDir(fabricAsset ?? asset);
        string prefix = fabricAsset ?? (set ?? asset);
        Texture2D diff = dir == null ? null : LabyrinthAssetImporter.FindMap(dir, prefix, "_diffA", "_diff", "_col_01");
        if (diff == null) { _mats[key] = null; return null; }
        Texture2D nor = LabyrinthAssetImporter.FindMap(dir, prefix, "_nor_gl");
        Material mat = LoadOrCreate($"{MAT_DIR}/{matName}.mat");
        LabyrinthAssetImporter.ConfigureSimpleLit(mat, diff, nor, tint, LabyrinthAssetImporter.FindMap(dir, prefix, "_diffA") != null);
        if (fabricAsset != null)
        {
            mat.SetTextureScale("_BaseMap", Vector2.one * fabricRepeat);
            mat.SetTextureScale("_MainTex", Vector2.one * fabricRepeat);
        }
        Texture2D emi = LabyrinthAssetImporter.FindMap(dir, prefix, "_emission");
        if (emission)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetTexture("_EmissionMap", emi);
            mat.SetColor("_EmissionColor", emissionColor);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        }
        mat.enableInstancing = true;
        EditorUtility.SetDirty(mat);
        _mats[key] = mat;
        return mat;
    }

    public static Material Emissive(string matName, Color color, float intensity)
    {
        string key = "emi_" + matName;
        if (_mats.TryGetValue(key, out Material cached)) return cached;
        Material mat = LoadOrCreate($"{MAT_DIR}/{matName}.mat");
        LabyrinthAssetImporter.ConfigureSimpleLit(mat, null, null, color, false);
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", color * intensity);
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        EditorUtility.SetDirty(mat);
        _mats[key] = mat;
        return mat;
    }

    private static Material LoadOrCreate(string path)
    {
        Shader simple = Shader.Find("Universal Render Pipeline/Simple Lit");
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) { mat = new Material(simple); AssetDatabase.CreateAsset(mat, path); }
        mat.shader = simple;
        return mat;
    }

    private static string AssetDir(string asset)
    {
        string full = LabyrinthAssetImporter.ProjectPath(LabyrinthAssetImporter.POLYHAVEN);
        if (!Directory.Exists(full)) return null;
        foreach (string cat in Directory.GetDirectories(full))
            if (Directory.Exists(Path.Combine(cat, asset)))
                return $"{LabyrinthAssetImporter.POLYHAVEN}/{Path.GetFileName(cat)}/{asset}";
        return null;
    }

    // ========================================================================
    // ALLÈGEMENT (générateur de LOD de Unity 6)
    // ========================================================================
    // Renvoie une version de 'src' sous 'maxTris' triangles si src dépasse le seuil des modèles lourds.
    public static Mesh Lighter(Mesh src, int maxTris, int threshold = HEAVY_TRIS)
    {
        if (src == null || Tris(src) <= Mathf.Max(threshold, maxTris)) return src;
        string cacheKey = src.GetHashCode() + "_" + maxTris;
        if (_light.TryGetValue(cacheKey, out Mesh done)) return done;
        string path = $"{LIGHT_DIR}/{San(src.name)}_{maxTris}.asset";
        Mesh disk = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (disk == null)
        {
            Mesh m = Reduce(Object.Instantiate(src), maxTris, src.name);
            if (m == null) { _light[cacheKey] = src; return src; }
            AssetDatabase.CreateAsset(m, path);
            disk = m;
        }
        _light[cacheKey] = disk;
        return disk;
    }

    // Génère les LOD de 'work', puis construit un maillage autonome avec le premier niveau sous 'maxTris'.
    // 'work' est une copie jetable. Renvoie null si l'allègement n'est pas possible.
    private static Mesh Reduce(Mesh work, int maxTris, string label)
    {
        try
        {
            if (work.vertexCount > 65535) work.indexFormat = IndexFormat.UInt32;
            MeshLodUtility.GenerateMeshLods(work);
            int levels = work.lodCount;
            if (levels <= 1) { Warn("lod_" + label, $"Allègement impossible pour {label} : maillage d'origine conservé."); return null; }

            int level = levels - 1;
            for (int l = 1; l < levels; l++)
            {
                long n = 0;
                for (int s = 0; s < work.subMeshCount; s++) n += work.GetLod(s, l).indexCount;
                if (n / 3 <= maxTris) { level = l; break; }
            }

            using (Mesh.MeshDataArray data = Mesh.AcquireReadOnlyMeshData(work))
            {
                Mesh.MeshData md = data[0];
                int[] all;
                if (md.indexFormat == IndexFormat.UInt32) all = md.GetIndexData<int>().ToArray();
                else all = md.GetIndexData<ushort>().ToArray().Select(i => (int)i).ToArray();

                Vector3[] v = work.vertices, n = work.normals;
                Vector4[] t = work.tangents;
                List<Vector2> uv0 = new List<Vector2>(), uv1 = new List<Vector2>();
                work.GetUVs(0, uv0);
                work.GetUVs(1, uv1);
                Dictionary<int, int> remap = new Dictionary<int, int>();
                List<int>[] subs = new List<int>[work.subMeshCount];
                for (int s = 0; s < work.subMeshCount; s++)
                {
                    SubMeshDescriptor d = work.GetSubMesh(s);
                    MeshLodRange r = work.GetLod(s, level);
                    // Selon la version, la plage d'un niveau est relative au début du sous-maillage ou absolue
                    long offset = work.GetLod(s, 0).indexStart == (uint)d.indexStart ? 0 : d.indexStart;
                    subs[s] = new List<int>((int)r.indexCount);
                    for (long i = offset + r.indexStart; i < offset + r.indexStart + r.indexCount; i++)
                    {
                        int src = all[i] + d.baseVertex;
                        if (!remap.TryGetValue(src, out int dst)) { dst = remap.Count; remap[src] = dst; }
                        subs[s].Add(dst);
                    }
                }
                int count = remap.Count;
                Vector3[] nv = new Vector3[count], nn = n.Length == v.Length ? new Vector3[count] : null;
                Vector4[] nt = t.Length == v.Length ? new Vector4[count] : null;
                Vector2[] nu0 = uv0.Count == v.Length ? new Vector2[count] : null, nu1 = uv1.Count == v.Length ? new Vector2[count] : null;
                foreach (KeyValuePair<int, int> kv in remap)
                {
                    nv[kv.Value] = v[kv.Key];
                    if (nn != null) nn[kv.Value] = n[kv.Key];
                    if (nt != null) nt[kv.Value] = t[kv.Key];
                    if (nu0 != null) nu0[kv.Value] = uv0[kv.Key];
                    if (nu1 != null) nu1[kv.Value] = uv1[kv.Key];
                }
                Mesh outM = new Mesh { name = label + "_allege", indexFormat = count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                outM.vertices = nv;
                if (nn != null) outM.normals = nn;
                if (nt != null) outM.tangents = nt;
                if (nu0 != null) outM.uv = nu0;
                if (nu1 != null) outM.uv2 = nu1;
                outM.subMeshCount = subs.Length;
                for (int s = 0; s < subs.Length; s++) outM.SetTriangles(subs[s], s, false);
                outM.RecalculateBounds();
                if (nn == null) outM.RecalculateNormals();
                if (nt == null) outM.RecalculateTangents();
                MeshUtility.SetMeshCompression(outM, ModelImporterMeshCompression.Medium);
                return outM;
            }
        }
        catch (Exception e)
        {
            Warn("lod_" + label, $"Allègement impossible pour {label} ({e.Message}) : maillage d'origine conservé.");
            return null;
        }
        finally
        {
            Object.DestroyImmediate(work);
        }
    }

    private static string San(string s)
    {
        foreach (char ch in Path.GetInvalidFileNameChars()) s = s.Replace(ch, '_');
        return s.Replace(' ', '_');
    }

    // ========================================================================
    // CORPS MIXAMO FIGÉS
    // ========================================================================
    public enum Who { Civil, Parasite, Warrok, Monster }
    public enum Pose { LyingBack, LyingFront, SitWall, SitChair, SitDesk, Hanging, Kneel, Crawl, Guardian, HangingUpsideDown }
    private enum Pivot { BottomCenter, BottomBack, Top, Hips }

    private static readonly string[] Civils = { "Ch10", "Ch15", "Ch33" };
    private static readonly string[] Monsters = { "Parasite", "Warrok" };
    private static readonly string[] CivilTints = { "Pale", "Grisatre", "Brule", "Ensanglante" };
    private static readonly Color[] CivilTintColors =
    {
        new Color(0.90f, 0.88f, 0.84f), new Color(0.60f, 0.64f, 0.64f), new Color(0.30f, 0.25f, 0.21f), new Color(0.78f, 0.40f, 0.38f),
    };
    private static readonly string[] MonsterTints = { "Normal", "Sombre", "Livide", "Ensanglante" };
    private static readonly Color[] MonsterTintColors =
    {
        new Color(0.85f, 0.85f, 0.85f), new Color(0.45f, 0.42f, 0.42f), new Color(0.80f, 0.88f, 0.80f), new Color(0.75f, 0.38f, 0.36f),
    };

    private static readonly HashSet<string> _usedCombos = new HashSet<string>();
    private static readonly Dictionary<string, Mesh> _corpseMeshes = new Dictionary<string, Mesh>();

    // Crée un corps figé. Le pivot dépend de la pose :
    //  - allongé / rampant / gardien : au sol, au centre ; la tête vers +Z local ;
    //  - adossé, à genoux : au sol, contre le mur (le dos vers -Z), le regard vers +Z ;
    //  - assis sur un siège, penché sur un bureau : au sol sous le bassin, le regard vers +Z ;
    //  - pendu : en haut (sommet de la tête, ou pieds pour un pendu à l'envers).
    // forceTint : -1 = au hasard. Renvoie null si aucun personnage n'est disponible.
    public static GameObject Corpse(string name, Who who, Pose pose, Transform parent, Vector3 pos, Quaternion rot,
        int forceTint = -1, string forceCharacter = null, float scaleMul = 1f)
    {
        string[] pool = forceCharacter != null ? new[] { forceCharacter }
            : who == Who.Civil ? Civils : who == Who.Parasite ? new[] { "Parasite" } : who == Who.Warrok ? new[] { "Warrok" } : Monsters;
        List<string> available = pool.Where(c => CharacterModel(c) != null).ToList();
        if (available.Count == 0)
        {
            Warn("char_" + who, $"Personnage Mixamo manquant ({who}) : corps procédural conservé.");
            return null;
        }

        bool monster = who != Who.Civil;
        string[] tints = monster ? MonsterTints : CivilTints;
        Color[] tintColors = monster ? MonsterTintColors : CivilTintColors;

        // Combinaison personnage x pose x teinte x échelle unique (tirage déterministe : graine du générateur)
        string ch = available[_rng.Next(available.Count)];
        int tint = forceTint >= 0 ? forceTint : _rng.Next(tints.Length);
        float scale = 0.92f + (float)_rng.NextDouble() * 0.16f;
        for (int guard = 0; guard < 64; guard++)
        {
            string combo = $"{ch}|{pose}|{tint}|{Mathf.RoundToInt(scale * 100f)}";
            if (_usedCombos.Add(combo)) break;
            if (guard % 4 == 3) ch = available[(available.IndexOf(ch) + 1) % available.Count];
            if (forceTint < 0) tint = (tint + 1) % tints.Length;
            scale = 0.92f + (float)_rng.NextDouble() * 0.16f;
        }

        Mesh mesh = CorpseMesh(ch, pose, out Material[] baseMats);
        if (mesh == null) return null;

        Material[] mats = new Material[baseMats.Length];
        for (int i = 0; i < mats.Length; i++) mats[i] = CorpseMaterial(ch, i, baseMats[i], tints[tint], tintColors[tint]);

        GameObject go = new GameObject(name);
        go.transform.SetParent(parent);
        go.transform.SetPositionAndRotation(pos, rot);
        go.transform.localScale = Vector3.one * scale * scaleMul;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterials = mats;
        mr.shadowCastingMode = ShadowCastingMode.On;
        mr.receiveGI = ReceiveGI.LightProbes;
        mr.lightProbeUsage = LightProbeUsage.BlendProbes;
        mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        SetStatic(go);
        CorpsesPlaced++;
        return go;
    }

    private static GameObject CharacterModel(string ch)
    {
        string key = "char_" + ch;
        if (_models.TryGetValue(key, out GameObject cached)) return cached;
        GameObject found = null;
        if (AssetDatabase.IsValidFolder(LabyrinthAssetImporter.MIXAMO))
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { LabyrinthAssetImporter.MIXAMO }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (LabyrinthAssetImporter.CharacterKey(p) != ch) continue;
                GameObject g = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                Animator a = g != null ? g.GetComponent<Animator>() : null;
                if (a != null && a.avatar != null && a.avatar.isHuman && a.avatar.isValid) found = g;
                else Warn("avatar_" + ch, $"{p} n'est pas un Humanoid valide : ignoré.");
                break;
            }
        _models[key] = found;
        return found;
    }

    private static Material CorpseMaterial(string ch, int slot, Material source, string tintName, Color tint)
    {
        string key = $"corpse_{ch}_{slot}_{tintName}";
        if (_mats.TryGetValue(key, out Material cached)) return cached;
        Texture2D diff = CharacterTexture(ch, slot, source, "Diffuse", "diffuse");
        Texture2D nor = CharacterTexture(ch, slot, source, "Normal", "normal");
        Material mat = LoadOrCreate($"{CORPSE_DIR}/Materials/{ch}_{slot}_{tintName}.mat");
        bool hair = source != null && source.name.ToLowerInvariant().Contains("hair");
        LabyrinthAssetImporter.ConfigureSimpleLit(mat, diff, nor, tint, hair);
        mat.enableInstancing = true;
        EditorUtility.SetDirty(mat);
        _mats[key] = mat;
        return mat;
    }

    // Textures extraites dans Mixamo/Characters/<Nom>/Textures : on prend celle du matériau d'origine si elle existe,
    // sinon le n-ième jeu (1001, 1002...) dans l'ordre des noms.
    private static Texture2D CharacterTexture(string ch, int slot, Material source, string kind, string kindLower)
    {
        if (source != null)
            foreach (string prop in source.GetTexturePropertyNames())
            {
                Texture2D t = source.GetTexture(prop) as Texture2D;
                if (t != null && t.name.ToLowerInvariant().Contains(kindLower)) return t;
            }
        string dir = $"{LabyrinthAssetImporter.MIXAMO}/{ch}/Textures";
        if (!AssetDatabase.IsValidFolder(dir)) return null;
        List<string> files = AssetDatabase.FindAssets("t:Texture2D", new[] { dir }).Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => Path.GetFileNameWithoutExtension(p).ToLowerInvariant().EndsWith(kindLower)).OrderBy(p => p, StringComparer.Ordinal).ToList();
        if (files.Count == 0) return null;
        // Parasite : la texture du corps porte le suffixe "_body_diffuse" et correspond au 2e matériau
        string pick = files[Mathf.Min(slot, files.Count - 1)];
        return AssetDatabase.LoadAssetAtPath<Texture2D>(pick);
    }

    // Maillage figé (pose appliquée, puis allégé), mis en cache dans Generated/Corpses
    private static Mesh CorpseMesh(string ch, Pose pose, out Material[] materials)
    {
        GameObject model = CharacterModel(ch);
        materials = UniqueMaterials(model).ToArray();
        string key = $"{ch}_{pose}_v{POSE_VERSION}";
        if (_corpseMeshes.TryGetValue(key, out Mesh cached)) return cached;
        string path = $"{CORPSE_DIR}/{key}.asset";
        Mesh disk = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (disk != null) { _corpseMeshes[key] = disk; return disk; }

        Mesh baked = Bake(model, pose);
        if (baked == null) return null;
        Mesh light = Reduce(Object.Instantiate(baked), ch.StartsWith("Ch") ? 6000 : 5000, key);
        if (light != null) { Object.DestroyImmediate(baked); baked = light; }
        baked.name = key;
        AssetDatabase.CreateAsset(baked, path);
        _corpseMeshes[key] = baked;
        return baked;
    }

    private static Mesh Bake(GameObject model, Pose pose)
    {
        GameObject inst = (GameObject)Object.Instantiate(model);
        inst.hideFlags = HideFlags.HideAndDontSave;
        try
        {
            inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Animator anim = inst.GetComponent<Animator>();
            HumanPoseHandler handler = new HumanPoseHandler(anim.avatar, inst.transform);
            HumanPose hp = new HumanPose();
            handler.GetHumanPose(ref hp);
            for (int i = 0; i < hp.muscles.Length; i++) hp.muscles[i] = 0f;
            foreach (KeyValuePair<string, float> m in Muscles(pose))
            {
                int idx = Array.IndexOf(HumanTrait.MuscleName, m.Key);
                if (idx >= 0) hp.muscles[idx] = m.Value;
                else Debug.LogWarning("[Labyrinthe] Muscle inconnu : " + m.Key);
            }
            hp.bodyRotation = Quaternion.identity;
            handler.SetHumanPose(ref hp);
            handler.Dispose();

            // Un sous-maillage par matériau (Ch33 a 9 morceaux pour 2 matériaux : corps et cheveux)
            List<Material> unique = UniqueMaterials(model);
            List<CombineInstance>[] perMat = unique.Select(_ => new List<CombineInstance>()).ToArray();
            List<Mesh> temps = new List<Mesh>();
            Matrix4x4 toRoot = inst.transform.worldToLocalMatrix;
            foreach (SkinnedMeshRenderer smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Mesh m = new Mesh();
                smr.BakeMesh(m, true);
                temps.Add(m);
                Matrix4x4 mtx = toRoot * Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                Material[] sm = smr.sharedMaterials;
                for (int s = 0; s < m.subMeshCount; s++)
                    perMat[Mathf.Max(0, unique.IndexOf(s < sm.Length ? sm[s] : null))].Add(new CombineInstance { mesh = m, subMeshIndex = s, transform = mtx });
            }
            Vector3 hips = toRoot.MultiplyPoint3x4(anim.GetBoneTransform(HumanBodyBones.Hips).position);

            List<CombineInstance> groups = new List<CombineInstance>();
            foreach (List<CombineInstance> list in perMat)
            {
                Mesh g = new Mesh { indexFormat = IndexFormat.UInt32 };
                g.CombineMeshes(list.ToArray(), true, true);
                temps.Add(g);
                groups.Add(new CombineInstance { mesh = g, subMeshIndex = 0, transform = Matrix4x4.identity });
            }
            Mesh outM = new Mesh { name = model.name + "_" + pose, indexFormat = IndexFormat.UInt32 };
            outM.CombineMeshes(groups.ToArray(), false, false);
            foreach (Mesh t in temps) Object.DestroyImmediate(t);

            // Orientation de la pose (allongé, à l'envers...) puis pivot
            Quaternion q = Orientation(pose);
            Vector3[] v = outM.vertices, n = outM.normals;
            Vector4[] tg = outM.tangents;
            for (int i = 0; i < v.Length; i++)
            {
                v[i] = q * v[i];
                if (i < n.Length) n[i] = q * n[i];
                if (i < tg.Length) { Vector3 t3 = q * new Vector3(tg[i].x, tg[i].y, tg[i].z); tg[i] = new Vector4(t3.x, t3.y, t3.z, tg[i].w); }
            }
            hips = q * hips;
            Bounds b = GeometryUtility.CalculateBounds(v, Matrix4x4.identity);
            Vector3 pivot;
            switch (PivotOf(pose))
            {
                case Pivot.BottomBack: pivot = new Vector3(b.center.x, b.min.y, b.min.z); break;
                case Pivot.Top: pivot = new Vector3(hips.x, b.max.y, hips.z); break;
                case Pivot.Hips: pivot = new Vector3(hips.x, b.min.y, hips.z); break;
                default: pivot = new Vector3(b.center.x, b.min.y, b.center.z); break;
            }
            for (int i = 0; i < v.Length; i++) v[i] -= pivot;
            outM.vertices = v;
            outM.normals = n;
            outM.tangents = tg;
            outM.RecalculateBounds();
            return outM;
        }
        catch (Exception e)
        {
            Warn("bake_" + model.name + pose, $"Pose « {pose} » impossible pour {model.name} ({e.Message}) : corps procédural conservé.");
            return null;
        }
        finally
        {
            Object.DestroyImmediate(inst);
        }
    }

    private static List<Material> UniqueMaterials(GameObject model)
    {
        List<Material> list = new List<Material>();
        foreach (SkinnedMeshRenderer smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            foreach (Material m in smr.sharedMaterials)
                if (!list.Contains(m)) list.Add(m);
        return list;
    }

    private static Pivot PivotOf(Pose p)
    {
        switch (p)
        {
            case Pose.SitWall: case Pose.Kneel: return Pivot.BottomBack;
            case Pose.SitChair: case Pose.SitDesk: return Pivot.Hips;
            case Pose.Hanging: case Pose.HangingUpsideDown: return Pivot.Top;
            default: return Pivot.BottomCenter;
        }
    }

    // Debout : tête vers +Y, regard vers +Z. Allongé sur le dos : tête vers +Z, visage vers le haut.
    private static Quaternion Orientation(Pose p)
    {
        switch (p)
        {
            case Pose.LyingBack: return Quaternion.Euler(0f, 0f, 180f) * Quaternion.Euler(90f, 0f, 0f);
            case Pose.LyingFront: case Pose.Crawl: return Quaternion.Euler(90f, 0f, 0f);
            case Pose.HangingUpsideDown: return Quaternion.Euler(0f, 0f, 180f);
            // Le muscle de hanche ne lève la cuisse que d'environ 50° : le buste est basculé
            // en arrière (adossé au mur) pour que les jambes reposent à plat devant.
            case Pose.SitWall: return Quaternion.Euler(-45f, 0f, 0f);
            default: return Quaternion.identity;
        }
    }

    // Valeurs de muscles Humanoid (-1..1). Les noms suivent HumanTrait.MuscleName.
    private static Dictionary<string, float> Muscles(Pose p)
    {
        Dictionary<string, float> m = new Dictionary<string, float>();
        void Both(string muscle, float v) { m["Left " + muscle] = v; m["Right " + muscle] = v; }
        void LR(string muscle, float l, float r) { m["Left " + muscle] = l; m["Right " + muscle] = r; }

        // Commun : bras le long du corps, mains relâchées
        Both("Arm Down-Up", -0.75f);
        Both("Forearm Stretch", 0.8f);
        Both("Lower Leg Stretch", 0.95f);
        Both("Shoulder Down-Up", -0.2f);

        switch (p)
        {
            case Pose.LyingBack:
                LR("Arm Down-Up", -0.35f, -0.55f);
                LR("Arm Front-Back", 0.1f, -0.2f);
                LR("Forearm Stretch", 0.4f, 0.9f);
                LR("Upper Leg In-Out", 0.25f, 0.4f);
                LR("Lower Leg Stretch", 0.7f, 0.95f);
                m["Head Turn Left-Right"] = 0.7f;
                m["Neck Turn Left-Right"] = 0.4f;
                Both("Foot Twist In-Out", -0.6f);
                break;
            case Pose.LyingFront:
                LR("Arm Down-Up", 0.6f, 0.9f);  // bras tendus au-dessus de la tête (vers la porte)
                LR("Arm Front-Back", -0.3f, -0.5f);
                Both("Forearm Stretch", 0.9f);
                LR("Upper Leg In-Out", 0.2f, 0.35f);
                LR("Lower Leg Stretch", 0.5f, 0.9f);
                m["Head Turn Left-Right"] = -0.8f;
                break;
            case Pose.SitWall:
                Both("Upper Leg Front-Back", 0.95f);
                LR("Upper Leg In-Out", 0.3f, 0.45f);
                LR("Lower Leg Stretch", 0.45f, 0.75f);
                m["Spine Front-Back"] = -0.5f;
                m["Chest Front-Back"] = -0.4f;
                m["Neck Nod Down-Up"] = -0.6f;
                m["Head Nod Down-Up"] = -0.6f;
                m["Head Tilt Left-Right"] = 0.5f;
                LR("Arm Down-Up", -0.85f, -0.7f);
                Both("Arm Front-Back", -0.25f);
                break;
            case Pose.SitChair:
                Both("Upper Leg Front-Back", 0.95f);
                LR("Upper Leg In-Out", 0.25f, 0.35f);
                Both("Lower Leg Stretch", -0.05f);
                m["Spine Front-Back"] = 0.15f;
                m["Neck Nod Down-Up"] = -0.5f;
                m["Head Nod Down-Up"] = -0.5f;
                m["Head Tilt Left-Right"] = -0.7f;
                LR("Arm Down-Up", -0.6f, -0.9f);
                Both("Arm Front-Back", -0.35f);
                break;
            case Pose.SitDesk:
                Both("Upper Leg Front-Back", 0.95f);
                LR("Upper Leg In-Out", 0.2f, 0.3f);
                Both("Lower Leg Stretch", -0.05f);
                m["Spine Front-Back"] = -0.9f;
                m["Chest Front-Back"] = -0.9f;
                m["UpperChest Front-Back"] = -0.6f;
                m["Neck Nod Down-Up"] = -0.3f;
                m["Head Nod Down-Up"] = 0.2f;
                m["Head Turn Left-Right"] = 0.8f;
                Both("Arm Down-Up", -0.1f);
                Both("Arm Front-Back", -0.9f);
                LR("Forearm Stretch", -0.2f, 0.2f);
                break;
            case Pose.Hanging:
                LR("Arm Down-Up", -0.9f, -0.85f);
                Both("Arm Front-Back", 0.1f);
                m["Neck Nod Down-Up"] = -0.9f;
                m["Head Nod Down-Up"] = -0.7f;
                m["Head Tilt Left-Right"] = 0.8f;
                Both("Foot Up-Down", 0.9f);
                LR("Lower Leg Stretch", 0.85f, 0.95f);
                break;
            case Pose.Kneel:
                Both("Upper Leg Front-Back", 0.15f);
                Both("Lower Leg Stretch", -1f);
                Both("Foot Up-Down", 0.8f);
                m["Spine Front-Back"] = -0.8f;
                m["Chest Front-Back"] = -0.5f;
                m["Neck Nod Down-Up"] = -0.8f;
                m["Head Nod Down-Up"] = -0.8f;
                Both("Arm Down-Up", -0.9f);
                Both("Arm Front-Back", -0.4f);
                break;
            case Pose.Crawl:
                LR("Arm Down-Up", 0.3f, 0.5f);
                Both("Arm Front-Back", -0.6f);
                LR("Forearm Stretch", 0.3f, 0.6f);
                LR("Upper Leg Front-Back", 0.4f, 0.1f);
                LR("Lower Leg Stretch", 0.2f, 0.6f);
                LR("Upper Leg In-Out", 0.4f, 0.5f);
                m["Neck Nod Down-Up"] = 0.8f;
                m["Head Nod Down-Up"] = 0.6f;
                break;
            case Pose.Guardian:
                Both("Upper Leg Front-Back", 0.35f);
                Both("Lower Leg Stretch", 0.4f);
                LR("Upper Leg In-Out", 0.4f, 0.45f);
                m["Spine Front-Back"] = -0.5f;
                m["Chest Front-Back"] = -0.4f;
                m["Neck Nod Down-Up"] = 0.7f;
                m["Head Nod Down-Up"] = 0.6f;
                Both("Arm Down-Up", -0.55f);
                Both("Arm Front-Back", -0.5f);
                Both("Forearm Stretch", 0.4f);
                break;
            case Pose.HangingUpsideDown:
                Both("Arm Down-Up", 0.85f);   // à l'envers : les bras pendent vers le sol
                Both("Forearm Stretch", 0.9f);
                m["Neck Nod Down-Up"] = 0.4f;
                m["Head Tilt Left-Right"] = 0.5f;
                Both("Foot Up-Down", -0.6f);
                break;
        }
        return m;
    }
}
#endif
