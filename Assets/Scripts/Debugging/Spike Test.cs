using UnityEngine;

public class SpikeTest : MonoBehaviour
{
    [SerializeField] private GameObject MM2Obj;
    [SerializeField] private GameObject crestObj;
    Vector3 shift = new Vector3(1000f, 0f, 0f);

    // Update is called once per frame
    void Update()
    {
        if (Input.GetKeyDown(KeyCode.F9))
        {
            Debug.Log($"Shift at frame {Time.frameCount}");
            MM2Obj.transform.position += shift;
            crestObj.transform.position += shift;
            Camera.main.transform.position += shift;
        }
        if (Input.GetKeyDown(KeyCode.F10))
        {
            Debug.Log($"Shift at frame {Time.frameCount}");
            MM2Obj.transform.position -= shift;
            crestObj.transform.position -= shift;
            Camera.main.transform.position -= shift;
        }
        //if (Time.unscaledDeltaTime > .05f) Debug.Log($"Slow frame {Time.frameCount}: {Time.unscaledDeltaTime * 1000f:F0} ms");

    }
}
