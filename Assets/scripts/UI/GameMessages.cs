using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// Messages courts affichés au joueur ("Porte verrouillée", "Clé trouvée"...).
/// Utilisation depuis n'importe quel script :
///
///     GameMessages.Instance.Show("Il te faut la clé rouge");
///
/// À placer sur un Canvas World Space avec une CanvasGroup.
/// Ajoute aussi le composant Lazy Follow (XRI) sur ce Canvas pour qu'il
/// suive doucement le regard au lieu d'être collé à la tête.
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class GameMessages : MonoBehaviour
{
    public static GameMessages Instance { get; private set; }

    public TMP_Text messageText;
    public float defaultDuration = 2.5f;
    public float fadeDuration = 0.3f;

    CanvasGroup group;
    Coroutine current;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        group = GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false; // ne bloque pas le rayon des manettes
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void Show(string message) => Show(message, defaultDuration);

    public void Show(string message, float duration)
    {
        messageText.text = message;
        if (current != null) StopCoroutine(current);
        current = StartCoroutine(ShowRoutine(duration));
    }

    IEnumerator ShowRoutine(float duration)
    {
        // Temps "unscaled" : fonctionne aussi quand le jeu est en pause
        yield return Fade(group.alpha, 1f);
        yield return new WaitForSecondsRealtime(duration);
        yield return Fade(1f, 0f);
        current = null;
    }

    IEnumerator Fade(float from, float to)
    {
        float t = 0f;
        while (t < fadeDuration)
        {
            t += Time.unscaledDeltaTime;
            group.alpha = Mathf.Lerp(from, to, t / fadeDuration);
            yield return null;
        }
        group.alpha = to;
    }
}
