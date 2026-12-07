using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Menu pause qui s'ouvre avec le bouton Menu de la manette gauche.
/// Le menu apparaît devant le joueur, le temps est figé et la locomotion désactivée.
/// À placer sur un objet toujours actif (PAS sur le panneau du menu lui-même).
/// </summary>
public class PauseMenu : MonoBehaviour
{
    [Header("Input")]
    [Tooltip("Ex. XRI Left > Menu dans XRI Default Input Actions.")]
    public InputActionReference menuAction;

    [Header("Références")]
    [Tooltip("Le Canvas World Space du menu pause.")]
    public GameObject menuPanel;
    [Tooltip("Panneau principal du menu (Reprendre / Options / Quitter).")]
    public GameObject mainPage;
    [Tooltip("Panneau des options de confort.")]
    public GameObject optionsPage;
    [Tooltip("La Main Camera du XR Origin.")]
    public Transform head;
    [Tooltip("L'objet 'Locomotion' sous le XR Origin (contient les providers).")]
    public GameObject locomotionRoot;

    [Header("Placement")]
    public float distance = 1.5f;
    public float heightOffset = -0.1f;

    [Header("Scènes")]
    public string mainMenuScene = "MainMenu";

    public bool IsPaused { get; private set; }

    void OnEnable()
    {
        if (menuAction != null)
        {
            menuAction.action.Enable();
            menuAction.action.performed += OnMenuPressed;
        }
    }

    void OnDisable()
    {
        if (menuAction != null)
            menuAction.action.performed -= OnMenuPressed;
        Time.timeScale = 1f; // sécurité : ne jamais laisser le jeu figé
    }

    void Start()
    {
        menuPanel.SetActive(false);
    }

    void Update()
    {
        // Raccourci pour tester dans l'éditeur sans casque
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            Toggle();

        // Test des messages (à retirer plus tard)
        if (Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame && GameMessages.Instance != null)
            GameMessages.Instance.Show("Porte verrouillée !");
    }

    void OnMenuPressed(InputAction.CallbackContext _) => Toggle();

    public void Toggle()
    {
        if (IsPaused) Resume();
        else Pause();
    }

    public void Pause()
    {
        IsPaused = true;
        PlaceInFrontOfPlayer();
        ShowMainPage();
        menuPanel.SetActive(true);
        Time.timeScale = 0f;
        // Désactiver le GameObject (et non les composants) préserve
        // les choix snap/continu faits par ComfortSettings.
        if (locomotionRoot != null) locomotionRoot.SetActive(false);
    }

    public void Resume()
    {
        IsPaused = false;
        menuPanel.SetActive(false);
        Time.timeScale = 1f;
        if (locomotionRoot != null) locomotionRoot.SetActive(true);
    }

    // --- Boutons ---

    public void ShowMainPage()
    {
        if (mainPage != null) mainPage.SetActive(true);
        if (optionsPage != null) optionsPage.SetActive(false);
    }

    public void ShowOptionsPage()
    {
        if (mainPage != null) mainPage.SetActive(false);
        if (optionsPage != null) optionsPage.SetActive(true);
    }

    public void RestartLevel()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void BackToMainMenu()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(mainMenuScene);
    }

    public void QuitGame()
    {
#if UNITY_EDITOR
        // Dans l'éditeur, Application.Quit() ne fait rien : on arrête le mode Play
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    /// <summary>Place le menu devant le regard du joueur, à l'horizontale.</summary>
    void PlaceInFrontOfPlayer()
    {
        if (head == null) return;

        Vector3 forward = head.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.001f) forward = head.up; // joueur qui regarde droit vers le bas/haut
        forward.y = 0f;
        forward.Normalize();

        Vector3 position = head.position + forward * distance;
        position.y += heightOffset;

        menuPanel.transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward));
    }
}