using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Inventaire du joueur (clés, pierres...). Point de contact avec le code
/// des interactions de l'équipe :
///
///     InventoryManager.Instance.AddItem("cle_rouge");
///     if (InventoryManager.Instance.HasItem("cle_rouge")) { /* ouvrir la porte */ }
///
/// L'UI écoute les événements ItemAdded / ItemRemoved pour se mettre à jour.
/// À placer sur un objet de la scène de jeu (ex. "GameManager").
/// </summary>
public class InventoryManager : MonoBehaviour
{
    public static InventoryManager Instance { get; private set; }

    public event Action<string> ItemAdded;
    public event Action<string> ItemRemoved;

    readonly HashSet<string> items = new HashSet<string>();

    public IReadOnlyCollection<string> Items => items;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void AddItem(string id)
    {
        if (items.Add(id))
            ItemAdded?.Invoke(id);
    }

    public bool RemoveItem(string id)
    {
        if (!items.Remove(id)) return false;
        ItemRemoved?.Invoke(id);
        return true;
    }

    public bool HasItem(string id) => items.Contains(id);
}
