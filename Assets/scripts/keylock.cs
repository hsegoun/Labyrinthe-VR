using UnityEngine;

public class KeyLock : MonoBehaviour
{
    public GameObject key;
    public GameObject door;

    void OnTriggerEnter(Collider other)
    {
        if (other.gameObject == key)
        {
            door.SetActive(false); // la porte disparaît
            if (GameMessages.Instance != null)
                GameMessages.Instance.Show("Porte déverrouillée !");
        }
    }
}