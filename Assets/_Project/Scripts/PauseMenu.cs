using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.XR;
using XRCommonUsages = UnityEngine.XR.CommonUsages;
using XRInputDevice = UnityEngine.XR.InputDevice;

// ============================================================================
// LABYRINTHE D'ÉCHO - Menu pause (PC et VR)
//
// Ouvrir / fermer : Échap (clavier), Start (manette), bouton Menu ≡ de la manette gauche (Quest).
// Le menu propose « Reprendre » et « Quitter ».
//  - PC  : souris, ou flèches + Entrée.
//  - VR  : joystick haut / bas pour choisir, gâchette ou bouton A / X pour valider
//          (les rayons XRI fonctionnent aussi s'il y en a sur le rig).
//
// Pendant la pause : Time.timeScale = 0 (portes, leviers, animations et physique figés), son en pause,
// contrôleur PC et locomotion VR désactivés le temps de la pause (puis remis dans leur état d'origine).
//
// Aucun réglage dans la scène : le menu se crée tout seul au lancement (RuntimeInitializeOnLoadMethod).
// Pour le retirer d'une scène, ajouter un objet avec PauseMenu et décocher « enabled ».
// ============================================================================
public class PauseMenu : MonoBehaviour
{
    [Tooltip("Distance du panneau devant les yeux (m).")]
    public float distance = 0.8f;

    public static bool IsPaused { get; private set; }

    private Canvas _canvas;
    private Button _resume, _quit;
    private Camera _camera;
    private float _timeScaleBefore = 1f;
    private readonly List<Behaviour> _frozen = new List<Behaviour>();
    private bool _menuWasDown, _submitWasDown;
    private int _stickDir;
    private bool _lockCursorOnResume, _lockCursorNow;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindAnyObjectByType<PauseMenu>(FindObjectsInactive.Include) != null) return;
        new GameObject("PauseMenu").AddComponent<PauseMenu>();
    }

    private void Awake()
    {
        IsPaused = false; // au cas où le rechargement de domaine est désactivé (Enter Play Mode Options)
        BuildUI();
        _canvas.gameObject.SetActive(false);
    }

    private void OnDisable()
    {
        if (IsPaused) SetPaused(false);
    }

    private void Update()
    {
        // --- Ouvrir / fermer ---
        bool toggle = false;
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame) toggle = true;
        Gamepad pad = Gamepad.current;
        if (pad != null && pad.startButton.wasPressedThisFrame) toggle = true;

        bool menuDown = XRButton(XRNode.LeftHand, XRCommonUsages.menuButton) || XRButton(XRNode.RightHand, XRCommonUsages.menuButton);
        if (menuDown && !_menuWasDown) toggle = true;
        _menuWasDown = menuDown;

        if (toggle) { SetPaused(!IsPaused); return; }
        if (!IsPaused) return;

        // --- Navigation à la manette VR (le clavier et la souris passent par l'EventSystem) ---
        float y = XRStick(XRNode.LeftHand).y + XRStick(XRNode.RightHand).y;
        int dir = y > 0.6f ? 1 : y < -0.6f ? -1 : 0;
        if (dir != 0 && dir != _stickDir) Select(dir > 0 ? _resume : _quit);
        _stickDir = dir;

        bool submit = false;
        foreach (XRNode hand in new[] { XRNode.LeftHand, XRNode.RightHand })
            submit |= XRButton(hand, XRCommonUsages.triggerButton) || XRButton(hand, XRCommonUsages.primaryButton);
        if (submit && !_submitWasDown)
        {
            GameObject sel = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            Button b = sel != null ? sel.GetComponent<Button>() : null;
            if (b != null) b.onClick.Invoke();
        }
        _submitWasDown = submit;
    }

    private void LateUpdate()
    {
        if (!_lockCursorNow) return;
        _lockCursorNow = false;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    // ========================================================================
    // PAUSE
    // ========================================================================
    public void SetPaused(bool paused)
    {
        if (paused == IsPaused) return;
        IsPaused = paused;

        if (paused)
        {
            _timeScaleBefore = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            FreezeControls();
            _lockCursorOnResume = Cursor.lockState == CursorLockMode.Locked || _frozen.Exists(b => b is SimplePlayerController);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            PlaceInFrontOfPlayer();
            _canvas.gameObject.SetActive(true);
            // Un appui encore enfoncé (gâchette, bouton Menu) ne doit pas valider tout de suite
            _submitWasDown = true;
            Select(_resume);
        }
        else
        {
            _canvas.gameObject.SetActive(false);
            Time.timeScale = _timeScaleBefore;
            AudioListener.pause = false;
            UnfreezeControls();
            // En LateUpdate : SimplePlayerController libère la souris sur Échap dans la même frame
            _lockCursorNow = _lockCursorOnResume && !XRSettings.isDeviceActive;
        }
    }

    public void Resume() { SetPaused(false); }

    public void Quit()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // Contrôleur PC et locomotion VR coupés pendant la pause (sinon le regard souris et le snap-turn
    // continuent : ils ne dépendent pas de Time.timeScale). Leur état d'origine est restauré ensuite.
    private void FreezeControls()
    {
        _frozen.Clear();
        foreach (SimplePlayerController c in FindObjectsByType<SimplePlayerController>(FindObjectsSortMode.None))
            if (c.enabled) { c.enabled = false; _frozen.Add(c); }
        foreach (UnityEngine.XR.Interaction.Toolkit.Locomotion.LocomotionProvider p in
                 FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Locomotion.LocomotionProvider>(FindObjectsSortMode.None))
            if (p.enabled) { p.enabled = false; _frozen.Add(p); }
    }

    private void UnfreezeControls()
    {
        foreach (Behaviour b in _frozen)
            if (b != null) b.enabled = true;
        _frozen.Clear();
    }

    // ========================================================================
    // PLACEMENT : panneau face au regard, à hauteur des yeux
    // ========================================================================
    private void PlaceInFrontOfPlayer()
    {
        _camera = PlayerCamera();
        if (_camera == null) return;
        Transform eye = _camera.transform;
        Vector3 fwd = Vector3.ProjectOnPlane(eye.forward, Vector3.up);
        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.ProjectOnPlane(eye.up, Vector3.up); // regard vertical
        fwd.Normalize();
        _canvas.transform.SetPositionAndRotation(eye.position + fwd * distance - Vector3.up * 0.05f, Quaternion.LookRotation(fwd));
        _canvas.worldCamera = _camera;
    }

    // La caméra réellement utilisée : celle du XR Origin si un casque est actif, sinon celle du joueur PC
    private static Camera PlayerCamera()
    {
        if (XRSettings.isDeviceActive)
        {
            Unity.XR.CoreUtils.XROrigin origin = FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
            if (origin != null && origin.Camera != null) return origin.Camera;
        }
        foreach (SimplePlayerController c in FindObjectsByType<SimplePlayerController>(FindObjectsSortMode.None))
        {
            Camera cam = c.GetComponentInChildren<Camera>();
            if (cam != null && cam.isActiveAndEnabled) return cam;
        }
        return Camera.main;
    }

    // ========================================================================
    // INTERFACE (uGUI en espace monde, construite par le script : aucun prefab)
    // ========================================================================
    private void BuildUI()
    {
        GameObject root = new GameObject("PauseMenu_Canvas", typeof(RectTransform));
        root.transform.SetParent(transform, false);
        _canvas = root.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.WorldSpace;
        _canvas.sortingOrder = 1000;
        RectTransform rt = (RectTransform)root.transform;
        rt.sizeDelta = new Vector2(800f, 560f);
        rt.localScale = Vector3.one * 0.0009f; // 0,72 m x 0,50 m
        root.AddComponent<GraphicRaycaster>();
        // Rayons XRI (s'il y en a sur le rig) : clic direct sur les boutons
        root.AddComponent<UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster>();

        // Toujours visible, même si un mur est plus proche que le panneau
        Material onTop = new Material(Shader.Find("UI/Default")) { name = "PauseMenu_SurTout" };
        onTop.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        Image bg = NewGraphic<Image>("Fond", root.transform, Vector2.zero, new Vector2(800f, 560f), onTop);
        bg.color = new Color(0.04f, 0.03f, 0.03f, 0.92f);
        Image frame = NewGraphic<Image>("Liseret", root.transform, new Vector2(0f, 255f), new Vector2(760f, 4f), onTop);
        frame.color = new Color(0.55f, 0.06f, 0.05f, 1f);

        Text title = NewGraphic<Text>("Titre", root.transform, new Vector2(0f, 180f), new Vector2(760f, 110f), onTop);
        SetText(title, font, "PAUSE", 84, new Color(0.85f, 0.12f, 0.10f));

        _resume = NewButton("Reprendre", "REPRENDRE", root.transform, new Vector2(0f, 40f), font, onTop, Resume);
        _quit = NewButton("Quitter", "QUITTER", root.transform, new Vector2(0f, -100f), font, onTop, Quit);

        Navigation nr = new Navigation { mode = Navigation.Mode.Explicit, selectOnDown = _quit, selectOnUp = _quit };
        Navigation nq = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = _resume, selectOnDown = _resume };
        _resume.navigation = nr;
        _quit.navigation = nq;

        Text hint = NewGraphic<Text>("Aide", root.transform, new Vector2(0f, -220f), new Vector2(760f, 60f), onTop);
        SetText(hint, font, "Échap / bouton Menu : reprendre", 30, new Color(0.7f, 0.66f, 0.6f));

        EnsureEventSystem();
    }

    private static T NewGraphic<T>(string name, Transform parent, Vector2 pos, Vector2 size, Material mat) where T : Graphic
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        T g = go.AddComponent<T>();
        g.material = mat;
        return g;
    }

    private static void SetText(Text t, Font font, string s, int size, Color color)
    {
        t.font = font;
        t.text = s;
        t.fontSize = size;
        t.color = color;
        t.alignment = TextAnchor.MiddleCenter;
        t.raycastTarget = false;
    }

    private static Button NewButton(string name, string label, Transform parent, Vector2 pos, Font font, Material mat, UnityEngine.Events.UnityAction action)
    {
        Image img = NewGraphic<Image>(name, parent, pos, new Vector2(520f, 110f), mat);
        img.color = Color.white;
        Button b = img.gameObject.AddComponent<Button>();
        ColorBlock cb = b.colors;
        cb.normalColor = new Color(0.20f, 0.17f, 0.15f);
        cb.highlightedColor = new Color(0.55f, 0.10f, 0.08f);
        cb.selectedColor = new Color(0.55f, 0.10f, 0.08f);
        cb.pressedColor = new Color(0.80f, 0.15f, 0.10f);
        cb.fadeDuration = 0.05f; // le fondu utilise le temps réel : il marche aussi en pause
        b.colors = cb;
        b.onClick.AddListener(action);

        Text t = NewGraphic<Text>("Texte", img.transform, Vector2.zero, new Vector2(520f, 110f), mat);
        SetText(t, font, label, 52, new Color(0.95f, 0.9f, 0.82f));
        return b;
    }

    private static void Select(Button b)
    {
        if (b != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(b.gameObject);
    }

    // Un seul EventSystem : on réutilise celui de la scène (XRI, par ex.) s'il existe
    private static void EnsureEventSystem()
    {
        if (FindAnyObjectByType<EventSystem>(FindObjectsInactive.Include) != null) return;
        GameObject es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        InputSystemUIInputModule module = es.AddComponent<InputSystemUIInputModule>();
        module.AssignDefaultActions();
    }

    // ========================================================================
    // MANETTES VR (API XR de base : fonctionne avec OpenXR sur Quest, sans action à configurer)
    // ========================================================================
    private static bool XRButton(XRNode node, InputFeatureUsage<bool> usage)
    {
        XRInputDevice d = InputDevices.GetDeviceAtXRNode(node);
        return d.isValid && d.TryGetFeatureValue(usage, out bool v) && v;
    }

    private static Vector2 XRStick(XRNode node)
    {
        XRInputDevice d = InputDevices.GetDeviceAtXRNode(node);
        return d.isValid && d.TryGetFeatureValue(XRCommonUsages.primary2DAxis, out Vector2 v) ? v : Vector2.zero;
    }
}
