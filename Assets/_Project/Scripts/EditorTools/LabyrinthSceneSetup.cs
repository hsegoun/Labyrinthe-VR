#if UNITY_EDITOR
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// ============================================================================
// LABYRINTHE D'ÉCHO - Bouton « Rejouer » dans le menu pause de l'équipe
//
// Menu Labyrinthe > 7. Ajouter « Rejouer » au menu pause.
// Le PauseMenu (Assets/scripts/UI/PauseMenu.cs) a déjà RestartLevel() mais aucun bouton ne l'appelait.
// L'outil copie le bouton « Reprendre » de la page principale (dans la scène, le prefab UI n'est pas
// modifié), l'appelle « Rejouer », le branche sur RestartLevel() du même PauseMenu et répartit les
// 4 boutons verticalement (Reprendre, Rejouer, Options, Quitter). Sans effet s'il existe déjà.
//
// SetupForBatch : ouvre SampleScene, ajoute le bouton, régénère l'audio, valide la topologie, enregistre.
// ============================================================================
public static class LabyrinthSceneSetup
{
    private const string SCENE = "Assets/Scenes/SampleScene.unity";

    [MenuItem("Labyrinthe/7. Ajouter « Rejouer » au menu pause", false, 61)]
    public static void AddRestartButtonMenu()
    {
        if (AddRestartButton()) EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    public static bool AddRestartButton()
    {
        Button resume = Object.FindObjectsByType<Button>(FindObjectsInactive.Include)
            .FirstOrDefault(b => b.name == "ResumeButton" && b.transform.parent != null && b.transform.parent.name == "Mainpage");
        if (resume == null) { Debug.LogWarning("[Rejouer] Bouton « ResumeButton » (Mainpage) introuvable dans la scène."); return false; }
        Transform page = resume.transform.parent;
        if (page.Find("RestartButton") != null) { Debug.Log("[Rejouer] Le bouton existe déjà."); return false; }
        if (resume.onClick.GetPersistentEventCount() == 0 || !(resume.onClick.GetPersistentTarget(0) is PauseMenu menu))
        {
            Debug.LogWarning("[Rejouer] « Reprendre » n'est pas relié à un PauseMenu : bouton non ajouté.");
            return false;
        }

        GameObject copy = Object.Instantiate(resume.gameObject, page);
        copy.name = "RestartButton";
        Undo.RegisterCreatedObjectUndo(copy, "Bouton Rejouer");
        copy.transform.SetSiblingIndex(resume.transform.GetSiblingIndex() + 1);

        Button restart = copy.GetComponent<Button>();
        restart.onClick = new Button.ButtonClickedEvent();
        UnityEventTools.AddVoidPersistentListener(restart.onClick, new UnityAction(menu.RestartLevel));
        TMP_Text label = copy.GetComponentInChildren<TMP_Text>(true);
        if (label != null) label.text = "Rejouer";

        // Reprendre / Rejouer / Options / Quitter, de haut en bas, espacés de 120 (comme avant)
        string[] order = { "ResumeButton", "RestartButton", "OptionsButton", "QuitButton" };
        for (int i = 0; i < order.Length; i++)
        {
            RectTransform rt = page.Find(order[i]) as RectTransform;
            if (rt == null) continue;
            Undo.RecordObject(rt, "Bouton Rejouer");
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, 180f - 120f * i);
        }
        Debug.Log("[Rejouer] Bouton « Rejouer » ajouté au menu pause (PauseMenu.RestartLevel).");
        return true;
    }

    public static void SetupForBatch()
    {
        var scene = EditorSceneManager.OpenScene(SCENE, OpenSceneMode.Single);
        AddRestartButton();
        LabyrinthGenerator.RebuildAudioMenu();
        LabyrinthGenerator.ValidateMenu();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[Setup] Scène enregistrée.");
    }
}
#endif
