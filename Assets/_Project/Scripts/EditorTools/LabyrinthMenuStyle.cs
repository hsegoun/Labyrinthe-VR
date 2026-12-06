#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// ============================================================================
// LABYRINTHE D'ÉCHO - Style « sang » du menu pause : fond noir, écriture rouge ensanglantée
//
// Menu Labyrinthe > 8. Styliser le menu pause (noir et sang).
// Panneaux et boutons noirs avec liseré rouge sombre, texte rouge sang en majuscules avec contour
// sombre et coulure rouge vers le bas (matériau TextMesh Pro Assets/_Project/UI/Menu_Sang.mat).
// S'applique au prefab UI et au menu de la scène (bouton « Rejouer » compris). Relançable sans risque.
// ============================================================================
public static class LabyrinthMenuStyle
{
    private const string PREFAB = "Assets/_Project/Prefabs/UI/UI.prefab";
    private const string SCENE = "Assets/Scenes/SampleScene.unity";
    private const string MAT = "Assets/_Project/UI/Menu_Sang.mat";
    private const string CANVAS = "PauseMenucanvas";

    private static readonly Color Panel = new Color(0.015f, 0f, 0f, 0.96f);
    private static readonly Color Blood = new Color(0.62f, 0.02f, 0.02f, 1f);
    private static readonly Color DarkBlood = new Color(0.32f, 0f, 0f, 1f);

    [MenuItem("Labyrinthe/8. Styliser le menu pause (noir et sang)", false, 62)]
    public static void StyleMenu()
    {
        Material mat = BloodMaterial();
        GameObject root = PrefabUtility.LoadPrefabContents(PREFAB);
        int n = Style(root.transform, mat);
        PrefabUtility.SaveAsPrefabAsset(root, PREFAB);
        PrefabUtility.UnloadPrefabContents(root);

        // Dans la scène : objets ajoutés hors prefab (« Rejouer ») et éventuelles surcharges
        foreach (GameObject go in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            n += Style(go.transform, mat);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        Debug.Log($"[Menu] Style noir et sang appliqué ({n} éléments).");
    }

    public static void StyleForBatch()
    {
        var scene = EditorSceneManager.OpenScene(SCENE, OpenSceneMode.Single);
        StyleMenu();
        EditorSceneManager.SaveScene(scene);
    }

    private static int Style(Transform root, Material mat)
    {
        int n = 0;
        foreach (Canvas c in root.GetComponentsInChildren<Canvas>(true))
        {
            if (c.name != CANVAS) continue;
            Transform canvas = c.transform;

            foreach (Image img in canvas.GetComponentsInChildren<Image>(true))
            {
                Undo.RecordObject(img, "Menu sang");
                string name = img.gameObject.name;
                if (img.GetComponent<Button>() != null) img.color = Color.white; // teinte gérée par le bouton
                else if (name == "Fill" || name == "Checkmark" || name == "Handle") img.color = Blood;
                else if (name == "Background") img.color = new Color(0.08f, 0f, 0f, 1f);
                else img.color = Panel;
                n++;
            }

            foreach (Selectable s in canvas.GetComponentsInChildren<Selectable>(true))
            {
                Undo.RecordObject(s, "Menu sang");
                ColorBlock cb = s.colors;
                bool button = s is Button;
                cb.normalColor = button ? new Color(0.05f, 0f, 0f, 1f) : Color.white;
                cb.highlightedColor = button ? new Color(0.30f, 0.01f, 0.01f, 1f) : new Color(1f, 0.6f, 0.6f, 1f);
                cb.pressedColor = button ? new Color(0.50f, 0.02f, 0.02f, 1f) : new Color(1f, 0.4f, 0.4f, 1f);
                cb.selectedColor = button ? new Color(0.18f, 0f, 0f, 1f) : Color.white;
                cb.disabledColor = new Color(0.1f, 0.1f, 0.1f, 0.6f);
                cb.colorMultiplier = 1f;
                cb.fadeDuration = 0.08f;
                s.colors = cb;

                if (button)
                {
                    Outline o = s.GetComponent<Outline>();
                    if (o == null) o = Undo.AddComponent<Outline>(s.gameObject);
                    o.effectColor = DarkBlood;
                    o.effectDistance = new Vector2(3f, -3f);
                }
                n++;
            }

            foreach (TMP_Text t in canvas.GetComponentsInChildren<TMP_Text>(true))
            {
                Undo.RecordObject(t, "Menu sang");
                t.fontSharedMaterial = mat;
                t.color = Blood;
                t.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
                t.characterSpacing = 4f;
                n++;
            }
        }
        return n;
    }

    private static Material BloodMaterial()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MAT);
        TMP_FontAsset font = TMP_Settings.defaultFontAsset;
        if (mat == null)
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Project/UI")) AssetDatabase.CreateFolder("Assets/_Project", "UI");
            mat = new Material(font.material) { name = "Menu_Sang" };
            AssetDatabase.CreateAsset(mat, MAT);
        }
        mat.SetColor("_FaceColor", Color.white);              // la couleur vient du texte (rouge sang)
        mat.SetFloat("_FaceDilate", 0.1f);
        mat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.18f);  // contour sang séché
        mat.SetColor(ShaderUtilities.ID_OutlineColor, new Color(0.12f, 0f, 0f, 1f));
        mat.EnableKeyword(ShaderUtilities.Keyword_Underlay);   // coulure rouge sous les lettres
        mat.SetColor("_UnderlayColor", new Color(0.45f, 0f, 0f, 0.85f));
        mat.SetFloat("_UnderlayOffsetX", 0.05f);
        mat.SetFloat("_UnderlayOffsetY", -0.9f);
        mat.SetFloat("_UnderlayDilate", 0.25f);
        mat.SetFloat("_UnderlaySoftness", 0.55f);
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
#endif
