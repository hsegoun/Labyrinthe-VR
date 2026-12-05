using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using XRInputDevice = UnityEngine.XR.InputDevice;
using XRCommonUsages = UnityEngine.XR.CommonUsages;

// ============================================================================
// LABYRINTHE D'ÉCHO - Courir en VR
//
// Cliquer (enfoncer) le joystick gauche lance la course : la vitesse du déplacement continu
// (ContinuousMoveProvider du XR Origin) est multipliée par sprintMultiplier. La course s'arrête
// quand on relâche le joystick (plus de déplacement) ou qu'on le reclique.
// Sur PC, la course existe déjà dans SimplePlayerController (touche Maj).
//
// Le script ne modifie pas le rig : il ajuste seulement la vitesse au runtime et la remet
// à sa valeur d'origine ensuite. Aucun réglage dans la scène : il se crée tout seul.
// ============================================================================
public class VRSprint : MonoBehaviour
{
    public float sprintMultiplier = 1.8f; // même valeur que la course PC

    private ContinuousMoveProvider _move;
    private float _baseSpeed;
    private bool _sprinting, _wasSprinting, _clickWasDown;
    private float _nextSearch;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindAnyObjectByType<VRSprint>() != null) return;
        GameObject go = new GameObject("VRSprint");
        DontDestroyOnLoad(go); // reste actif après « Rejouer »
        go.AddComponent<VRSprint>();
    }

    private void Update()
    {
        if (!XRSettings.isDeviceActive) return;

        // Le fournisseur de déplacement peut changer (rechargement de la scène avec « Rejouer »)
        if (_move == null)
        {
            _sprinting = _wasSprinting = false;
            if (Time.unscaledTime < _nextSearch) return;
            _nextSearch = Time.unscaledTime + 1f;
            _move = FindAnyObjectByType<ContinuousMoveProvider>();
            if (_move == null) return;
            _baseSpeed = _move.moveSpeed;
        }

        XRInputDevice left = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
        bool click = left.isValid && left.TryGetFeatureValue(XRCommonUsages.primary2DAxisClick, out bool c) && c;
        Vector2 stick = left.isValid && left.TryGetFeatureValue(XRCommonUsages.primary2DAxis, out Vector2 v) ? v : Vector2.zero;

        if (click && !_clickWasDown) _sprinting = !_sprinting;
        _clickWasDown = click;
        if (stick.sqrMagnitude < 0.04f) _sprinting = false; // joystick relâché : on repasse à la marche
        if (!_move.isActiveAndEnabled) _sprinting = false; // menu pause : la locomotion est désactivée

        // Vitesse de marche : celle réglée par le joueur (curseur Vitesse du menu Options de confort)
        if (!_wasSprinting) _baseSpeed = _move.moveSpeed;
        float target = _sprinting ? _baseSpeed * sprintMultiplier : _baseSpeed;
        if (!Mathf.Approximately(_move.moveSpeed, target)) _move.moveSpeed = target;
        _wasSprinting = _sprinting;
    }

    private void OnDestroy()
    {
        if (_move != null) _move.moveSpeed = _baseSpeed;
    }
}
