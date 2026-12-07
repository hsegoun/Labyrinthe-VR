using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Relie les contrôles du panneau Options à ComfortSettings
/// et affiche les valeurs actuelles quand le panneau s'ouvre.
/// À placer sur le panneau Options (dans le menu pause).
/// </summary>
public class ComfortSettingsUI : MonoBehaviour
{
    public ComfortSettings settings;

    [Header("Contrôles")]
    public Toggle snapTurnToggle;
    public Toggle vignetteToggle;
    public Slider moveSpeedSlider;   // ex. min 1, max 4
    public Slider snapAngleSlider;   // ex. min 15, max 90, Whole Numbers coché

    [Header("Libellés (optionnels)")]
    public TMP_Text moveSpeedLabel;
    public TMP_Text snapAngleLabel;

    void OnEnable()
    {
        if (settings == null) return;

        // Afficher les valeurs actuelles sans déclencher les callbacks
        snapTurnToggle?.SetIsOnWithoutNotify(settings.SnapTurn);
        vignetteToggle?.SetIsOnWithoutNotify(settings.VignetteOn);
        moveSpeedSlider?.SetValueWithoutNotify(settings.MoveSpeed);
        snapAngleSlider?.SetValueWithoutNotify(settings.SnapAngle);
        RefreshLabels();

        snapTurnToggle?.onValueChanged.AddListener(OnSnapTurn);
        vignetteToggle?.onValueChanged.AddListener(OnVignette);
        moveSpeedSlider?.onValueChanged.AddListener(OnMoveSpeed);
        snapAngleSlider?.onValueChanged.AddListener(OnSnapAngle);
    }

    void OnDisable()
    {
        snapTurnToggle?.onValueChanged.RemoveListener(OnSnapTurn);
        vignetteToggle?.onValueChanged.RemoveListener(OnVignette);
        moveSpeedSlider?.onValueChanged.RemoveListener(OnMoveSpeed);
        snapAngleSlider?.onValueChanged.RemoveListener(OnSnapAngle);
    }

    void OnSnapTurn(bool v)   { settings.SetSnapTurn(v); RefreshLabels(); }
    void OnVignette(bool v)   { settings.SetVignette(v); }
    void OnMoveSpeed(float v) { settings.SetMoveSpeed(v); RefreshLabels(); }
    void OnSnapAngle(float v) { settings.SetSnapAngle(v); RefreshLabels(); }

    void RefreshLabels()
    {
        if (moveSpeedLabel != null) moveSpeedLabel.text = $"Vitesse : {settings.MoveSpeed:0.0} m/s";
        if (snapAngleLabel != null) snapAngleLabel.text = $"Angle de rotation : {settings.SnapAngle:0}°";
        // L'angle n'a de sens qu'en mode snap
        if (snapAngleSlider != null) snapAngleSlider.interactable = settings.SnapTurn;
    }
}
