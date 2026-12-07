// Placer ce fichier dans Assets/Editor/
// Menu : Outils > Matériaux manquants
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class FixMissingMaterials
{
    static readonly string[] DiffKeys = { "_diff", "_col", "albedo", "basecolor", "base_color" };

    [MenuItem("Outils/Matériaux manquants/1 - Lister")]
    static void ListMissing()
    {
        int count = 0;
        foreach (var r in FindRenderers())
        {
            if (!HasMissing(r)) continue;
            count++;
            Debug.Log($"[Manquant] {GetPath(r.transform)}", r);
        }
        Debug.Log($"[Manquant] Total : {count} objet(s). Clique sur une ligne pour sélectionner l'objet.");
    }

    [MenuItem("Outils/Matériaux manquants/2 - Réparer (Poly Haven)")]
    static void RepairMissing()
    {
        // Index de toutes les textures du projet : nom en minuscules -> chemin
        var textures = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets" })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => !p.Contains("/Editor/"))
            .ToList();

        var cache = new Dictionary<string, Material>();
        int repaired = 0, manual = 0;

        foreach (var r in FindRenderers())
        {
            if (!HasMissing(r)) continue;

            Material mat = null;
            foreach (var candidate in GetCandidateNames(r))
            {
                mat = GetOrCreateMaterial(candidate, textures, cache);
                if (mat != null) break;
            }

            if (mat == null)
            {
                manual++;
                Debug.LogWarning($"[À faire à la main] {GetPath(r.transform)} | mesh : {GetMeshPath(r)}", r);
                continue;
            }

            Undo.RecordObject(r, "Réparer matériaux manquants");
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
                if (mats[i] == null) mats[i] = mat;
            r.sharedMaterials = mats;
            EditorUtility.SetDirty(r);
            repaired++;
            Debug.Log($"[Réparé] {GetPath(r.transform)} -> {mat.name}", r);
        }

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkAllScenesDirty();
        Debug.Log($"[Réparation] {repaired} objet(s) réparé(s), {manual} à faire à la main. Pense à Cmd+S.");
    }

    // Noms possibles du modèle Poly Haven : nom du mesh, de l'objet, puis de ses parents
    static IEnumerable<string> GetCandidateNames(Renderer r)
    {
        var seen = new HashSet<string>();

        Mesh mesh = GetMesh(r);
        if (mesh != null)
        {
            // "Lantern_01_2305" -> "lantern_01"
            string n = Clean(Regex.Replace(mesh.name, @"_\d{3,}$", ""));
            if (seen.Add(n)) yield return n;
        }

        for (Transform t = r.transform; t != null; t = t.parent)
        {
            string n = Clean(t.name);
            if (n.Length >= 4 && seen.Add(n)) yield return n;
        }
    }

    static string Clean(string name)
    {
        string n = name.ToLower().Trim();
        n = Regex.Replace(n, @"\s*\(\d+\)$", ""); // "lantern_01 (1)" -> "lantern_01"
        n = Regex.Replace(n, @"_\d+k$", "");      // "utility_box_01_1k" -> "utility_box_01"
        return n;
    }

    static Material GetOrCreateMaterial(string name, List<string> textures, Dictionary<string, Material> cache)
    {
        if (cache.TryGetValue(name, out var cached)) return cached;

        // Textures dont le nom commence par "nom_du_modele_"
        var own = textures.Where(p => Path.GetFileNameWithoutExtension(p).ToLower().StartsWith(name + "_")).ToList();

        string Find(params string[] keys) => own.FirstOrDefault(p =>
        {
            string f = Path.GetFileNameWithoutExtension(p).ToLower();
            return keys.Any(k => f.Contains(k));
        });

        string diffPath = Find(DiffKeys);
        if (diffPath == null) { cache[name] = null; return null; }
        string norPath = Find("_nor_gl", "normal_gl") ?? Find("_nor", "normal");

        // Le matériau va dans le dossier du modèle (le parent du dossier "textures")
        string texFolder = Path.GetDirectoryName(diffPath).Replace('\\', '/');
        string folder = Path.GetFileName(texFolder).ToLower() == "textures"
            ? Path.GetDirectoryName(texFolder).Replace('\\', '/')
            : texFolder;

        // Un matériau existe déjà (par exemple fait à la main) ?
        foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { folder }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileNameWithoutExtension(p).ToLower().StartsWith(name))
            {
                var existing = AssetDatabase.LoadAssetAtPath<Material>(p);
                cache[name] = existing;
                return existing;
            }
        }

        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) { Debug.LogError("Shader URP/Lit introuvable."); return null; }

        var mat = new Material(shader);
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(diffPath));
        mat.SetFloat("_Smoothness", 0.3f);

        if (norPath != null)
        {
            if (AssetImporter.GetAtPath(norPath) is TextureImporter imp &&
                imp.textureType != TextureImporterType.NormalMap)
            {
                imp.textureType = TextureImporterType.NormalMap;
                imp.SaveAndReimport();
            }
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(norPath));
            mat.EnableKeyword("_NORMALMAP");
        }

        string matPath = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{name}_mat.mat");
        AssetDatabase.CreateAsset(mat, matPath);
        Debug.Log($"[Nouveau matériau] {matPath}");
        cache[name] = mat;
        return mat;
    }

    static IEnumerable<Renderer> FindRenderers()
    {
        return Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                     .Where(r => r is MeshRenderer || r is SkinnedMeshRenderer);
    }

    static bool HasMissing(Renderer r)
    {
        var mats = r.sharedMaterials;
        return mats.Length > 0 && mats.Any(m => m == null);
    }

    static Mesh GetMesh(Renderer r)
    {
        if (r is SkinnedMeshRenderer smr) return smr.sharedMesh;
        var mf = r.GetComponent<MeshFilter>();
        return mf != null ? mf.sharedMesh : null;
    }

    static string GetMeshPath(Renderer r)
    {
        Mesh mesh = GetMesh(r);
        if (mesh == null) return "(aucun mesh)";
        string p = AssetDatabase.GetAssetPath(mesh);
        return string.IsNullOrEmpty(p) ? $"{mesh.name} (pas de fichier)" : $"{p} [{mesh.name}]";
    }

    static string GetPath(Transform t)
    {
        string path = t.name;
        while (t.parent != null) { t = t.parent; path = t.name + "/" + path; }
        return path;
    }
}

