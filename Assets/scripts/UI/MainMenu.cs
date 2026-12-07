using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Menu principal (scène de départ). Boutons : Jouer, Options, Quitter.
/// À placer sur le Canvas du menu principal.
/// </summary>
public class MainMenu : MonoBehaviour
{
    [Tooltip("Nom exact de la scène du labyrinthe (doit être dans File > Build Profiles).")]
    public string gameScene = "Labyrinthe";

    public GameObject mainPage;
    public GameObject optionsPage;
    public GameObject creditsPage;

    void Start()
    {
        ShowMainPage();
    }

    public void Play()
    {
        SceneManager.LoadScene(gameScene);
    }

    public void ShowMainPage()    => ShowOnly(mainPage);
    public void ShowOptionsPage() => ShowOnly(optionsPage);
    public void ShowCreditsPage() => ShowOnly(creditsPage);

    public void QuitGame()
    {
        Application.Quit();
    }

    void ShowOnly(GameObject page)
    {
        if (mainPage != null)    mainPage.SetActive(page == mainPage);
        if (optionsPage != null) optionsPage.SetActive(page == optionsPage);
        if (creditsPage != null) creditsPage.SetActive(page == creditsPage);
    }
}
