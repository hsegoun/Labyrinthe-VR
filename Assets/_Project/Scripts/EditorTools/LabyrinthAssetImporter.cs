#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// ============================================================================
// LABYRINTHE D'ÉCHO - Import des assets Poly Haven et Mixamo
// Menu : Labyrinthe > 0. Importer les assets
//
// 1. Dézippe les téléchargements (rangés par salle) vers Assets/_Project/ThirdParty/PolyHaven/<Catégorie>/<asset>/
//    - ignore les .blend, les maps de relief (disp) et les maps que URP/Simple Lit n'utilise pas
//      (rugosité, métal, arm, ao) : le projet reste léger ;
//    - fusionne une map d'opacité dans l'alpha de la couleur (_diffA.png) pour l'alpha clipping ;
//    - un asset présent en plusieurs résolutions n'est importé qu'une fois (la plus petite) ;
//    - rusty_metal_03 (présent deux fois) va dans PolyHaven/Partage.
// 2. Copie les personnages .fbx vers Assets/_Project/ThirdParty/Mixamo/Characters/.
// 3. Les réglages d'import (taille, compression, normal maps, rig...) sont appliqués par ThirdPartyImportRules.
// 4. Crée un matériau URP/Simple Lit partagé par jeu de textures et l'assigne aux modèles (remap FBX).
//
// Relancer le menu est sans danger : les fichiers déjà présents sont réécrits à l'identique.
// ============================================================================
public static class LabyrinthAssetImporter
{
    public const string THIRD_PARTY = "Assets/_Project/ThirdParty";
    public const string POLYHAVEN = THIRD_PARTY + "/PolyHaven";
    public const string MIXAMO = THIRD_PARTY + "/Mixamo/Characters";
    public const string MAT_DIR = "Assets/_Project/Materials/ThirdParty";
    private const string PREF_SOURCE = "Labyrinthe.AssetSourceFolder";

    // Assets présents dans plusieurs salles : une seule copie dans PolyHaven/Partage
    private static readonly HashSet<string> Shared = new HashSet<string> { "rusty_metal_03" };

    // Modèles trop lourds pour un iGPU et le Quest : jamais importés (root_cluster_01 : 225 000 triangles, sans LOD)
    private static readonly HashSet<string> TooHeavy = new HashSet<string> { "root_cluster_01" };

    // Maps inutiles avec URP/Simple Lit (pas de rugosité, pas de métal) ou interdites (relief)
    private static readonly string[] MapSuffixes = { "_diffA", "_diff", "_col_01", "_nor_gl", "_emission", "_opacity", "_alpha" };

    [MenuItem("Labyrinthe/0. Importer les assets", false, 0)]
    public static void ImportMenu()
    {
        string src = EditorPrefs.GetString(PREF_SOURCE, DefaultSource());
        if (!Directory.Exists(src))
        {
            src = EditorUtility.OpenFolderPanel("Dossier des téléchargements (asset jeu unity)", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "");
            if (string.IsNullOrEmpty(src)) return;
        }
        EditorPrefs.SetString(PREF_SOURCE, src);
        Import(src);
    }

    // Mode batch : Unity.exe -batchmode -executeMethod LabyrinthAssetImporter.ImportBatch [-assetSource "dossier"]
    public static void ImportBatch()
    {
        string src = DefaultSource();
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-assetSource") src = args[i + 1];
        Import(src);
    }

    private static string DefaultSource()
    {
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "asset jeu unity");
    }

    public static void Import(string source)
    {
        if (!Directory.Exists(source))
        {
            Debug.LogWarning($"[Import] Dossier introuvable : {source}. Rien n'a été importé.");
            return;
        }

        StringBuilder log = new StringBuilder("[Import] Assets importés :\n");
        List<string> zips = Directory.GetFiles(source, "*.zip", SearchOption.AllDirectories).OrderBy(p => p, StringComparer.Ordinal).ToList();

        // Une seule résolution par asset : la plus petite (ex. stone_wall_02 1k plutôt que 2k)
        Dictionary<string, string> chosen = new Dictionary<string, string>();
        foreach (string zip in zips)
        {
            string name = AssetName(zip, out int res);
            if (TooHeavy.Contains(name)) { log.AppendLine($"  trop lourd, non importé : {Path.GetFileName(zip)}"); continue; }
            string cat = Shared.Contains(name) ? "Partage" : Category(Path.GetFileName(Path.GetDirectoryName(zip)));
            if (cat == null) { Debug.LogWarning($"[Import] Dossier non reconnu, ignoré : {zip}"); continue; }
            string key = cat + "/" + name;
            if (chosen.TryGetValue(key, out string other))
            {
                AssetName(other, out int otherRes);
                if (otherRes <= res) { log.AppendLine($"  doublon ignoré : {Path.GetFileName(zip)}"); continue; }
            }
            chosen[key] = zip;
        }

        try
        {
            AssetDatabase.StartAssetEditing();
            int n = 0;
            foreach (KeyValuePair<string, string> kv in chosen)
            {
                EditorUtility.DisplayProgressBar("Import des assets", kv.Key, n++ / (float)chosen.Count);
                string dest = Path.Combine(ProjectPath(POLYHAVEN), kv.Key);
                ExtractZip(kv.Value, dest);
                log.AppendLine($"  {kv.Key}  <=  {Path.GetFileName(kv.Value)}");
            }

            string chars = Directory.GetDirectories(source).FirstOrDefault(d => Path.GetFileName(d).ToLowerInvariant().StartsWith("personnage"));
            if (chars != null)
            {
                Directory.CreateDirectory(ProjectPath(MIXAMO));
                foreach (string fbx in Directory.GetFiles(chars, "*.fbx"))
                {
                    string target = Path.Combine(ProjectPath(MIXAMO), CleanName(Path.GetFileNameWithoutExtension(fbx)) + ".fbx");
                    if (!File.Exists(target) || new FileInfo(target).Length != new FileInfo(fbx).Length) File.Copy(fbx, target, true);
                    log.AppendLine($"  Mixamo/{Path.GetFileName(target)}");
                }
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
            EditorUtility.ClearProgressBar();
        }
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        RepairEmptyModels(log);
        ConvertExrNormals(log);
        ExtractCharacterTextures(log);
        CreateMaterials(log);
        AssetDatabase.SaveAssets();
        Debug.Log(log.ToString());
    }

    // ------------------------------------------------------------------------
    // Zips Poly Haven
    // ------------------------------------------------------------------------
    // "old_wood_floor_2k.blend.zip" -> "old_wood_floor" (res = 2)
    private static string AssetName(string zipPath, out int res)
    {
        string n = Path.GetFileName(zipPath);
        foreach (string ext in new[] { ".fbx.zip", ".blend.zip", ".gltf.zip", ".zip" })
            if (n.EndsWith(ext, StringComparison.OrdinalIgnoreCase)) { n = n.Substring(0, n.Length - ext.Length); break; }
        res = 99;
        int u = n.LastIndexOf('_');
        if (u > 0 && n.EndsWith("k", StringComparison.OrdinalIgnoreCase) && int.TryParse(n.Substring(u + 1, n.Length - u - 2), out int r))
        {
            res = r;
            n = n.Substring(0, u);
        }
        return n;
    }

    // "Salle 2 — Les Piliers" -> "Salle2", "Objets interactifs" -> "Interactifs", "portes et autre" -> "Portes"
    private static string Category(string folder)
    {
        string f = RemoveAccents(folder).ToLowerInvariant().Trim();
        if (f.StartsWith("couloir")) return "Couloirs";
        if (f.StartsWith("objets")) return "Interactifs";
        if (f.StartsWith("porte")) return "Portes";
        if (f.StartsWith("salle"))
        {
            string digits = new string(f.Substring(5).TakeWhile(ch => char.IsDigit(ch) || ch == ' ').Where(char.IsDigit).ToArray());
            if (digits.Length > 0) return "Salle" + digits;
        }
        return null;
    }

    private static void ExtractZip(string zipPath, string destDir)
    {
        using (ZipArchive zip = ZipFile.OpenRead(zipPath))
        {
            // Couleur + opacité fusionnées dans une seule texture (alpha clipping)
            Dictionary<string, ZipArchiveEntry> diffs = new Dictionary<string, ZipArchiveEntry>();
            Dictionary<string, ZipArchiveEntry> alphas = new Dictionary<string, ZipArchiveEntry>();
            foreach (ZipArchiveEntry e in zip.Entries)
            {
                string p = SetPrefix(e.Name, out string map);
                if (p == null) continue;
                if (map == "_diff" || map == "_col_01") diffs[p] = e;
                if (map == "_opacity" || map == "_alpha") alphas[p] = e;
            }

            foreach (ZipArchiveEntry e in zip.Entries)
            {
                if (string.IsNullOrEmpty(e.Name)) continue; // dossier
                string lower = e.Name.ToLowerInvariant();
                if (lower.EndsWith(".blend") || lower.EndsWith(".blend1")) continue;
                // Textures : seules les maps utiles sont gardées (couleur, normale, émission, opacité).
                // Test sur le suffixe de la map, pas sur le nom entier : « rusty_metal_04_diff » est une couleur.
                if (!lower.EndsWith(".fbx") && SetPrefix(e.Name, out _) == null) continue;

                string prefix = SetPrefix(e.Name, out string map);
                if (prefix != null && (map == "_opacity" || map == "_alpha")) continue; // fusionnée ci-dessous
                if (prefix != null && (map == "_diff" || map == "_col_01") && alphas.ContainsKey(prefix))
                {
                    WriteMerged(e, alphas[prefix], Path.Combine(destDir, "textures", prefix + "_diffA.png"));
                    continue;
                }

                bool isModel = lower.EndsWith(".fbx");
                string target = isModel ? Path.Combine(destDir, e.Name) : Path.Combine(destDir, "textures", e.Name);
                if (lower.EndsWith(".exr") && File.Exists(Path.ChangeExtension(target, ".png"))) continue; // normale déjà convertie
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                if (File.Exists(target) && new FileInfo(target).Length == e.Length) continue;
                e.ExtractToFile(target, true);
            }
        }
    }

    // "sofa_02_nor_gl_1k.exr" -> "sofa_02" (map = "_nor_gl")
    private static string SetPrefix(string fileName, out string map)
    {
        map = null;
        string n = Path.GetFileNameWithoutExtension(fileName);
        int u = n.LastIndexOf('_');
        if (u > 0 && n.EndsWith("k", StringComparison.OrdinalIgnoreCase) && int.TryParse(n.Substring(u + 1, n.Length - u - 2), out _))
            n = n.Substring(0, u);
        foreach (string s in MapSuffixes)
            if (n.EndsWith(s, StringComparison.OrdinalIgnoreCase)) { map = s; return n.Substring(0, n.Length - s.Length); }
        return null;
    }

    private static void WriteMerged(ZipArchiveEntry diff, ZipArchiveEntry alpha, string target)
    {
        if (File.Exists(target)) return;
        Texture2D a = LoadEntry(diff), b = LoadEntry(alpha);
        try
        {
            Color32[] c = a.GetPixels32();
            for (int y = 0; y < a.height; y++)
                for (int x = 0; x < a.width; x++)
                {
                    Color s = b.GetPixelBilinear((x + 0.5f) / a.width, (y + 0.5f) / a.height);
                    c[y * a.width + x].a = (byte)Mathf.RoundToInt(Mathf.Clamp01(s.r) * 255f);
                }
            a.SetPixels32(c);
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            File.WriteAllBytes(target, a.EncodeToPNG());
        }
        finally
        {
            Object.DestroyImmediate(a);
            Object.DestroyImmediate(b);
        }
    }

    private static Texture2D LoadEntry(ZipArchiveEntry e)
    {
        using (Stream s = e.Open())
        using (MemoryStream m = new MemoryStream())
        {
            s.CopyTo(m);
            Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(m.ToArray());
            return t;
        }
    }

    // Un import interrompu (dépliage des UV de lightmap coupé) peut laisser des maillages vides :
    // on réimporte tout modèle dont un maillage n'a aucun sommet alors que le FBX en contient.
    private static void RepairEmptyModels(StringBuilder log)
    {
        if (!AssetDatabase.IsValidFolder(POLYHAVEN)) return;
        foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { POLYHAVEN }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            bool empty = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().Any(m => m.vertexCount == 0);
            if (!empty || AssetImporter.GetAtPath(path).userData == ThirdPartyImportRules.NO_LIGHTMAP_UV) continue;
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            bool still = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().Any(m => m.vertexCount == 0);
            if (still)
            {
                // Dernier recours : sans UV de lightmap (le prop est éclairé par light probes)
                AssetImporter ai = AssetImporter.GetAtPath(path);
                ai.userData = ThirdPartyImportRules.NO_LIGHTMAP_UV;
                ai.SaveAndReimport();
                still = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().Any(m => m.vertexCount == 0);
            }
            log.AppendLine($"  modèle réimporté ({(still ? "maillage encore vide" : "réparé")}) : {path}");
        }
    }

    // ------------------------------------------------------------------------
    // Normales EXR (32 bits flottants) -> PNG 8 bits
    // Les normales EXR compressées en ASTC donnent un bruit coloré dans l'éditeur (vérifié sur rendu) ;
    // en PNG, elles sont fiables sur PC et Quest, et 3 à 10 fois plus légères dans le dépôt.
    // ------------------------------------------------------------------------
    private static void ConvertExrNormals(StringBuilder log)
    {
        if (!AssetDatabase.IsValidFolder(POLYHAVEN)) return;
        foreach (string full in Directory.GetFiles(ProjectPath(POLYHAVEN), "*.exr", SearchOption.AllDirectories))
        {
            string path = ToAssetPath(full);
            string png = Path.ChangeExtension(path, ".png");
            TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) continue;
            int max = ti.maxTextureSize;
            ThirdPartyImportRules.RawImport = path; // import brut, lisible, non compressé, le temps de la lecture
            try
            {
                ti.SaveAndReimport();
                Texture2D src = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                int w = Mathf.Min(max, src.width), h = Mathf.Min(max, src.height);
                Color[] px = src.GetPixels();
                float min = float.MaxValue;
                for (int i = 0; i < px.Length; i += 97) min = Mathf.Min(min, Mathf.Min(px[i].r, px[i].g));
                bool signed = min < -0.02f; // normales en [-1, 1] au lieu de [0, 1]

                Texture2D tmp = new Texture2D(src.width, src.height, TextureFormat.RGBAFloat, false, true);
                for (int i = 0; i < px.Length; i++)
                {
                    Color c = px[i];
                    if (signed) c = new Color(c.r * 0.5f + 0.5f, c.g * 0.5f + 0.5f, c.b * 0.5f + 0.5f, 1f);
                    px[i] = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f);
                }
                tmp.SetPixels(px);
                tmp.Apply();
                RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
                Graphics.Blit(tmp, rt);
                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = rt;
                Texture2D dst = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
                dst.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                dst.Apply();
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                File.WriteAllBytes(ProjectPath(png), dst.EncodeToPNG());
                Object.DestroyImmediate(tmp);
                Object.DestroyImmediate(dst);
            }
            finally
            {
                ThirdPartyImportRules.RawImport = null;
            }
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.ImportAsset(png, ImportAssetOptions.ForceSynchronousImport);
            log.AppendLine($"  normale convertie en PNG : {png}");
        }
    }

    // ------------------------------------------------------------------------
    // Mixamo : textures intégrées extraites à côté du modèle (réduites à 1024 par ThirdPartyImportRules)
    // ------------------------------------------------------------------------
    private static void ExtractCharacterTextures(StringBuilder log)
    {
        if (!AssetDatabase.IsValidFolder(MIXAMO)) return;
        foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { MIXAMO }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetDirectoryName(path).Replace('\\', '/') != MIXAMO) continue;
            ModelImporter mi = AssetImporter.GetAtPath(path) as ModelImporter;
            if (mi == null) continue;
            string dir = $"{MIXAMO}/{CharacterKey(path)}";
            EnsureFolder(dir + "/Textures");
            if (AssetDatabase.FindAssets("t:Texture2D", new[] { dir + "/Textures" }).Length == 0)
            {
                bool ok = mi.ExtractTextures(dir + "/Textures");
                log.AppendLine($"  textures extraites ({(ok ? "ok" : "aucune")}) : {dir}/Textures");
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }
            ShrinkCharacterTextures(dir + "/Textures", log);
        }
    }

    // Mixamo livre des textures 4K (15 à 30 Mo chacune) : on garde la couleur et la normale, réduites à 1024
    // sur le disque (le dépôt reste léger). Brillance, spéculaire et émissif ne servent pas avec Simple Lit.
    private static void ShrinkCharacterTextures(string dir, StringBuilder log)
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { dir }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string lower = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            if (lower.Contains("gloss") || lower.Contains("specular") || lower.Contains("emissive"))
            {
                AssetDatabase.DeleteAsset(path);
                continue;
            }
            string full = ProjectPath(path);
            if (PngWidth(full) <= 1024) continue; // déjà réduite (ou pas un PNG)

            Texture2D src = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            src.LoadImage(File.ReadAllBytes(full));
            int w = Mathf.Min(1024, src.width), h = Mathf.Min(1024, src.height);
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            Graphics.Blit(src, rt);
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            Texture2D dst = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
            dst.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            dst.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            File.WriteAllBytes(full, dst.EncodeToPNG());
            Object.DestroyImmediate(src);
            Object.DestroyImmediate(dst);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            log.AppendLine($"  réduite à {w}x{h} : {path}");
        }
    }

    private static int PngWidth(string file)
    {
        byte[] h = new byte[24];
        using (FileStream fs = File.OpenRead(file)) if (fs.Read(h, 0, 24) < 24) return 0;
        if (h[1] != 'P' || h[2] != 'N' || h[3] != 'G') return 0;
        return (h[16] << 24) | (h[17] << 16) | (h[18] << 8) | h[19];
    }

    // "Parasite_L_Starkie.fbx" -> "Parasite", "Ch10_nonPBR.fbx" -> "Ch10"
    public static string CharacterKey(string fbxPath)
    {
        string n = Path.GetFileNameWithoutExtension(fbxPath);
        int u = n.IndexOf('_');
        return u > 0 ? n.Substring(0, u) : n;
    }

    // ------------------------------------------------------------------------
    // Matériaux URP/Simple Lit : un par jeu de textures, partagé par toutes les copies
    // ------------------------------------------------------------------------
    private static void CreateMaterials(StringBuilder log)
    {
        EnsureFolder(MAT_DIR);
        if (!AssetDatabase.IsValidFolder(POLYHAVEN)) return;
        foreach (string assetDir in Directory.GetDirectories(ProjectPath(POLYHAVEN)).SelectMany(Directory.GetDirectories))
        {
            string assetPath = ToAssetPath(assetDir);
            string assetName = Path.GetFileName(assetDir);
            Dictionary<string, Material> sets = new Dictionary<string, Material>();
            foreach (string prefix in TexturePrefixes(assetPath))
                sets[prefix] = CreateMaterialForSet(assetPath, prefix);

            string fbx = Directory.GetFiles(assetDir, "*.fbx").Select(ToAssetPath).FirstOrDefault();
            if (fbx == null || sets.Count == 0) continue;

            ModelImporter mi = AssetImporter.GetAtPath(fbx) as ModelImporter;
            if (mi == null) continue;
            bool changed = false;
            foreach (Material embedded in AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Material>())
            {
                Material m = BestSet(sets, embedded.name);
                if (m == null) continue;
                mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), embedded.name), m);
                changed = true;
            }
            // Matériaux déjà remappés lors d'un import précédent : on les met à jour aussi
            foreach (KeyValuePair<AssetImporter.SourceAssetIdentifier, Object> kv in mi.GetExternalObjectMap())
                if (kv.Key.type == typeof(Material))
                {
                    Material m = BestSet(sets, kv.Key.name);
                    if (m != null && kv.Value != m) { mi.AddRemap(kv.Key, m); changed = true; }
                }
            if (changed) mi.SaveAndReimport();
            log.AppendLine($"  matériaux : {assetName} ({sets.Count})");
        }
    }

    private static Material BestSet(Dictionary<string, Material> sets, string materialName)
    {
        if (sets.Count == 1) return sets.Values.First();
        string n = materialName.ToLowerInvariant();
        return sets.Where(kv => n.Contains(kv.Key.ToLowerInvariant()) || kv.Key.ToLowerInvariant().Contains(n))
                   .OrderByDescending(kv => kv.Key.Length).Select(kv => kv.Value).FirstOrDefault()
               ?? sets.Where(kv => kv.Key.ToLowerInvariant().Split('_').Any(w => w.Length > 3 && n.Contains(w)))
                   .Select(kv => kv.Value).LastOrDefault()
               ?? sets.Values.First();
    }

    private static IEnumerable<string> TexturePrefixes(string assetPath)
    {
        string texDir = assetPath + "/textures";
        if (!AssetDatabase.IsValidFolder(texDir)) yield break;
        HashSet<string> seen = new HashSet<string>();
        foreach (string f in Directory.GetFiles(ProjectPath(texDir)))
        {
            if (f.EndsWith(".meta")) continue;
            string p = SetPrefix(Path.GetFileName(f), out string map);
            if (p != null && (map == "_diff" || map == "_diffA" || map == "_col_01") && seen.Add(p)) yield return p;
        }
    }

    public static Texture2D FindMap(string assetPath, string prefix, params string[] maps)
    {
        string texDir = ProjectPath(assetPath + "/textures");
        if (!Directory.Exists(texDir)) return null;
        foreach (string map in maps)
            foreach (string f in Directory.GetFiles(texDir))
            {
                if (f.EndsWith(".meta")) continue;
                string p = SetPrefix(Path.GetFileName(f), out string m);
                if (p == prefix && m == map) return AssetDatabase.LoadAssetAtPath<Texture2D>(ToAssetPath(f));
            }
        return null;
    }

    private static Material CreateMaterialForSet(string assetPath, string prefix)
    {
        string path = $"{MAT_DIR}/PH_{prefix}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader simple = Shader.Find("Universal Render Pipeline/Simple Lit");
        if (mat == null) { mat = new Material(simple); AssetDatabase.CreateAsset(mat, path); }
        mat.shader = simple;

        Texture2D diffA = FindMap(assetPath, prefix, "_diffA");
        Texture2D diff = diffA != null ? diffA : FindMap(assetPath, prefix, "_diff", "_col_01");
        Texture2D nor = FindMap(assetPath, prefix, "_nor_gl");
        Texture2D emi = FindMap(assetPath, prefix, "_emission");
        ConfigureSimpleLit(mat, diff, nor, Color.white, diffA != null);
        if (emi != null)
        {
            mat.SetTexture("_EmissionMap", emi);
            mat.SetColor("_EmissionColor", Color.white);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        }
        mat.enableInstancing = true; // props répétés (caisses, tabourets, néons...)
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // Réglages URP/Simple Lit communs (aussi utilisés par le générateur pour ses variantes teintées)
    public static void ConfigureSimpleLit(Material mat, Texture2D baseMap, Texture2D normal, Color tint, bool alphaClip)
    {
        mat.SetTexture("_BaseMap", baseMap);
        mat.SetTexture("_MainTex", baseMap);
        mat.SetColor("_BaseColor", tint);
        mat.SetColor("_Color", tint);
        mat.SetTexture("_BumpMap", normal);
        if (normal != null) mat.EnableKeyword("_NORMALMAP"); else mat.DisableKeyword("_NORMALMAP");
        mat.SetFloat("_SpecularHighlights", 0f); // pas de spéculaire : moins cher sur iGPU et Quest
        mat.DisableKeyword("_SPECULAR_COLOR");
        mat.DisableKeyword("_SPECGLOSSMAP");
        mat.SetFloat("_ReceiveShadows", 1f);
        mat.DisableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", Color.black);
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
        if (alphaClip)
        {
            mat.SetFloat("_AlphaClip", 1f);
            mat.SetFloat("_Cutoff", 0.5f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.SetOverrideTag("RenderType", "TransparentCutout");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            mat.SetFloat("_Cull", 0f); // grillage et verre vus des deux côtés
        }
        else
        {
            mat.SetFloat("_AlphaClip", 0f);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.SetOverrideTag("RenderType", "Opaque");
            mat.renderQueue = -1;
            mat.SetFloat("_Cull", 2f);
        }
    }

    // ------------------------------------------------------------------------
    // Utilitaires
    // ------------------------------------------------------------------------
    public static string ProjectPath(string assetPath)
    {
        return Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetPath));
    }

    private static string ToAssetPath(string full)
    {
        string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..")).Replace('\\', '/').TrimEnd('/') + "/";
        return full.Replace('\\', '/').Replace(root, "");
    }

    private static string RemoveAccents(string s)
    {
        string d = s.Normalize(NormalizationForm.FormD);
        StringBuilder sb = new StringBuilder();
        foreach (char ch in d)
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) sb.Append(ch);
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    // Sans accents, espaces ni tirets longs
    private static string CleanName(string s)
    {
        string a = RemoveAccents(s).Replace('—', '_').Replace('–', '_').Replace(' ', '_');
        while (a.Contains("__")) a = a.Replace("__", "_");
        return a.Trim('_');
    }

    public static void EnsureFolder(string path)
    {
        string[] parts = path.Split('/');
        string cur = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = cur + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
            cur = next;
        }
    }
}
#endif
