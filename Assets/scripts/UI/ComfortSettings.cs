using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

/// <summary>
/// Options de confort du joueur (rotation snap/continue, vignette, vitesse).
/// Les choix sont sauvegardés avec PlayerPrefs et réappliqués au lancement.
/// À placer sur un objet de la scène de jeu (ex. "GameSettings").
/// Écrit pour XR Interaction Toolkit 3.x.
/// </summary>
public class ComfortSettings : MonoBehaviour
{
    [Header("Providers de locomotion (enfants de XR Origin > Locomotion)")]
    public ContinuousMoveProvider moveProvider;
    public SnapTurnProvider snapTurnProvider;
    public ContinuousTurnProvider continuousTurnProvider;

    [Header("Gestionnaires d'input des manettes (Left/Right Controller)")]
    [Tooltip("Dans le XR Origin des Starter Assets, ce composant active l'input snap OU continu.")]
    public ControllerInputActionManager[] controllerInputManagers;

    [Header("Vignette de confort")]
    [Tooltip("L'objet TunnelingVignette sous la Main Camera.")]
    public GameObject vignette;

    [Header("Valeurs par défaut")]
    public bool defaultSnapTurn = true;
    public bool defaultVignette = true;
    public float defaultMoveSpeed = 2f;
    public float defaultSnapAngle = 45f;

    const string KeySnap = "comfort_snapTurn";
    const string KeyVignette = "comfort_vignette";
    const string KeySpeed = "comfort_moveSpeed";
    const string KeyAngle = "comfort_snapAngle";

    public bool SnapTurn { get; private set; }
    public bool VignetteOn { get; private set; }
    public float MoveSpeed { get; private set; }
    public float SnapAngle { get; private set; }

    void Awake()
    {
        SnapTurn   = PlayerPrefs.GetInt(KeySnap, defaultSnapTurn ? 1 : 0) == 1;
        VignetteOn = PlayerPrefs.GetInt(KeyVignette, defaultVignette ? 1 : 0) == 1;
        MoveSpeed  = PlayerPrefs.GetFloat(KeySpeed, defaultMoveSpeed);
        SnapAngle  = PlayerPrefs.GetFloat(KeyAngle, defaultSnapAngle);
        Apply();
    }

    // --- Méthodes appelées par l'UI (Toggle.onValueChanged, Slider.onValueChanged) ---

    public void SetSnapTurn(bool value)   { SnapTurn = value;   PlayerPrefs.SetInt(KeySnap, value ? 1 : 0); Save(); }
    public void SetVignette(bool value)   { VignetteOn = value; PlayerPrefs.SetInt(KeyVignette, value ? 1 : 0); Save(); }
    public void SetMoveSpeed(float value) { MoveSpeed = value;  PlayerPrefs.SetFloat(KeySpeed, value); Save(); }
    public void SetSnapAngle(float value) { SnapAngle = value;  PlayerPrefs.SetFloat(KeyAngle, value); Save(); }

    public void ResetToDefaults()
    {
        PlayerPrefs.DeleteKey(KeySnap);
        PlayerPrefs.DeleteKey(KeyVignette);
        PlayerPrefs.DeleteKey(KeySpeed);
        PlayerPrefs.DeleteKey(KeyAngle);
        Awake();
    }

    void Save()
    {
        PlayerPrefs.Save();
        Apply();
    }

    void Apply()
    {
        if (snapTurnProvider != null)
        {
            snapTurnProvider.enabled = SnapTurn;
            snapTurnProvider.turnAmount = SnapAngle;
        }
        if (continuousTurnProvider != null)
            continuousTurnProvider.enabled = !SnapTurn;

        if (controllerInputManagers != null)
            foreach (var manager in controllerInputManagers)
                if (manager != null) manager.smoothTurnEnabled = !SnapTurn;

        if (moveProvider != null)
            moveProvider.moveSpeed = MoveSpeed;

        if (vignette != null)
            vignette.SetActive(VignetteOn);
    }
}
