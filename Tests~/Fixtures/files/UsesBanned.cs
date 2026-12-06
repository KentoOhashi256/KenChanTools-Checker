using UnityEngine;
public class UsesBanned : MonoBehaviour
{
    void Update()
    {
        if (Input.GetKey(KeyCode.Space)) Debug.Log("space");
    }
}
