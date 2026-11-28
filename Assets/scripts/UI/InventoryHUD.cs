using System;
using UnityEngine;

/// <summary>
/// Panneau d'inventaire au poignet : chaque objet a une icône,
/// cachée au départ et affichée quand le joueur le ramasse.
/// À placer sur un Canvas World Space enfant de la manette gauche.
/// </summary>
public class InventoryHUD : MonoBehaviour
{
    [Serializable]
    public class ItemSlot
    {
        [Tooltip("Même identifiant que dans InventoryManager.AddItem (ex. cle_rouge).")]
        public string id;
        [Tooltip("Nom affiché dans le message (ex. Clé rouge).")]
        public string displayName;
        [Tooltip("L'icône (Image) de cet objet dans le panneau.")]
        public GameObject icon;
    }

    public ItemSlot[] slots;
    [Tooltip("Afficher un message quand un objet est ramassé.")]
    public bool showPickupMessage = true;

    void Start()
    {
        foreach (var slot in slots)
            if (slot.icon != null) slot.icon.SetActive(false);

        if (InventoryManager.Instance == null)
        {
            Debug.LogWarning("InventoryHUD : aucun InventoryManager dans la scène.");
            return;
        }

        InventoryManager.Instance.ItemAdded += OnItemAdded;
        InventoryManager.Instance.ItemRemoved += OnItemRemoved;

        // Au cas où des objets auraient été ajoutés avant le Start de ce script
        foreach (var id in InventoryManager.Instance.Items)
            SetIconVisible(id, true);
    }

    void OnDestroy()
    {
        if (InventoryManager.Instance == null) return;
        InventoryManager.Instance.ItemAdded -= OnItemAdded;
        InventoryManager.Instance.ItemRemoved -= OnItemRemoved;
    }

    void OnItemAdded(string id)
    {
        var slot = SetIconVisible(id, true);
        if (showPickupMessage && GameMessages.Instance != null)
            GameMessages.Instance.Show($"Objet trouvé : {(slot != null ? slot.displayName : id)}");
    }

    void OnItemRemoved(string id) => SetIconVisible(id, false);

    ItemSlot SetIconVisible(string id, bool visible)
    {
        foreach (var slot in slots)
        {
            if (slot.id != id) continue;
            if (slot.icon != null) slot.icon.SetActive(visible);
            return slot;
        }
        return null;
    }
}
