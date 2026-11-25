using UnityEngine;

public class KeyLock : MonoBehaviour
{
    public GameObject key;
    public DoorUnlock door;

    void OnTriggerEnter(Collider other)
    {
        if (other.gameObject == key)
            door.Open();
    }
}