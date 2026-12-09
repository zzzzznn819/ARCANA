
using UnityEngine;

public class MortarTrigger : MonoBehaviour
{
    public bool hasHerb = false;

    private void OnTriggerEnter(Collider other)
    {
        if (other.gameObject.name == "Test_Herb")
        {
            hasHerb = true;
            Debug.Log("材料已放入研磨碗！");
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.gameObject.name == "Test_Herb")
        {
            hasHerb = false;
            Debug.Log("材料已離開研磨碗！");
        }
    }
}
