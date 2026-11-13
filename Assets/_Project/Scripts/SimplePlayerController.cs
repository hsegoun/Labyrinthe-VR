using UnityEngine;
using UnityEngine.InputSystem;

// ============================================================================
// LABYRINTHE D'ÉCHO - Contrôleur de TEST sur PC (sans casque)
// Emplacement : Assets/_Project/Scripts/Runtime/SimplePlayerController.cs
//
// - Utilise le New Input System (comme XRI) : plus d'erreur avec "Active Input Handling".
// - Le corps tourne à l'horizontale, seule la caméra enfant s'incline : le joueur ne
//   "monte" plus vers le plafond en regardant en l'air (bug de la version précédente).
// - ZQSD sur clavier AZERTY / WASD sur QWERTY (touches physiques), Maj = courir.
// - Se désactive tout seul si un casque XR est actif : le XR Origin prend le relais.
// ============================================================================
[RequireComponent(typeof(CharacterController))]
public class SimplePlayerController : MonoBehaviour
{
    [Header("Déplacement")]
    [Tooltip("Même valeur que la locomotion continue VR pour tester les mêmes distances.")]
    public float moveSpeed = 2.0f;
    public float sprintMultiplier = 1.8f;
    public float gravity = -9.81f;

    [Header("Regard (souris)")]
    public Transform cameraPivot;
    [Tooltip("Degrés par pixel de mouvement de souris.")]
    public float lookSensitivity = 0.12f;

    [Header("XR")]
    public bool disableWhenXRActive = true;

    private CharacterController _controller;
    private float _pitch;
    private float _verticalSpeed;

    private void Awake()
    {
        _controller = GetComponent<CharacterController>();
        if (cameraPivot == null)
        {
            Camera cam = GetComponentInChildren<Camera>();
            if (cam != null) cameraPivot = cam.transform;
        }
    }

    private void Start()
    {
        if (disableWhenXRActive && UnityEngine.XR.XRSettings.isDeviceActive)
        {
            enabled = false;
            return;
        }
        LockCursor(true);
    }

    private void Update()
    {
        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;
        if (kb == null) return;

        // Échap libère la souris, clic gauche la reprend
        if (kb.escapeKey.wasPressedThisFrame) LockCursor(false);
        if (mouse != null && mouse.leftButton.wasPressedThisFrame) LockCursor(true);

        // 1. Regard : lacet sur le corps, tangage sur la caméra
        if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
        {
            Vector2 delta = mouse.delta.ReadValue() * lookSensitivity;
            transform.Rotate(0f, delta.x, 0f, Space.World);
            _pitch = Mathf.Clamp(_pitch - delta.y, -80f, 80f);
            if (cameraPivot != null) cameraPivot.localEulerAngles = new Vector3(_pitch, 0f, 0f);
        }

        // 2. Déplacement horizontal (touches physiques : W = Z sur AZERTY, A = Q)
        Vector2 input = Vector2.zero;
        if (kb.wKey.isPressed || kb.upArrowKey.isPressed) input.y += 1f;
        if (kb.sKey.isPressed || kb.downArrowKey.isPressed) input.y -= 1f;
        if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) input.x += 1f;
        if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) input.x -= 1f;

        Vector3 move = transform.right * input.x + transform.forward * input.y;
        if (move.sqrMagnitude > 1f) move.Normalize();
        float speed = moveSpeed * (kb.leftShiftKey.isPressed ? sprintMultiplier : 1f);

        // 3. Gravité (pas de saut : déconseillé en VR et inutile dans le niveau)
        if (_controller.isGrounded && _verticalSpeed < 0f) _verticalSpeed = -2f;
        _verticalSpeed += gravity * Time.deltaTime;

        _controller.Move((move * speed + Vector3.up * _verticalSpeed) * Time.deltaTime);
    }

    private static void LockCursor(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
