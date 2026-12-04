using UnityEngine;

[ExecuteInEditMode]
[RequireComponent(typeof(Camera))]
public class CustomCameraScaler : MonoBehaviour
{

    private Camera mainCamera;
    private void Awake()
    {
        mainCamera = GetComponent<Camera>();
        if (mainCamera == null)
        {
            Debug.LogError("Camera component required!");
            return;
        }
    }

    public int PixelsPerUnit = 100;

    public int baseWidth = 480;
    public int baseHeight = 270;
    public float targetAspectRatio = 16f / 9f;

    private int lastHeight;
    private int lastWidth;
    private int lastPPU;

    private float screenAspectRatio;

    public void Update()
    {

        //if (lastHeight == Screen.height && lastPPU == PixelsPerUnit) return;

        lastHeight = Screen.height;
        lastWidth = Screen.width;
        lastPPU = PixelsPerUnit;

        screenAspectRatio = (float)Screen.width / (float)Screen.height;

        if (Screen.width % baseWidth == 0)
        {
            mainCamera.orthographicSize = baseWidth / (screenAspectRatio * (PixelsPerUnit * 2f));
        } else
        {
            mainCamera.orthographicSize = Screen.height / (PixelsPerUnit * 2f);
            //mainCamera.rect = new Rect(0f, 0f, 1f, 1f);
        }

    }
}