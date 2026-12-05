#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

// ============================================================================
// LABYRINTHE D'ÉCHO - Réglages d'import automatiques des assets tiers
// S'applique à tout fichier importé sous Assets/_Project/ThirdParty (Poly Haven et Mixamo).
//  Textures : 1024 max (murs, sols, personnages), 512 max (petits props), jamais 2048 ;
//             normal maps en "Normal map", maps techniques en linéaire (sRGB décoché) ;
//             compression Normal Quality (PC), ASTC 6x6 (Android / Quest) ; mipmaps activés.
//  Modèles  : Read/Write désactivé, compression Medium, UV de lightmap générés,
//             ni caméras ni lumières. Personnages Mixamo en Humanoid.
// ============================================================================
public class ThirdPartyImportRules : AssetPostprocessor
{
    private const string ROOT = "Assets/_Project/ThirdParty/";

    // Chemin importé « brut » (lisible, non compressé) le temps d'une conversion par LabyrinthAssetImporter
    public static string RawImport;

    private void OnPreprocessTexture()
    {
        string path = assetPath.Replace('\\', '/');
        if (!path.StartsWith(ROOT)) return;
        TextureImporter ti = (TextureImporter)assetImporter;
        if (path == RawImport)
        {
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = false;
            ti.isReadable = true;
            ti.mipmapEnabled = false;
            ti.maxTextureSize = 8192;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.ClearPlatformTextureSettings("Android");
            return;
        }
        string name = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();

        bool normal = name.Contains("_nor_gl") || name.Contains("normal");
        bool linear = name.Contains("_rough") || name.Contains("_metal") || name.Contains("_arm") || name.Contains("_ao")
                      || name.Contains("gloss") || name.Contains("specular") || name.Contains("_opacity") || name.Contains("_alpha");

        ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        if (!normal) ti.sRGBTexture = !linear;
        ti.mipmapEnabled = true;
        ti.isReadable = false;
        ti.alphaIsTransparency = name.EndsWith("_diffa");
        ti.wrapMode = TextureWrapMode.Repeat;
        ti.anisoLevel = 2;

        int max = MaxSize(path);
        ti.maxTextureSize = max;
        ti.textureCompression = TextureImporterCompression.Compressed; // "Normal Quality"
        ti.crunchedCompression = false;

        TextureImporterPlatformSettings android = ti.GetPlatformTextureSettings("Android");
        android.overridden = true;
        android.maxTextureSize = max;
        android.format = TextureImporterFormat.ASTC_6x6;
        android.textureCompression = TextureImporterCompression.Compressed;
        ti.SetPlatformTextureSettings(android);
    }

    // Murs, sols et personnages : 1024. Textures d'un modèle Poly Haven (petit prop) : 512.
    private static int MaxSize(string path)
    {
        if (path.Contains("/Mixamo/")) return 1024;
        string assetDir = Path.GetDirectoryName(Path.GetDirectoryName(path)); // .../<asset>/textures/x -> .../<asset>
        bool isModel = assetDir != null && Directory.Exists(assetDir) && Directory.GetFiles(assetDir, "*.fbx").Length > 0;
        return isModel ? 512 : 1024;
    }

    private const long HEAVY_MODEL_BYTES = 5L * 1024 * 1024;
    public const string NO_LIGHTMAP_UV = "noLightmapUV";

    private static bool IsHeavy(string path)
    {
        string full = Path.GetFullPath(path);
        return File.Exists(full) && new FileInfo(full).Length > HEAVY_MODEL_BYTES;
    }

    private void OnPreprocessModel()
    {
        string path = assetPath.Replace('\\', '/');
        if (!path.StartsWith(ROOT)) return;
        ModelImporter mi = (ModelImporter)assetImporter;

        mi.isReadable = false;
        mi.meshCompression = ModelImporterMeshCompression.Medium;
        mi.importCameras = false;
        mi.importLights = false;
        mi.importBlendShapes = false;
        mi.importVisibility = false;
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;

        if (path.Contains("/Mixamo/"))
        {
            // Humanoid : les poses des corps sont appliquées par valeurs de muscles (HumanPoseHandler)
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.importAnimation = false;
            mi.generateSecondaryUV = false; // corps figés éclairés par light probes : pas de lightmap
        }
        else
        {
            mi.animationType = ModelImporterAnimationType.None;
            mi.importAnimation = false;
            // UV de lightmap pour l'éclairage baké, sauf pour les modèles très denses (ex. root_cluster_01, 12 Mo) :
            // leur dépliage prend des dizaines de minutes et ces props sont de toute façon éclairés par light probes.
            // Marge minimale : avec la marge par défaut, le dépliage échoue sur les petits objets
            // (« Could not pack uvs ») et Unity laisse un maillage vide. En dernier recours,
            // LabyrinthAssetImporter marque le modèle "noLightmapUV" et il est importé sans UV de lightmap.
            mi.generateSecondaryUV = !IsHeavy(path) && mi.userData != NO_LIGHTMAP_UV;
            mi.secondaryUVMarginMethod = ModelImporterSecondaryUVMarginMethod.Manual;
            mi.secondaryUVPackMargin = 1f;
        }
    }
}
#endif
